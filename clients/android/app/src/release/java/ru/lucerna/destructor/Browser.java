package ru.lucerna.destructor;

import android.app.Activity;
import android.content.Intent;
import android.net.Uri;

final class Browser {
    static final String CALLBACK = "ru.lucerna-studio.destructor:/oauth/callback";

    static void open(Activity activity, Uri uri) {
        activity.startActivity(new Intent(Intent.ACTION_VIEW, uri).addCategory(Intent.CATEGORY_BROWSABLE));
    }
}
