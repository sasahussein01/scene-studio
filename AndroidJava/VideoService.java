package com.mostafa.scenestudio;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.os.Build;
import android.os.IBinder;

// A foreground service keeps the process alive while the video renders, so leaving the app by
// mistake does not kill the export. The notification is the progress readout.
public class VideoService extends Service
{
    private static final String CHANNEL = "scene_studio_render";
    private static final int ID = 4711;
    private static VideoService running;

    public static void start(Context ctx, String text)
    {
        Intent i = new Intent(ctx, VideoService.class);
        if (Build.VERSION.SDK_INT >= 26) ctx.startForegroundService(i); else ctx.startService(i);
        progress(ctx, text, 0);
    }

    public static void progress(Context ctx, String text, int pct)
    {
        try
        {
            NotificationManager nm = (NotificationManager) ctx.getSystemService(Context.NOTIFICATION_SERVICE);
            if (Build.VERSION.SDK_INT >= 26 && nm.getNotificationChannel(CHANNEL) == null)
                nm.createNotificationChannel(new NotificationChannel(CHANNEL, "Video export", NotificationManager.IMPORTANCE_LOW));
            Notification.Builder b = Build.VERSION.SDK_INT >= 26
                ? new Notification.Builder(ctx, CHANNEL)
                : new Notification.Builder(ctx);
            b.setContentTitle("Rendering video")
             .setContentText(text)
             .setSmallIcon(android.R.drawable.stat_sys_upload)
             .setOngoing(true)
             .setProgress(100, pct, false);
            nm.notify(ID, b.build());
        }
        catch (Throwable ignored) { }
    }

    public static void stop(Context ctx)
    {
        try { ctx.stopService(new Intent(ctx, VideoService.class)); } catch (Throwable ignored) { }
        try
        {
            NotificationManager nm = (NotificationManager) ctx.getSystemService(Context.NOTIFICATION_SERVICE);
            nm.cancel(ID);
        }
        catch (Throwable ignored) { }
    }

    @Override public int onStartCommand(Intent intent, int flags, int startId)
    {
        running = this;
        Notification.Builder b = Build.VERSION.SDK_INT >= 26
            ? new Notification.Builder(this, CHANNEL)
            : new Notification.Builder(this);
        b.setContentTitle("Rendering video").setContentText("Starting").setSmallIcon(android.R.drawable.stat_sys_upload).setOngoing(true);
        startForeground(ID, b.build());
        return START_NOT_STICKY;
    }

    @Override public IBinder onBind(Intent intent) { return null; }
}
