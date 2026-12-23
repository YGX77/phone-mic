using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace PhoneMic
{
    /// <summary>Laptop side: fake phones that misbehave, and fast connect/disconnect cycles against FakePhone.</summary>
    static class ClientStress
    {
        static int failures;
        static void Check(bool ok, string what) { Console.WriteLine((ok ? "PASS " : "FAIL ") + what); if (!ok) failures++; }

        // A server on the phone's port at another loopback address, so it does not clash with FakePhone.
        static void Evil(string name, string ip, byte[] reply, string expect)
        {
            var l = new TcpListener(IPAddress.Parse(ip), Link.Port);
            l.Start();
            new Thread(() => { try { while (true) { var c = l.AcceptTcpClient(); c.GetStream().Write(reply, 0, reply.Length); Thread.Sleep(300); c.Close(); } } catch (Exception) { } }) { IsBackground = true }.Start();
            bool on = false, finished = false;
            string last = "";
            var link = new Link(ip, "ABCDE23456", (s, n) => { }, (c, m, f) => { on |= c; last = m; finished |= f; });
            link.Start();
            Thread.Sleep(2500);
            link.Stop();
            l.Stop();
            Check(!on && !last.StartsWith("Unexpected") && last.Contains(expect), name + " -> \"" + last + "\"");
        }

        static int Main()
        {
            var junk = new byte[5000];
            new Random(3).NextBytes(junk);
            Evil("random data", "127.0.0.2", junk, "Cannot reach");
            Evil("phone hangs up at once", "127.0.0.3", new byte[0], "Cannot reach");
            var old = new byte[37];
            new byte[] { 80, 77, 73, 67, 1 }.CopyTo(old, 0);
            Evil("old app version", "127.0.0.4", old, "same version");
            var liar = new byte[37 + 1 + 1 + 255 + 32];
            new byte[] { 80, 77, 73, 67, 2 }.CopyTo(liar, 0);
            liar[37] = 1; liar[38] = 255;
            Evil("impostor without the code", "127.0.0.5", liar, "wrong");

            Console.WriteLine("start FakePhone");
            Thread.Sleep(2500);
            int threads = Process.GetCurrentProcess().Threads.Count, ok = 0;
            for (int i = 0; i < 12; i++)
            {
                var up = new ManualResetEvent(false);
                var link = new Link("127.0.0.1", "ABCDE23456", (s, n) => { }, (c, m, f) => { if (c) up.Set(); });
                link.Start();
                if (up.WaitOne(3000)) ok++;
                link.Stop();
            }
            Check(ok == 12, "12 quick connect/disconnect cycles, connected " + ok);
            for (int i = 0; i < 40; i++) { var l = new Link("127.0.0.1", "ABCDE23456", (s, n) => { }, (c, m, f) => { }); l.Start(); l.Stop(); }
            Thread.Sleep(3000);
            int now = Process.GetCurrentProcess().Threads.Count;
            Check(now < threads + 12, "threads do not pile up: " + threads + " -> " + now);
            Console.WriteLine(failures == 0 ? "ALL PASSED" : failures + " FAILED");
            return failures;
        }
    }
}
