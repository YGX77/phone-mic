using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace PhoneMic
{
    sealed class WrongCodeException : Exception
    {
        public WrongCodeException() : base("The pairing code is wrong. Check it on the phone.") { }
    }

    sealed class VersionException : Exception
    {
        public VersionException() : base("Install the same version of Phone Mic on the phone and this PC.") { }
    }

    /// <summary>Finds phones on every network this PC is on: Wi-Fi, phone hotspot and USB tethering.</summary>
    static class Discovery
    {
        public static List<IPEndPoint> Find(int port, int milliseconds)
        {
            var found = new List<IPEndPoint>();
            var sockets = new List<Socket>();
            var targets = new List<List<IPAddress>>();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    IPInterfaceProperties ip;
                    try { ip = nic.GetIPProperties(); } catch (NetworkInformationException) { continue; }
                    foreach (var a in ip.UnicastAddresses)
                    {
                        if (a.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        var to = new List<IPAddress>();
                        if (IPAddress.IsLoopback(a.Address)) to.Add(a.Address);
                        else
                        {
                            byte[] addr = a.Address.GetAddressBytes(), mask = a.IPv4Mask.GetAddressBytes();
                            for (int i = 0; i < 4; i++) addr[i] |= (byte)~mask[i];
                            to.Add(new IPAddress(addr));
                            to.Add(IPAddress.Broadcast);
                            // On a hotspot or USB tethering the phone is the gateway.
                            foreach (var g in ip.GatewayAddresses)
                                if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) to.Add(g.Address);
                        }
                        var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                        try
                        {
                            s.EnableBroadcast = true;
                            s.Bind(new IPEndPoint(a.Address, 0));
                            sockets.Add(s);
                            targets.Add(to);
                        }
                        catch (SocketException) { s.Dispose(); }
                    }
                }
                byte[] question = Encoding.ASCII.GetBytes("PMIC?1"), buffer = new byte[256];
                var clock = Stopwatch.StartNew();
                long nextAsk = 0;
                while (clock.ElapsedMilliseconds < milliseconds)
                {
                    if (clock.ElapsedMilliseconds >= nextAsk)
                    {
                        nextAsk += 400;
                        for (int i = 0; i < sockets.Count; i++)
                            foreach (var t in targets[i])
                                try { sockets[i].SendTo(question, new IPEndPoint(t, port)); } catch (SocketException) { }
                    }
                    foreach (var s in sockets)
                    {
                        try
                        {
                            while (s.Available > 0)
                            {
                                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                                int n = s.ReceiveFrom(buffer, ref from);
                                string[] p = Encoding.UTF8.GetString(buffer, 0, n).Split('|');
                                int tcp;
                                if (p.Length != 3 || p[0] != "PMIC!1" || !int.TryParse(p[1], out tcp) || tcp < 1 || tcp > 65535) continue;
                                var e = new IPEndPoint(((IPEndPoint)from).Address, tcp);
                                if (!found.Contains(e)) found.Add(e);
                            }
                        }
                        catch (SocketException) { } // "port unreachable" from a router that is not a phone
                    }
                    if (found.Count > 0 && clock.ElapsedMilliseconds > 600) break;
                    Thread.Sleep(20);
                }
            }
            finally { foreach (var s in sockets) s.Dispose(); }
            return found;
        }
    }

    /// <summary>Connects to the phone, checks the pairing code both ways, and receives audio. See MicServer.java.</summary>
    sealed class Link
    {
        public const int Port = 47800, DiscoveryPort = 47801;
        readonly string address, code;
        readonly Action<float[], int> onAudio;
        readonly Action<bool, string, bool> onState; // connected, message or phone name, finished
        readonly object gate = new object();
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        Socket socket;
        bool stopped;
        byte[] cachedSalt, cachedMaster;

        /// <param name="address">Empty to search for the phone.</param>
        public Link(string address, string code, Action<float[], int> onAudio, Action<bool, string, bool> onState)
        {
            this.address = address;
            this.code = code;
            this.onAudio = onAudio;
            this.onState = onState;
        }

        public void Start() { new Thread(Loop) { IsBackground = true, Name = "link" }.Start(); }

        public void Stop()
        {
            lock (gate)
            {
                stopped = true;
                if (socket != null) socket.Close();
            }
            stop.Set();
        }

        public static string CleanCode(string s)
        {
            var b = new StringBuilder();
            foreach (char c in s.ToUpperInvariant()) if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) b.Append(c);
            return b.ToString();
        }

        void Loop()
        {
            while (!stop.WaitOne(0))
            {
                string problem;
                try
                {
                    var phones = new List<IPEndPoint>();
                    if (address.Length > 0) phones.Add(new IPEndPoint(IPAddress.Parse(address), Port));
                    else
                    {
                        onState(false, "Looking for your phone...", false);
                        phones = Discovery.Find(DiscoveryPort, 2500);
                    }
                    problem = "No phone found. Press Start in the phone app and use the same Wi-Fi.";
                    int wrong = 0;
                    foreach (var phone in phones)
                    {
                        if (stop.WaitOne(0)) return;
                        try { Receive(phone); }
                        catch (WrongCodeException e) { wrong++; problem = e.Message; }
                        catch (VersionException e) { problem = e.Message; }
                        catch (Exception e)
                        {
                            if (!(e is IOException || e is SocketException || e is ObjectDisposedException || e is CryptographicException)) throw;
                            problem = e is SocketException || address.Length > 0
                                ? "Cannot reach the phone. Check that its app says Waiting." : "Connection lost. Reconnecting...";
                        }
                    }
                    if (wrong > 0 && wrong == phones.Count)
                    {
                        if (!stop.WaitOne(0)) onState(false, problem, true);
                        return;
                    }
                }
                catch (Exception e)
                {
                    if (!stop.WaitOne(0)) onState(false, "Unexpected problem: " + e.Message, true);
                    return;
                }
                if (stop.WaitOne(0)) return;
                onState(false, problem, false);
                stop.WaitOne(1500);
            }
        }

        void Receive(IPEndPoint phone)
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            lock (gate)
            {
                if (stopped) { s.Dispose(); return; }
                socket = s;
            }
            try
            {
                s.NoDelay = true;
                var attempt = s.BeginConnect(phone, null, null);
                if (!attempt.AsyncWaitHandle.WaitOne(4000)) throw new SocketException((int)SocketError.TimedOut);
                s.EndConnect(attempt);
                s.SendTimeout = 5000;
                s.ReceiveTimeout = 5000;

                byte[] hello = Exact(s, 37);
                if (Encoding.ASCII.GetString(hello, 0, 4) != "PMIC") throw new IOException("not a Phone Mic app");
                if (hello[4] != 2) throw new VersionException();
                byte[] salt = Slice(hello, 5, 16), theirs = Slice(hello, 21, 16), mine = new byte[16];
                using (var r = RandomNumberGenerator.Create()) r.GetBytes(mine);
                byte[] master = Master(salt);
                byte[] pcName = Encoding.UTF8.GetBytes(Environment.MachineName);
                Send(s, Join(Join(mine, new[] { (byte)pcName.Length }), Join(pcName, Derive(master, "pc", theirs, mine, pcName))));
                if (Exact(s, 1)[0] != 1) throw new WrongCodeException();
                byte[] phoneName = Exact(s, Exact(s, 1)[0]);
                if (!Same(Exact(s, 32), Derive(master, "phone", theirs, mine, phoneName), 32)) throw new WrongCodeException();

                bool live = false;
                using (var mac = new HMACSHA256(Derive(master, "mac", theirs, mine, new byte[0])))
                using (var ctr = new AesCtr(Derive(master, "enc", theirs, mine, new byte[0])))
                {
                    long seq = 0;
                    var alive = Stopwatch.StartNew();
                    var audio = new float[4096];
                    while (true)
                    {
                        byte[] head = Exact(s, 2);
                        int length = head[0] << 8 | head[1];
                        if (length == 0 || length > 8192 || length % 2 != 0) throw new IOException("bad frame");
                        byte[] body = Exact(s, length + 16);
                        var signed = new byte[10 + length];
                        for (int i = 0; i < 8; i++) signed[i] = (byte)(seq >> (56 - 8 * i));
                        seq++;
                        signed[8] = head[0];
                        signed[9] = head[1];
                        Buffer.BlockCopy(body, 0, signed, 10, length);
                        if (!Same(Slice(body, length, 16), mac.ComputeHash(signed), 16)) throw new IOException("bad signature");
                        ctr.Apply(body, length);
                        for (int i = 0; i < length / 2; i++) audio[i] = (short)(body[2 * i] | body[2 * i + 1] << 8) / 32768f;
                        if (!live)
                        {
                            live = true;
                            onState(true, Encoding.UTF8.GetString(phoneName), false);
                        }
                        onAudio(audio, length / 2);
                        if (alive.ElapsedMilliseconds > 1000)
                        {
                            alive.Restart();
                            Send(s, new byte[1]);
                        }
                    }
                }
            }
            finally
            {
                lock (gate) socket = null;
                s.Dispose();
            }
        }

        byte[] Master(byte[] salt)
        {
            if (cachedSalt == null || !Same(cachedSalt, salt, 16))
            {
                using (var k = new Rfc2898DeriveBytes(Encoding.ASCII.GetBytes(code), salt, 100000, HashAlgorithmName.SHA256))
                    cachedMaster = k.GetBytes(32);
                cachedSalt = salt;
            }
            return cachedMaster;
        }

        static byte[] Derive(byte[] master, string label, byte[] phoneNonce, byte[] pcNonce, byte[] extra)
        {
            using (var h = new HMACSHA256(master))
                return h.ComputeHash(Join(Join(Join(Encoding.ASCII.GetBytes(label), phoneNonce), pcNonce), extra));
        }

        static void Send(Socket s, byte[] b)
        {
            for (int n = 0; n < b.Length; ) n += s.Send(b, n, b.Length - n, SocketFlags.None);
        }

        static byte[] Exact(Socket s, int count)
        {
            var b = new byte[count];
            for (int n = 0; n < count; )
            {
                int r = s.Receive(b, n, count - n, SocketFlags.None);
                if (r == 0) throw new IOException("closed");
                n += r;
            }
            return b;
        }

        static bool Same(byte[] a, byte[] b, int count)
        {
            int diff = 0;
            for (int i = 0; i < count; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        static byte[] Slice(byte[] b, int start, int count)
        {
            var r = new byte[count];
            Buffer.BlockCopy(b, start, r, 0, count);
            return r;
        }

        static byte[] Join(byte[] a, byte[] b)
        {
            var r = new byte[a.Length + b.Length];
            a.CopyTo(r, 0);
            b.CopyTo(r, a.Length);
            return r;
        }
    }

    /// <summary>AES-CTR with a zero start counter; .NET Framework has no built-in version.</summary>
    sealed class AesCtr : IDisposable
    {
        readonly Aes aes = Aes.Create();
        readonly ICryptoTransform block;
        readonly byte[] counter = new byte[16], pad = new byte[16];
        int used = 16;

        public AesCtr(byte[] key)
        {
            aes.Mode = CipherMode.ECB;
            aes.Padding = PaddingMode.None;
            aes.Key = key;
            block = aes.CreateEncryptor();
        }

        public void Apply(byte[] data, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (used == 16)
                {
                    block.TransformBlock(counter, 0, 16, pad, 0);
                    for (int j = 15; j >= 0 && ++counter[j] == 0; j--) { }
                    used = 0;
                }
                data[i] ^= pad[used++];
            }
        }

        public void Dispose() { block.Dispose(); aes.Dispose(); }
    }
}
