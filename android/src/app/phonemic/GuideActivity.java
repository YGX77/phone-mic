package app.phonemic;

import android.app.Activity;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.Typeface;
import android.os.Bundle;
import android.view.View;
import android.view.ViewGroup;
import android.widget.Button;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;

/** Step-by-step pictures. The PC app shows the same ones (Guide.cs). */
public final class GuideActivity extends Activity {
    private static final int[] PICTURES = {R.drawable.guide_setup, R.drawable.guide_network,
            R.drawable.guide_start, R.drawable.guide_pair, R.drawable.guide_choose};
    private static final String[][] TEXT = {
            {"Set up your laptop", "On your Windows laptop, open PhoneMicSetup.exe and press Install. Restart the laptop when it asks."},
            {"Use the same Wi-Fi", "Connect this phone and the laptop to the same Wi-Fi. No Wi-Fi? Plug in a USB cable and turn on USB tethering in this phone's settings."},
            {"Tap to Start", "Tap the big microphone button in this app. Allow the microphone when the phone asks."},
            {"Type the code and connect", "Type the pairing code from this screen in Phone Mic on the laptop and press Connect. You only type it once."},
            {"Choose CABLE Output", "In Discord, Zoom, your game or recorder on the laptop, choose CABLE Output as the microphone. Now talk into your phone!"},
    };
    private ImageView picture;
    private TextView step, title, text;
    private Button back, next;
    private ScrollView scroll;
    private int page;

    @Override protected void onCreate(Bundle state) {
        super.onCreate(state);
        LinearLayout content = column();
        picture = new ImageView(this);
        picture.setAdjustViewBounds(true);
        picture.setMaxHeight(getResources().getDisplayMetrics().heightPixels / 2);
        picture.setBackgroundColor(0xFFD3E6FD);
        content.addView(picture, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT));
        LinearLayout words = column();
        words.setPadding(dp(24), dp(20), dp(24), dp(12));
        step = text(14, Look.SOFT);
        title = text(24, Look.NAVY);
        title.setTypeface(Typeface.DEFAULT_BOLD);
        text = text(17, Look.BLUE);
        text.setLineSpacing(0, 1.15f);
        text.setPadding(0, dp(8), 0, 0);
        words.addView(step);
        words.addView(title);
        words.addView(text);
        content.addView(words);
        scroll = new ScrollView(this);
        scroll.addView(content);

        LinearLayout buttons = new LinearLayout(this);
        buttons.setPadding(dp(20), dp(4), dp(20), dp(16));
        back = button(0xFFCDE2FD, Look.NAVY);
        back.setText("Back");
        back.setOnClickListener(v -> show(page - 1));
        next = button(0xFF1B6FEA, Color.WHITE);
        next.setOnClickListener(v -> {
            if (page == TEXT.length - 1) finish(); else show(page + 1);
        });
        buttons.addView(back, new LinearLayout.LayoutParams(0, dp(60), 1));
        buttons.addView(next, new LinearLayout.LayoutParams(0, dp(60), 1));

        LinearLayout root = column();
        root.addView(scroll, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, 0, 1));
        root.addView(buttons);
        setContentView(root);
        show(state == null ? 0 : state.getInt("page"));
    }

    @Override protected void onSaveInstanceState(Bundle state) {
        super.onSaveInstanceState(state);
        state.putInt("page", page);
    }

    private void show(int to) {
        page = to;
        picture.setImageResource(PICTURES[page]);
        step.setText("Step " + (page + 1) + " of " + TEXT.length);
        title.setText(TEXT[page][0]);
        text.setText(TEXT[page][1]);
        back.setVisibility(page == 0 ? View.INVISIBLE : View.VISIBLE);
        next.setText(page == TEXT.length - 1 ? "Done" : "Next");
        scroll.scrollTo(0, 0);
    }

    private LinearLayout column() {
        LinearLayout l = new LinearLayout(this);
        l.setOrientation(LinearLayout.VERTICAL);
        return l;
    }

    private TextView text(int size, int color) {
        TextView t = new TextView(this);
        t.setTextSize(size);
        t.setTextColor(color);
        return t;
    }

    private Button button(int background, int ink) {
        Button b = new Button(this);
        b.setAllCaps(false);
        b.setTextSize(17);
        b.setTextColor(ink);
        b.setBackgroundTintList(ColorStateList.valueOf(background));
        return b;
    }

    private int dp(int v) { return Math.round(v * getResources().getDisplayMetrics().density); }
}
