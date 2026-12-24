package app.phonemic;

import android.Manifest;
import android.app.Activity;
import android.app.AlertDialog;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.graphics.Color;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.provider.Settings;
import android.view.View;
import android.widget.LinearLayout;
import android.widget.Switch;
import android.widget.TextView;
import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.NetworkInterface;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;

public final class MainActivity extends Activity {
    private final Handler handler = new Handler(Looper.getMainLooper());
    private Screen screen;
    private View power, mute, info;
    private String shown;

    private final Runnable refresh = new Runnable() {
        @Override public void run() {
            render();
            // Fast only while the level meter is moving.
            boolean meter = screen.state.pc != null && !screen.state.muted && screen.state.tab == 0;
            handler.postDelayed(this, meter ? 100 : 500);
        }
    };

    @SuppressWarnings("deprecation") // the replacements need Android 11
    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        getWindow().setStatusBarColor(Color.TRANSPARENT);
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LAYOUT_STABLE
                | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN | View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR
                | (Build.VERSION.SDK_INT >= 27 ? View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR : 0));
        if (Build.VERSION.SDK_INT >= 27) getWindow().setNavigationBarColor(Look.NAV);

        screen = new Screen(this);
        screen.state.version = version();
        if (state != null) screen.state.tab = state.getInt("tab");
        power = screen.button(0, 130, 435, 260, 325, 130, "", this::toggle);
        mute = screen.button(0, 8, 76, 70, 70, 35, "", this::toggleMute);
        info = screen.button(0, 33, 786, 448, 99, 20, "", this::showConnection);
        screen.button(0, 433, 75, 70, 70, 35, "Settings", this::showSettings);
        screen.button(2, 33, 766, 448, 76, 20, "How to use", this::showGuide);
        String[] tabs = {"Home", "Stats", "About"};
        for (int i = 0; i < 3; i++) {
            final int tab = i;
            screen.button(-1, 5 + 170 * i, 4, 160, 86, 30, tabs[i], () -> {
                screen.state.tab = tab;
                render();
            });
        }
        setContentView(screen);
        if (!MicService.prefs(this).getBoolean("guideSeen", false)) {
            MicService.prefs(this).edit().putBoolean("guideSeen", true).apply();
            showGuide();
        }
    }

    private String version() {
        try {
            return getPackageManager().getPackageInfo(getPackageName(), 0).versionName;
        } catch (PackageManager.NameNotFoundException e) {
            return "";
        }
    }

    @Override protected void onSaveInstanceState(Bundle state) {
        super.onSaveInstanceState(state);
        state.putInt("tab", screen.state.tab);
    }

    @Override protected void onStart() {
        super.onStart();
        handler.post(refresh);
    }

    @Override protected void onStop() {
        handler.removeCallbacks(refresh);
        super.onStop();
    }

    @SuppressWarnings("deprecation")
    @Override public void onBackPressed() {
        if (screen.state.tab == 0) super.onBackPressed();
        else {
            screen.state.tab = 0;
            render();
        }
    }

    private void render() {
        Look.State s = screen.state;
        MicServer m = MicService.server;
        s.on = MicService.running;
        s.pc = m == null ? null : m.client;
        s.muted = MicService.muted;
        s.code = prettyCode();
        s.error = MicService.startError != null ? MicService.startError : m == null ? null : m.error;
        int p = s.pc == null ? 0 : m.peak;
        s.level = p < 33 ? 0 : (float) Math.min(1, 1 + 20 * Math.log10(p / 32768.0) / 60);
        long since = m == null ? 0 : m.connectedAt;
        s.sessionSeconds = since == 0 ? 0 : (SystemClock.elapsedRealtime() - since) / 1000;
        s.totalSeconds = MicService.prefs(this).getLong("totalSeconds", 0) + (m == null ? 0 : m.finishedMillis / 1000) + s.sessionSeconds;
        s.bytes = m == null ? 0 : m.sentBytes;
        describe(power, s.on ? "Stop the microphone" : "Start the microphone");
        describe(mute, s.muted ? "Unmute" : "Mute");
        describe(info, s.pc != null ? "Connected to " + s.pc : "Pairing code " + s.code);
        // Redraw only when something on screen is different.
        String now = s.tab + "|" + s.on + s.muted + "|" + s.pc + "|" + s.code + "|" + s.error + "|"
                + Math.round(s.level * 50) + "|" + s.sessionSeconds + "|" + s.totalSeconds + "|"
                + (s.tab == 1 ? s.bytes : 0);
        if (now.equals(shown)) return;
        shown = now;
        screen.refresh();
        if (s.pc == null) mute.setVisibility(View.GONE);
    }

    private static void describe(View v, String s) {
        if (!s.contentEquals(v.getContentDescription())) v.setContentDescription(s);
    }

    private String prettyCode() {
        String c = MicService.code(this);
        return c.substring(0, 5) + "-" + c.substring(5);
    }

    private void toggleMute() {
        MicService.muted = !MicService.muted;
        MicServer s = MicService.server;
        if (s != null) s.muted = MicService.muted;
        render();
    }

    private void showGuide() { startActivity(new Intent(this, GuideActivity.class)); }

    private void showConnection() {
        new AlertDialog.Builder(this).setTitle("Connect your PC")
                .setMessage("Pairing code: " + prettyCode() + "\nPhone address: " + addresses()
                        + "\n\nType the code in Phone Mic on your PC. The address is only needed if the PC cannot find this phone.")
                .setPositiveButton("OK", null).show();
    }

    private void showSettings() {
        LinearLayout box = new LinearLayout(this);
        box.setOrientation(LinearLayout.VERTICAL);
        int pad = Math.round(24 * getResources().getDisplayMetrics().density);
        box.setPadding(pad, pad / 2, pad, 0);
        Switch clean = new Switch(this);
        clean.setText("Reduce noise and echo");
        clean.setTextSize(17);
        clean.setMinHeight(pad * 2);
        clean.setChecked(MicService.prefs(this).getBoolean("clean", true));
        clean.setOnCheckedChangeListener((v, on) -> MicService.prefs(this).edit().putBoolean("clean", on).apply());
        box.addView(clean);
        TextView note = new TextView(this);
        note.setText("Applies the next time the PC connects.\n\nPhone address: " + addresses());
        note.setTextIsSelectable(true);
        box.addView(note);
        new AlertDialog.Builder(this).setTitle("Settings").setView(box)
                .setPositiveButton("Done", null)
                .setNegativeButton("New code", (d, w) -> askNewCode())
                .setNeutralButton("How to use", (d, w) -> showGuide()).show();
    }

    private void askNewCode() {
        new AlertDialog.Builder(this).setTitle("Make a new pairing code?")
                .setMessage("This stops the microphone. You will have to type the new code on your PC.")
                .setNegativeButton("Cancel", null)
                .setPositiveButton("New code", (d, w) -> {
                    stopService(new Intent(this, MicService.class));
                    MicService.prefs(this).edit().putString("code", MicServer.newCode()).apply();
                }).show();
    }

    private void toggle() {
        if (MicService.running) {
            stopService(new Intent(this, MicService.class));
        } else if (allowed()) {
            startMic();
        } else if (Build.VERSION.SDK_INT >= 33) {
            requestPermissions(new String[] {Manifest.permission.RECORD_AUDIO,
                    Manifest.permission.POST_NOTIFICATIONS}, 1);
        } else {
            requestPermissions(new String[] {Manifest.permission.RECORD_AUDIO}, 1);
        }
    }

    private boolean allowed() {
        return checkSelfPermission(Manifest.permission.RECORD_AUDIO) == PackageManager.PERMISSION_GRANTED;
    }

    @Override public void onRequestPermissionsResult(int request, String[] names, int[] results) {
        if (names.length == 0) return; // the dialog was interrupted
        if (allowed()) {
            startMic();
        } else if (!shouldShowRequestPermissionRationale(Manifest.permission.RECORD_AUDIO)) {
            new AlertDialog.Builder(this)
                    .setMessage("Phone Mic needs the microphone permission. Allow it in the app settings.")
                    .setNegativeButton("Cancel", null)
                    .setPositiveButton("Open settings", (d, w) -> startActivity(new Intent(
                            Settings.ACTION_APPLICATION_DETAILS_SETTINGS,
                            Uri.fromParts("package", getPackageName(), null))))
                    .show();
        } else {
            MicService.startError = "Allow the microphone permission to continue.";
        }
    }

    private void startMic() {
        MicService.startError = null;
        startForegroundService(new Intent(this, MicService.class));
    }

    private static String addresses() {
        List<String> found = new ArrayList<>();
        try {
            for (NetworkInterface n : Collections.list(NetworkInterface.getNetworkInterfaces())) {
                String name = n.getName();
                if (!n.isUp() || n.isLoopback() || name.startsWith("rmnet") || name.startsWith("ccmni")
                        || name.startsWith("tun") || name.startsWith("v4-")) continue;
                for (InetAddress a : Collections.list(n.getInetAddresses())) {
                    if (a instanceof Inet4Address && a.isSiteLocalAddress()) found.add(a.getHostAddress());
                }
            }
        } catch (Exception ignored) { }
        return found.isEmpty() ? "not on Wi-Fi" : String.join(", ", found);
    }
}
