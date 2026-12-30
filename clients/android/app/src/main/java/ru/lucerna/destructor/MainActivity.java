package ru.lucerna.destructor;

import android.app.Activity;
import android.content.Intent;
import android.graphics.Color;
import android.graphics.Insets;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.view.WindowInsets;
import android.webkit.WebView;
import android.window.OnBackInvokedDispatcher;
import org.json.JSONException;
import org.json.JSONObject;

public final class MainActivity extends Activity {
    private WebView web;
    private Device device;
    private LocalPage page;
    private boolean ready;
    private Intent pending;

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
        if (Build.VERSION.SDK_INT >= 33) {
            getOnBackInvokedDispatcher().registerOnBackInvokedCallback(OnBackInvokedDispatcher.PRIORITY_DEFAULT,
                    this::back);
        }
    }

    private void request(JSONObject request) {
        long id = request.optLong("id", -1);
        String op = request.optString("op");
        if (id < 1) return;
        if ("init".equals(op)) {
            Intent initial = pending;
            pending = null;
            ready = true;
            open(initial, id);
            return;
        }
        if ("hide".equals(op) || "hold".equals(op)) {
            if ("hide".equals(op)) moveTaskToBack(true);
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

    @Override protected void onResume() {
        super.onResume();
        web.onResume();
        if (ready) page.event("active", true);
    }

    @Override protected void onPause() {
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
