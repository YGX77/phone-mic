package app.phonemic;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.ServiceInfo;
import android.graphics.drawable.Icon;
import android.media.AudioFormat;
import android.media.AudioRecord;
import android.media.MediaRecorder;
import android.net.wifi.WifiManager;
import android.os.Build;
import android.os.IBinder;
import android.os.PowerManager;
import android.os.Process;
import android.os.SystemClock;
import android.util.Base64;
import java.io.IOException;
import java.security.SecureRandom;

/** Keeps the microphone available while the screen is off. The mic only opens once a laptop is paired. */
public final class MicService extends Service {
    static final String STOP = "app.phonemic.STOP";
    // Read by the activity, which refreshes a few times a second.
    static volatile MicServer server;
    static volatile boolean running;
    static volatile String startError;
    static volatile boolean muted;

    private PowerManager.WakeLock wake;
    private WifiManager.WifiLock wifi;
    private WifiManager.MulticastLock multicast;
    private MicServer mine;
    private boolean destroyed;
    private final Object power = new Object();
    private boolean released;
    // After the last PC leaves, stay awake this long so it can reconnect quickly.
    private static final long IDLE_AWAKE_MS = 10 * 60 * 1000;

    static SharedPreferences prefs(Context c) {
        return c.getSharedPreferences("phonemic", MODE_PRIVATE);
    }

    static String code(Context c) {
        String code = prefs(c).getString("code", null);
        if (code == null) {
            code = MicServer.newCode();
            prefs(c).edit().putString("code", code).apply();
        }
        return code;
    }

    private static byte[] salt(Context c) {
        String s = prefs(c).getString("salt", null);
        if (s != null) return Base64.decode(s, Base64.NO_WRAP);
        byte[] salt = new byte[16];
        new SecureRandom().nextBytes(salt);
        prefs(c).edit().putString("salt", Base64.encodeToString(salt, Base64.NO_WRAP)).apply();
        return salt;
    }

    @Override public IBinder onBind(Intent intent) { return null; }

