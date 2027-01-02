package ru.lucerna.destructor;

import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.res.TypedArray;
import android.net.Uri;
import android.util.TypedValue;
import android.view.View;
import android.widget.RemoteViews;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.Arrays;
import java.util.Locale;

// Both the launcher and the appearance editor inflate these same resources.
final class WidgetViews {
    private static final int FLAGS = PendingIntent.FLAG_IMMUTABLE | PendingIntent.FLAG_UPDATE_CURRENT;
    private final Context context;
    private final JSONArray tasks;
    private final int count;
    private final int empty;
    private final boolean offline;
    private final WidgetPalette palette;
    private final float density;
    private final float scale;
    private final long revision;

    WidgetViews(Context context, JSONObject preview, boolean signedIn, boolean offline, WidgetAppearance appearance) {
        this.context = context;
        this.offline = offline;
        var resources = context.getResources();
        palette = WidgetPalette.resolve(resources, appearance);
        density = resources.getDisplayMetrics().density;
        scale = resources.getConfiguration().fontScale;
        count = preview == null ? 0 : preview.optInt("count");
        JSONArray items = preview == null ? null : preview.optJSONArray("items");
        tasks = items == null ? new JSONArray() : items;
        empty = !signedIn ? R.string.sign_in : preview == null ? R.string.open_app : R.string.all_done;
        revision = preview == null ? -1 : preview.optLong("revision", -1);
    }

    private int px(float dp) { return Math.round(dp * density); }

    RemoteViews layout(int width, int height) {
        var fit = WidgetLayout.fit(width, height, scale, tasks.length(), count, offline);
        var views = new RemoteViews(context.getPackageName(), R.layout.tasks);
        palette.apply(views);
        views.setViewPadding(R.id.widget_body, px(fit.gutter()), px(6), px(fit.gutter()), px(6 + fit.surplus()));
        if (fit.surplus() > 46) {
            views.setViewPadding(R.id.ridge, px(12), px(height - fit.surplus()), px(12), px(6));
        }
        show(views, R.id.ridge, fit.surplus() > 46);
        header(views, fit, width);
        lead(views, fit, width);
        views.removeAllViews(R.id.rows);
        for (int i = 1; i < fit.rows(); i++) {
            var row = new RemoteViews(context.getPackageName(), R.layout.widget_row);
            palette.applyRow(row);
            int extra = px(fit.rowHeight() - WidgetLayout.ROW);
            row.setViewPadding(R.id.task_row, 0, extra / 2, 0, extra - extra / 2);
            row.setInt(R.id.row_title, "setMaxLines", fit.rowLines());
            if (width < 220) row.setViewPadding(R.id.row_title, px(2), 0, px(3), 0);
            int maxText = fit.rowLines() == 1 ? 23 : width < 160 ? 16 : 17;
            font(row, R.id.row_title, width < 220 ? 14 : 15, maxText);
            task(row, tasks.optJSONObject(i), R.id.row_title, R.id.row_icon);
            views.addView(R.id.rows, row);
        }
        return views;
    }

    private void header(RemoteViews views, WidgetLayout fit, int width) {
        views.setOnClickPendingIntent(R.id.open, open(context, "main", null));
        views.setOnClickPendingIntent(R.id.add, open(context, "new", null));
        String status = offline ? context.getString(R.string.offline) : String.format(Locale.ROOT, "%02d", count);
        views.setTextViewText(R.id.count, status);
        views.setContentDescription(R.id.open, context.getString(R.string.open_list) + ", " + status);
        show(views, R.id.widget_label, fit.label());
        show(views, R.id.widget_mark, fit.mark());
        show(views, R.id.widget_next, fit.arrow());
        font(views, R.id.widget_label, width < 240 ? 15 : 16, 23);
        font(views, R.id.count, 12, width < 160 ? 12 : 16);
        int inset = width < 160 ? 3 : 6;
        views.setViewPadding(R.id.open, px(inset), 0, 0, 0);
        int chip = px(width < 132 && offline ? 3 : width < 160 ? 6 : 8);
        views.setViewPadding(R.id.widget_chip, chip, 0, chip, 0);
    }

