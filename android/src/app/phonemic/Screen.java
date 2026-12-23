package app.phonemic;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.LinearGradient;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.RectF;
import android.graphics.Shader;
import android.graphics.Typeface;
import android.graphics.drawable.RippleDrawable;
import android.content.res.ColorStateList;
import android.graphics.drawable.GradientDrawable;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowInsets;
import java.util.HashMap;
import java.util.Map;

/** Draws Look to fit any phone. Real, invisible buttons sit on top so taps and screen readers work normally. */
final class Screen extends ViewGroup implements Look.Pen {
    final Look.State state = new Look.State();
    private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Map<String, Path> paths = new HashMap<>();
    private final Typeface[] fonts = {Typeface.SANS_SERIF, Typeface.create("sans-serif-medium", Typeface.NORMAL),
            Typeface.create(Typeface.SANS_SERIF, Typeface.BOLD)};
    private final RectF rect = new RectF();
    private Canvas canvas;
    private int insetTop, insetBottom;

    Screen(Context c) {
        super(c);
        setWillNotDraw(false);
    }

    /** A tap target in design units. tab -1 is the tab bar, measured from its top. */
    View button(int tab, float x, float y, float w, float h, float radius, String description, Runnable action) {
        View v = new View(getContext());
        v.setTag(new Object[] {tab, new RectF(x, y, x + w, y + h)});
        GradientDrawable mask = new GradientDrawable();
        mask.setColor(0xFFFFFFFF);
        mask.setCornerRadius(radius * getResources().getDisplayMetrics().widthPixels / Look.WIDTH);
        v.setBackground(new RippleDrawable(ColorStateList.valueOf(0x30227DFF), null, mask));
        v.setContentDescription(description);
        v.setOnClickListener(b -> action.run());
        addView(v);
        return v;
    }

    @SuppressWarnings("deprecation") // the replacement needs Android 11
    @Override public WindowInsets onApplyWindowInsets(WindowInsets insets) {
        insetTop = insets.getSystemWindowInsetTop();
        insetBottom = insets.getSystemWindowInsetBottom();
        requestLayout();
        invalidate();
        return insets;
    }

    private float scale() {
        return Math.min(getWidth() / (float) Look.WIDTH,
                (getHeight() - insetTop - insetBottom) / (float) (Look.CONTENT + Look.NAV_HEIGHT));
    }

    private float left() { return (getWidth() - Look.WIDTH * scale()) / 2; }

    private float navTop() { return getHeight() - insetBottom - Look.NAV_HEIGHT * scale(); }

    /** Spare height on tall phones is split above and below the content. */
    private float contentTop() {
        float spare = navTop() - insetTop - Look.CONTENT * scale();
        return insetTop + spare / 2 - Look.TOP * scale();
    }

    @Override protected void onMeasure(int w, int h) {
        setMeasuredDimension(MeasureSpec.getSize(w), MeasureSpec.getSize(h));
    }

    @Override protected void onLayout(boolean changed, int l, int t, int r, int b) {
        float k = scale();
        for (int i = 0; i < getChildCount(); i++) {
            View v = getChildAt(i);
            Object[] tag = (Object[]) v.getTag();
            RectF f = (RectF) tag[1];
            float top = (int) tag[0] < 0 ? navTop() : contentTop();
            v.layout(Math.round(left() + f.left * k), Math.round(top + f.top * k),
                    Math.round(left() + f.right * k), Math.round(top + f.bottom * k));
        }
    }

    void refresh() {
        for (int i = 0; i < getChildCount(); i++) {
            View v = getChildAt(i);
            int tab = (int) ((Object[]) v.getTag())[0];
            v.setVisibility(tab < 0 || tab == state.tab ? VISIBLE : GONE);
        }
        invalidate();
    }

    @Override protected void onDraw(Canvas c) {
        canvas = c;
        float w = getWidth() / (float) Look.WIDTH;
        push(0, 0, w);
        Look.background(this, getHeight() / w);
        pop();
        push(left(), contentTop(), scale());
        Look.content(this, state);
        pop();
        paint.setShader(null);
        paint.setStyle(Paint.Style.FILL);
        paint.setColor(Look.NAV);
        c.drawRect(0, navTop(), getWidth(), getHeight(), paint);
        paint.setColor(0xFFCFDFF7);
        c.drawRect(0, navTop(), getWidth(), navTop() + 2 * scale(), paint);
        push(left(), navTop(), scale());
        Look.tabs(this, state.tab);
        pop();
    }

    @Override public void push(float x, float y, float k) {
        canvas.save();
        canvas.translate(x, y);
        canvas.scale(k, k);
    }

    @Override public void pop() { canvas.restore(); }

    private Path path(String d) {
        Path p = paths.get(d);
        if (p != null) return p;
        p = new Path();
        String[] t = d.split(" ");
        for (int i = 0; i < t.length; ) {
            switch (t[i]) {
                case "M": p.moveTo(f(t, i + 1), f(t, i + 2)); i += 3; break;
                case "L": p.lineTo(f(t, i + 1), f(t, i + 2)); i += 3; break;
                case "C": p.cubicTo(f(t, i + 1), f(t, i + 2), f(t, i + 3), f(t, i + 4), f(t, i + 5), f(t, i + 6)); i += 7; break;
                default: p.close(); i++;
            }
        }
        paths.put(d, p);
        return p;
    }

    private static float f(String[] t, int i) { return Float.parseFloat(t[i]); }

    private void set(Paint.Style style, float width, int color) {
        paint.setShader(null);
        paint.setStyle(style);
        paint.setStrokeWidth(width);
        paint.setStrokeCap(Paint.Cap.ROUND);
        paint.setStrokeJoin(Paint.Join.ROUND);
        paint.setColor(color);
    }

    @Override public void fill(String d, float y0, int a, float y1, int b) {
        set(Paint.Style.FILL, 0, a);
        if (a != b) {
            paint.setColor(0xFFFFFFFF);
            paint.setShader(new LinearGradient(0, y0, 0, y1, a, b, Shader.TileMode.CLAMP));
        }
        canvas.drawPath(path(d), paint);
        paint.setShader(null);
    }

    @Override public void stroke(String d, float width, int color) {
        set(Paint.Style.STROKE, width, color);
        canvas.drawPath(path(d), paint);
    }

    @Override public void arc(float x, float y, float r, float start, float sweep, float width, int color) {
        set(Paint.Style.STROKE, width, color);
        rect.set(x - r, y - r, x + r, y + r);
        canvas.drawArc(rect, start, sweep, false, paint);
    }

    @Override public void circle(float x, float y, float r, int color) {
        set(Paint.Style.FILL, 0, color);
        canvas.drawCircle(x, y, r, paint);
    }

    @Override public void box(float x, float y, float w, float h, float r, int color) {
        set(Paint.Style.FILL, 0, color);
        rect.set(x, y, x + w, y + h);
        canvas.drawRoundRect(rect, r, r, paint);
    }

    @Override public void text(String s, float x, float baseline, float size, int weight, int align, int color) {
        set(Paint.Style.FILL, 0, color);
        paint.setTypeface(fonts[weight]);
        paint.setTextSize(size);
        paint.setTextAlign(align == Look.CENTER ? Paint.Align.CENTER : Paint.Align.LEFT);
        canvas.drawText(s, x, baseline, paint);
    }

    @Override public float width(String s, float size, int weight) {
        paint.setTypeface(fonts[weight]);
        paint.setTextSize(size);
        return paint.measureText(s);
    }
}