    @Override public int onStartCommand(Intent intent, int flags, int startId) {
        if (intent == null || STOP.equals(intent.getAction())) {
            stopSelf();
            return START_NOT_STICKY;
        }
        if (running) return START_NOT_STICKY;
        startError = null;
        try {
            if (Build.VERSION.SDK_INT >= 30) {
                startForeground(1, notification(), ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE);
            } else {
                startForeground(1, notification());
            }
        } catch (RuntimeException e) {
            startError = "Android refused to start the microphone: " + e.getMessage();
            stopSelf();
            return START_NOT_STICKY;
        }
        running = true;
        PowerManager pm = (PowerManager) getSystemService(POWER_SERVICE);
        wake = pm.newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "phonemic:stream");
        wake.setReferenceCounted(false);
        wake.acquire(IDLE_AWAKE_MS);
        WifiManager wm = (WifiManager) getApplicationContext().getSystemService(WIFI_SERVICE);
        if (wm != null) {
            wifi = wm.createWifiLock(WifiManager.WIFI_MODE_FULL_HIGH_PERF, "phonemic:wifi");
            wifi.setReferenceCounted(false);
            multicast = wm.createMulticastLock("phonemic:search");
            multicast.acquire();
        }
        final Context app = getApplicationContext();
        // Deriving the key takes a moment, so it stays off the main thread.
        new Thread(() -> {
            try {
                MicServer s = new MicServer(MicServer.PORT, MicServer.DISCOVERY_PORT, Build.MODEL,
                        code(app), salt(app), () -> new Recorder(app));
                s.clock = SystemClock::elapsedRealtime;
                synchronized (MicService.this) {
                    if (destroyed) return;
                    s.onStreaming = this::setStreaming;
                    s.start();
                    s.muted = muted;
                    mine = s;
                    server = s;
                }
            } catch (Exception e) {
                startError = "Could not start: " + e.getMessage();
                stopSelf();
            }
        }, "start").start();
        return START_NOT_STICKY;
    }

    @Override public void onDestroy() {
        synchronized (this) {
            destroyed = true;
            if (mine != null) {
                long since = mine.connectedAt;
                long ms = mine.finishedMillis + (since == 0 ? 0 : SystemClock.elapsedRealtime() - since);
                prefs(this).edit().putLong("totalSeconds", prefs(this).getLong("totalSeconds", 0) + ms / 1000).apply();
                mine.close();
            }
            server = null;
        }
        running = false;
        synchronized (power) {
            released = true;
            if (wake != null && wake.isHeld()) wake.release();
            if (wifi != null && wifi.isHeld()) wifi.release();
        }
        if (multicast != null && multicast.isHeld()) multicast.release();
        super.onDestroy();
    }

    private void setStreaming(boolean streaming) {
        synchronized (power) {
            if (released) return;
            if (streaming) {
                wake.acquire();
                if (wifi != null) wifi.acquire();
            } else {
                wake.acquire(IDLE_AWAKE_MS);
                if (wifi != null && wifi.isHeld()) wifi.release();
            }
        }
    }

    private Notification notification() {
        NotificationManager nm = (NotificationManager) getSystemService(NOTIFICATION_SERVICE);
        nm.createNotificationChannel(new NotificationChannel("mic", "Microphone", NotificationManager.IMPORTANCE_LOW));
        PendingIntent open = PendingIntent.getActivity(this, 0, new Intent(this, MainActivity.class),
                PendingIntent.FLAG_IMMUTABLE);
        PendingIntent stop = PendingIntent.getService(this, 1, new Intent(this, MicService.class).setAction(STOP),
                PendingIntent.FLAG_IMMUTABLE);
        return new Notification.Builder(this, "mic")
                .setSmallIcon(R.drawable.ic_mic)
                .setContentTitle("Phone Mic is on")
                .setContentText("Your paired laptop can use this microphone")
                .setContentIntent(open)
                .setOngoing(true)
                .addAction(new Notification.Action.Builder(
                        Icon.createWithResource(this, R.drawable.ic_mic), "Stop", stop).build())
                .build();
    }

    private static final class Recorder implements MicServer.Source {
        private final Context context;
        private AudioRecord record;

        Recorder(Context context) { this.context = context; }

        @Override public void open() throws IOException {
            Process.setThreadPriority(Process.THREAD_PRIORITY_URGENT_AUDIO);
            int min = AudioRecord.getMinBufferSize(MicServer.RATE, AudioFormat.CHANNEL_IN_MONO,
                    AudioFormat.ENCODING_PCM_16BIT);
            if (min <= 0) throw new IOException("This phone cannot record at 48 kHz");
            int source = prefs(context).getBoolean("clean", true)
                    ? MediaRecorder.AudioSource.VOICE_COMMUNICATION : MediaRecorder.AudioSource.MIC;
            try {
                record = new AudioRecord(source, MicServer.RATE, AudioFormat.CHANNEL_IN_MONO,
                        AudioFormat.ENCODING_PCM_16BIT, Math.max(min, MicServer.FRAME_BYTES * 4));
            } catch (SecurityException e) {
                throw new IOException("Microphone permission is missing");
            }
            if (record.getState() != AudioRecord.STATE_INITIALIZED) {
                throw new IOException("The microphone could not be opened");
            }
            record.startRecording();
            if (record.getRecordingState() != AudioRecord.RECORDSTATE_RECORDING) {
                throw new IOException("Another app is using the microphone");
            }
        }

        @Override public void read(byte[] frame) throws IOException {
            int n = 0;
            while (n < frame.length) {
                int r = record.read(frame, n, frame.length - n);
                if (r <= 0) throw new IOException("The microphone stopped (" + r + ")");
                n += r;
            }
        }

        @Override public void close() {
            if (record == null) return;
            try { record.stop(); } catch (IllegalStateException ignored) { }
            record.release();
            record = null;
        }
    }
}
