package ru.lucerna.destructor;

import android.app.PendingIntent;
import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProvider;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.res.Configuration;
import android.net.Uri;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.util.TypedValue;
import android.view.View;
import android.widget.RemoteViews;
import android.widget.Toast;
import org.json.JSONArray;
import org.json.JSONObject;

import java.util.Locale;

public final class TaskWidget extends AppWidgetProvider {
    private static final String COMPLETE = BuildConfig.APPLICATION_ID + ".COMPLETE";
    private static final int FLAGS = PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT;
    private static final int[] TITLES = { R.id.title0, R.id.title1, R.id.title2 };
    private static final int[] ICONS = { R.id.icon0, R.id.icon1, R.id.icon2 };
    private static final int[] ROWS = { R.id.lead, R.id.row1, R.id.row2 };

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
            try { new Device(context).showCachedWidget(false); }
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

    private static PendingIntent open(Context context, String route, String id) {
        Intent intent = new Intent(context, MainActivity.class)
                .setAction(BuildConfig.APPLICATION_ID + ".OPEN." + route + "." + id)
                .putExtra("route", route).putExtra("task", id)
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        return PendingIntent.getActivity(context, 0, intent, FLAGS);
    }

    private static PendingIntent complete(Context context, String id, long revision) {
        Intent intent = new Intent(context, TaskWidget.class).setAction(COMPLETE)
                .setData(Uri.parse("destructor-widget://complete/" + id + "/" + revision))
                .putExtra("task", id).putExtra("revision", revision);
        return PendingIntent.getBroadcast(context, 0, intent, FLAGS);
    }

    static void render(Context context, JSONObject preview, boolean signedIn, boolean offline) {
        AppWidgetManager manager = AppWidgetManager.getInstance(context);
        int[] widgets = manager.getAppWidgetIds(new ComponentName(context, TaskWidget.class));
        boolean landscape = context.getResources().getConfiguration().orientation == Configuration.ORIENTATION_LANDSCAPE;
        for (int widget : widgets) {
            Bundle options = manager.getAppWidgetOptions(widget);
            int height = options.getInt(landscape ?
                    AppWidgetManager.OPTION_APPWIDGET_MIN_HEIGHT : AppWidgetManager.OPTION_APPWIDGET_MAX_HEIGHT, 272);
            int width = options.getInt(landscape ?
                    AppWidgetManager.OPTION_APPWIDGET_MAX_WIDTH : AppWidgetManager.OPTION_APPWIDGET_MIN_WIDTH, 345);
            manager.updateAppWidget(widget, layout(context, preview, signedIn, offline, width, height));
        }
    }

    static RemoteViews layout(Context context, JSONObject preview, boolean signedIn, boolean offline,
                              int width, int height) {
        RemoteViews views = new RemoteViews(context.getPackageName(), R.layout.tasks);
        int count = preview == null ? 0 : preview.optInt("count");
        JSONArray tasks = preview == null ? new JSONArray() : preview.optJSONArray("items");
        PendingIntent main = open(context, "main", null);
        views.setOnClickPendingIntent(R.id.open, main);
        views.setOnClickPendingIntent(R.id.add, open(context, "new", null));
        views.setTextViewText(R.id.count, offline ? context.getString(R.string.offline) :
                String.format(Locale.ROOT, "%02d", count));
        int maxRows = height < 164 ? 1 : height < 215 ? 2 : 3;
        boolean compact = width < 285 || height < 170;
        views.setTextViewTextSize(R.id.title0, TypedValue.COMPLEX_UNIT_SP, compact ? 18 : 22);
        views.setInt(R.id.title0, "setMaxLines", height < 132 ? 1 : 2);
        for (int i = 0; i < ROWS.length; i++) {
            JSONObject task = tasks == null ? null : tasks.optJSONObject(i);
            boolean visible = i == 0 || task != null && i < maxRows;
            views.setViewVisibility(ROWS[i], visible ? View.VISIBLE : View.GONE);
            if (!visible) continue;
            if (task == null) {
                int text = !signedIn ? R.string.sign_in : preview == null ? R.string.open_app : R.string.all_done;
                views.setTextViewText(TITLES[i], context.getString(text));
                views.setOnClickPendingIntent(TITLES[i], main);
                views.setImageViewResource(ICONS[i], R.drawable.mark);
                views.setOnClickPendingIntent(ICONS[i], main);
                views.setContentDescription(ICONS[i], context.getString(R.string.open_list));
                continue;
            }
            String id = task.optString("id");
            String title = task.optString("title");
            views.setTextViewText(TITLES[i], title);
            views.setOnClickPendingIntent(TITLES[i], open(context, "edit", id));
            views.setImageViewResource(ICONS[i], icon(task.optString("art")));
            views.setContentDescription(ICONS[i], context.getString(R.string.complete, title));
            views.setOnClickPendingIntent(ICONS[i], complete(context, id, preview.optLong("revision")));
        }
        return views;
    }

    private static int icon(String name) {
        return switch (name) {
            case "document" -> R.drawable.art_document;
            case "camera" -> R.drawable.art_camera;
            case "package" -> R.drawable.art_package;
            case "coffee" -> R.drawable.art_coffee;
            case "light" -> R.drawable.art_light;
            case "auto" -> R.drawable.art_auto;
            case "mail" -> R.drawable.art_mail;
            case "house" -> R.drawable.art_house;
            case "tools" -> R.drawable.art_tools;
            case "book" -> R.drawable.art_book;
            case "pine" -> R.drawable.art_pine;
            case "sail" -> R.drawable.art_sail;
            default -> R.drawable.art_plain;
        };
    }
}
