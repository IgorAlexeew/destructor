package ru.lucerna.destructor;

import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProvider;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.widget.Toast;
import org.json.JSONObject;

public final class TaskWidget extends AppWidgetProvider {
    static final String COMPLETE = BuildConfig.APPLICATION_ID + ".COMPLETE";

    @Override public void onUpdate(Context context, AppWidgetManager manager, int[] ids) {
        display(context);
        WidgetRefresh.schedule(context);
    }

    @Override public void onAppWidgetOptionsChanged(Context context, AppWidgetManager manager,
                                                   int widget, Bundle options) {
        display(context);
    }

    private void display(Context context) {
        PendingResult result = goAsync();
        Device.IO.execute(() -> {
            try { new Device(context).showCachedWidget(); }
            finally { if (result != null) result.finish(); }
        });
    }

    @Override public void onReceive(Context context, Intent intent) {
        if (!COMPLETE.equals(intent.getAction())) {
            super.onReceive(context, intent);
            return;
        }
        String id = intent.getStringExtra("task");
        long revision = intent.getLongExtra("revision", -1);
        if (id == null || revision < 0) return;
        PendingResult result = goAsync();
        Device.IO.execute(() -> {
            try {
                int message = new Device(context).complete(id, revision);
                if (message != 0) new Handler(Looper.getMainLooper()).post(() ->
                        Toast.makeText(context, message, Toast.LENGTH_LONG).show());
                WidgetRefresh.schedule(context);
            } finally { result.finish(); }
        });
    }

    static void render(Context context, JSONObject preview, boolean signedIn, boolean offline,
                       WidgetAppearance appearance) {
        AppWidgetManager manager = AppWidgetManager.getInstance(context);
        int[] widgets = manager.getAppWidgetIds(new ComponentName(context, TaskWidget.class));
        if (widgets.length == 0) return;
        var views = new WidgetViews(context, preview, signedIn, offline, appearance);
        for (int widget : widgets) {
            var options = manager.getAppWidgetOptions(widget);
            manager.updateAppWidget(widget, WidgetSizes.bind(options, views::layout));
        }
    }
}
