package ru.lucerna.destructor;

import android.content.Context;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.AtomicFile;
import org.json.JSONObject;

import java.io.File;
import java.io.FileOutputStream;
import java.nio.charset.StandardCharsets;
import java.security.KeyStore;
import java.util.Arrays;

import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;
import javax.crypto.spec.GCMParameterSpec;

// All calls run on the device executor. Only the OS keystore holds the wrapping key.
final class Vault {
    private static final String PROVIDER = "AndroidKeyStore";
    private static final String ALIAS = "destructor.device";
    private final File directory;
    private SecretKey secret;

    Vault(Context context) {
        directory = context.getNoBackupFilesDir();
    }

    private SecretKey key() throws Exception {
        if (secret != null) return secret;
        KeyStore keys = KeyStore.getInstance(PROVIDER);
        keys.load(null);
        secret = (SecretKey) keys.getKey(ALIAS, null);
        if (secret == null) {
            KeyGenerator generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, PROVIDER);
            generator.init(new KeyGenParameterSpec.Builder(ALIAS,
                    KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
                    .setKeySize(256)
                    .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                    .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build());
            secret = generator.generateKey();
        }
        return secret;
    }

    private AtomicFile file(String name) {
        return new AtomicFile(new File(directory, name + ".bin"));
    }

    void save(String name, JSONObject value) throws Exception {
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.ENCRYPT_MODE, key());
        cipher.updateAAD(name.getBytes(StandardCharsets.UTF_8));
        byte[] cipherText = cipher.doFinal(value.toString().getBytes(StandardCharsets.UTF_8));
        AtomicFile destination = file(name);
        FileOutputStream stream = destination.startWrite();
        try {
            stream.write(cipher.getIV());
            stream.write(cipherText);
            destination.finishWrite(stream);
        } catch (Exception error) {
            destination.failWrite(stream);
            throw error;
        }
    }

    JSONObject read(String name) throws Exception {
        AtomicFile source = file(name);
        byte[] payload;
        try {
            payload = source.readFully();
        } catch (java.io.FileNotFoundException missing) {
            return null;
        }
        if (payload.length < 28) throw new java.io.IOException();
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.DECRYPT_MODE, key(), new GCMParameterSpec(128, Arrays.copyOf(payload, 12)));
        cipher.updateAAD(name.getBytes(StandardCharsets.UTF_8));
        byte[] clear = cipher.doFinal(payload, 12, payload.length - 12);
        return new JSONObject(new String(clear, StandardCharsets.UTF_8));
    }

    void delete(String name) {
        file(name).delete();
    }
}
