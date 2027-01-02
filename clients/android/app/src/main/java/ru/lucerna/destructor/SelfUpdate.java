package ru.lucerna.destructor;

import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageInstaller;
import android.os.Build;

import java.io.FileInputStream;
import java.util.concurrent.TimeUnit;
import java.util.function.BooleanSupplier;

// The scheduler and foreground checks use UpdateDownloads.IO, so a new download
// cannot replace the verified APK between this check and the last write.
final class SelfUpdate {
    static boolean allowed(Context app) {
        return !BuildConfig.DEBUG && Build.VERSION.SDK_INT >= Build.VERSION_CODES.S
                && app.getPackageManager().canRequestPackageInstalls();
    }

    static void useSystemDialog(Context app, String version) {
        app.getSharedPreferences("updates", Context.MODE_PRIVATE).edit().putString("manual", version).apply();
    }

    static boolean canAttempt(String version, String manual, String previous, long elapsed) {
        return !version.equals(manual) && (!version.equals(previous) ||
                elapsed < 0 || elapsed >= TimeUnit.HOURS.toMillis(1));
    }

    static void install(Context app, String version, BooleanSupplier idle) {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.S || !allowed(app)) return;
        var attempts = app.getSharedPreferences("updates", Context.MODE_PRIVATE);
        long elapsed = System.currentTimeMillis() - attempts.getLong("time", 0);
        if (!canAttempt(version, attempts.getString("manual", null), attempts.getString("version", null), elapsed))
            return;
        if (!UpdateDownloads.canInstall(app, version) || !idle.getAsBoolean()) return;

        var installer = app.getPackageManager().getPackageInstaller();
        var apk = UpdateDownloads.installer(app);
        int sessionId = -1;
        try {
            var params = new PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL);
            params.setAppPackageName(app.getPackageName());
            params.setSize(apk.length());
            params.setRequireUserAction(PackageInstaller.SessionParams.USER_ACTION_NOT_REQUIRED);
            sessionId = installer.createSession(params);
            try (var session = installer.openSession(sessionId)) {
                try (var input = new FileInputStream(apk);
                     var target = session.openWrite("base.apk", 0, apk.length())) {
                    byte[] buffer = new byte[65536];
                    for (int n; (n = input.read(buffer)) != -1;) target.write(buffer, 0, n);
                    session.fsync(target);
                }
                var callback = new Intent(app, UpdateReceiver.class).setAction(UpdateReceiver.RESULT)
                        .putExtra("version", version);
                // PackageInstaller supplies the result extras. Keep the receiver explicit and private.
                var result = PendingIntent.getBroadcast(app, sessionId, callback,
                        PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_MUTABLE);
                if (!idle.getAsBoolean() || !allowed(app)) return;
                if (!attempts.edit().putString("version", version)
                        .putLong("time", System.currentTimeMillis()).commit()) return;
                if (!idle.getAsBoolean()) return;
                session.commit(result.getIntentSender());
                sessionId = -1;
            }
        } catch (Exception unavailable) {
            // The verified cached APK remains available through the normal system installer.
        } finally {
            if (sessionId >= 0) abandon(app, sessionId);
        }
    }

    static void abandon(Context app, int sessionId) {
        try { app.getPackageManager().getPackageInstaller().abandonSession(sessionId); }
        catch (RuntimeException finished) { /* Already removed by Android. */ }
    }
}
