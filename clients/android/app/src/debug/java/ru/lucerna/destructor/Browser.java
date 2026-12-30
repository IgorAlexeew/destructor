package ru.lucerna.destructor;

import android.app.Activity;
import android.content.Intent;
import android.net.Uri;

// The debug APK has its own package, callback, loopback-only API and test identity.
final class Browser {
    static final String CALLBACK = "ru.lucerna-studio.destructor.debug:/oauth/callback";

    static void open(Activity activity, Uri start) {
        Uri testReturn = Uri.parse(CALLBACK).buildUpon()
                .appendQueryParameter("state", start.getQueryParameter("state"))
                .appendQueryParameter("code", "00+test/Code=").build();
        activity.startActivity(new Intent(Intent.ACTION_VIEW, testReturn, activity, MainActivity.class));
    }
}
