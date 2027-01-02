package ru.lucerna.destructor;

import android.content.Context;
import android.content.SharedPreferences;
import android.net.Uri;
import org.json.JSONArray;
import org.json.JSONObject;

import java.io.IOException;
import java.time.Instant;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

// Activity and widget share this queue. Completing a task, updating the snapshot
// and ending a session cannot interleave with another local write.
final class Device {
    static final ExecutorService IO = Executors.newSingleThreadExecutor();
    private final Context app;
    private final Vault vault;
    private final SharedPreferences preferences;

    Device(Context context) {
        app = context.getApplicationContext();
        vault = new Vault(app);
        preferences = app.getSharedPreferences("destructor", Context.MODE_PRIVATE);
    }

    private void clear() {
        vault.delete("session");
        vault.delete("login");
        vault.delete("board");
        vault.delete("preview");
        renderWidget(null, false, false);
    }

    // The launcher and the activity must ignore snapshots left by another login,
    // even if the process stopped in the middle of clearing local data.
    private JSONObject readCache(String name, JSONObject account) {
        try {
            JSONObject saved = vault.read(name);
            if (saved == null) return null;
            if (account.getJSONObject("session").getString("id").equals(saved.optString("sessionId")))
                return saved.getJSONObject("data");
        } catch (Exception damaged) {
            // Reload incomplete or unreadable data from the API.
        }
        vault.delete(name);
        return null;
    }

    private void saveCache(String name, JSONObject account, JSONObject data) throws Exception {
        String sessionId = account.getJSONObject("session").getString("id");
        vault.save(name, new JSONObject().put("sessionId", sessionId).put("data", data));
    }

    private JSONObject session() throws Exception {
        JSONObject session = vault.read("session");
        if (session == null) return null;
        String expires = session.getJSONObject("session").getString("expiresAt");
        if (Instant.parse(expires).isAfter(Instant.now())) return session;
        clear();
        return null;
    }

    JSONObject init(Uri callback, JSONObject route) throws Exception {
        JSONObject state = new JSONObject().put("backdrop", preferences.getString("backdrop", "fjord"));
        state.put("appearance", WidgetAppearance.read(preferences).json());
        if (route != null) state.put("route", route);
        JSONObject session = session();
        if (session == null && callback != null) {
            try {
                int error = Login.finish(vault, callback);
                if (error != 0) state.put("error", app.getString(error));
                session = session();
            } catch (Exception error) {
                state.put("error", app.getString(R.string.login_failed));
            }
        }
        state.put("signedIn", session != null);
        if (session != null) state.put("cache", readCache("board", session));
        return state;
    }

    Object dispatch(String operation, JSONObject value) throws Exception {
        switch (operation) {
            case "login":
                if (session() != null) throw new IllegalStateException();
                return Login.start(vault);
            case "logout":
                JSONObject current = session();
                if (current != null) {
                    Api.Result result = Api.revoke(current);
                    if (result.status != 204 && result.status != 401) throw new IOException();
                }
                clear();
                return null;
            case "appearance":
                String key = value.getString("backdrop");
                if (!key.matches("fjord|taiga|aurora|graphite|mist|dunes")) throw new IllegalArgumentException();
                var editor = preferences.edit().putString("backdrop", key);
                WidgetAppearance.parse(value).save(editor);
                if (!editor.commit()) throw new IOException("Cannot save appearance");
                showCachedWidget();
                return null;
            case "cache":
                JSONObject active = session();
                if (active == null) throw new IllegalStateException();
                JSONObject latest = readCache("preview", active);
                if (latest != null && latest.getLong("revision") > value.getLong("revision")) return null;
                saveCache("board", active, value);
                savePreview(active, WidgetPreview.fromBoard(value));
                return null;
            case "tasks":
                JSONObject account = session();
                if (account == null) return new JSONObject().put("status", 401);
                Api.Result response = Api.tasks(account, value);
                if (response.status == 401) clear();
                return response.json();
            default:
                throw new IllegalArgumentException();
        }
    }

    private void savePreview(JSONObject account, JSONObject preview) throws Exception {
        JSONObject previous = readCache("preview", account);
        if (previous != null && previous.getLong("revision") > preview.getLong("revision")) return;
        saveCache("preview", account, preview);
        renderWidget(preview, true, false);
    }

    private void renderWidget(JSONObject preview, boolean signedIn, boolean offline) {
        if (preferences.getBoolean("widgetOffline", false) != offline)
            preferences.edit().putBoolean("widgetOffline", offline).apply();
        TaskWidget.render(app, preview, signedIn, offline, WidgetAppearance.read(preferences));
    }

    void showCachedWidget() {
        showCachedWidget(preferences.getBoolean("widgetOffline", false));
    }

    // Older versions only saved three rows. When offline, a matching board
    // can fill a larger widget without undoing a more recent widget action.
    private JSONObject cachedPreview(JSONObject account) throws Exception {
        JSONObject preview = readCache("preview", account);
        if (preview != null && preview.getJSONArray("items").length() >=
                Math.min(preview.getInt("count"), WidgetSizes.cacheSize(app))) return preview;
        JSONObject board = readCache("board", account);
        if (board == null || preview != null && board.getLong("revision") < preview.getLong("revision"))
            return preview;
        return WidgetPreview.fromBoard(board);
    }

    private void showCachedWidget(boolean offline) {
        try {
            JSONObject account = session();
            renderWidget(account != null ? cachedPreview(account) : null, account != null, offline);
        } catch (Exception unavailable) {
            renderWidget(null, false, true);
        }
    }

    void refreshWidget() {
        try {
            JSONObject account = session();
            if (account == null) {
                renderWidget(null, false, false);
                return;
            }
            Api.Result response = Api.top(account, WidgetSizes.cacheSize(app));
            if (response.status == 401) clear();
            else if (response.status == 200) savePreview(account, WidgetPreview.fromResponse(response.data));
            else showCachedWidget(true);
        } catch (Exception offline) {
            showCachedWidget(true);
        }
    }

    int complete(String id, long revision) {
        try {
            JSONObject account = session();
            if (account == null) return R.string.expired;
            Api.Result changed = Api.complete(account, id, revision);
            if (changed.status == 401) {
                clear();
                return R.string.expired;
            }
            if (changed.status == 404 || changed.status == 412) return R.string.stale;
            if (changed.status != 200) return R.string.retry;
            try { recordCompletion(account, id, revision, changed.data.getLong("revision")); }
            catch (Exception localFailure) {
                // The server already accepted this action. Never prompt for a second completion.
                vault.delete("board");
            }
            return 0;
        } catch (Exception offline) {
            showCachedWidget(true);
            return R.string.retry;
        }
    }

    private void recordCompletion(JSONObject account, String id, long before, long revision) throws Exception {
        JSONObject board = readCache("board", account);
        if (board != null && board.getLong("revision") == before && revision == before + 1) {
            JSONArray active = board.getJSONArray("main");
            for (int i = 0; i < active.length(); i++) {
                if (!id.equals(active.getJSONObject(i).getString("id"))) continue;
                JSONArray previous = board.getJSONArray("history");
                JSONArray history = new JSONArray().put(active.remove(i));
                for (int j = 0; j < previous.length(); j++) history.put(previous.get(j));
                board.put("history", history).put("revision", revision).put("updated", System.currentTimeMillis());
                saveCache("board", account, board);
                savePreview(account, WidgetPreview.fromBoard(board));
                return;
            }
        }
        JSONObject preview = readCache("preview", account);
        if (preview != null && preview.getLong("revision") == before)
            savePreview(account, WidgetPreview.afterCompletion(preview, id, revision));
    }
}
