package ru.lucerna.destructor;

import android.app.job.JobInfo;
import android.app.job.JobParameters;
import android.app.job.JobScheduler;
import android.app.job.JobService;
import android.content.ComponentName;
import android.content.Context;

public final class WidgetRefresh extends JobService {
    private static final int JOB = 35;

    static void schedule(Context context) {
        JobScheduler scheduler = context.getSystemService(JobScheduler.class);
        scheduler.schedule(new JobInfo.Builder(JOB, new ComponentName(context, WidgetRefresh.class))
                .setRequiredNetworkType(JobInfo.NETWORK_TYPE_ANY)
                .setMinimumLatency(0)
                .build());
    }

    @Override public boolean onStartJob(JobParameters parameters) {
        Device.IO.execute(() -> {
            try { new Device(this).refreshWidget(); }
            finally { jobFinished(parameters, false); }
        });
        return true;
    }

    @Override public boolean onStopJob(JobParameters parameters) {
        return true;
    }
}
