using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace PhoneMic
{
    /// <summary>Step-by-step pictures. The phone app shows the same ones (GuideActivity.java).</summary>
    sealed class GuideForm : Form
    {
        static readonly string[][] Pages = {
            new[] { "install", "Put the app on your phone", "Click the gear in Phone Mic, choose \"Get the phone app\" and send PhoneMic.apk to your Android phone. Open it there and press Install. If the phone asks, allow installing from this source." },
            new[] { "network", "Use the same Wi-Fi", "Connect the phone and this PC to the same Wi-Fi. No Wi-Fi? Plug the phone in with a USB cable and turn on USB tethering in its settings." },
            new[] { "start", "Tap to Start on the phone", "Open Phone Mic on the phone and tap the big microphone button. Allow the microphone when the phone asks." },
            new[] { "pair", "Type the code and connect", "Type the phone's pairing code on this PC and press Connect. You only type it once." },
            new[] { "choose", "Choose CABLE Output", "In Discord, Zoom, your game or recorder, open the voice settings and choose CABLE Output as the microphone. Now talk into your phone!" },
        };
        readonly PictureBox picture;
        readonly Label step, title, text;
        readonly Button back, next;
        int page;

        public GuideForm()
        {
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            Text = "How to use Phone Mic";
            Font = new Font("Segoe UI", 11);
            BackColor = Skin.Page;
            ForeColor = Skin.Navy;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Dpi.Px(560), Dpi.Px(532));
            picture = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(211, 230, 253), Bounds = Dpi.Box(0, 0, 560, 305) };
            step = new Label { ForeColor = Skin.Soft, Font = new Font("Segoe UI", 9.5f), Bounds = Dpi.Box(24, 318, 512, 20) };
            title = new Label { Font = new Font("Segoe UI Semibold", 15), Bounds = Dpi.Box(22, 338, 514, 34) };
            text = new Label { Bounds = Dpi.Box(24, 376, 512, 86) };
            back = MakeButton("Back", 24, Skin.Pale, Skin.Navy);
            next = MakeButton("Next", 288, Skin.Button, Color.White);
            back.Click += delegate { Go(page - 1); };
            next.Click += delegate { if (page == Pages.Length - 1) Close(); else Go(page + 1); };
            Controls.AddRange(new Control[] { picture, step, title, text, next, back });
            AcceptButton = next;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            ResumeLayout(false);
            Go(0);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Skin.TitleBar(this);
        }

        static Button MakeButton(string s, int x, Color fill, Color ink)
        {
            var b = new Button { Text = s, FlatStyle = FlatStyle.Flat, BackColor = fill, ForeColor = ink, Font = new Font("Segoe UI Semibold", 11), Bounds = Dpi.Box(x, 470, 248, 44) };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        void Go(int to)
        {
            page = to;
            string[] p = Pages[page];
            var old = picture.Image;
            // The stream stays open on purpose: the picture reads from it.
            picture.Image = Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("guide_" + p[0]));
            picture.AccessibleName = p[1];
            if (old != null) old.Dispose();
            step.Text = "Step " + (page + 1) + " of " + Pages.Length;
            title.Text = p[1];
            text.Text = p[2];
            back.Visible = page > 0;
            next.Text = page == Pages.Length - 1 ? "Done" : "Next";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && picture.Image != null) picture.Image.Dispose();
            base.Dispose(disposing);
        }
    }
}
