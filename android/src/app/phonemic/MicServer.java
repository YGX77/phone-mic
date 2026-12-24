package app.phonemic;

import java.io.DataInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.DatagramPacket;
import java.net.DatagramSocket;
import java.net.InetSocketAddress;
import java.net.ServerSocket;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.security.GeneralSecurityException;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.util.Arrays;
import java.util.concurrent.ArrayBlockingQueue;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.Semaphore;
import java.util.concurrent.TimeUnit;
import javax.crypto.Cipher;
import javax.crypto.Mac;
import javax.crypto.SecretKeyFactory;
import javax.crypto.spec.IvParameterSpec;
import javax.crypto.spec.PBEKeySpec;
import javax.crypto.spec.SecretKeySpec;

/**
 * Network side of the phone. Plain Java with no Android classes, so tests run it on a PC.
 *
 * The laptop connects to the phone. Both prove they know the pairing code, then the phone sends
 * encrypted frames: length (2 bytes), AES-256-CTR data, first 16 bytes of HMAC-SHA256.
 */
final class MicServer {
    static final int PORT = 47800;
    static final int DISCOVERY_PORT = 47801;
    static final int RATE = 48000;
    static final int FRAME_BYTES = RATE / 50 * 2; // 20 ms, mono, 16-bit: fewer radio wakeups than 10 ms
    static final int KDF_ROUNDS = 100000;
    static final String CODE_CHARS = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    interface Source {
        void open() throws IOException;
        /** Fills the whole buffer with little-endian 16-bit samples. */
        void read(byte[] frame) throws IOException;
        void close();
    }

    interface SourceFactory { Source create(); }

    private final int port;
    private final int discoveryPort;
    private final String name;
    private final byte[] salt;
    private final byte[] master;
    private final SourceFactory sources;
    private final SecureRandom random = new SecureRandom();
    private final Semaphore handshakes = new Semaphore(8);
    private final Object lock = new Object();
    private ServerSocket server;
    private DatagramSocket udp;
    private Session current;
    private boolean closed;

    volatile boolean muted;
    /** Told when a PC starts or stops listening, so the phone only stays fully awake while it has to. */
    volatile java.util.function.Consumer<Boolean> onStreaming = on -> { };
    volatile int peak;
    volatile String client; // name of the connected PC
    volatile long connectedAt, finishedMillis, sentBytes;
    volatile String error;

    MicServer(int port, int discoveryPort, String name, String code, byte[] salt, SourceFactory sources)
            throws GeneralSecurityException {
        this.port = port;
        this.discoveryPort = discoveryPort;
        this.name = name;
        this.salt = salt;
        this.sources = sources;
        this.master = SecretKeyFactory.getInstance("PBKDF2WithHmacSHA256")
                .generateSecret(new PBEKeySpec(code.toCharArray(), salt, KDF_ROUNDS, 256)).getEncoded();
    }

    static String newCode() {
        SecureRandom r = new SecureRandom();
        StringBuilder s = new StringBuilder();
        for (int i = 0; i < 10; i++) s.append(CODE_CHARS.charAt(r.nextInt(CODE_CHARS.length())));
        return s.toString();
    }

    void start() throws IOException {
        server = new ServerSocket();
        server.setReuseAddress(true);
        try {
            server.bind(new InetSocketAddress(port));
        } catch (IOException e) {
            server.close();
            throw e;
        }
        new Thread(this::acceptLoop, "accept").start();
        try {
            udp = new DatagramSocket(null);
            udp.setReuseAddress(true);
            udp.bind(new InetSocketAddress(discoveryPort));
            new Thread(this::discoveryLoop, "discovery").start();
        } catch (IOException e) {
            // Automatic search is optional: typing the address still works.
            if (udp != null) udp.close();
        }
    }

    void close() {
        Session s;
        synchronized (lock) {
            closed = true;
            s = current;
        }
        try { server.close(); } catch (IOException ignored) { }
        if (udp != null) udp.close();
        if (s != null) s.end();
    }

    private boolean isClosed() {
        synchronized (lock) { return closed; }
    }

    private void acceptLoop() {
        while (!isClosed()) {
            final Socket s;
            try {
                s = server.accept();
            } catch (IOException e) {
                if (isClosed()) return;
                pause(200);
                continue;
            }
            if (!handshakes.tryAcquire()) {
                quietClose(s);
                continue;
            }
            new Thread(() -> serve(s), "client").start();
        }
    }

