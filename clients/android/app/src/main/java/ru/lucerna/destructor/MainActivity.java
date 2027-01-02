package ru.lucerna.destructor;

import android.app.Activity;
import android.content.Intent;
import android.graphics.Color;
import android.graphics.Insets;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.provider.Settings;
import android.widget.Toast;
import android.view.WindowInsets;
import android.webkit.WebView;
import android.window.OnBackInvokedDispatcher;
import org.json.JSONException;
import org.json.JSONObject;

import java.util.concurrent.CompletableFuture;

public final class MainActivity extends Activity {
    private WebView web;
    private Device device;
    private LocalPage page;
    private boolean ready;
    private boolean resumed;
    private final Runnable updateCheck = this::checkUpdates;
    private Intent pending;
    private long permissionRequest;
    private String pendingVersion;

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        pending = getIntent();
        setIntent(new Intent());
        device = new Device(this);
        web = new WebView(this);
        web.setBackgroundColor(Color.rgb(24, 30, 30));
        setContentView(web);
        if (Build.VERSION.SDK_INT >= 30) {
            getWindow().setDecorFitsSystemWindows(false);
            getWindow().getDecorView().setOnApplyWindowInsetsListener((view, insets) -> {
                Insets safe = insets.getInsets(WindowInsets.Type.systemBars() | WindowInsets.Type.displayCutout()
                        | WindowInsets.Type.ime());
                view.setPadding(safe.left, safe.top, safe.right, safe.bottom);
                return WindowInsets.CONSUMED;
            });
        }
        page = new LocalPage(web, this::request);
        UpdateJob.schedule(this);
        if (Build.VERSION.SDK_INT >= 33) {
            getOnBackInvokedDispatcher().registerOnBackInvokedCallback(OnBackInvokedDispatcher.PRIORITY_DEFAULT,
                    this::back);
        }
    }

    private void request(JSONObject request) {
        long id = request.optLong("id", -1);
        String op = request.optString("op");
        JSONObject input = request.optJSONObject("value");
        if (id < 1) return;
        if ("init".equals(op)) {
            Intent initial = pending;
            pending = null;
            ready = true;
            open(initial, id);
            checkUpdates();
            return;
        }
        if ("widgetPreview".equals(op)) {
            try {
                var sample = WidgetSample.draw(this, request.getJSONObject("value"));
                CompletableFuture.supplyAsync(sample::encode).whenComplete((image, error) ->
                        runOnUiThread(() -> {
                            if (!isDestroyed()) page.reply(id, image, error != null);
                        }));
            } catch (JSONException | RuntimeException unavailable) {
                page.reply(id, null, true);
            }
            return;
        }
        if ("installUpdate".equals(op)) {
            installUpdate(id, input == null ? "" : input.optString("version"));
            return;
        }
        if ("updatePermission".equals(op)) {
            if (BuildConfig.DEBUG || Build.VERSION.SDK_INT < 31) {
                page.reply(id, null, false);
                return;
            }
            try {
                if (input != null && input.optBoolean("open")) openInstallPermission();
                page.reply(id, SelfUpdate.allowed(this), false);
            } catch (RuntimeException unavailable) {
                page.reply(id, null, true);
            }
            return;
        }
        if ("hide".equals(op) || "hold".equals(op)) {
            if ("hide".equals(op)) moveTaskToBack(true);
            else UpdateJob.hold(this, input == null || input.optBoolean("enabled", true));
            page.reply(id, true, false);
            return;
        }
        Device.IO.execute(() -> {
            try {
                Object result = device.dispatch(op, request.getJSONObject("value"));
                runOnUiThread(() -> {
                    if (isDestroyed()) return;
                    if (result instanceof Uri login) {
                        try {
                            Browser.open(this, login);
                            page.reply(id, true, false);
                        } catch (RuntimeException unavailable) {
                            page.reply(id, null, true);
                        }
                    } else page.reply(id, result, false);
                });
            } catch (Exception failure) {
                runOnUiThread(() -> page.reply(id, null, true));
            }
        });
    }

    private void checkUpdates() {
        if (BuildConfig.DEBUG || !ready || !resumed) return;
        UpdateDownloads.IO.execute(() -> {
            var result = UpdateDownloads.check(getApplicationContext());
            runOnUiThread(() -> {
                if (isDestroyed() || !resumed) return;
                page.event("update", result.version());
                web.removeCallbacks(updateCheck);
                web.postDelayed(updateCheck, result.checkAfterMillis());
            });
        });
    }

    private void openInstallPermission() {
        startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                Uri.parse("package:" + getPackageName())));
    }

    private void installUpdate(long id, String version) {
        UpdateDownloads.IO.execute(() -> {
            boolean valid = UpdateDownloads.canInstall(getApplicationContext(), version);
            runOnUiThread(() -> {
                if (isDestroyed()) return;
                if (!valid) {
                    page.event("update", null);
                    page.reply(id, null, true);
                    checkUpdates();
                    return;
                }
                try {
                    if (!getPackageManager().canRequestPackageInstalls()) {
                        Toast.makeText(this, R.string.install_permission, Toast.LENGTH_LONG).show();
                        openInstallPermission();
                        permissionRequest = id;
                        pendingVersion = version;
                        return;
                    }
                    startActivity(UpdateProvider.install());
                    SelfUpdate.useSystemDialog(this, version);
                    page.reply(id, true, false);
                } catch (RuntimeException unavailable) {
                    page.reply(id, null, true);
                }
            });
        });
    }

    @Override protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        if (!ready) pending = intent;
        else open(intent, 0);
    }

    private static JSONObject route(Intent intent) throws JSONException {
        if (intent == null) return null;
        String action = intent.getStringExtra("route");
        if (action == null || !action.matches("new|edit|main")) return null;
        return new JSONObject().put("action", action).put("id", intent.getStringExtra("task"));
    }

    private void open(Intent intent, long requestId) {
        Device.IO.execute(() -> {
            try {
                Uri callback = intent != null && Intent.ACTION_VIEW.equals(intent.getAction()) ? intent.getData() : null;
                JSONObject route = route(intent);
                if (requestId == 0 && callback == null) {
                    if (route != null) runOnUiThread(() -> page.event("route", route));
                    return;
                }
                JSONObject state = device.init(callback, route);
                runOnUiThread(() -> {
                    if (requestId > 0) page.reply(requestId, state, false);
                    else page.event("signedIn", state);
                });
            } catch (Exception unavailable) {
                runOnUiThread(() -> {
                    if (requestId > 0) page.reply(requestId, null, true);
                    page.event("notice", getString(R.string.unavailable));
                });
            }
        });
    }

    @Override protected void onStart() {
        super.onStart();
        UpdateJob.visible(this, true);
    }

    @Override protected void onStop() {
        UpdateJob.visible(this, false);
        super.onStop();
    }

    @Override protected void onResume() {
        super.onResume();
        web.onResume();
        resumed = true;
        if (permissionRequest != 0) {
            long id = permissionRequest;
            permissionRequest = 0;
            if (getPackageManager().canRequestPackageInstalls()) installUpdate(id, pendingVersion);
            else page.reply(id, true, false);
            pendingVersion = null;
        }
        if (ready) {
            page.event("active", true);
            checkUpdates();
        }
    }

    @Override protected void onPause() {
        resumed = false;
        web.removeCallbacks(updateCheck);
        page.event("active", false);
        web.onPause();
        super.onPause();
    }

    @SuppressWarnings("deprecation")
    @Override public void onBackPressed() {
        back();
    }

    private void back() {
        if (ready) page.event("back", true);
        else moveTaskToBack(true);
    }

    @Override protected void onDestroy() {
        page.close();
        web.destroy();
        super.onDestroy();
    }
}
