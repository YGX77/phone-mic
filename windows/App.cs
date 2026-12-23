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
[assembly: AssemblyVersion("1.3.0.0")]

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
        public int Volume = 80;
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
                if (l.Length > 4 && l[4] == "2") s.Volume = Math.Max(0, Math.Min(100, int.Parse(l[3], CultureInfo.InvariantCulture))); // older files used another scale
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
                    Address, Device, Volume.ToString(CultureInfo.InvariantCulture), "2" });
            }
            catch (Exception) { } // not worth interrupting the user
        }
    }

    /// <summary>A real button (mouse, keyboard, screen reader) whose looks are painted by the form behind it.</summary>
    sealed class HitButton : Button
    {
        public Action<Graphics, Control> Backdrop;
        public HitButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
            Cursor = Cursors.Hand;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Backdrop != null) Backdrop(e.Graphics, this);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle);
        }
    }

    /// <summary>Volume from 0 to 100, painted by the form.</summary>
    sealed class Slider : Control
    {
        int value;
        public Action<Graphics, Control> Backdrop;
        public event EventHandler Changed;
        public int Value
        {
            get { return value; }
            set
            {
                value = Math.Max(0, Math.Min(100, value));
                if (value == this.value) return;
                this.value = value;
                if (Changed != null) Changed(this, EventArgs.Empty);
                AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
            }
        }

        public Slider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.Slider;
        }

        /// <summary>Space at each end so the round handle is not cut off.</summary>
        public float Pad { get { return Height / 2f; } }

        void Take(MouseEventArgs e) { Value = (int)Math.Round((e.X - Pad) * 100 / (Width - 2 * Pad)); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left) Take(e); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Take(e); base.OnMouseMove(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { Value += Math.Sign(e.Delta) * 5; base.OnMouseWheel(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Value += 2;
            else if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Value -= 2;
            else if (e.KeyCode == Keys.PageUp) Value += 10;
            else if (e.KeyCode == Keys.PageDown) Value -= 10;
            else if (e.KeyCode == Keys.Home) Value = 0;
            else if (e.KeyCode == Keys.End) Value = 100;
            base.OnKeyDown(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Backdrop != null) Backdrop(e.Graphics, this);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle);
        }
        protected override AccessibleObject CreateAccessibilityInstance() { return new Info(this); }

        sealed class Info : ControlAccessibleObject
        {
            readonly Slider slider;
            public Info(Slider s) : base(s) { slider = s; }
            public override string Value { get { return slider.Value + "%"; } set { int v; if (int.TryParse(value.TrimEnd('%'), out v)) slider.Value = v; } }
        }
    }

    sealed class MainForm : Form
    {
        const float DesignWidth = 633, DesignHeight = 832;
        enum Phase { Idle, Connecting, Connected }

        readonly Settings settings = Settings.Load();
        readonly JitterBuffer buffer = new JitterBuffer();
        readonly TextBox code;
        readonly HitButton connect, gear;
        readonly Slider volume;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 50 };
        List<AudioDevice> outputs = new List<AudioDevice>();
        AudioDevice output;
        Bitmap back;
        float scale = 1, left, top;
        Link link;
        Player player;
        Phase phase = Phase.Idle;
        string message = "", phone = "";
        bool failed, hover, drawnHover;
        volatile float peak;
        float level, drawnLevel = -1;
        int ticks;

        public MainForm()
        {
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            Text = "Phone Mic";
            BackColor = Skin.Page;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Dpi.Px(456), Dpi.Px(600));
            MinimumSize = new Size(Dpi.Px(360), Dpi.Px(500));
            Icon = Skin.AppIcon();
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);

            code = new TextBox { BorderStyle = BorderStyle.None, BackColor = Color.White, ForeColor = Skin.Navy, CharacterCasing = CharacterCasing.Upper, MaxLength = 20, Text = Pretty(settings.Code), AccessibleName = "Pairing code shown on the phone" };
            connect = new HitButton { Backdrop = PaintBehind, Text = "Connect" };
            volume = new Slider { Backdrop = PaintBehind, Value = settings.Volume, AccessibleName = "Input volume" };
            gear = new HitButton { Backdrop = PaintBehind, Text = "Settings" };
            Controls.AddRange(new Control[] { code, connect, volume, gear });
            AcceptButton = connect;
            ResumeLayout(false);

            connect.Click += delegate { if (link == null) Connect(); else Disconnect("", false); };
            connect.MouseEnter += delegate { hover = true; };
            connect.MouseLeave += delegate { hover = false; };
            gear.Click += delegate { ShowMenu(); };
            volume.Changed += delegate
            {
                settings.Volume = volume.Value;
                if (player != null) player.Gain = Gain(volume.Value);
                Redraw();
            };
            Resize += delegate { Arrange(); };
            Shown += delegate
            {
                if (!settings.FirstRun) return;
                settings.FirstRun = false;
                settings.Save();
                ShowGuide();
            };
            FillOutputs();
            Arrange();
            timer.Tick += delegate { Tick(); };
            timer.Start();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Skin.TitleBar(this);
        }

        static string Pretty(string c) { return c.Length == 10 ? c.Substring(0, 5) + "-" + c.Substring(5) : c; }

        /// <summary>80% leaves the sound as it is; above that it gets louder, up to three times.</summary>
        static float Gain(int v) { return v <= 80 ? v * v / 6400f : 1 + (v - 80) / 10f; }

        // ---- layout and painting ----

        Rectangle Place(float x, float y, float w, float h)
        {
            return Rectangle.Round(new RectangleF(left + x * scale, top + y * scale, w * scale, h * scale));
        }

        void Arrange()
        {
            if (ClientSize.Width < 10 || ClientSize.Height < 10) return; // minimised
            scale = Math.Min(ClientSize.Width / DesignWidth, ClientSize.Height / DesignHeight);
            left = (ClientSize.Width - DesignWidth * scale) / 2;
            top = (ClientSize.Height - DesignHeight * scale) / 2;
            var old = code.Font;
            code.Font = new Font("Consolas", 30 * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            if (old != null && old != Font) old.Dispose();
            code.Bounds = Place(80, 433, 290, 40);
            connect.Bounds = phase == Phase.Connected ? Place(436, 378, 152, 105) : Place(408, phase == Phase.Idle ? 420 : 400, 168, 60);
            code.Visible = phase == Phase.Idle;
            volume.Bounds = Place(135, 592, 376, 40);
            gear.Bounds = Place(566, 14, 52, 52);
            Redraw();
        }

        void Redraw()
        {
            if (ClientSize.Width < 10 || ClientSize.Height < 10) return;
            if (back == null || back.Size != ClientSize)
            {
                if (back != null) back.Dispose();
                back = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            }
            using (var g = Graphics.FromImage(back))
            {
                Skin.Smooth(g);
                float k = Math.Max(ClientSize.Width / DesignWidth, 0.1f);
                g.ScaleTransform(k, k);
                Skin.Background(g, DesignWidth, ClientSize.Height / k);
                g.ResetTransform();
                g.TranslateTransform(left, top);
                g.ScaleTransform(scale, scale);
                Draw(g);
            }
            drawnLevel = level;
            drawnHover = hover;
            Invalidate(true);
        }

        protected override void OnPaint(PaintEventArgs e) { if (back != null) e.Graphics.DrawImageUnscaled(back, 0, 0); }

        void PaintBehind(Graphics g, Control c) { if (back != null) g.DrawImageUnscaled(back, -c.Left, -c.Top); }

        void Draw(Graphics g)
        {
            Skin.Gear(g, 592, 40);
            Skin.Logo(g, 318, 86, 1);
            Skin.Text(g, "Phone Mic", 316, 240, 60, 2, 1, Skin.Navy);
            string line1 = "Turn your phone into a", line2 = "wireless microphone for PC";
            if (phase == Phase.Connected) { line1 = "Your Android phone is now"; line2 = "a wireless microphone!"; }
            else if (message.Length > 0) Split(g, message, 27, 540, out line1, out line2);
            var tone = failed && phase != Phase.Connected ? Skin.Red : Skin.Soft;
            Skin.Text(g, line1, 317, 290, 27, 0, 1, tone);
            Skin.Text(g, line2, 317, 326, 27, 0, 1, tone);

            Skin.CardBox(g, 364, 133, Skin.Card);
            if (phase == Phase.Idle)
            {
                Skin.Text(g, "Pairing code shown on the phone", 66, 402, 23, 0, 0, Skin.Soft);
                Skin.Box(g, 64, 420, 328, 60, 14, Skin.Bright);
                Skin.Box(g, 66, 422, 324, 56, 12, Color.White);
                Skin.Box(g, 408, 420, 168, 60, 14, hover ? Skin.Blue : Skin.Button);
                Skin.Text(g, "Connect", 492, 459, 26, 1, 1, Color.White);
            }
            else if (phase == Phase.Connecting)
            {
                Skin.Arc(g, 116, 430, 28, 0, 360, 7, Skin.Pale);
                Skin.Arc(g, 116, 430, 28, ticks * 18 % 360, 90, 7, Skin.Bright);
                Skin.Text(g, "Connecting", 174, 440, 28, 1, 0, Skin.Navy);
                Skin.Box(g, 408, 400, 168, 60, 14, hover ? Skin.Card2 : Skin.Pale);
                Skin.Text(g, "Cancel", 492, 439, 26, 1, 1, Skin.Blue);
            }
            else
            {
                Skin.Check(g, 116, 428);
                Skin.Text(g, "Connected", 174, 423, 28, 1, 0, Skin.Navy);
                string to = "to:  " + phone;
                while (to.Length > 6 && Skin.Width(g, to, 26, 0) > 262) to = to.Substring(0, to.Length - 4) + "...";
                Skin.Text(g, to, 174, 464, 26, 0, 0, Skin.Soft);
                if (hover || connect.Focused)
                {
                    Skin.Box(g, 440, 400, 144, 60, 14, Skin.Pale);
                    Skin.Text(g, "Disconnect", 512, 438, 23, 1, 1, Skin.Blue);
                }
                else Skin.Wifi(g, 532, 451, 1.25f);
            }

            Skin.CardBox(g, 530, 121, Skin.Card);
            Skin.Speaker(g, 98, 580);
            Skin.Text(g, "Input Volume", 151, 579, 25, 0, 0, Skin.Soft);
            float x = 155 + 336 * volume.Value / 100f;
            Skin.Box(g, 150, 606.5f, 346, 11, 5.5f, Skin.Card2);
            if (x > 156) Skin.Box(g, 150, 606.5f, x - 150, 11, 5.5f, Skin.Bright);
            Skin.Circle(g, x, 612, 16 + level * 4, Color.FromArgb(level > 0 ? 70 : 0, Skin.Bright));
            Skin.Circle(g, x, 612, 16, Skin.Bright);
            Skin.Text(g, volume.Value + "%", 516, 621, 26, 0, 0, Skin.Blue);

            Skin.CardBox(g, 685, 116, Skin.Card2);
            Skin.Gamepad(g, 102, 745);
            string problem = Problem();
            string a = "Works with Discord, Zoom,", b = "Games and more!";
            if (problem != null) Split(g, problem, 23, 400, out a, out b);
            Skin.Text(g, a, 174, 737, problem == null ? 25 : 23, 0, 0, problem == null ? Skin.Blue : Skin.Red);
            Skin.Text(g, b, 174, 770, problem == null ? 25 : 23, 0, 0, problem == null ? Skin.Blue : Skin.Red);
        }

        static void Split(Graphics g, string s, float size, float max, out string a, out string b)
        {
            a = s;
            b = "";
            while (Skin.Width(g, a, size, 0) > max && a.LastIndexOf(' ') > 0) a = a.Substring(0, a.LastIndexOf(' '));
            if (a.Length < s.Length) b = s.Substring(a.Length + 1);
        }

        string Problem()
        {
            if (player != null && player.Error != null) return player.Error;
            if (output.IsCable) return null;
            if (outputs.Exists(d => d.IsCable)) return "Other apps cannot hear you: choose CABLE Input in the settings.";
            return "Virtual microphone missing. Run Phone Mic Setup, then restart.";
        }

        // ---- settings menu ----

        void ShowMenu()
        {
            FillOutputs();
            var menu = new ContextMenuStrip { Font = new Font("Segoe UI", 10), ShowImageMargin = false };
            if (link != null) menu.Items.Add("Disconnect", null, delegate { Disconnect("", false); });
            var send = new ToolStripMenuItem("Send sound to");
            foreach (var d in outputs)
            {
                var device = d;
                send.DropDownItems.Add(new ToolStripMenuItem(d.Name, null, delegate { Choose(device); }) { Checked = d.Id == output.Id });
            }
            menu.Items.Add(send);
            menu.Items.Add("Phone address...", null, delegate { AskAddress(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("How to use", null, delegate { ShowGuide(); });
            menu.Items.Add("Get the phone app", null, delegate { ShowPhoneApp(); });
            menu.Items.Add("About VB-CABLE", null, delegate
            {
                if (MessageBox.Show(this, "The virtual microphone is VB-CABLE by VB-Audio (www.vb-cable.com).\n\n"
                    + "VB-CABLE is a donationware, all participations are welcome.\n\nOpen the VB-CABLE website?",
                    "About VB-CABLE", MessageBoxButtons.YesNo) == DialogResult.Yes) Process.Start("https://www.vb-cable.com");
            });
            menu.Closed += delegate { BeginInvoke((Action)menu.Dispose); };
            menu.Show(gear, new Point(gear.Width, gear.Height), ToolStripDropDownDirection.BelowLeft);
        }

        void Choose(AudioDevice d)
        {
            output = d;
            settings.Device = d.IsCable ? "" : d.Id;
            settings.Save();
            if (link != null) StartPlayer();
            Redraw();
        }

        void FillOutputs()
        {
            var items = new List<AudioDevice> { new AudioDevice { Id = "none", Name = "Nothing" } };
            try { items.AddRange(AudioDevices.List(AudioDevices.Render)); }
            catch (Exception) { } // Windows audio service is off
            outputs = items;
            output = (settings.Device == "" ? null : items.Find(d => d.Id == settings.Device)) ?? items.Find(d => d.IsCable) ?? items[0];
        }

        void AskAddress()
        {
            using (var f = new Form { Text = "Phone address", ClientSize = new Size(Dpi.Px(360), Dpi.Px(170)), Font = new Font("Segoe UI", 10), BackColor = Skin.Page, ForeColor = Skin.Navy, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.None })
            {
                var text = new Label { Text = "Leave empty to find the phone automatically. The address is in the phone app's settings.", Bounds = Dpi.Box(16, 14, 328, 46) };
                var box = new TextBox { Text = settings.Address, MaxLength = 15, Bounds = Dpi.Box(16, 66, 328, 28) };
                var ok = new Button { Text = "OK", FlatStyle = FlatStyle.Flat, BackColor = Skin.Button, ForeColor = Color.White, Bounds = Dpi.Box(224, 116, 120, 38) };
                ok.Click += delegate
                {
                    IPAddress ip;
                    string a = box.Text.Trim();
                    if (a.Length > 0 && (a.Split('.').Length != 4 || !IPAddress.TryParse(a, out ip) || ip.AddressFamily != AddressFamily.InterNetwork))
                    {
                        text.Text = "The address should look like 192.168.1.20.";
                        text.ForeColor = Skin.Red;
                        return;
                    }
                    settings.Address = a;
                    settings.Save();
                    f.Close();
                };
                f.Controls.AddRange(new Control[] { text, box, ok });
                f.AcceptButton = ok;
                f.ShowDialog(this);
            }
        }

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

        // ---- connection ----

        void Connect()
        {
            string c = Link.CleanCode(code.Text);
            if (c.Length != 10)
            {
                message = "Type the pairing code shown on the phone.";
                failed = true;
                code.Focus();
                Redraw();
                return;
            }
            settings.Code = c;
            settings.Save();
            code.Text = Pretty(c);
            message = "";
            failed = false;
            buffer.Reset();
            FillOutputs();
            StartPlayer();
            Link mine = null;
            mine = new Link(settings.Address, c, (samples, count) =>
            {
                buffer.Write(samples, count);
                float max = 0;
                for (int i = 0; i < count; i++) max = Math.Max(max, Math.Abs(samples[i]));
                peak = Math.Max(peak, max);
            }, (on, text, finished) =>
            {
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        if (link != mine) return;
                        if (finished) { Disconnect(text, true); return; }
                        if (on) phone = text; else message = text;
                        Go(on ? Phase.Connected : Phase.Connecting);
                    });
                }
                catch (InvalidOperationException) { } // window is closing
            });
            link = mine;
            Go(Phase.Connecting);
            mine.Start();
        }

        void Disconnect(string text, bool error)
        {
            if (link != null) link.Stop();
            link = null;
            StopPlayer();
            message = text;
            failed = error;
            Go(Phase.Idle);
        }

        void Go(Phase p)
        {
            phase = p;
            connect.Text = p == Phase.Idle ? "Connect" : p == Phase.Connecting ? "Cancel" : "Disconnect";
            // Hiding the code box would hand the focus to Cancel, and Enter would press it. Moving it to the volume
            // also keeps the Wi-Fi sign visible once connected.
            if (p == Phase.Connecting && code.Focused || p == Phase.Connected && connect.Focused) volume.Focus();
            // Enter connects, but a second press must not cancel or disconnect.
            AcceptButton = p == Phase.Idle ? connect : null;
            Arrange();
        }

        void StartPlayer()
        {
            StopPlayer();
            if (output.Id != "none") player = new Player(buffer, output.Id) { Gain = Gain(volume.Value) };
        }

        void StopPlayer()
        {
            if (player != null) player.Dispose();
            player = null;
        }

        void Tick()
        {
            float p = peak;
            peak = 0;
            float now = phase != Phase.Connected || p < 0.001f ? 0 : (float)Math.Max(0, Math.Min(1, 1 + 20 * Math.Log10(p) / 60));
            level = Math.Max(now, level - 0.05f);
            if (level < 0.01f) level = 0;
            ticks++;
            bool slow = ticks % 40 == 0;
            if (slow && link == null) FillOutputs();
            if (slow || phase == Phase.Connecting || hover != drawnHover || Math.Abs(level - drawnLevel) > 0.02f) Redraw();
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
