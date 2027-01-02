package ru.lucerna.destructor;

import android.app.job.JobInfo;
import android.app.job.JobParameters;
import android.app.job.JobScheduler;
import android.app.job.JobService;
import android.content.ComponentName;
import android.content.Context;

import java.util.concurrent.TimeUnit;

public final class UpdateJob extends JobService {
    private static final int JOB = 36;
    private static final int INSTALL = 37;
    private static volatile boolean visible;
    private static volatile boolean held;
    private static final long INTERVAL = TimeUnit.HOURS.toMillis(1);

    static void schedule(Context context) {
        if (BuildConfig.DEBUG) return;
        JobScheduler scheduler = context.getSystemService(JobScheduler.class);
        JobInfo existing = scheduler.getPendingJob(JOB);
        // Replace the six-hour schedule left behind by an earlier release.
        if (existing == null || !existing.isPersisted() || existing.getIntervalMillis() != INTERVAL) {
            scheduler.schedule(new JobInfo.Builder(JOB, new ComponentName(context, UpdateJob.class))
                    .setRequiredNetworkType(JobInfo.NETWORK_TYPE_ANY)
                    .setPeriodic(INTERVAL)
                    .setPersisted(true)
                    .build());
        }
    }

    static void visible(Context context, boolean value) {
        visible = value;
        if (value) context.getSystemService(JobScheduler.class).cancel(INSTALL);
        else installWhenIdle(context.getApplicationContext());
    }

    static void hold(Context context, boolean value) {
        held = value;
        if (!value) installWhenIdle(context.getApplicationContext());
    }

    private static boolean idle() { return !visible && !held; }

    private static void installWhenIdle(Context app) {
        if (!idle() || BuildConfig.DEBUG) return;
        // Run behind any ongoing download; the activity may have just gone into the background.
        UpdateDownloads.IO.execute(() -> {
            if (!idle() || !UpdateDownloads.hasUpdate() || !SelfUpdate.allowed(app)) return;
            var scheduler = app.getSystemService(JobScheduler.class);
            if (scheduler.getPendingJob(INSTALL) == null)
                scheduler.schedule(new JobInfo.Builder(INSTALL, new ComponentName(app, UpdateJob.class))
                        .setMinimumLatency(TimeUnit.SECONDS.toMillis(10))
                        .setOverrideDeadline(TimeUnit.MINUTES.toMillis(2))
                        .build());
        });
    }

    @Override public boolean onStartJob(JobParameters parameters) {
        UpdateDownloads.IO.execute(() -> {
            try {
                var app = getApplicationContext();
                var result = UpdateDownloads.check(app);
                if (result.version() != null && idle())
                    SelfUpdate.install(app, result.version(), UpdateJob::idle);
            }
            finally { jobFinished(parameters, false); }
        });
        return true;
    }

    @Override public boolean onStopJob(JobParameters parameters) {
        return true;
    }
}
