using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Phone Mic Setup")]
[assembly: AssemblyProduct("Phone Mic")]
[assembly: AssemblyVersion("1.3.0.0")]

namespace PhoneMic
{
    static class Installer
    {
        const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PhoneMic";
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Phone Mic");

        static string MenuLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Phone Mic.lnk"); } }
        static string DesktopLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "Phone Mic.lnk"); } }

        /// <returns>True if Windows must restart before the virtual microphone works.</returns>
        public static bool Install(Action<string> step)
        {
            step("Closing Phone Mic if it is open...");
            CloseApp(Folder);
            step("Copying files...");
            CopyFiles(Folder);
            Shortcut(MenuLink);
            Shortcut(DesktopLink);
            using (var k = Registry.LocalMachine.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", "Phone Mic");
                k.SetValue("DisplayVersion", "1.3");
                k.SetValue("Publisher", "Phone Mic");
                k.SetValue("DisplayIcon", Path.Combine(Folder, "PhoneMic.exe"));
                k.SetValue("InstallLocation", Folder);
                k.SetValue("UninstallString", "\"" + Path.Combine(Folder, "PhoneMicSetup.exe") + "\" /uninstall");
                k.SetValue("NoModify", 1);
                k.SetValue("NoRepair", 1);
                if (AudioDevices.FindCable() != null) return false;
            }
            step("Installing the virtual microphone (VB-CABLE)...\nThis can take a minute. If a VB-CABLE window opens, press Install Driver.");
            string[] before = AudioDevices.Defaults();
            RunDriver("-i -h");
            bool found = false;
            for (int i = 0; i < 40 && !found; i++)
            {
                Thread.Sleep(500);
                found = AudioDevices.FindCable() != null;
            }
            using (var k = Registry.LocalMachine.CreateSubKey(UninstallKey)) k.SetValue("InstalledCable", 1);
            if (found)
            {
                // Windows likes to make a new device the default, which would silence the speakers.
                Thread.Sleep(2000);
                try { AudioDevices.RestoreDefaults(before); } catch (Exception) { }
            }
            return true;
        }

        public static void CopyFiles(string folder)
        {
            Directory.CreateDirectory(folder);
            Extract("app", Path.Combine(folder, "PhoneMic.exe"));
            Extract("apk", Path.Combine(folder, "PhoneMic.apk"));
            string self = Path.Combine(folder, "PhoneMicSetup.exe");
            if (!string.Equals(self, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) File.Copy(Application.ExecutablePath, self, true);
            string driver = Path.Combine(folder, "driver"), zip = Path.Combine(folder, "driver.zip");
            if (Directory.Exists(driver)) Directory.Delete(driver, true);
            Extract("driver", zip);
            ZipFile.ExtractToDirectory(zip, driver);
            File.Delete(zip);
        }

        static void Extract(string resource, string path)
        {
            using (var from = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            using (var to = File.Create(path)) from.CopyTo(to);
        }

        public static string DriverSetup(string folder)
        {
            string cpu = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432") ?? Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE");
            // The x64 setup also covers ARM64. Ask the machine-wide setting, not this process.
            using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Environment"))
                if (k != null) cpu = (string)k.GetValue("PROCESSOR_ARCHITECTURE", cpu);
            string name = cpu == "x86" ? "VBCABLE_Setup.exe" : "VBCABLE_Setup_x64.exe";
            string[] match = Directory.GetFiles(Path.Combine(folder, "driver"), name, SearchOption.AllDirectories);
            if (match.Length == 0) throw new Exception("There is no VB-CABLE driver for this type of PC (" + cpu + ").");
            return match[0];
        }

        static void RunDriver(string arguments)
        {
            string exe = DriverSetup(Folder);
            var info = new ProcessStartInfo(exe, arguments) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false };
            using (var p = Process.Start(info))
                if (!p.WaitForExit(600000)) throw new Exception("The VB-CABLE installer did not finish. Restart the PC and run this setup again.");
        }

        static void CloseApp(string folder)
        {
            foreach (var p in Process.GetProcessesByName("PhoneMic"))
                using (p)
                {
                    string path;
                    try { path = p.MainModule.FileName; } catch (Exception) { continue; }
                    if (!path.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                    p.CloseMainWindow();
                    if (!p.WaitForExit(5000)) throw new Exception("Phone Mic is still open. Close it and try again.");
                }
        }

        static void Shortcut(string path)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(path);
            link.TargetPath = Path.Combine(Folder, "PhoneMic.exe");
            link.WorkingDirectory = Folder;
            link.Description = "Use your phone as a microphone";
            link.Save();
        }

        public static bool InstalledCable()
        {
            using (var k = Registry.LocalMachine.OpenSubKey(UninstallKey)) return k != null && k.GetValue("InstalledCable") != null;
        }

        public static void Uninstall(bool cable)
        {
            CloseApp(Folder);
            if (cable) RunDriver("-u -h");
            File.Delete(MenuLink);
            File.Delete(DesktopLink);
            // Only files this setup created, so nothing else in the folder is lost.
            foreach (string f in new[] { "PhoneMic.exe", "PhoneMic.apk", "PhoneMicSetup.exe" }) File.Delete(Path.Combine(Folder, f));
            string driver = Path.Combine(Folder, "driver");
            if (Directory.Exists(driver)) Directory.Delete(driver, true);
            if (Directory.Exists(Folder) && Directory.GetFileSystemEntries(Folder).Length == 0) Directory.Delete(Folder);
            Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false);
        }
    }

    static class SetupProgram
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string mode = args.Length > 0 ? args[0] : "";
            try
            {
                if (mode == "/uninstall")
                {
                    // Run from a copy, because a program cannot delete itself.
                    string copy = Path.Combine(Path.GetTempPath(), "PhoneMicUninstall-" + Guid.NewGuid().ToString("N") + ".exe");
                    File.Copy(Application.ExecutablePath, copy);
                    Process.Start(new ProcessStartInfo(copy, "/remove") { UseShellExecute = false });
                    return 0;
                }
                if (mode == "/remove")
                {
                    if (MessageBox.Show("Remove Phone Mic from this PC?", "Phone Mic", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 0;
                    bool cable = Installer.InstalledCable() && MessageBox.Show("Also remove the VB-CABLE virtual microphone?\n\nChoose No if another program uses it.",
                        "Phone Mic", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
                    Installer.Uninstall(cable);
                    MessageBox.Show(cable ? "Phone Mic was removed. Restart the PC to finish removing VB-CABLE." : "Phone Mic was removed.", "Phone Mic");
                    return 0;
                }
            }
            catch (Exception e)
            {
                MessageBox.Show("Could not finish: " + e.Message, "Phone Mic", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            Application.Run(new SetupForm());
            return 0;
        }
    }

    sealed class SetupForm : Form
    {
        readonly Label text;
        readonly Button go;
        readonly ProgressBar bar;
        bool busy;
        int stage; // 0 ready, 1 done, 2 done and needs a restart

        public SetupForm()
        {
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            Text = "Phone Mic Setup";
            Font = new Font("Segoe UI", 10);
            BackColor = Skin.Page;
            ForeColor = Skin.Navy;
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Dpi.Px(460), Dpi.Px(470));
            Icon = Skin.AppIcon();
            var title = new Label { Text = "Use your phone as a microphone", Font = new Font("Segoe UI Semibold", 14), Bounds = Dpi.Box(24, 146, 412, 34), TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.Transparent };
            text = new Label { Text = "This installs Phone Mic and the virtual microphone it needs, so calls, games and recorders can hear your phone.", Bounds = Dpi.Box(40, 186, 380, 100), TextAlign = ContentAlignment.TopCenter, ForeColor = Skin.Soft, BackColor = Color.Transparent };
            bar = new ProgressBar { Style = ProgressBarStyle.Marquee, Visible = false, Bounds = Dpi.Box(24, 296, 412, 8) };
            var credit = new LinkLabel { Text = "The virtual microphone is VB-CABLE by VB-Audio (www.vb-cable.com). VB-CABLE is a donationware, all participations are welcome. By installing you accept its licence.",
                ForeColor = Skin.Soft, LinkColor = Skin.Button, Bounds = Dpi.Box(24, 314, 412, 70), BackColor = Color.Transparent };
            credit.Links.Clear();
            credit.Links.Add(credit.Text.IndexOf("www."), "www.vb-cable.com".Length, "site");
            credit.Links.Add(credit.Text.LastIndexOf("licence"), "licence".Length, "licence");
            // Through Explorer, so the browser does not run as administrator.
            credit.LinkClicked += (s, e) => { if ((string)e.Link.LinkData == "site") Process.Start("explorer.exe", "https://www.vb-cable.com"); else ShowLicence(); };
            go = new Button { Text = "Install", FlatStyle = FlatStyle.Flat, BackColor = Skin.Button, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 11), Bounds = Dpi.Box(24, 400, 412, 48) };
            go.FlatAppearance.BorderSize = 0;
            go.Click += delegate { Next(); };
            Controls.AddRange(new Control[] { title, text, bar, credit, go });
            AcceptButton = go;
            ResumeLayout(false);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Skin.TitleBar(this);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Skin.Smooth(e.Graphics);
            float k = ClientSize.Width / 633f;
            e.Graphics.ScaleTransform(k, k);
            Skin.Background(e.Graphics, 633, ClientSize.Height / k);
            Skin.Logo(e.Graphics, 316, 78, 1.1f);
            e.Graphics.ResetTransform();
        }

        void ShowLicence()
        {
            using (var zip = new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("driver")))
            using (var r = new StreamReader(zip.GetEntry("readme.txt").Open(), System.Text.Encoding.GetEncoding(1252)))
            using (var f = new Form { Text = "VB-CABLE licence", ClientSize = new Size(Dpi.Px(560), Dpi.Px(480)), StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, MinimizeBox = false })
            {
                var t = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Font = new Font("Consolas", 10), Text = r.ReadToEnd() };
                t.Select(0, 0);
                f.Controls.Add(t);
                f.ShowDialog(this);
            }
        }

        void Next()
        {
            if (stage == 1)
            {
                Process.Start("explorer.exe", "\"" + Path.Combine(Installer.Folder, "PhoneMic.exe") + "\"");
                Close();
                return;
            }
            if (stage == 2)
            {
                if (MessageBox.Show(this, "Save your work first. Restart the PC now?", Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 3") { UseShellExecute = false, CreateNoWindow = true });
                Close();
                return;
            }
            busy = true;
            go.Enabled = false;
            bar.Visible = true;
            new Thread(() =>
            {
                string error = null;
                bool restart = false;
                try { restart = Installer.Install(s => Invoke((Action)delegate { text.Text = s; })); }
                catch (Exception e) { error = e.Message; }
                Invoke((Action)delegate
                {
                    busy = false;
                    bar.Visible = false;
                    go.Enabled = true;
                    if (error != null) { text.Text = "Setup could not finish: " + error; go.Text = "Try again"; return; }
                    stage = restart ? 2 : 1;
                    text.Text = restart ? "Installed. Restart the PC to turn on the virtual microphone, then open Phone Mic from the desktop." : "Installed. Open Phone Mic, then press \"Get the phone app\" to put the app on your phone.";
                    go.Text = restart ? "Restart now" : "Open Phone Mic";
                });
            }) { IsBackground = true }.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (busy) e.Cancel = true; // never stop half way through a driver install
            base.OnFormClosing(e);
        }
    }
}
