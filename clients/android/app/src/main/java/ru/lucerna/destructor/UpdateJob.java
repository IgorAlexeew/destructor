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

    @Override public boolean onStartJob(JobParameters parameters) {
        UpdateDownloads.IO.execute(() -> {
            try { UpdateDownloads.check(getApplicationContext()); }
            finally { jobFinished(parameters, false); }
        });
        return true;
    }

    @Override public boolean onStopJob(JobParameters parameters) {
        return true;
    }
}
