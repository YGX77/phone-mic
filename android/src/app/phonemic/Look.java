package app.phonemic;

/**
 * Everything the phone screen shows, in the units of the design (511 wide). It draws through Pen, which has
 * an Android version (Screen.java) and a desktop one (tests/PhonePreview.java) for checking the look on a PC.
 */
final class Look {
    static final int NAVY = 0xFF062B66, TITLE = 0xFF0A3A80, BLUE = 0xFF1A4DA6, SOFT = 0xFF56699A, OFF = 0xFF7D8CAF, BRIGHT = 0xFF227DFF,
            LIGHT = 0xFF48A3FE, MIC = 0xFF195AB5, CARD = 0xFFE3EDFD, CARD2 = 0xFFCDE2FD, EDGE = 0xFFC9DBF7,
            GREEN = 0xFF0DC966, RED = 0xFFB42318, AMBER = 0xFFF2A33A, WHITE = 0xFFFFFFFF, NAV = 0xFFF2F7FE;
    static final int WIDTH = 511, TOP = 76, CONTENT = 976, NAV_HEIGHT = 123;
    static final int REGULAR = 0, MEDIUM = 1, BOLD = 2, LEFT = 0, CENTER = 1;

    interface Pen {
        void push(float x, float y, float scale);
        void pop();
        /** Fills a path made of "M x y", "L x y", "C x y x y x y" and "Z", fading from color a at y0 to b at y1. */
        void fill(String path, float y0, int a, float y1, int b);
        void stroke(String path, float width, int color);
        void arc(float cx, float cy, float r, float start, float sweep, float width, int color);
        void circle(float cx, float cy, float r, int color);
        void box(float x, float y, float w, float h, float r, int color);
        void text(String s, float x, float baseline, float size, int weight, int align, int color);
        float width(String s, float size, int weight);
    }

    static final class State {
        int tab;
        boolean on, muted;
        String pc, code = "", error;
        float level; // 0 to 1
        long sessionSeconds, totalSeconds, bytes;
        String address = "", version = "";
    }

    /** Backdrop from the top of the screen; height is in design units. */
    static void background(Pen p, float height) {
        float mid = height * 0.42f;
        p.fill("M 0 0 L 511 0 L 511 " + (mid + 1) + " L 0 " + (mid + 1) + " Z", 0, 0xFFCDE2FD, mid, 0xFFE9F1FD);
        p.fill("M 0 " + mid + " L 511 " + mid + " L 511 " + height + " L 0 " + height + " Z", mid, 0xFFE9F1FD, height, 0xFFEFF5FE);
        p.fill("M 0 0 L 160 0 C 150 40 160 90 190 130 C 230 190 160 330 0 420 Z", 0, 0x30FFFFFF, 420, 0x00FFFFFF);
        p.fill("M 0 60 C 30 120 88 160 88 232 C 88 290 50 335 0 345 Z", 60, 0xFFD3E6FD, 345, 0xFFBBD8FD);
        p.fill("M 0 153 C 45 160 79 205 79 247 C 79 295 45 335 0 345 Z", 153, 0xFFC0DCFD, 345, 0xFFAFD2FD);
        p.fill("M 511 326 C 480 350 470 400 440 425 C 415 445 395 465 393 500 C 430 540 480 560 511 570 Z", 326, 0xFFC5DEFD, 570, 0x00E9F1FD);
    }

    /** Content above the tab bar. */
    static void content(Pen p, State s) {
        if (s.tab == 1) stats(p, s);
        else if (s.tab == 2) about(p, s);
        else home(p, s);
    }

