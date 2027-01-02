package ru.lucerna.destructor;

import android.appwidget.AppWidgetManager;
import android.content.ComponentName;
import android.content.Context;
import android.content.res.Configuration;
import android.os.Build;
import android.os.Bundle;
import android.util.SizeF;
import android.widget.RemoteViews;

import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.function.BiFunction;

import static android.appwidget.AppWidgetManager.*;

final class WidgetSizes {
    @SuppressWarnings("deprecation") // Typed Bundle overload requires API 33.
    private static List<SizeF> exact(Bundle options) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            ArrayList<SizeF> sizes = options.getParcelableArrayList(OPTION_APPWIDGET_SIZES);
            if (sizes != null && !sizes.isEmpty() && sizes.size() <= 16 &&
                    sizes.stream().allMatch(s -> s != null && s.getWidth() > 0 && s.getHeight() > 0))
                return sizes;
        }
        return java.util.Collections.emptyList();
    }

    private static SizeF bounds(Bundle options, boolean landscape) {
        int w = options.getInt(landscape ? OPTION_APPWIDGET_MAX_WIDTH : OPTION_APPWIDGET_MIN_WIDTH);
        int h = options.getInt(landscape ? OPTION_APPWIDGET_MIN_HEIGHT : OPTION_APPWIDGET_MAX_HEIGHT);
        return new SizeF(w > 0 ? w : 345, h > 0 ? h : 240);
    }

    private static RemoteViews at(SizeF size, BiFunction<Integer, Integer, RemoteViews> render) {
        return render.apply(Math.round(size.getWidth()), Math.round(size.getHeight()));
    }

    static RemoteViews bind(Bundle options, BiFunction<Integer, Integer, RemoteViews> render) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            var layouts = new LinkedHashMap<SizeF, RemoteViews>();
            for (SizeF size : exact(options)) layouts.put(size, at(size, render));
            if (!layouts.isEmpty()) return new RemoteViews(layouts);
        }
        // Older launchers provide ranges. Let the host choose on rotation.
        SizeF portrait = bounds(options, false);
        SizeF landscape = bounds(options, true);
        RemoteViews normal = at(portrait, render);
        return landscape.equals(portrait) ? normal : new RemoteViews(at(landscape, render), normal);
    }

    // Fetch enough for a full-height widget in either orientation, plus a spare
    // task so a completion can fill the last visible row before the next refresh.
    static int cacheSize(Context context) {
        var config = context.getResources().getConfiguration();
        int height = Math.max(config.screenWidthDp, config.screenHeightDp);
        return Math.min(Api.PAGE_SIZE, WidgetLayout.maximumRows(height) + 1);
    }

    static SizeF current(Context context) {
        var manager = AppWidgetManager.getInstance(context);
        int[] widgets = manager.getAppWidgetIds(new ComponentName(context, TaskWidget.class));
        if (widgets.length == 0) return null;
        Bundle options = manager.getAppWidgetOptions(widgets[0]);
        SizeF expected = bounds(options, context.getResources().getConfiguration().orientation
                == Configuration.ORIENTATION_LANDSCAPE);
        SizeF closest = expected;
        double distance = Double.MAX_VALUE;
        for (SizeF size : exact(options)) {
            double diff = Math.hypot(size.getWidth() - expected.getWidth(), size.getHeight() - expected.getHeight());
            if (diff < distance) { closest = size; distance = diff; }
        }
        return closest;
    }
}
