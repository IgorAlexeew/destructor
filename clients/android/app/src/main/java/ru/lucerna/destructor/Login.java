package ru.lucerna.destructor;

import android.net.Uri;
import android.util.Base64;
import org.json.JSONObject;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.SecureRandom;

final class Login {
    private static String encode(byte[] bytes) {
        return Base64.encodeToString(bytes, Base64.NO_PADDING | Base64.NO_WRAP | Base64.URL_SAFE);
    }

    private static String random() {
        byte[] bytes = new byte[32];
        new SecureRandom().nextBytes(bytes);
        return encode(bytes);
    }

    static Uri start(Vault vault) throws Exception {
        String state = random(), verifier = random();
        String challenge = encode(MessageDigest.getInstance("SHA-256")
                .digest(verifier.getBytes(StandardCharsets.US_ASCII)));
        vault.save("login", new JSONObject().put("state", state).put("verifier", verifier)
                .put("created", System.currentTimeMillis()));
        return Uri.parse(BuildConfig.API + "auth/yandex/start").buildUpon()
                .appendQueryParameter("code_challenge", challenge)
                .appendQueryParameter("state", state).build();
    }

    static int finish(Vault vault, Uri uri) throws Exception {
        if (!uri.toString().startsWith(Browser.CALLBACK + "?") || uri.getFragment() != null ||
                uri.getAuthority() != null || uri.toString().length() > 8192) return R.string.login_cancelled;
        JSONObject login = vault.read("login");
        if (login == null) return R.string.login_cancelled;
        long age = System.currentTimeMillis() - login.getLong("created");
        if (age < 0 || age > 600000) {
            vault.delete("login");
            return R.string.login_cancelled;
        }
        if (uri.getQueryParameters("state").size() != 1 ||
                !login.getString("state").equals(uri.getQueryParameter("state"))) return R.string.login_cancelled;
        vault.delete("login");
        String code = uri.getQueryParameter("code");
        if (uri.getQueryParameterNames().size() != 2 || uri.getQueryParameters("code").size() != 1 ||
                code == null || code.isEmpty() || code.length() > 2048) return R.string.login_cancelled;

        Api.Result response = Api.exchange(code, login.getString("verifier"));
        if (response.status == 403) return R.string.denied;
        if (response.status != 200) return R.string.login_failed;
        response.data.getString("accessToken");
        response.data.getJSONObject("session").getString("id");
        vault.save("session", response.data);
        return 0;
    }
}