    private void discoveryLoop() {
        byte[] buf = new byte[64];
        byte[] answer = ("PMIC!1|" + port + "|" + name.replace('|', ' ')).getBytes(StandardCharsets.UTF_8);
        while (!isClosed()) {
            try {
                DatagramPacket p = new DatagramPacket(buf, buf.length);
                udp.receive(p);
                String q = new String(p.getData(), 0, p.getLength(), StandardCharsets.US_ASCII);
                if (q.equals("PMIC?1")) udp.send(new DatagramPacket(answer, answer.length, p.getSocketAddress()));
            } catch (IOException e) {
                if (isClosed()) return;
                pause(200);
            }
        }
    }

    private void serve(Socket socket) {
        try {
            Session session;
            try {
                session = handshake(socket);
            } finally {
                handshakes.release();
            }
            if (session != null) session.run();
        } catch (IOException | GeneralSecurityException e) {
            // The laptop went away; it reconnects by itself.
        } finally {
            quietClose(socket);
        }
    }

    private Session handshake(Socket socket) throws IOException, GeneralSecurityException {
        socket.setTcpNoDelay(true);
        socket.setSendBufferSize(16 * 1024); // keeps old audio from piling up
        // Bounds the whole handshake, not just each read.
        final CountDownLatch finished = new CountDownLatch(1);
        Thread dog = new Thread(() -> {
            try {
                if (!finished.await(8, TimeUnit.SECONDS)) quietClose(socket);
            } catch (InterruptedException ignored) { }
        }, "handshake-timeout");
        dog.setDaemon(true);
        dog.start();
        try {
            OutputStream out = socket.getOutputStream();
            DataInputStream in = new DataInputStream(socket.getInputStream());
            byte[] mine = new byte[16];
            random.nextBytes(mine);
            byte[] hello = new byte[37];
            System.arraycopy("PMIC".getBytes(StandardCharsets.US_ASCII), 0, hello, 0, 4);
            hello[4] = 2; // protocol version
            System.arraycopy(salt, 0, hello, 5, 16);
            System.arraycopy(mine, 0, hello, 21, 16);
            out.write(hello);
            byte[] theirs = new byte[16];
            byte[] proof = new byte[32];
            in.readFully(theirs);
            byte[] pcName = new byte[in.readUnsignedByte()];
            in.readFully(pcName);
            in.readFully(proof);
            if (!MessageDigest.isEqual(proof, derive("pc", mine, theirs, pcName))) {
                pause(1000); // slows down guessing
                out.write(0);
                return null;
            }
            byte[] phoneName = name.substring(0, Math.min(40, name.length())).getBytes(StandardCharsets.UTF_8);
            byte[] ok = new byte[2 + phoneName.length + 32];
            ok[0] = 1;
            ok[1] = (byte) phoneName.length;
            System.arraycopy(phoneName, 0, ok, 2, phoneName.length);
            System.arraycopy(derive("phone", mine, theirs, phoneName), 0, ok, 2 + phoneName.length, 32);
            out.write(ok);
            byte[] none = new byte[0];
            return new Session(socket, new String(pcName, StandardCharsets.UTF_8),
                    derive("enc", mine, theirs, none), derive("mac", mine, theirs, none));
        } finally {
            finished.countDown();
        }
    }

    private byte[] derive(String label, byte[] phoneNonce, byte[] pcNonce, byte[] extra) throws GeneralSecurityException {
        Mac m = Mac.getInstance("HmacSHA256");
        m.init(new SecretKeySpec(master, "HmacSHA256"));
        m.update(label.getBytes(StandardCharsets.US_ASCII));
        m.update(phoneNonce);
        m.update(pcNonce);
        m.update(extra);
        return m.doFinal();
    }

    private final class Session {
        final Socket socket;
        final String pcName;
        final Cipher cipher;
        final Mac mac;
        final ArrayBlockingQueue<byte[]> queue = new ArrayBlockingQueue<>(5);
        final CountDownLatch done = new CountDownLatch(1);
        volatile boolean ended;

