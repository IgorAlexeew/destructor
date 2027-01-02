package ru.lucerna.destructor;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageInstaller;

public final class UpdateReceiver extends BroadcastReceiver {
    static final String RESULT = BuildConfig.APPLICATION_ID + ".UPDATE_RESULT";

    @Override public void onReceive(Context context, Intent intent) {
        if (Intent.ACTION_MY_PACKAGE_REPLACED.equals(intent.getAction())) {
            UpdateJob.schedule(context);
            return;
        }
        if (!RESULT.equals(intent.getAction())) return;
        int status = intent.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE);
        int id = intent.getIntExtra(PackageInstaller.EXTRA_SESSION_ID, -1);
        if (status == PackageInstaller.STATUS_PENDING_USER_ACTION && id >= 0) {
            // Never open a confirmation screen on top of another app. Use the
            // existing install button to start an interactive installation instead.
            SelfUpdate.useSystemDialog(context, intent.getStringExtra("version"));
            SelfUpdate.abandon(context, id);
        }
    }
}
