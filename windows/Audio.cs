using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace PhoneMic
{
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int states, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PropertyKey { public Guid Id; public int Pid; }

    [StructLayout(LayoutKind.Sequential)]
    struct PropVariant { public ushort Type; public ushort R1, R2, R3; public IntPtr Value; public IntPtr Value2; }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int mode, uint flags, long duration, long period, ref WaveFormat format, IntPtr session);
        [PreserveSig] int GetBufferSize(out int frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out int frames);
        [PreserveSig] int IsFormatSupported(int mode, ref WaveFormat format, IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long normal, out long minimum);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioRenderClient
    {
        [PreserveSig] int GetBuffer(int frames, out IntPtr data);
        [PreserveSig] int ReleaseBuffer(int frames, int flags);
    }

    // Undocumented but unchanged since Windows 7; used only to undo a changed default speaker.
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        void Unused1(); void Unused2(); void Unused3(); void Unused4(); void Unused5();
        void Unused6(); void Unused7(); void Unused8(); void Unused9(); void Unused10();
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct WaveFormat
    {
        public ushort Tag, Channels;
        public uint Rate, BytesPerSecond;
        public ushort BlockAlign, Bits, Extra;
    }

    sealed class AudioDevice
    {
        public string Id, Name;
        public bool IsCable { get { return Name.IndexOf("CABLE In", StringComparison.OrdinalIgnoreCase) >= 0; } }
        public override string ToString() { return Name; }
    }

    /// <summary>Sizes are written for 96 DPI and scaled here; WinForms' own scaling resized labels twice.</summary>
    static class Dpi
    {
        static readonly float factor = Factor();
        static float Factor() { using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96; }
        public static int Px(int v) { return (int)Math.Round(v * factor); }
        public static System.Drawing.Rectangle Box(int x, int y, int w, int h) { return new System.Drawing.Rectangle(Px(x), Px(y), Px(w), Px(h)); }
    }

    static class AudioDevices
    {
        public const int Render = 0, Capture = 1;

        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant v);

        internal static IMMDeviceEnumerator Enumerator()
        {
            return (IMMDeviceEnumerator)Activator.CreateInstance(
                Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
        }

        public static List<AudioDevice> List(int flow)
        {
            var list = new List<AudioDevice>();
            IMMDeviceCollection all;
            if (Enumerator().EnumAudioEndpoints(flow, 1, out all) != 0) return list;
            int count;
            all.GetCount(out count);
            for (int i = 0; i < count; i++)
            {
                IMMDevice d;
                string id;
                if (all.Item(i, out d) != 0 || d.GetId(out id) != 0) continue;
                list.Add(new AudioDevice { Id = id, Name = Name(d) });
            }
            return list;
        }

        static string Name(IMMDevice d)
        {
            IPropertyStore store;
            if (d.OpenPropertyStore(0, out store) != 0) return "Unknown device";
            var key = new PropertyKey { Id = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Pid = 14 };
            PropVariant v;
            if (store.GetValue(ref key, out v) != 0) return "Unknown device";
            string name = v.Type == 31 ? Marshal.PtrToStringUni(v.Value) : null;
            PropVariantClear(ref v);
            return name ?? "Unknown device";
        }

        public static AudioDevice FindCable()
        {
            return List(Render).Find(d => d.IsCable);
        }

        /// <summary>Default device ids: speaker and microphone, each for three Windows roles.</summary>
        public static string[] Defaults()
        {
            var ids = new string[6];
            var e = Enumerator();
            for (int i = 0; i < 6; i++)
            {
                IMMDevice d;
                if (e.GetDefaultAudioEndpoint(i / 3, i % 3, out d) == 0) d.GetId(out ids[i]);
            }
            return ids;
        }

        public static void RestoreDefaults(string[] before)
        {
            var now = Defaults();
            IPolicyConfig policy = null;
            for (int i = 0; i < 6; i++)
            {
                if (before[i] == null || before[i] == now[i]) continue;
                if (policy == null) policy = (IPolicyConfig)Activator.CreateInstance(
                    Type.GetTypeFromCLSID(new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")));
                policy.SetDefaultEndpoint(before[i], i % 3);
            }
        }
    }

    /// <summary>
    /// Absorbs uneven network timing. The phone and laptop clocks differ slightly, so playback speed is
    /// nudged by at most 0.5% to hold a steady delay instead of slowly running dry or falling behind.
    /// </summary>
    sealed class JitterBuffer
    {
        public const int Rate = 48000;
        const int Mask = 65535, MinTarget = Rate / 25, MaxTarget = Rate / 5, Step = Rate / 50, Fade = 240;
        readonly float[] ring = new float[Mask + 1];
        readonly object gate = new object();
        long written;
        double read, average, target = MinTarget;
        bool playing;
        float last;
        int fade, calm;

        public int Underruns { get; private set; }
        public double DelayMs { get { lock (gate) return playing ? average * 1000 / Rate : 0; } }

        public void Reset()
        {
            lock (gate) { written = 0; read = 0; playing = false; target = MinTarget; calm = 0; }
        }

        public void Write(float[] samples, int count)
        {
            lock (gate) for (int i = 0; i < count; i++) ring[written++ & Mask] = samples[i];
        }

        public void Read(float[] output, int count)
        {
            lock (gate)
            {
                double available = written - read;
                if (!playing && available >= target + count) Jump(count);
                else if (playing && available > target + count + Rate * 0.15) Jump(count);
                if (playing)
                {
                    average += (written - read - average) * Math.Min(1, count / (Rate * 0.5));
                    calm += count;
                    if (calm > Rate * 30)
                    {
                        calm = 0;
                        target = Math.Max(MinTarget, target - Step / 2);
                    }
                }
                double speed = 1 + Math.Max(-0.005, Math.Min(0.005, (average - target - count) / 480 * 0.001));
                for (int i = 0; i < count; i++)
                {
                    long n = (long)read;
                    if (playing && n + 2 >= written)
                    {
                        playing = false;
                        Underruns++;
                        calm = 0;
                        target = Math.Min(MaxTarget, target + Step);
                    }
                    if (!playing)
                    {
                        last *= 0.98f; // fade out instead of clicking
                        output[i] = last;
                        continue;
                    }
                    float a = n > 0 ? ring[(n - 1) & Mask] : 0, b = ring[n & Mask], c = ring[(n + 1) & Mask], d = ring[(n + 2) & Mask];
                    float t = (float)(read - n);
                    float v = b + 0.5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));
                    if (fade < Fade) v *= (float)fade++ / Fade;
                    output[i] = last = v;
                    read += speed;
                }
            }
        }

        void Jump(int count)
        {
            read = written - target - count;
            average = target + count;
            playing = true;
            fade = 0;
        }
    }

    /// <summary>Plays the jitter buffer into a Windows output device and reopens it if it disappears.</summary>
    sealed class Player : IDisposable
    {
        [DllImport("avrt.dll", CharSet = CharSet.Unicode)] static extern IntPtr AvSetMmThreadCharacteristics(string task, ref int index);
        [DllImport("avrt.dll")] static extern bool AvRevertMmThreadCharacteristics(IntPtr handle);

        readonly JitterBuffer source;
        readonly string deviceId;
        readonly Thread thread;
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        public volatile float Gain = 1;
        public volatile string Error;
        public volatile bool Playing;

        public Player(JitterBuffer source, string deviceId)
        {
            this.source = source;
            this.deviceId = deviceId;
            thread = new Thread(Loop) { IsBackground = true, Name = "player" };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        public void Dispose()
        {
            stop.Set();
            if (thread.Join(3000)) stop.Dispose();
        }

        void Loop()
        {
            while (!stop.WaitOne(0))
            {
                try { Play(); }
                catch (Exception e) { Error = "Sound output problem: " + e.Message; }
                Playing = false;
                if (stop.WaitOne(1000)) return;
            }
        }

        static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }

        void Play()
        {
            IMMDevice device;
            Check(AudioDevices.Enumerator().GetDevice(deviceId, out device));
            Guid clientId = typeof(IAudioClient).GUID, renderId = typeof(IAudioRenderClient).GUID;
            object o;
            Check(device.Activate(ref clientId, 23, IntPtr.Zero, out o));
            var client = (IAudioClient)o;
            var format = new WaveFormat { Tag = 3, Channels = 2, Rate = JitterBuffer.Rate, Bits = 32, BlockAlign = 8, BytesPerSecond = JitterBuffer.Rate * 8 };
            // Shared mode, event driven, Windows converts to whatever format the device uses.
            Check(client.Initialize(0, 0x00040000 | 0x80000000 | 0x08000000, 200000, 0, ref format, IntPtr.Zero));
            int size;
            Check(client.GetBufferSize(out size));
            int task = 0;
            IntPtr priority = IntPtr.Zero;
            using (var ready = new AutoResetEvent(false))
            {
                try
                {
                    Check(client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle()));
                    Check(client.GetService(ref renderId, out o));
                    var render = (IAudioRenderClient)o;
                    priority = AvSetMmThreadCharacteristics("Pro Audio", ref task);
                    var mono = new float[size];
                    var stereo = new float[size * 2];
                    Check(client.Start());
                    Error = null;
                    Playing = true;
                    var waits = new WaitHandle[] { stop, ready };
                    while (true)
                    {
                        int w = WaitHandle.WaitAny(waits, 2000);
                        if (w == 0) return;
                        if (w == WaitHandle.WaitTimeout) throw new Exception("the device stopped responding");
                        int padding;
                        Check(client.GetCurrentPadding(out padding));
                        int count = size - padding;
                        if (count <= 0) continue;
                        IntPtr data;
                        Check(render.GetBuffer(count, out data));
                        source.Read(mono, count);
                        float gain = Gain;
                        for (int i = 0; i < count; i++)
                            stereo[2 * i] = stereo[2 * i + 1] = Math.Max(-1, Math.Min(1, mono[i] * gain));
                        Marshal.Copy(stereo, 0, data, count * 2);
                        Check(render.ReleaseBuffer(count, 0));
                    }
                }
                finally
                {
                    client.Stop();
                    if (priority != IntPtr.Zero) AvRevertMmThreadCharacteristics(priority);
                    Marshal.FinalReleaseComObject(client);
                }
            }
        }
    }
}
