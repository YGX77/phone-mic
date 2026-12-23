package app.phonemic;

import android.Manifest;
import android.app.Activity;
import android.app.AlertDialog;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.provider.Settings;
import android.view.ViewGroup;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.ProgressBar;
import android.widget.ScrollView;
import android.widget.Switch;
import android.widget.TextView;
import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.NetworkInterface;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;

public final class MainActivity extends Activity {
    private static final int ACCENT = 0xFF0F766E, INK = 0xFF132A2A, SOFT = 0xFF526866, RED = 0xFFB42318;
    private static final int PALE = 0xFFDDE8E7;
    private final Handler handler = new Handler(Looper.getMainLooper());
    private TextView status, detail, code, address;
    private ProgressBar level;
    private Button power, mute, renew;
    private int tick;

    private final Runnable refresh = new Runnable() {
        @Override public void run() {
            render();
            handler.postDelayed(this, 80);
        }
    };

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setPadding(dp(24), dp(28), dp(24), dp(28));

        root.addView(text("Phone Mic", 28, INK, true));
        status = text("", 18, SOFT, true);
        root.addView(status, top(18));
        detail = text("", 15, SOFT, false);
        root.addView(detail, top(4));
        level = new ProgressBar(this, null, android.R.attr.progressBarStyleHorizontal);
        level.setMax(100);
        level.setProgressTintList(ColorStateList.valueOf(ACCENT));
        root.addView(level, top(14));

        power = button();
        power.setOnClickListener(v -> toggle());
        root.addView(power, top(14));
        mute = button();
        mute.setOnClickListener(v -> {
            MicService.muted = !MicService.muted;
            MicServer s = MicService.server;
            if (s != null) s.muted = MicService.muted;
            render();
        });
        root.addView(mute, top(8));

        LinearLayout card = new LinearLayout(this);
        card.setOrientation(LinearLayout.VERTICAL);
        card.setPadding(dp(18), dp(16), dp(18), dp(16));
        GradientDrawable bg = new GradientDrawable();
        bg.setColor(Color.WHITE);
        bg.setCornerRadius(dp(14));
        card.setBackground(bg);
        card.addView(text("Pairing code", 14, SOFT, false));
        code = text("", 28, INK, true);
        code.setTypeface(Typeface.MONOSPACE, Typeface.BOLD);
        code.setTextIsSelectable(true);
        card.addView(code, top(2));
        card.addView(text("Phone address", 14, SOFT, false), top(14));
        address = text("", 18, INK, false);
        address.setTextIsSelectable(true);
        card.addView(address, top(2));
        root.addView(card, top(22));

        Switch clean = new Switch(this);
        clean.setText("Reduce noise and echo");
        clean.setTextSize(16);
        clean.setTextColor(INK);
        clean.setMinHeight(dp(48));
        clean.setChecked(MicService.prefs(this).getBoolean("clean", true));
        clean.setOnCheckedChangeListener((v, on) ->
                MicService.prefs(this).edit().putBoolean("clean", on).apply());
        root.addView(clean, top(14));
        root.addView(text("Applies the next time the laptop connects.", 13, SOFT, false));

        Button guide = button();
        guide.setText("How to use");
        paint(guide, PALE, INK);
        guide.setOnClickListener(v -> startActivity(new Intent(this, GuideActivity.class)));
        root.addView(guide, top(14));

        renew = button();
        renew.setText("Make a new pairing code");
        renew.setOnClickListener(v -> new AlertDialog.Builder(this)
                .setMessage("Make a new code? You will have to type it on your laptop again.")
                .setNegativeButton("Cancel", null)
                .setPositiveButton("New code", (d, w) -> {
                    if (MicService.running) return;
                    MicService.prefs(this).edit().putString("code", MicServer.newCode()).apply();
                    showCode();
                }).show());
        root.addView(renew, top(8));

        ScrollView scroll = new ScrollView(this);
        scroll.setFillViewport(true);
        scroll.addView(root);
        setContentView(scroll);
        showCode();
        if (!MicService.prefs(this).getBoolean("guideSeen", false)) {
            MicService.prefs(this).edit().putBoolean("guideSeen", true).apply();
            startActivity(new Intent(this, GuideActivity.class));
        }
    }

    @Override protected void onStart() {
        super.onStart();
        tick = 0;
        handler.post(refresh);
    }

    @Override protected void onStop() {
        handler.removeCallbacks(refresh);
        super.onStop();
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

    private void showCode() {
        String c = MicService.code(this);
        code.setText(c.substring(0, 5) + "-" + c.substring(5));
    }

    private void render() {
        boolean on = MicService.running;
        MicServer s = MicService.server;
        String client = s == null ? null : s.client;
        String error = MicService.startError != null ? MicService.startError : s == null ? null : s.error;
        boolean failed = error != null && client == null;
        if (client != null) {
            set(status, MicService.muted ? "Connected, muted" : "Your laptop is using this mic");
            set(detail, "Laptop address " + client);
        } else {
            set(status, on ? "Waiting for your laptop" : "Off");
            set(detail, failed ? error : on ? "Open Phone Mic on the laptop and press Connect."
                    : "Press Start, then connect from the laptop.");
        }
        status.setTextColor(client != null ? ACCENT : SOFT);
        detail.setTextColor(failed ? RED : SOFT);
        int p = client == null ? 0 : s.peak;
        // -60 dB to 0 dB mapped to the bar
        level.setProgress(p < 33 ? 0 : (int) Math.min(100, 100 + 20 * Math.log10(p / 32768.0) / 60 * 100));
        set(power, on ? "Stop" : "Start");
        paint(power, on ? 0xFF334948 : ACCENT, Color.WHITE);
        set(mute, MicService.muted ? "Unmute" : "Mute");
        paint(mute, MicService.muted ? RED : PALE, MicService.muted ? Color.WHITE : INK);
        paint(renew, PALE, INK);
        renew.setEnabled(!on);
        renew.setAlpha(on ? 0.45f : 1f);
        if (tick++ % 25 == 0) set(address, addresses());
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
        return found.isEmpty() ? "Not on Wi-Fi" : String.join("\n", found);
    }

    private static void set(TextView v, String s) {
        if (!s.contentEquals(v.getText())) v.setText(s);
    }

    private static void paint(Button b, int background, int ink) {
        Object key = background;
        if (key.equals(b.getTag())) return;
        b.setTag(key);
        b.setBackgroundTintList(ColorStateList.valueOf(background));
        b.setTextColor(ink);
    }

    private Button button() {
        Button b = new Button(this);
        b.setAllCaps(false);
        b.setTextSize(17);
        b.setMinHeight(dp(56));
        return b;
    }

    private TextView text(String s, int size, int color, boolean bold) {
        TextView t = new TextView(this);
        t.setText(s);
        t.setTextSize(size);
        t.setTextColor(color);
        if (bold) t.setTypeface(Typeface.DEFAULT_BOLD);
        return t;
    }

    private LinearLayout.LayoutParams top(int margin) {
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        p.topMargin = dp(margin);
        return p;
    }

    private int dp(int v) { return Math.round(v * getResources().getDisplayMetrics().density); }
}