    private void lead(RemoteViews views, WidgetLayout fit, int width) {
        show(views, R.id.landscape, fit.artwork());
        show(views, R.id.widget_sun, fit.artwork());
        show(views, R.id.lead_stack, fit.stacked());
        show(views, R.id.lead_wide, !fit.stacked());
        if (fit.stacked()) {
            int maxText = Math.min(21, (int) ((fit.leadHeight() - 50) / (1.2 * fit.titleLines())));
            font(views, R.id.stack_title, fit.titleSize(), maxText);
            views.setInt(R.id.stack_title, "setMaxLines", fit.titleLines());
            task(views, tasks.optJSONObject(0), R.id.stack_title, R.id.stack_icon);
            return;
        }
        views.setInt(R.id.title0, "setMaxLines", fit.titleLines());
        font(views, R.id.title0, fit.titleSize(), Math.min(32, fit.leadHeight() / 2));
        int left = width < 180 ? 8 : width < 240 ? 12 : 16;
        views.setViewPadding(R.id.title0, px(left), 0, px(width < 240 ? 2 : 8), 0);
        int iconWidth = Math.round((width - fit.gutter() * 2 - 6) * .29f);
        int horizontal = px(Math.max(width < 200 ? 1 : 5, (iconWidth - 86) / 2f));
        int vertical = px(Math.max(4, (fit.leadHeight() - 86) / 2f));
        for (int id : new int[]{ R.id.icon0, R.id.widget_sun })
            views.setViewPadding(id, horizontal, vertical, horizontal, vertical);
        task(views, tasks.optJSONObject(0), R.id.title0, R.id.icon0);
    }

    private void font(RemoteViews views, int id, int sp, int maxDp) {
        views.setTextViewTextSize(id, TypedValue.COMPLEX_UNIT_SP, Math.min(sp, maxDp / scale));
    }

    private static void show(RemoteViews views, int id, boolean visible) {
        views.setViewVisibility(id, visible ? View.VISIBLE : View.GONE);
    }

    private void task(RemoteViews views, JSONObject task, int titleView, int iconView) {
        if (task == null) {
            PendingIntent main = open(context, "main", null);
            views.setTextViewText(titleView, context.getString(empty));
            views.setImageViewResource(iconView, R.drawable.mark);
            views.setContentDescription(iconView, context.getString(R.string.open_list));
            views.setOnClickPendingIntent(titleView, main);
            views.setOnClickPendingIntent(iconView, main);
            return;
        }
        String title = task.optString("title");
        views.setTextViewText(titleView, title);
        views.setImageViewResource(iconView, icon(context, task.optString("art")));
        views.setContentDescription(iconView, context.getString(R.string.complete, title));
        String id = task.optString("id");
        if (!id.isEmpty() && revision >= 0) {
            views.setOnClickPendingIntent(titleView, open(context, "edit", id));
            views.setOnClickPendingIntent(iconView, complete(context, id, revision));
        }
    }

    private static PendingIntent open(Context context, String route, String id) {
        Intent intent = new Intent(context, MainActivity.class)
                .setAction(BuildConfig.APPLICATION_ID + ".OPEN." + route + "." + id)
                .putExtra("route", route).putExtra("task", id)
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        return PendingIntent.getActivity(context, 0, intent, FLAGS);
    }

    private static PendingIntent complete(Context context, String id, long revision) {
        Intent intent = new Intent(context, TaskWidget.class).setAction(TaskWidget.COMPLETE)
                .setData(Uri.parse("destructor-widget://complete/" + id + "/" + revision))
                .putExtra("task", id).putExtra("revision", revision);
        return PendingIntent.getBroadcast(context, 0, intent, FLAGS);
    }

    private static int icon(Context context, String name) {
        var resources = context.getResources();
        int index = Arrays.binarySearch(resources.getStringArray(R.array.icon_names), name);
        if (index < 0) return R.drawable.art_plain;
        TypedArray icons = resources.obtainTypedArray(R.array.icon_drawables);
        try {
            return icons.getResourceId(index, R.drawable.art_plain);
        } finally {
            icons.recycle();
        }
    }
}
