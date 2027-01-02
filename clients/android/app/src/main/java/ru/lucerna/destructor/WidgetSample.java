package ru.lucerna.destructor;

import android.content.Context;
import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.util.Base64;
import android.util.SizeF;
import android.view.View;
import android.widget.FrameLayout;
import org.json.JSONException;
import org.json.JSONObject;

import java.io.ByteArrayOutputStream;

// Inflate the production RemoteViews off screen. Keep the two layers separate
// so changing opacity never redraws text or sends a stream of large messages.
record WidgetSample(Bitmap background, Bitmap content, boolean installed) {
    static WidgetSample draw(Context context, JSONObject request) throws JSONException {
        SizeF current = WidgetSizes.current(context);
        SizeF size = switch (request.getString("size")) {
            case "auto" -> current != null ? current : new SizeF(336, 240);
            case "narrow" -> new SizeF(148, 246);
            case "wide" -> new SizeF(350, 166);
            case "tall" -> new SizeF(320, 392);
            default -> throw new IllegalArgumentException();
        };
        int width = Math.min(1400, Math.round(size.getWidth()));
        int height = Math.min(1400, Math.round(size.getHeight()));
        var appearance = new WidgetAppearance(request.getString("theme"), request.getString("mode"),
                false, 16, request.getString("accent"));
        var views = new WidgetViews(context, request.optBoolean("loaded") ? request : null,
                true, request.optBoolean("offline"), appearance);
        View body = views.layout(width, height).apply(context, new FrameLayout(context));
        float density = context.getResources().getDisplayMetrics().density;
        int w = Math.max(1, Math.round(width * density));
        int h = Math.max(1, Math.round(height * density));
        body.measure(View.MeasureSpec.makeMeasureSpec(w, View.MeasureSpec.EXACTLY),
                View.MeasureSpec.makeMeasureSpec(h, View.MeasureSpec.EXACTLY));
        body.layout(0, 0, w, h);
        View backdrop = body.findViewById(R.id.widget_backdrop);
        Bitmap background = layer(backdrop);
        backdrop.setVisibility(View.INVISIBLE);
        return new WidgetSample(background, layer(body), current != null);
    }

    private static Bitmap layer(View view) {
        // A narrow preview can be enlarged to the width of the phone.
        float factor = Math.min(2f, 1080f / Math.max(view.getWidth(), view.getHeight()));
        int width = Math.max(1, Math.round(view.getWidth() * factor));
        int height = Math.max(1, Math.round(view.getHeight() * factor));
        Bitmap bitmap = Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888);
        var canvas = new Canvas(bitmap);
        canvas.scale(factor, factor);
        view.draw(canvas);
        return bitmap;
    }

    JSONObject encode() {
        try {
            return new JSONObject().put("background", image(background)).put("content", image(content))
                    .put("installed", installed);
        } catch (JSONException invalid) {
            throw new IllegalStateException(invalid);
        } finally {
            background.recycle();
            content.recycle();
        }
    }

    private static String image(Bitmap bitmap) {
        var stream = new ByteArrayOutputStream();
        if (!bitmap.compress(Bitmap.CompressFormat.PNG, 100, stream)) throw new IllegalStateException();
        return "data:image/png;base64," + Base64.encodeToString(stream.toByteArray(), Base64.NO_WRAP);
    }
}