        Session(Socket socket, String pcName, byte[] encKey, byte[] macKey) throws GeneralSecurityException {
            this.socket = socket;
            this.pcName = pcName.isEmpty() ? "PC" : pcName;
            cipher = Cipher.getInstance("AES/CTR/NoPadding");
            // A zero start counter is safe: the key is unique to this session.
            cipher.init(Cipher.ENCRYPT_MODE, new SecretKeySpec(encKey, "AES"), new IvParameterSpec(new byte[16]));
            mac = Mac.getInstance("HmacSHA256");
            mac.init(new SecretKeySpec(macKey, "HmacSHA256"));
        }

        void end() {
            ended = true;
            quietClose(socket);
        }

        void run() throws IOException {
            Session old;
            synchronized (lock) {
                if (closed) return;
                old = current;
                current = this;
            }
            Thread capture = new Thread(this::capture, "capture");
            try {
                if (old != null) {
                    old.end();
                    old.done.await(3, TimeUnit.SECONDS);
                }
                error = null;
                synchronized (lock) {
                    if (current != this) return; // already replaced by a newer connection
                    if (connectedAt != 0) finishedMillis += now() - connectedAt;
                    client = pcName;
                    connectedAt = now();
                    onStreaming.accept(true);
                }
                capture.setPriority(Thread.MAX_PRIORITY);
                capture.start();
                new Thread(this::watch, "watch").start();
                send();
            } catch (InterruptedException e) {
                Thread.currentThread().interrupt();
            } finally {
                end();
                try { capture.join(2000); } catch (InterruptedException ignored) { }
                synchronized (lock) {
                    if (current == this) {
                        current = null;
                        client = null;
                        if (connectedAt != 0) finishedMillis += now() - connectedAt;
                        connectedAt = 0;
                        peak = 0;
                        onStreaming.accept(false);
                    }
                }
                done.countDown();
            }
        }

        /** The laptop sends one byte a second; silence means it is gone. */
        private void watch() {
            try {
                socket.setSoTimeout(6000);
                InputStream in = socket.getInputStream();
                byte[] b = new byte[16];
                while (!ended && in.read(b) >= 0) { }
            } catch (IOException ignored) { }
            end();
        }

        private void capture() {
            Source source = sources.create();
            try {
                source.open();
                while (!ended) {
                    byte[] frame = new byte[FRAME_BYTES];
                    source.read(frame);
                    if (muted) Arrays.fill(frame, (byte) 0);
                    int max = 0;
                    for (int i = 0; i < frame.length; i += 2) {
                        max = Math.max(max, Math.abs((frame[i] & 255) | (frame[i + 1] << 8)));
                    }
                    peak = Math.max(max, peak * 4 / 5);
                    while (!queue.offer(frame)) queue.poll(); // slow network: drop the oldest
                }
            } catch (IOException | RuntimeException e) {
                if (!ended) error = e.getMessage() == null ? e.toString() : e.getMessage();
            } finally {
                source.close();
                end();
            }
        }

        private void send() throws IOException, InterruptedException {
            OutputStream out = socket.getOutputStream();
            long seq = 0;
            byte[] seqBytes = new byte[8];
            while (!ended) {
                byte[] pcm = queue.poll(500, TimeUnit.MILLISECONDS);
                if (pcm == null) continue;
                byte[] enc = cipher.update(pcm);
                byte[] packet = new byte[2 + enc.length + 16];
                packet[0] = (byte) (enc.length >> 8);
                packet[1] = (byte) enc.length;
                System.arraycopy(enc, 0, packet, 2, enc.length);
                for (int i = 0; i < 8; i++) seqBytes[i] = (byte) (seq >>> (56 - 8 * i));
                seq++;
                mac.update(seqBytes);
                mac.update(packet, 0, 2 + enc.length);
                System.arraycopy(mac.doFinal(), 0, packet, 2 + enc.length, 16);
                out.write(packet);
                sentBytes += packet.length;
            }
        }
    }

    /** Same clock as Android's elapsedRealtime when supplied by the service. */
    java.util.function.LongSupplier clock = () -> System.nanoTime() / 1000000;

    private long now() { return clock.getAsLong(); }

    private static void quietClose(Socket s) {
        try { s.close(); } catch (IOException ignored) { }
    }

    private static void pause(long ms) {
        try { Thread.sleep(ms); } catch (InterruptedException e) { Thread.currentThread().interrupt(); }
    }
}
