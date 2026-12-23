package app.phonemic;

import java.io.*;
import java.net.*;
import java.util.*;

/** Attacks the phone's network code with garbage, stalled and abandoned connections, then checks it still answers. */
public final class ServerStress {
    public static void main(String[] a) throws Exception {
        int port = 47900;
        MicServer s = new MicServer(port, 47901, "Stress", "ABCDE23456", new byte[16], FakePhone.Tone::new);
        s.start();
        Random r = new Random(7);
        for (int i = 0; i < 300; i++) {
            try (Socket c = new Socket("127.0.0.1", port)) {
                byte[] junk = new byte[r.nextInt(400)];
                r.nextBytes(junk);
                c.getOutputStream().write(junk);
                if (i % 3 == 0) c.setSoLinger(true, 0); // hard reset
            } catch (IOException ignored) { }
        }
        try (DatagramSocket u = new DatagramSocket()) {
            for (int i = 0; i < 500; i++) {
                byte[] junk = new byte[r.nextInt(1200)];
                r.nextBytes(junk);
                u.send(new DatagramPacket(junk, junk.length, InetAddress.getLoopbackAddress(), 47901));
            }
            byte[] q = "PMIC?1".getBytes();
            u.send(new DatagramPacket(q, q.length, InetAddress.getLoopbackAddress(), 47901));
            u.setSoTimeout(2000);
            DatagramPacket p = new DatagramPacket(new byte[200], 200);
            u.receive(p);
            check(new String(p.getData(), 0, p.getLength()).startsWith("PMIC!1|47900|"), "search still answers after 500 junk packets");
        }
        List<Socket> stalled = new ArrayList<>();
        for (int i = 0; i < 30; i++) stalled.add(new Socket("127.0.0.1", port)); // connect and say nothing
        Thread.sleep(11000); // stalled handshakes are cut after 8 seconds
        try (Socket c = new Socket("127.0.0.1", port)) {
            c.setSoTimeout(3000);
            byte[] hello = new byte[37];
            new DataInputStream(c.getInputStream()).readFully(hello);
            check(hello[0] == 'P' && hello[4] == 2, "accepts new connections after 300 junk and 30 stalled ones");
        }
        for (Socket c : stalled) c.close();
        check(s.client == null && s.error == null, "nobody got in without the code");
        s.close();
        Thread.sleep(1500);
        int left = 0;
        for (Thread t : Thread.getAllStackTraces().keySet()) if (t.getName().matches("accept|discovery|client|capture|watch")) left++;
        check(left == 0, "no threads left behind: " + left);
        MicServer again = new MicServer(port, 47901, "Again", "ABCDE23456", new byte[16], FakePhone.Tone::new);
        again.start();
        again.close();
        check(true, "can start again at once on the same port");
        System.exit(0);
    }

    static void check(boolean ok, String what) {
        System.out.println((ok ? "PASS " : "FAIL ") + what);
        if (!ok) System.exit(1);
    }
}
