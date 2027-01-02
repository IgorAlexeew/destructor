package ru.lucerna.destructor;

import org.json.JSONObject;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.util.UUID;

final class Api {
    static final int PAGE_SIZE = 100;
    private static final String ITEM = "tasks/[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}";

    static final class Result {
        final int status;
        final JSONObject data;
        final Long revision;

        Result(int status, JSONObject data, Long revision) {
            this.status = status;
            this.data = data;
            this.revision = revision;
        }

        JSONObject json() throws Exception {
            return new JSONObject().put("status", status).put("data", data).put("revision", revision);
        }
    }

    private static boolean allowed(String method, String path) {
        if (path.length() > 150) return false;
        return switch (method) {
            case "GET" -> path.matches("tasks\\?view=(required|pile|completed)&offset=[0-9]+&limit=" + PAGE_SIZE);
            case "POST" -> path.equals("tasks") ||
                    path.matches(ITEM + "/(complete|reopen(\\?position=[1-9][0-9]*)?)");
            case "PUT" -> path.matches(ITEM + "(/placement)?");
            case "DELETE" -> path.matches(ITEM);
            default -> false;
        };
    }

    static Result exchange(String code, String verifier) throws Exception {
        JSONObject body = new JSONObject().put("code", code).put("codeVerifier", verifier).put("device", "android");
        return send(null, "POST", "auth/yandex/session", null, body, 12000);
    }

    static Result revoke(JSONObject session) throws Exception {
        UUID id = UUID.fromString(session.getJSONObject("session").getString("id"));
        return send(session, "DELETE", "auth/sessions/" + id, null, null, 10000);
    }

    static Result tasks(JSONObject session, JSONObject args) throws Exception {
        String method = args.getString("method");
        String path = args.getString("path");
        if (!allowed(method, path)) throw new IllegalArgumentException();
        Long revision = args.isNull("revision") ? null : args.getLong("revision");
        return send(session, method, path, revision, args.optJSONObject("body"), 12000);
    }

    static Result top(JSONObject session, int limit) throws Exception {
        return send(session, "GET", "tasks?view=required&offset=0&limit=" + limit, null, null, 7000);
    }

    static Result complete(JSONObject session, String id, long revision) throws Exception {
        return send(session, "POST", "tasks/" + UUID.fromString(id) + "/complete", revision, null, 3500);
    }

    private static Result send(JSONObject session, String method, String path, Long revision,
                               JSONObject body, int timeout) throws Exception {
        HttpURLConnection connection = (HttpURLConnection) new URL(BuildConfig.API + path).openConnection();
        try {
            connection.setInstanceFollowRedirects(false);
            connection.setConnectTimeout(timeout);
            connection.setReadTimeout(timeout);
            connection.setUseCaches(false);
            connection.setRequestMethod(method);
            connection.setRequestProperty("Accept", "application/json");
            if (session != null) {
                connection.setRequestProperty("Authorization", "Bearer " + session.getString("accessToken"));
            }
            if (revision != null) {
                connection.setRequestProperty(method.equals("GET") ? "If-None-Match" : "If-Match", "\"" + revision + "\"");
            }
            if (body != null) {
                byte[] bytes = body.toString().getBytes(StandardCharsets.UTF_8);
                connection.setDoOutput(true);
                connection.setFixedLengthStreamingMode(bytes.length);
                connection.setRequestProperty("Content-Type", "application/json; charset=utf-8");
                try (OutputStream output = connection.getOutputStream()) {
                    output.write(bytes);
                }
            }
            int status = connection.getResponseCode();
            JSONObject data = null;
            if (status == 200 || status == 201) {
                try (InputStream input = connection.getInputStream()) {
                    data = read(input);
                }
            }
            String tag = connection.getHeaderField("ETag");
            Long version = tag != null && tag.matches("\"[0-9]+\"") ?
                    Long.valueOf(tag.substring(1, tag.length() - 1)) : null;
            return new Result(status, data, version);
        } finally {
            connection.disconnect();
        }
    }

    private static JSONObject read(InputStream input) throws Exception {
        ByteArrayOutputStream data = new ByteArrayOutputStream();
        byte[] buffer = new byte[8192];
        int length;
        while ((length = input.read(buffer)) != -1) {
            if (data.size() + length > 8 * 1024 * 1024) throw new IOException();
            data.write(buffer, 0, length);
        }
        return new JSONObject(new String(data.toByteArray(), StandardCharsets.UTF_8));
    }
}
