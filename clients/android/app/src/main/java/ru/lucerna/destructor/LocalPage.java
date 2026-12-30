package ru.lucerna.destructor;

import android.annotation.SuppressLint;
import android.net.Uri;
import android.webkit.WebMessage;
import android.webkit.WebMessagePort;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import org.json.JSONException;
import org.json.JSONObject;

import java.io.ByteArrayInputStream;
import java.io.IOException;
import java.util.Collections;
import java.util.function.Consumer;

// Only this bundled document receives a message port. The WebView never fetches the API.
final class LocalPage extends WebViewClient {
    private static final String ORIGIN = "https://appassets.androidplatform.net";
    private static final String PAGE = ORIGIN + "/index.html";
    private final Consumer<JSONObject> handler;
    private WebMessagePort port;

    @SuppressLint("SetJavaScriptEnabled")
    LocalPage(WebView web, Consumer<JSONObject> handler) {
        this.handler = handler;
        web.setWebViewClient(this);
        WebSettings settings = web.getSettings();
        settings.setAllowFileAccess(false);
        settings.setAllowContentAccess(false);
        settings.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        settings.setCacheMode(WebSettings.LOAD_NO_CACHE);
        settings.setJavaScriptEnabled(true);
        settings.setJavaScriptCanOpenWindowsAutomatically(false);
        settings.setSupportMultipleWindows(false);
        settings.setSupportZoom(false);
        web.loadUrl(PAGE);
    }

    @Override public boolean shouldOverrideUrlLoading(WebView web, WebResourceRequest request) {
        return true;
    }

    @Override public WebResourceResponse shouldInterceptRequest(WebView web, WebResourceRequest request) {
        String url = request.getUrl().toString();
        if (url.startsWith(ORIGIN + "/") && request.getMethod().equals("GET")) {
            String name = url.substring(ORIGIN.length() + 1);
            if (name.matches("[a-z-]+\\.(js|css)") || name.equals("index.html")) {
                String type = name.endsWith(".js") ? "text/javascript" :
                        (name.endsWith(".css") ? "text/css" : "text/html");
                try {
                    return new WebResourceResponse(type, "utf-8", 200, "OK",
                            Collections.singletonMap("Cache-Control", "no-store"), web.getContext().getAssets().open(name));
                } catch (IOException missing) {
                    // Unknown resources cannot fall through to a network load.
                }
            }
        }
        return new WebResourceResponse("text/plain", "utf-8", 404, "Not Found",
                Collections.emptyMap(), new ByteArrayInputStream(new byte[0]));
    }

    @Override public void onPageFinished(WebView web, String url) {
        if (!PAGE.equals(url) || port != null) return;
        WebMessagePort[] ports = web.createWebMessageChannel();
        port = ports[0];
        port.setWebMessageCallback(new WebMessagePort.WebMessageCallback() {
            @Override public void onMessage(WebMessagePort from, WebMessage message) {
                if (from != port || message.getData() == null) return;
                try {
                    handler.accept(new JSONObject(message.getData()));
                } catch (JSONException invalid) {
                    // Non-JSON messages have no operation or reply identifier.
                }
            }
        });
        web.postWebMessage(new WebMessage("destructor", new WebMessagePort[]{ports[1]}), Uri.parse(ORIGIN));
    }

    void reply(long id, Object value, boolean failed) {
        try {
            send(new JSONObject().put("id", id).put("value", value).put("error", failed ? "failed" : null));
        } catch (JSONException invalid) {
            throw new IllegalStateException(invalid);
        }
    }

    void event(String event, Object value) {
        try {
            send(new JSONObject().put("event", event).put("value", value));
        } catch (JSONException invalid) {
            throw new IllegalStateException(invalid);
        }
    }

    private void send(JSONObject message) {
        if (port != null) port.postMessage(new WebMessage(message.toString()));
    }

    void close() {
        if (port != null) port.close();
        port = null;
    }
}
