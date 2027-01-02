package ru.lucerna.destructor;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

// Keep only titles and icons from the first page. Notes and the other lists stay in the app.
final class WidgetPreview {
    static JSONObject fromBoard(JSONObject board) throws JSONException {
        JSONArray items = board.getJSONArray("main");
        return build(board.getLong("revision"), items.length(), items);
    }

    // A widget may be newer than the app's complete snapshot. Discard only the
    // acknowledged item, then let the scheduled refresh fill the remaining slot.
    static JSONObject afterCompletion(JSONObject preview, String id, long revision) throws JSONException {
        JSONArray items = preview.getJSONArray("items");
        for (int i = 0; i < items.length(); i++) {
            if (id.equals(items.getJSONObject(i).getString("id"))) {
                items.remove(i);
                return build(revision, preview.getInt("count") - 1, items);
            }
        }
        return preview;
    }

    static JSONObject fromResponse(JSONObject response) throws JSONException {
        return build(response.getLong("revision"), response.getJSONObject("counts").getInt("required"),
                response.getJSONArray("items"));
    }

    private static JSONObject build(long revision, int count, JSONArray items) throws JSONException {
        JSONArray preview = new JSONArray();
        for (int i = 0; i < Math.min(items.length(), Api.PAGE_SIZE); i++) {
            JSONObject item = items.getJSONObject(i);
            preview.put(new JSONObject().put("id", item.getString("id")).put("title", item.getString("title"))
                    .put("art", item.optString("art", item.optString("icon", "none"))));
        }
        return new JSONObject().put("revision", revision).put("count", count).put("items", preview);
    }
}
