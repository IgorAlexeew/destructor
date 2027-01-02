package ru.lucerna.destructor;

import android.content.res.Resources;
import android.content.res.TypedArray;
import android.widget.RemoteViews;
import java.util.Arrays;

// Resolve the colours once per widget, including all its size variants.
record WidgetPalette(int panel, int priority, int chip, int text, int lead, int emphasis, int sun, int alpha) {
    static WidgetPalette resolve(Resources resources, WidgetAppearance style) {
        boolean light = style.mode().equals("light");
        int chip = light ? R.drawable.pill_light : R.drawable.pill_dark;
        int alpha = style.transparent() ? Math.round(255 * (100 - style.transparency()) / 100f) : 255;
        int theme = Arrays.binarySearch(resources.getStringArray(R.array.widget_themes),
                style.theme() + "_" + style.mode());
        int accent = Arrays.binarySearch(resources.getStringArray(R.array.widget_accents), style.accent());
        if (theme < 0 || accent < 0) throw new IllegalArgumentException("Unknown widget colours");
        return new WidgetPalette(
                drawable(resources, R.array.widget_panels, theme),
                drawable(resources, R.array.widget_cards, theme), chip,
                color(resources, R.array.widget_text, theme),
                color(resources, R.array.widget_lead, theme),
                color(resources, light ? R.array.widget_deep : R.array.widget_bright, accent),
                color(resources, light ? R.array.widget_deep : R.array.widget_sun, accent), alpha);
    }

    private static int drawable(Resources resources, int catalog, int index) {
        TypedArray array = resources.obtainTypedArray(catalog);
        try { return array.getResourceId(index, 0); }
        finally { array.recycle(); }
    }

    private static int color(Resources resources, int catalog, int index) {
        TypedArray array = resources.obtainTypedArray(catalog);
        try { return array.getColor(index, 0); }
        finally { array.recycle(); }
    }

    void apply(RemoteViews views) {
        // Only the background image is translucent. Keep the text and card opaque.
        views.setImageViewResource(R.id.widget_backdrop, panel);
        views.setInt(R.id.widget_backdrop, "setImageAlpha", alpha);
        views.setInt(R.id.lead, "setBackgroundResource", priority);
        views.setInt(R.id.widget_chip, "setBackgroundResource", chip);
        views.setInt(R.id.widget_add, "setBackgroundResource", chip);
        views.setInt(R.id.widget_add, "setColorFilter", emphasis);
        views.setInt(R.id.widget_mark, "setColorFilter", emphasis);
        views.setInt(R.id.widget_sun, "setColorFilter", sun);
        views.setInt(R.id.stack_sun, "setColorFilter", sun);
        views.setInt(R.id.widget_next, "setColorFilter", text);
        views.setInt(R.id.icon0, "setColorFilter", lead);
        views.setTextColor(R.id.title0, lead);
        views.setInt(R.id.stack_icon, "setColorFilter", lead);
        views.setTextColor(R.id.stack_title, lead);
        views.setTextColor(R.id.widget_label, text);
        views.setTextColor(R.id.count, text);
        views.setInt(R.id.ridge, "setColorFilter", text);
    }

    void applyRow(RemoteViews row) {
        row.setInt(R.id.row_icon, "setColorFilter", text);
        row.setTextColor(R.id.row_title, text);
    }
}