    private static void home(Pen p, State s) {
        gear(p, 468, 110);
        boolean live = s.pc != null;
        if (live) {
            mic(p, 43, 92, 0.38f, s.muted ? RED : MIC);
            if (s.muted) p.stroke("M 27 92 L 59 128", 4, RED);
        }
        logo(p, 260, 148);
        p.text("Phone Mic", 260, 304, 55, BOLD, CENTER, TITLE);
        p.text("Turn your phone into a", 260, 356, 28, REGULAR, CENTER, SOFT);
        p.text("wireless microphone for PC", 260, 392, 28, REGULAR, CENTER, SOFT);

        float grow = live && !s.muted ? s.level * 16 : 0;
        p.circle(260, 565, 155 + grow, 0x70D3E6FD);
        p.circle(260, 565, 136 + grow / 2, 0xFFC4DCFC);
        p.circle(260, 565, 133, 0xFFCFE4FD);
        p.circle(260, 565, 106, 0xFFF1F6FE);
        p.arc(260, 565, 107, 0, 360, 10, 0xFF3A90FE);
        mic(p, 260, 524, 0.86f, s.on ? BRIGHT : MIC);
        p.text(live ? "Tap to Stop" : s.on ? "Waiting... Tap to Stop" : "Tap to Start", 260, 746, 29, MEDIUM, CENTER, BLUE);

        card(p, 33, 786, 448, 99, CARD);
        wifi(p, 90, 858, 1);
        p.text(live ? s.muted ? "Connected, muted:" : "Connected to:" : s.on ? "Type this code on your PC:" : "Pairing code:",
                152, 829, 23, REGULAR, LEFT, SOFT);
        p.text(live ? fit(p, s.pc, 25, MEDIUM, 270) : s.code, 152, 862, live ? 25 : 27, live ? MEDIUM : BOLD, LEFT, NAVY);
        if (live) p.circle(449, 837, 9, s.muted ? AMBER : GREEN);

        card(p, 33, 913, 448, 117, CARD2);
        float[] bars = {14, 30, 18, 48, 18, 30, 14};
        for (int i = 0; i < 7; i++) p.box(90 - 28.5f + i * 8.6f, 965 - bars[i] / 2, 5.4f, bars[i], 2.7f, i == 3 ? BRIGHT : LIGHT);
        if (s.error != null && !live) {
            String[] w = wrap(p, s.error, 21, 310);
            for (int i = 0; i < Math.min(3, w.length); i++) p.text(w[i], 152, 952 + i * 29, 21, REGULAR, LEFT, RED);
        } else {
            p.text("Your voice will be available in:", 154, 952, 21.5f, REGULAR, LEFT, SOFT);
            p.text("Discord, Zoom, Games", 154, 981, 23, MEDIUM, LEFT, BLUE);
            p.text("and more!", 154, 1010, 23, MEDIUM, LEFT, BLUE);
        }
    }

    private static void stats(Pen p, State s) {
        p.text("Stats", 260, 190, 48, BOLD, CENTER, TITLE);
        String[][] rows = {
                {"Status", s.pc != null ? s.muted ? "Muted" : "Live" : s.on ? "Waiting for PC" : "Off"},
                {"This session", time(s.sessionSeconds)},
                {"Total time", time(s.totalSeconds)},
                {"Sent since start", size(s.bytes)},
        };
        for (int i = 0; i < rows.length; i++) {
            float y = 240 + i * 122;
            card(p, 33, y, 448, 99, CARD);
            p.text(rows[i][0], 62, y + 42, 23, REGULAR, LEFT, SOFT);
            p.text(rows[i][1], 62, y + 77, 27, MEDIUM, LEFT, NAVY);
        }
        card(p, 33, 728, 448, 117, CARD2);
        p.text("Microphone level", 62, 772, 23, REGULAR, LEFT, SOFT);
        p.box(62, 798, 390, 14, 7, 0xFFE9F1FD);
        if (s.level > 0.02f) p.box(62, 798, Math.max(14, 390 * s.level), 14, 7, BRIGHT);
    }

    private static void about(Pen p, State s) {
        logo(p, 260, 148);
        p.text("Phone Mic", 260, 304, 55, BOLD, CENTER, TITLE);
        p.text("Version " + s.version, 260, 350, 25, REGULAR, CENTER, SOFT);
        card(p, 33, 400, 448, 330, CARD);
        String[] text = wrap(p, "Phone Mic turns this phone into a microphone for your Windows PC, for calls, games and recording. "
                + "Your voice goes straight to your own PC over Wi-Fi or USB, encrypted. Nothing is stored or sent anywhere else.", 24, 392);
        for (int i = 0; i < text.length; i++) p.text(text[i], 62, 446 + i * 34, 24, REGULAR, LEFT, BLUE);
        p.box(33, 766, 448, 76, 20, 0xFF1B6FEA);
        p.text("How to use", 257, 813, 26, MEDIUM, CENTER, WHITE);
    }

