using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Phone Mic")]
[assembly: AssemblyProduct("Phone Mic")]
[assembly: AssemblyVersion("1.1.0.0")]

namespace PhoneMic
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first;
            using (var single = new Mutex(true, "Local\\PhoneMicApp", out first))
            {
                if (!first)
                {
                    MessageBox.Show("Phone Mic is already open.", "Phone Mic");
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
        }
    }

    sealed class Settings
    {
        public string Code = "", Address = "", Device = "";
        public int Volume = 100;
        public bool FirstRun = !File.Exists(FilePath);

        static string FilePath
        {
            get
            {
                return Environment.GetEnvironmentVariable("PHONEMIC_SETTINGS") ?? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PhoneMic", "settings.txt");
            }
        }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                string[] l = File.ReadAllLines(FilePath);
                s.Address = l[1];
                s.Device = l[2];
                s.Volume = Math.Max(0, Math.Min(300, int.Parse(l[3], CultureInfo.InvariantCulture)));
                s.Code = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(l[0]), null, DataProtectionScope.CurrentUser));
            }
            catch (Exception) { } // first run or a damaged file: use defaults
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllLines(FilePath, new[] {
                    Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(Code), null, DataProtectionScope.CurrentUser)),
                    Address, Device, Volume.ToString(CultureInfo.InvariantCulture) });
            }
            catch (Exception) { } // not worth interrupting the user
        }
    }

    sealed class Meter : Control
    {
        float shown;
        public volatile float Peak;
        public Meter() { DoubleBuffered = true; }

        public void Tick()
        {
            float p = Peak;
            Peak = 0;
            double db = p < 0.001 ? 0 : Math.Min(1, 1 + 20 * Math.Log10(p) / 60);
            shown = Math.Max((float)db, shown - 0.04f);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(MainForm.Pale);
            using (var b = new SolidBrush(shown > 0.97f ? MainForm.Red : MainForm.Accent))
                e.Graphics.FillRectangle(b, 0, 0, Width * shown, Height);
        }
    }

    sealed class MainForm : Form
    {
        public static readonly Color Accent = Color.FromArgb(15, 118, 110), Pale = Color.FromArgb(221, 232, 231),
            Red = Color.FromArgb(180, 35, 24), Ink = Color.FromArgb(19, 42, 42), Soft = Color.FromArgb(82, 104, 102);

        readonly Settings settings = Settings.Load();
        readonly JitterBuffer buffer = new JitterBuffer();
        readonly Label status, hint, volumeText;
        readonly TextBox code, address;
        readonly ComboBox output;
        readonly TrackBar volume;
        readonly Meter meter;
        readonly Button connect;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 50 };
        Link link;
        Player player;
        bool connected, filling;
        string message = "Not connected";
        int ticks;

        public MainForm()
        {
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            Text = "Phone Mic";
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;
            ForeColor = Ink;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Dpi.Px(440), Dpi.Px(604));
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            status = Add(new Label { Font = new Font("Segoe UI Semibold", 13), ForeColor = Soft }, 24, 20, 392, 54);
            meter = Add(new Meter(), 24, 80, 392, 10);
            hint = Add(new Label { ForeColor = Soft }, 24, 100, 392, 62);

            Add(new Label { Text = "&Pairing code (shown on the phone)" }, 24, 172, 392, 22);
            code = Add(new TextBox { Font = new Font("Consolas", 15), CharacterCasing = CharacterCasing.Upper, MaxLength = 20, Text = Pretty(settings.Code) }, 24, 196, 392, 32);
            Add(new Label { Text = "Phone &address (leave empty to find it automatically)" }, 24, 242, 392, 22);
            address = Add(new TextBox { Text = settings.Address, MaxLength = 15 }, 24, 266, 392, 28);
            Add(new Label { Text = "&Send sound to" }, 24, 308, 392, 22);
            output = Add(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, 24, 332, 392, 28);
            volumeText = Add(new Label(), 24, 376, 392, 22);
            volume = Add(new TrackBar { Maximum = 300, TickFrequency = 100, LargeChange = 25, SmallChange = 5, Value = settings.Volume, AccessibleName = "Volume" }, 16, 398, 408, 45);

            connect = Add(new Button { FlatStyle = FlatStyle.Flat, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 11) }, 24, 452, 392, 46);
            connect.FlatAppearance.BorderSize = 0;
            var phoneApp = Add(new LinkLabel { Text = "Get the phone app", LinkColor = Accent }, 24, 562, 180, 24);
            var about = Add(new LinkLabel { Text = "About VB-CABLE", LinkColor = Accent, TextAlign = ContentAlignment.TopRight }, 236, 562, 180, 24);
            var guide = Add(new Button { Text = "&How to use", FlatStyle = FlatStyle.Flat, BackColor = Pale }, 24, 506, 392, 40);
            guide.FlatAppearance.BorderSize = 0;
            guide.Click += delegate { ShowGuide(); };
            Shown += delegate
            {
                if (!settings.FirstRun) return;
                settings.FirstRun = false;
                settings.Save();
                ShowGuide();
            };
            AcceptButton = connect;
            ResumeLayout(false);

            FillOutputs();
            ShowVolume();
            output.DropDown += delegate { FillOutputs(); };
            output.SelectedIndexChanged += delegate
            {
                if (filling) return;
                var d = (AudioDevice)output.SelectedItem;
                settings.Device = d.IsCable ? "" : d.Id;
                settings.Save();
                if (link != null) StartPlayer();
            };
            volume.ValueChanged += delegate
            {
                settings.Volume = volume.Value;
                if (player != null) player.Gain = volume.Value / 100f;
                ShowVolume();
            };
            connect.Click += delegate { if (link == null) Connect(); else Disconnect("Not connected"); };
            phoneApp.LinkClicked += delegate { ShowPhoneApp(); };
            about.LinkClicked += delegate
            {
                if (MessageBox.Show(this, "The virtual microphone is VB-CABLE by VB-Audio (www.vb-cable.com).\n\n"
                    + "VB-CABLE is a donationware, all participations are welcome.\n\nOpen the VB-CABLE website?",
                    "About VB-CABLE", MessageBoxButtons.YesNo) == DialogResult.Yes) Process.Start("https://www.vb-cable.com");
            };
            timer.Tick += delegate { Tick(); };
            timer.Start();
            Tick();
        }

        T Add<T>(T c, int x, int y, int w, int h) where T : Control
        {
            c.Bounds = Dpi.Box(x, y, w, h);
            Controls.Add(c);
            return c;
        }

        static string Pretty(string c) { return c.Length == 10 ? c.Substring(0, 5) + "-" + c.Substring(5) : c; }

        void ShowVolume() { volumeText.Text = "&Volume: " + volume.Value + "%"; }

        void FillOutputs()
        {
            filling = true;
            var items = new List<AudioDevice> { new AudioDevice { Id = "none", Name = "Nothing (only show the level)" } };
            try { items.AddRange(AudioDevices.List(AudioDevices.Render)); }
            catch (Exception) { } // Windows audio service is off
            output.Items.Clear();
            output.Items.AddRange(items.ToArray());
            int pick = items.FindIndex(d => settings.Device == "" ? d.IsCable : d.Id == settings.Device);
            if (pick < 0) pick = items.FindIndex(d => d.IsCable);
            output.SelectedIndex = Math.Max(0, pick);
            filling = false;
        }

        void Connect()
        {
            string c = Link.CleanCode(code.Text), a = address.Text.Trim();
            IPAddress ip;
            if (c.Length != 10)
            {
                Fail("Type the 10-character pairing code from the phone.", code);
                return;
            }
            if (a.Length > 0 && (a.Split('.').Length != 4 || !IPAddress.TryParse(a, out ip) || ip.AddressFamily != AddressFamily.InterNetwork))
            {
                Fail("The phone address should look like 192.168.1.20.", address);
                return;
            }
            settings.Code = c;
            settings.Address = a;
            settings.Save();
            code.Text = Pretty(c);
            code.Enabled = address.Enabled = false;
            message = "Connecting...";
            buffer.Reset();
            StartPlayer();
            Link mine = null;
            mine = new Link(a, c, (samples, count) =>
            {
                buffer.Write(samples, count);
                float max = 0;
                for (int i = 0; i < count; i++) max = Math.Max(max, Math.Abs(samples[i]));
                meter.Peak = Math.Max(meter.Peak, max * settings.Volume / 100f);
            }, (on, text, finished) =>
            {
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        if (link != mine) return;
                        if (finished) Disconnect(text);
                        else { connected = on; message = text; }
                        Tick();
                    });
                }
                catch (InvalidOperationException) { } // window is closing
            });
            link = mine;
            mine.Start();
            Tick();
        }

        void Fail(string text, Control field)
        {
            message = text;
            Tick();
            field.Focus();
        }

        void Disconnect(string text)
        {
            if (link != null) link.Stop();
            link = null;
            connected = false;
            StopPlayer();
            code.Enabled = address.Enabled = true;
            message = text;
            Tick();
        }

        void StartPlayer()
        {
            StopPlayer();
            var d = (AudioDevice)output.SelectedItem;
            if (d.Id != "none") player = new Player(buffer, d.Id) { Gain = volume.Value / 100f };
        }

        void StopPlayer()
        {
            if (player != null) player.Dispose();
            player = null;
        }

        void Tick()
        {
            meter.Tick();
            if (ticks++ % 40 == 0 && link == null && !output.DroppedDown) FillOutputs();
            Set(status, message);
            status.ForeColor = connected ? Accent : Soft;
            Set(connect, link == null ? "Connect" : "Disconnect");
            connect.BackColor = link == null ? Accent : Color.FromArgb(51, 73, 72);
            var d = (AudioDevice)output.SelectedItem;
            string text;
            bool bad = false;
            if (player != null && player.Error != null) { text = player.Error; bad = true; }
            else if (d.IsCable) text = "In your call, game or recording app, choose \"CABLE Output\" as the microphone.";
            else if (HasCable()) text = "Other apps only hear the phone when sound goes to \"CABLE Input\".";
            else { text = "The virtual microphone is missing, so other apps cannot hear the phone. Run Phone Mic Setup, then restart the PC."; bad = true; }
            Set(hint, text);
            hint.ForeColor = bad ? Red : Soft;
        }

        bool HasCable()
        {
            foreach (AudioDevice d in output.Items) if (d.IsCable) return true;
            return false;
        }

        static void Set(Control c, string text) { if (c.Text != text) c.Text = text; }

        void ShowGuide() { using (var g = new GuideForm()) g.ShowDialog(this); }

        void ShowPhoneApp()
        {
            string apk = Path.Combine(Application.StartupPath, "PhoneMic.apk");
            if (!File.Exists(apk))
            {
                MessageBox.Show(this, "PhoneMic.apk is not next to this program.", "Phone Mic");
                return;
            }
            Process.Start("explorer.exe", "/select,\"" + apk + "\"");
            MessageBox.Show(this, "Send PhoneMic.apk to your Android phone (USB cable, email or a cloud drive), then open it there to install.", "Phone Mic");
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            timer.Stop();
            settings.Save();
            if (link != null) link.Stop();
            link = null;
            StopPlayer();
            base.OnFormClosing(e);
        }
    }
}
