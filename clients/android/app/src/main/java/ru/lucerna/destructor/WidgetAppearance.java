package ru.lucerna.destructor;

import android.content.SharedPreferences;
import android.widget.RemoteViews;
import org.json.JSONException;
import org.json.JSONObject;

// The launcher renders RemoteViews in its own process. Only the background image
// is translucent. The title, action targets and priority card stay opaque.
record WidgetAppearance(String theme, boolean transparent, int transparency) {
    private static final WidgetAppearance DEFAULT = new WidgetAppearance("night", false, 16);

    WidgetAppearance {
        if (!("night".equals(theme) || "pine".equals(theme) || "frost".equals(theme)) ||
                transparency < 1 || transparency > 22) throw new IllegalArgumentException();
    }

    static WidgetAppearance read(SharedPreferences preferences) {
        try {
            return new WidgetAppearance(preferences.getString("widgetTheme", DEFAULT.theme),
                    preferences.getBoolean("widgetTransparent", DEFAULT.transparent),
                    preferences.getInt("widgetTransparency", DEFAULT.transparency));
        } catch (ClassCastException | IllegalArgumentException damaged) {
            return DEFAULT;
        }
    }

    static WidgetAppearance parse(JSONObject input) throws JSONException {
        if (!(input.get("transparent") instanceof Boolean) || !(input.get("transparency") instanceof Integer))
            throw new IllegalArgumentException();
        return new WidgetAppearance(input.getString("theme"), input.getBoolean("transparent"),
                input.getInt("transparency"));
    }

    JSONObject json() throws JSONException {
        return new JSONObject().put("theme", theme).put("transparent", transparent).put("transparency", transparency);
    }

    void save(SharedPreferences.Editor editor) {
        editor.putString("widgetTheme", theme).putBoolean("widgetTransparent", transparent)
                .putInt("widgetTransparency", transparency);
    }

    private record Palette(int panel, int priority, int chip, int text, int lead, int icon, int accent) {}

    private Palette palette() {
        return switch (theme) {
            case "frost" -> new Palette(R.drawable.widget_frost, R.drawable.priority_frost, R.drawable.pill_frost,
                    0xff132526, 0xfffcfcf6, 0xff152f2b, 0xffc44814);
            case "pine" -> new Palette(R.drawable.widget_pine, R.drawable.priority_pine, R.drawable.pill_pine,
                    0xfff0f7ec, 0xff132e27, 0xffe1f4dd, 0xffff975b);
            default -> new Palette(R.drawable.widget_panel, R.drawable.priority, R.drawable.pill,
                    0xfff3f7fa, 0xff192733, 0xffe5edf4, 0xffff9657);
        };
    }

    void apply(RemoteViews views) {
        Palette colors = palette();
        views.setImageViewResource(R.id.widget_backdrop, colors.panel);
        views.setInt(R.id.widget_backdrop, "setImageAlpha", transparent ? Math.round(255 * (100 - transparency) / 100f) : 255);
        views.setInt(R.id.lead, "setBackgroundResource", colors.priority);
        views.setInt(R.id.widget_chip, "setBackgroundResource", colors.chip);
        views.setInt(R.id.widget_add, "setBackgroundResource", colors.chip);
        views.setInt(R.id.widget_add, "setColorFilter", colors.text);
        views.setInt(R.id.widget_mark, "setColorFilter", colors.accent);
        views.setInt(R.id.widget_next, "setColorFilter", colors.text);
        views.setInt(R.id.icon0, "setColorFilter", colors.lead);
        views.setTextColor(R.id.title0, colors.lead);
        views.setInt(R.id.stack_icon, "setColorFilter", colors.lead);
        views.setTextColor(R.id.stack_title, colors.lead);
        views.setTextColor(R.id.widget_label, colors.text);
        views.setTextColor(R.id.count, colors.text);
        views.setInt(R.id.ridge, "setColorFilter", colors.icon);
    }

    void applyRow(RemoteViews row) {
        Palette colors = palette();
        row.setInt(R.id.row_icon, "setColorFilter", colors.icon);
        row.setTextColor(R.id.row_title, colors.text);
    }
}