    /** Tab bar, with y 0 at its top edge. */
    static void tabs(Pen p, int tab) {
        String[] names = {"Home", "Stats", "About"};
        float[] x = {89, 261, 431};
        p.box(x[tab] - 30, 14, 60, 42, 21, 0xFFCBE3FE);
        int c = tab == 0 ? BRIGHT : OFF;
        p.fill("M 89 20 L 104 33 L 104 47 C 104 49 103 50 101 50 L 94 50 L 94 40 L 84 40 L 84 50 L 77 50 C 75 50 74 49 74 47 L 74 33 Z", 20, c, 50, c);
        c = tab == 1 ? BRIGHT : OFF;
        p.box(248, 36, 7, 14, 3, c);
        p.box(258, 21, 7, 29, 3, c);
        p.box(268, 29, 7, 21, 3, c);
        c = tab == 2 ? BRIGHT : OFF;
        p.arc(431, 35, 14, 0, 360, 3, c);
        p.circle(431, 29, 2, c);
        p.stroke("M 431 34 L 431 42", 3.4f, c);
        for (int i = 0; i < 3; i++) p.text(names[i], x[i], 78, 21.5f, MEDIUM, CENTER, i == tab ? BRIGHT : OFF);
    }

    private static void card(Pen p, float x, float y, float w, float h, int color) {
        for (int i = 3; i > 0; i--) p.box(x - i + 1, y + i, w + 2 * i - 2, h + i, 20 + i, 0x0C2B62B8);
        p.box(x, y, w, h, 20, EDGE);
        p.box(x + 2, y + 2, w - 4, h - 4, 18, color);
    }

    /** Microphone with radio waves; y is the top of the microphone's head. */
    private static void logo(Pen p, float x, float y) {
        p.arc(x, y + 17, 57, -147, 114, 9, LIGHT);
        p.arc(x, y + 13, 35, -143, 106, 8.5f, LIGHT);
        mic(p, x, y, 1, MIC);
    }

    private static void mic(Pen p, float x, float y, float k, int color) {
        p.push(x, y, k);
        p.box(-20, 0, 40, 62, 20, color);
        p.arc(0, 44, 34.5f, 0, 180, 8, color);
        p.stroke("M 0 79 L 0 90", 8, color);
        p.stroke("M -11 91 L 11 91", 7, color);
        p.pop();
    }

    private static void wifi(Pen p, float x, float y, float k) {
        p.push(x, y, k);
        p.circle(0, 0, 5.5f, BRIGHT);
        for (int i = 1; i < 4; i++) p.arc(0, 2, 2 + 13 * i, -135, 90, 6.5f, i == 3 ? 0xFF2E8BFD : BRIGHT);
        p.pop();
    }

    private static void gear(Pen p, float x, float y) {
        StringBuilder d = new StringBuilder();
        for (int i = 0; i < 32; i++) {
            double a = (i - 0.5) * Math.PI / 16;
            double r = i % 4 < 2 ? 15.5 : 11.5;
            d.append(i == 0 ? "M " : "L ").append((float) (x + r * Math.cos(a))).append(' ').append((float) (y + r * Math.sin(a))).append(' ');
        }
        p.stroke(d.append('Z').toString(), 3.6f, MIC);
        p.arc(x, y, 4, 0, 360, 3.4f, MIC);
    }

    private static String fit(Pen p, String s, float size, int weight, float max) {
        if (p.width(s, size, weight) <= max) return s;
        while (s.length() > 1 && p.width(s + "...", size, weight) > max) s = s.substring(0, s.length() - 1);
        return s + "...";
    }

    private static String[] wrap(Pen p, String s, float size, float max) {
        StringBuilder out = new StringBuilder(), line = new StringBuilder();
        for (String word : s.split(" ")) {
            if (line.length() > 0 && p.width(line + " " + word, size, REGULAR) > max) {
                out.append(line).append('\n');
                line.setLength(0);
            }
            if (line.length() > 0) line.append(' ');
            line.append(word);
        }
        return out.append(line).toString().split("\n");
    }

    private static String time(long s) {
        if (s < 60) return s + " s";
        return s < 3600 ? s / 60 + " min " + s % 60 + " s" : s / 3600 + " h " + s / 60 % 60 + " min";
    }

    private static String size(long b) {
        return b < 1000000 ? b / 1000 + " KB" : b / 1000000 + "." + b / 100000 % 10 + " MB";
    }
}
