package ru.lucerna.destructor;

import android.content.SharedPreferences;
import org.json.JSONException;
import org.json.JSONObject;

// Preferences are local to the device and survive account changes.
record WidgetAppearance(String theme, String mode, boolean transparent, int transparency, String accent) {
    private static final WidgetAppearance DEFAULT = new WidgetAppearance("night", "dark", false, 16, "orange");

    WidgetAppearance {
        if (theme == null || !theme.matches("night|pine|frost|coal|stone|ochre|sea|plum|clay") ||
                !("dark".equals(mode) || "light".equals(mode)) ||
                accent == null || !accent.matches("orange|sand|sage|sky|lilac|rose|silver") ||
                transparency < 1 || transparency > 22) throw new IllegalArgumentException();
    }

    // Before the mode selector, only Frost used a light background.
    static String originalMode(String theme) {
        return "frost".equals(theme) ? "light" : "dark";
    }

    static WidgetAppearance read(SharedPreferences preferences) {
        try {
            String theme = preferences.getString("widgetTheme", DEFAULT.theme);
            return new WidgetAppearance(theme, preferences.getString("widgetMode", originalMode(theme)),
                    preferences.getBoolean("widgetTransparent", DEFAULT.transparent),
                    preferences.getInt("widgetTransparency", DEFAULT.transparency),
                    preferences.getString("accent", DEFAULT.accent));
        } catch (ClassCastException | IllegalArgumentException damaged) {
            return DEFAULT;
        }
    }

    static WidgetAppearance parse(JSONObject input) throws JSONException {
        if (!(input.get("transparent") instanceof Boolean) || !(input.get("transparency") instanceof Integer))
            throw new IllegalArgumentException();
        String theme = input.getString("theme");
        return new WidgetAppearance(theme, input.optString("mode", originalMode(theme)), input.getBoolean("transparent"),
                input.getInt("transparency"), input.optString("accent", DEFAULT.accent));
    }

    JSONObject json() throws JSONException {
        return new JSONObject().put("theme", theme).put("mode", mode).put("accent", accent)
                .put("transparent", transparent).put("transparency", transparency);
    }

    void save(SharedPreferences.Editor editor) {
        editor.putString("widgetTheme", theme).putString("widgetMode", mode).putBoolean("widgetTransparent", transparent)
                .putInt("widgetTransparency", transparency).putString("accent", accent);
    }
}
