package ru.lucerna.destructor;

import android.content.Context;
import android.os.SystemClock;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.nio.file.Files;
import java.nio.file.StandardCopyOption;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

// JobScheduler and the activity share one queue, separate from tasks and login.
final class UpdateDownloads {
    static final ExecutorService IO = Executors.newSingleThreadExecutor();
    static final long INTERVAL = TimeUnit.HOURS.toMillis(6);
    private static final String ORIGIN = "https://destructor.lucerna-studio.ru/";
    private static long nextCheck;
    private static UpdatePackage ready;

    static File installer(Context context) {
        return new File(context.getCacheDir(), "destructor-update.apk");
    }

    static String check(Context context) {
        if (BuildConfig.DEBUG) return null;
        if (SystemClock.elapsedRealtime() >= nextCheck || (ready != null && !installer(context).exists())) {
            try {
                ready = fetch(context);
                nextCheck = SystemClock.elapsedRealtime() + INTERVAL;
            } catch (Exception unavailable) {
                nextCheck = SystemClock.elapsedRealtime() + TimeUnit.MINUTES.toMillis(20);
            }
        }
        return ready == null ? null : ready.version;
    }

    static boolean canInstall(Context context, String version) {
        try {
            if (ready != null && ready.version.equals(version) && ready.matches(context, installer(context)))
                return true;
        } catch (Exception invalid) {
            // A removed or damaged cache entry must be checked again.
        }
        ready = null;
        nextCheck = 0;
        return false;
    }

    private static UpdatePackage fetch(Context context) throws Exception {
        ByteArrayOutputStream description = new ByteArrayOutputStream();
        download("updates.json", description, 8192);
        UpdatePackage update = UpdatePackage.verify(context, description.toByteArray());
        File apk = installer(context);
        File part = new File(context.getCacheDir(), "destructor-part.apk");
        Files.deleteIfExists(part.toPath());
        if (update.code <= BuildConfig.VERSION_CODE) {
            Files.deleteIfExists(apk.toPath());
            return null;
        }
        if (update.matches(context, apk)) return update;
        try {
            try (OutputStream output = new FileOutputStream(part)) {
                download("destructor-android.apk", output, update.size);
            }
            if (!update.matches(context, part)) throw new SecurityException("APK verification failed");
            Files.move(part.toPath(), apk.toPath(), StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING);
            return update;
        } finally {
            Files.deleteIfExists(part.toPath());
        }
    }

    private static void download(String name, OutputStream target, long limit) throws IOException {
        HttpURLConnection connection = (HttpURLConnection) new URL(ORIGIN + name).openConnection();
        connection.setInstanceFollowRedirects(false);
        connection.setConnectTimeout(15000);
        connection.setReadTimeout(30000);
        connection.setUseCaches(false);
        try {
            if (connection.getResponseCode() != HttpURLConnection.HTTP_OK ||
                    connection.getContentLengthLong() > limit) throw new IOException("Unexpected update response");
            try (InputStream source = connection.getInputStream()) {
                byte[] buffer = new byte[32768];
                for (int n; (n = source.read(buffer)) != -1;) {
                    limit -= n;
                    if (limit < 0) throw new IOException("Update too large");
                    target.write(buffer, 0, n);
                }
            }
        } finally {
            connection.disconnect();
        }
    }
}
