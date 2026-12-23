package app.phonemic;

import java.awt.*;
import java.awt.geom.*;
import java.awt.image.BufferedImage;
import java.io.File;
import java.util.ArrayDeque;
import javax.imageio.ImageIO;

/** Draws the phone screens on a PC, to check the look without a phone. Args: output folder. */
public final class PhonePreview implements Look.Pen {
    private final Graphics2D g;
    private final ArrayDeque<AffineTransform> saved = new ArrayDeque<>();
    private final Font[] fonts = {new Font("Segoe UI", Font.PLAIN, 1), new Font("Segoe UI Semibold", Font.PLAIN, 1), new Font("Segoe UI", Font.BOLD, 1)};

    PhonePreview(Graphics2D g) {
        this.g = g;
        g.setRenderingHint(RenderingHints.KEY_ANTIALIASING, RenderingHints.VALUE_ANTIALIAS_ON);
        g.setRenderingHint(RenderingHints.KEY_TEXT_ANTIALIASING, RenderingHints.VALUE_TEXT_ANTIALIAS_ON);
        g.setRenderingHint(RenderingHints.KEY_STROKE_CONTROL, RenderingHints.VALUE_STROKE_PURE);
        g.setRenderingHint(RenderingHints.KEY_FRACTIONALMETRICS, RenderingHints.VALUE_FRACTIONALMETRICS_ON);
    }

    public static void main(String[] a) throws Exception {
        String[] names = {"mock", "off", "waiting", "muted", "error", "stats", "about"};
        for (String n : names) {
            Look.State s = new Look.State();
            s.code = "K7QF9-M2XTP";
            s.version = "1.2";
            s.address = "192.168.1.20";
            s.on = !n.equals("off") && !n.equals("error");
            if (n.equals("mock") || n.equals("muted") || n.equals("stats")) s.pc = "MyPC";
            s.muted = n.equals("muted");
            s.level = n.equals("stats") ? 0.6f : 0;
            s.sessionSeconds = 754;
            s.totalSeconds = 9321;
            s.bytes = 73400000;
            if (n.equals("error")) s.error = "Allow the microphone permission to continue.";
            s.tab = n.equals("stats") ? 1 : n.equals("about") ? 2 : 0;
            BufferedImage im = new BufferedImage(511, 1182, BufferedImage.TYPE_INT_RGB);
            PhonePreview p = new PhonePreview(im.createGraphics());
            Look.background(p, 1182);
            Look.content(p, s);
            p.box(0, 1059, 511, 123, 0, Look.NAV);
            p.box(0, 1059, 511, 2, 0, 0xFFCFDFF7);
            p.push(0, 1059, 1);
            Look.tabs(p, s.tab);
            p.pop();
            ImageIO.write(im, "png", new File(a[0], "phone-" + n + ".png"));
        }
    }

    public void push(float x, float y, float k) { saved.push(g.getTransform()); g.translate(x, y); g.scale(k, k); }
    public void pop() { g.setTransform(saved.pop()); }

    private static Path2D path(String d) {
        Path2D p = new Path2D.Float();
        String[] t = d.split(" ");
        float[] v = new float[t.length];
        for (int i = 0; i < t.length; i++) if (!t[i].matches("[MLCZ]")) v[i] = Float.parseFloat(t[i]);
        for (int i = 0; i < t.length; ) {
            switch (t[i]) {
                case "M": p.moveTo(v[i + 1], v[i + 2]); i += 3; break;
                case "L": p.lineTo(v[i + 1], v[i + 2]); i += 3; break;
                case "C": p.curveTo(v[i + 1], v[i + 2], v[i + 3], v[i + 4], v[i + 5], v[i + 6]); i += 7; break;
                default: p.closePath(); i++;
            }
        }
        return p;
    }

    private void pen(float width, int color) {
        g.setColor(new Color(color, true));
        g.setStroke(new BasicStroke(width, BasicStroke.CAP_ROUND, BasicStroke.JOIN_ROUND));
    }

    public void fill(String d, float y0, int a, float y1, int b) {
        g.setPaint(new GradientPaint(0, y0, new Color(a, true), 0, y1, new Color(b, true)));
        g.fill(path(d));
    }
    public void stroke(String d, float w, int c) { pen(w, c); g.draw(path(d)); }
    public void arc(float x, float y, float r, float start, float sweep, float w, int c) {
        pen(w, c);
        g.draw(sweep == 360 ? new Ellipse2D.Float(x - r, y - r, 2 * r, 2 * r) : new Arc2D.Float(x - r, y - r, 2 * r, 2 * r, -start, -sweep, Arc2D.OPEN));
    }
    public void circle(float x, float y, float r, int c) { pen(1, c); g.fill(new Ellipse2D.Float(x - r, y - r, 2 * r, 2 * r)); }
    public void box(float x, float y, float w, float h, float r, int c) { pen(1, c); g.fill(new RoundRectangle2D.Float(x, y, w, h, 2 * r, 2 * r)); }
    public void text(String s, float x, float y, float size, int weight, int align, int c) {
        g.setColor(new Color(c, true));
        g.setFont(fonts[weight].deriveFont(size));
        g.drawString(s, align == Look.CENTER ? x - width(s, size, weight) / 2 : x, y);
    }
    public float width(String s, float size, int weight) {
        return (float) fonts[weight].deriveFont(size).getStringBounds(s, g.getFontRenderContext()).getWidth();
    }
}
