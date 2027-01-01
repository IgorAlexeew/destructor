package ru.lucerna.destructor;

import android.content.Context;
import android.content.pm.PackageInfo;
import android.content.pm.PackageManager;
import android.os.Build;
import android.util.Base64;

import org.json.JSONObject;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;
import java.security.KeyFactory;
import java.security.MessageDigest;
import java.security.Signature;
import java.security.spec.X509EncodedKeySpec;
import java.util.Arrays;

final class UpdatePackage {
    final int code;
    final String version;
    final long size;
    private final String hash;

    private UpdatePackage(JSONObject android) throws Exception {
        code = android.getInt("versionCode");
        version = android.getString("version");
        size = android.getLong("size");
        hash = android.getString("sha256");
        if (code <= 0 || !version.matches("[0-9]+\\.[0-9]+\\." + code)
                || size <= 0 || size > 100L * 1024 * 1024 || !hash.matches("[a-f0-9]{64}")) {
            throw new SecurityException("Invalid Android update");
        }
    }

    static UpdatePackage verify(Context context, byte[] description) throws Exception {
        String pem;
        try (InputStream source = context.getAssets().open("update-key.pub")) {
            ByteArrayOutputStream data = new ByteArrayOutputStream();
            byte[] buffer = new byte[1024];
            for (int n; (n = source.read(buffer)) != -1;) data.write(buffer, 0, n);
            pem = data.toString("US-ASCII").replace("-----BEGIN PUBLIC KEY-----", "")
                    .replace("-----END PUBLIC KEY-----", "");
        }
        byte[] key = Base64.decode(pem, Base64.DEFAULT);
        JSONObject envelope = new JSONObject(new String(description, StandardCharsets.UTF_8));
        byte[] payload = Base64.decode(envelope.getString("payload"), Base64.DEFAULT);
        byte[] signature = Base64.decode(envelope.getString("signature"), Base64.DEFAULT);
        Signature verifier = Signature.getInstance("SHA256withRSA");
        verifier.initVerify(KeyFactory.getInstance("RSA").generatePublic(new X509EncodedKeySpec(key)));
        verifier.update(payload);
        if (!verifier.verify(signature)) throw new SecurityException("Invalid update signature");
        JSONObject manifest = new JSONObject(new String(payload, StandardCharsets.UTF_8));
        if (manifest.getInt("format") != 1) throw new SecurityException("Unknown update format");
        return new UpdatePackage(manifest.getJSONObject("android"));
    }

    @SuppressWarnings("deprecation") // Also support the single APK signer on Android 8.
    boolean matches(Context context, File apk) throws Exception {
        if (code <= BuildConfig.VERSION_CODE || !apk.isFile() || apk.length() != size) return false;
        MessageDigest sha = MessageDigest.getInstance("SHA-256");
        try (InputStream input = new FileInputStream(apk)) {
            byte[] buffer = new byte[65536];
            for (int n; (n = input.read(buffer)) != -1;) sha.update(buffer, 0, n);
        }
        byte[] digest = sha.digest();
        for (int i = 0; i < digest.length; i++) {
            if ((digest[i] & 255) != Integer.parseInt(hash.substring(i * 2, i * 2 + 2), 16)) return false;
        }
        PackageManager manager = context.getPackageManager();
        PackageInfo installed = manager.getPackageInfo(context.getPackageName(), PackageManager.GET_SIGNATURES);
        PackageInfo next = manager.getPackageArchiveInfo(apk.getPath(), PackageManager.GET_SIGNATURES);
        if (next == null || !context.getPackageName().equals(next.packageName)) return false;
        long actualCode = Build.VERSION.SDK_INT >= 28 ? next.getLongVersionCode() : next.versionCode;
        return actualCode == code && version.equals(next.versionName) && installed.signatures != null
                && installed.signatures.length == 1 && Arrays.equals(installed.signatures, next.signatures);
    }
}
