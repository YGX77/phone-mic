using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace PhoneMic
{
    static class CoreTest
    {
        static int failures;
        static void Check(bool ok, string what) { Console.WriteLine((ok ? "PASS " : "FAIL ") + what); if (!ok) failures++; }

        // Largest deviation from a pure 440 Hz sine recurrence; clicks and gaps show up here.
        static double Roughness(List<float> x, int from)
        {
            double k = 2 * Math.Cos(2 * Math.PI * 440 / 48000), worst = 0;
            for (int i = from + 2; i < x.Count; i++) worst = Math.Max(worst, Math.Abs(x[i] - k * x[i - 1] + x[i - 2]));
            return worst;
        }

        static void Simulate(string name, double clock, int jitterMs, int allowed)
        {
            var b = new JitterBuffer();
            var rnd = new Random(1);
            var output = new List<float>();
            var arrivals = new List<double>();
            const int seconds = 300;
            double latest = 0;
            for (int f = 0; f < seconds * 100; f++) { latest = Math.Max(latest, f * 0.01 / clock + rnd.NextDouble() * jitterMs / 1000); arrivals.Add(latest); }
            int next = 0;
            var frame = new float[480];
            var chunk = new float[480];
            double worstDelay = 0;
            int early = 0;
            for (int t = 0; t < seconds * 100 - 100; t++)
            {
                while (next < arrivals.Count && arrivals[next] <= t * 0.01)
                {
                    for (int i = 0; i < 480; i++) frame[i] = (float)(0.25 * Math.Sin(2 * Math.PI * 440 * (next * 480.0 + i) / 48000));
                    b.Write(frame, 480);
                    next++;
                }
                b.Read(chunk, 480);
                output.AddRange(chunk);
                if (t == 6000) early = b.Underruns;
                if (t > 6000) worstDelay = Math.Max(worstDelay, b.DelayMs);
            }
            int late = b.Underruns - early;
            Check(late <= allowed, name + ": dropouts after first minute = " + late + " (first minute " + early + ")");
            Check(worstDelay < 140, name + ": worst delay " + worstDelay.ToString("0") + " ms");
            if (late == 0) Check(Roughness(output, output.Count - 48000 * 100) < 0.002, name + ": smooth, roughness " + Roughness(output, output.Count - 48000 * 100).ToString("0.00000"));
        }

        static int Main(string[] a)
        {
            Simulate("steady", 1.0, 2, 0);
            Simulate("phone clock +300ppm", 1.0003, 5, 0);
            Simulate("phone clock -300ppm", 0.9997, 5, 0);
            Simulate("jittery Wi-Fi 40 ms", 1.0001, 40, 5);

            if (a.Length > 0)
            {
                var got = new List<float>();
                string last = "";
                bool on = false, finished = false;
                Action<float[], int> audio = (s, n) => { lock (got) for (int i = 0; i < n; i++) got.Add(s[i]); };
                Action<bool, string, bool> state = (c, m, f) => { on = c; last = m; finished = f; Console.WriteLine("  [" + c + "] " + m); };

                var phones = Discovery.Find(Link.DiscoveryPort, 2500);
                Check(phones.Count > 0, "automatic search found " + string.Join(", ", phones));

                var link = new Link("", Link.CleanCode("abcde-23456"), audio, state);
                link.Start();
                Thread.Sleep(6000);
                Check(on, "connected with the right code");
                lock (got)
                {
                    Check(got.Count > 48000 * 2, "received " + got.Count + " samples");
                    if (got.Count > 0) Check(Roughness(got, 0) < 0.0005, "decrypted audio is an unbroken tone, roughness " + Roughness(got, 0).ToString("0.00000"));
                }

                // A second laptop takes over; the first is dropped and must not crash.
                var second = new Link("127.0.0.1", "ABCDE23456", (s, n) => { }, (c, m, f) => { });
                second.Start();
                Thread.Sleep(700);
                second.Stop();
                Thread.Sleep(5000);
                Check(on, "reconnects by itself after being cut off");
                link.Stop();

                on = finished = false;
                var wrong = new Link("127.0.0.1", "ABCDE23457", audio, state);
                wrong.Start();
                Thread.Sleep(4000);
                Check(finished && !on && last.Contains("wrong"), "wrong code is refused");
                wrong.Stop();
            }

            foreach (var d in AudioDevices.List(AudioDevices.Render)) Console.WriteLine("  output: " + d.Name);
            string id = AudioDevices.Defaults()[0];
            if (id != null)
            {
                var b = new JitterBuffer();
                var silence = new float[480];
                using (var p = new Player(b, id) { Gain = 0 })
                {
                    var clock = Stopwatch.StartNew();
                    long sent = 0;
                    while (clock.ElapsedMilliseconds < 5000) { while (sent < clock.ElapsedMilliseconds / 10) { b.Write(silence, 480); sent++; } Thread.Sleep(1); }
                    Check(p.Playing && p.Error == null, "Windows playback runs. " + p.Error);
                    Check(b.DelayMs > 0 && b.DelayMs < 120, "playback consumes audio, buffer " + b.DelayMs.ToString("0") + " ms, dropouts " + b.Underruns);
                }
                using (var p = new Player(b, "bad-id")) { Thread.Sleep(500); Check(p.Error != null, "missing device is reported, not a crash"); }
            }
            Console.WriteLine(failures == 0 ? "ALL PASSED" : failures + " FAILED");
            return failures;
        }
    }
}
