package app.phonemic;

import java.io.IOException;

/** Runs the real phone network code on a PC with a quiet 440 Hz tone in place of the microphone. */
public final class FakePhone {
    public static void main(String[] a) throws Exception {
        MicServer s = new MicServer(MicServer.PORT, MicServer.DISCOVERY_PORT, "Test Phone", "ABCDE23456",
                "0123456789abcdef".getBytes("US-ASCII"), Tone::new);
        s.start();
        System.out.println("ready");
        long end = System.currentTimeMillis() + Integer.parseInt(a[0]) * 1000L;
        String last = "";
        while (System.currentTimeMillis() < end) {
            String now = "client=" + s.client + " error=" + s.error;
            if (!now.equals(last)) System.out.println(last = now);
            Thread.sleep(50);
        }
        s.close();
    }

    static final class Tone implements MicServer.Source {
        long n, start;
        public void open() { start = System.nanoTime(); }
        public void read(byte[] f) throws IOException {
            for (int i = 0; i < f.length; i += 2, n++) {
                int v = (int) Math.round(8000 * Math.sin(2 * Math.PI * 440 * n / 48000));
                f[i] = (byte) v;
                f[i + 1] = (byte) (v >> 8);
            }
            long wait = start + n * 1000000000L / 48000 - System.nanoTime();
            try { if (wait > 0) Thread.sleep(wait / 1000000, (int) (wait % 1000000)); }
            catch (InterruptedException e) { throw new IOException(e); }
        }
        public void close() { }
    }
}
