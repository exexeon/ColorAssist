// ColorAssist - full-screen protanopia & deuteranopia color filter that lives in the system tray.
// Uses the Windows Magnification API (same mechanism as Windows' built-in color filters).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Reflection;

[assembly: AssemblyTitle("ColorAssist - Protanopia & Deuteranopia color filter")]
[assembly: AssemblyDescription("Full-screen protanopia & deuteranopia color filter that lives in the system tray")]
[assembly: AssemblyProduct("ColorAssist")]
[assembly: AssemblyCompany("Ahmed Asker")]
[assembly: AssemblyCopyright("Made by Ahmed Asker - github.com/exexeon")]
[assembly: AssemblyVersion("1.2.2.0")]
[assembly: AssemblyFileVersion("1.2.2.0")]

namespace ColorAssist
{
    static class Credits
    {
        public const string Author = "Ahmed Asker";
        public const string GitHub = "https://github.com/exexeon";
        public static void OpenGitHub() { try { System.Diagnostics.Process.Start(GitHub); } catch { } }
    }

    class AboutForm : Form
    {
        public AboutForm()
        {
            Text = "About ColorAssist";
            Icon = TrayApp.AppIcon(new Size(32, 32));
            Font = new Font("Segoe UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ClientSize = new Size(360, 190);

            var pic = new PictureBox { Image = TrayApp.AppIcon(new Size(64, 64)).ToBitmap(), Location = new Point(20, 20), Size = new Size(64, 64) };
            var title = new Label { Text = "ColorAssist", Font = new Font("Segoe UI", 16f, FontStyle.Bold), Location = new Point(100, 18), AutoSize = true };
            var ver = new Label { Text = "Version 1.2 - red/green color filter", Location = new Point(102, 52), AutoSize = true, ForeColor = SystemColors.GrayText };
            var by = new Label { Text = "Made by " + Credits.Author, Location = new Point(102, 80), AutoSize = true };
            var link = new LinkLabel { Text = "github.com/exexeon", Location = new Point(102, 102), AutoSize = true };
            link.LinkClicked += delegate { Credits.OpenGitHub(); };
            var ok = new Button { Text = "OK", Location = new Point(260, 145), Size = new Size(80, 30), DialogResult = DialogResult.OK };
            AcceptButton = ok; CancelButton = ok;
            Controls.AddRange(new Control[] { pic, title, ver, by, link, ok });
        }
    }

    enum FilterMode { Correction, PinkPop, Custom, Simulate }
    enum CvdType { Protanopia, Deuteranopia }

    // ---------------------------------------------------------------- settings
    class Settings
    {
        public bool Enabled = true;
        public FilterMode Mode = FilterMode.Correction;
        public CvdType Type = CvdType.Protanopia;
        public int Intensity = 100;
        public bool StartMenuOffered = false;          // 0..100 for presets
        // custom/advanced parameters
        public double Strength = 1.0;        // overall multiplier of the correction
        public double RedToGreen = 0.7;      // lost red info pushed into green
        public double RedToBlue = 0.7;       // lost red info pushed into blue
        public double RedBoost = 0.0;        // lost red info pushed back into red (brightens reds)

        static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ColorAssist"); } }
        static string FilePath { get { return Path.Combine(Dir, "settings.txt"); } }
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int i = line.IndexOf('=');
                    if (i < 0) continue;
                    string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                    switch (k)
                    {
                        case "Enabled": s.Enabled = v == "1"; break;
                        case "StartMenuOffered": s.StartMenuOffered = v == "1"; break;
                        case "Type": s.Type = (CvdType)Enum.Parse(typeof(CvdType), v); break;
                        case "Mode": s.Mode = (FilterMode)Enum.Parse(typeof(FilterMode), v); break;
                        case "Intensity": s.Intensity = int.Parse(v, Inv); break;
                        case "Strength": s.Strength = double.Parse(v, Inv); break;
                        case "RedToGreen": s.RedToGreen = double.Parse(v, Inv); break;
                        case "RedToBlue": s.RedToBlue = double.Parse(v, Inv); break;
                        case "RedBoost": s.RedBoost = double.Parse(v, Inv); break;
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllLines(FilePath, new[] {
                    "Enabled=" + (Enabled ? "1" : "0"),
                    "StartMenuOffered=" + (StartMenuOffered ? "1" : "0"),
                    "Mode=" + Mode,
                    "Type=" + Type,
                    "Intensity=" + Intensity.ToString(Inv),
                    "Strength=" + Strength.ToString(Inv),
                    "RedToGreen=" + RedToGreen.ToString(Inv),
                    "RedToBlue=" + RedToBlue.ToString(Inv),
                    "RedBoost=" + RedBoost.ToString(Inv),
                });
            }
            catch { }
        }
    }

    // ---------------------------------------------------------------- color math
    static class ColorMath
    {
        // Machado et al. 2009 simulation matrices (severity 1.0). Column-vector convention: out = S * in
        static readonly double[,] DeutanSim = {
            {  0.367322,  0.860646, -0.227968 },
            {  0.280085,  0.672501,  0.047413 },
            { -0.011820,  0.042940,  0.968881 } };
        static readonly double[,] ProtanSim = {
            {  0.152286,  1.052583, -0.204868 },
            {  0.114503,  0.786281,  0.099216 },
            { -0.003882, -0.048116,  1.051998 } };

        // Daltonization: out = in + k * E * (in - S*in)
        // E routes the "error" (what a protanope can't see) into channels they CAN see.
        public static double[,] Sim(CvdType t) { return t == CvdType.Deuteranopia ? DeutanSim : ProtanSim; }

        public static double[,] Daltonize(CvdType t, double k, double redBoost, double redToGreen, double redToBlue)
        {
            double[,] S = Sim(t);
            double[,] E = {
                { redBoost,   0, 0 },
                { redToGreen, 1, 0 },
                { redToBlue,  0, 1 } };
            double[,] IminusS = new double[3, 3];
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                    IminusS[r, c] = (r == c ? 1 : 0) - S[r, c];
            double[,] D = new double[3, 3];
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    double sum = 0;
                    for (int m = 0; m < 3; m++) sum += E[r, m] * IminusS[m, c];
                    D[r, c] = (r == c ? 1 : 0) + k * sum;
                }
            return D;
        }

        public static double[,] Simulate(CvdType t) { return (double[,])Sim(t).Clone(); }

        public static double[,] Identity() { return new double[,] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } }; }

        public static double[,] ForSettings(Settings s)
        {
            double k = s.Intensity / 100.0;
            switch (s.Mode)
            {
                case FilterMode.Correction: return Daltonize(s.Type, k, 0.0, 0.7, 0.7);   // iPhone-like red/green filter
                case FilterMode.PinkPop:    return Daltonize(s.Type, k * 1.2, 0.3, -0.5, 1.6); // pinks/reds turn vivid purple-blue
                case FilterMode.Custom:     return Daltonize(s.Type, s.Strength, s.RedBoost, s.RedToGreen, s.RedToBlue);
                case FilterMode.Simulate:   return Simulate(s.Type);
            }
            return Identity();
        }

        // Convert to the Magnification API 5x5 row-vector layout (out = in * M).
        public static float[] ToMag(double[,] D)
        {
            var m = new float[25];
            for (int i = 0; i < 3; i++)        // input channel
                for (int j = 0; j < 3; j++)    // output channel
                    m[i * 5 + j] = (float)D[j, i];
            m[3 * 5 + 3] = 1f;
            m[4 * 5 + 4] = 1f;
            return m;
        }

        public static Color Apply(double[,] D, Color c)
        {
            double r = c.R, g = c.G, b = c.B;
            Func<double, int> cl = x => (int)Math.Max(0, Math.Min(255, Math.Round(x)));
            return Color.FromArgb(
                cl(D[0, 0] * r + D[0, 1] * g + D[0, 2] * b),
                cl(D[1, 0] * r + D[1, 1] * g + D[1, 2] * b),
                cl(D[2, 0] * r + D[2, 1] * g + D[2, 2] * b));
        }
    }

    // ---------------------------------------------------------------- native
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct MAGCOLOREFFECT
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 25)]
            public float[] transform;
        }

        [DllImport("Magnification.dll", SetLastError = true)] public static extern bool MagInitialize();
        [DllImport("Magnification.dll", SetLastError = true)] public static extern bool MagUninitialize();
        [DllImport("Magnification.dll", SetLastError = true)] public static extern bool MagSetFullscreenColorEffect(ref MAGCOLOREFFECT effect);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_NOREPEAT = 0x4000;
        public const int WM_HOTKEY = 0x0312;
    }

    // ---------------------------------------------------------------- startup
    static class Startup
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "ColorAssist";
        static string Cmd { get { return "\"" + Application.ExecutablePath + "\""; } }

        public static bool IsEnabled()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue(Name) != null;
        }
        public static void Set(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue(Name, Cmd);
                else if (k.GetValue(Name) != null) k.DeleteValue(Name);
            }
        }
        // keep the path current if the exe was moved
        public static void Refresh() { if (IsEnabled()) Set(true); }
    }

    // ---------------------------------------------------------------- start menu shortcut (makes the app show up in Windows Search)
    static class StartMenu
    {
        static string LinkPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "ColorAssist.lnk"); } }
        public static bool Exists() { return File.Exists(LinkPath); }
        public static void Create()
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            dynamic sh = Activator.CreateInstance(t);
            dynamic lnk = sh.CreateShortcut(LinkPath);
            lnk.TargetPath = Application.ExecutablePath;
            lnk.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath);
            lnk.Description = "ColorAssist - protanopia & deuteranopia color filter";
            lnk.IconLocation = Application.ExecutablePath + ",0";
            lnk.Save();
        }
        public static void Remove() { if (Exists()) File.Delete(LinkPath); }
    }

    // ---------------------------------------------------------------- tray app
    class TrayApp : Form
    {
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Settings settings = Settings.Load();
        ToolStripMenuItem miEnabled, miStartup, miCorrection, miPinkPop, miCustom, miSimulate, miIntensity, miStartMenu, miProtan, miDeutan;
        Icon iconOn, iconOff;
        AdvancedForm advanced;
        const int HOTKEY_ID = 0xC0A;

        public TrayApp()
        {
            ShowInTaskbar = false;
            WindowState = FormWindowState.Minimized;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            Opacity = 0;

            if (!Native.MagInitialize())
            {
                MessageBox.Show("Could not initialise the Windows Magnification API.", "ColorAssist", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Environment.Exit(1);
            }

            iconOn = MakeIcon(true);
            iconOff = MakeIcon(false);

            var menu = new ContextMenuStrip();
            miEnabled = new ToolStripMenuItem("Filter enabled", null, delegate { SetEnabled(!settings.Enabled); });
            miEnabled.ShortcutKeyDisplayString = "Ctrl+Alt+F";
            menu.Items.Add(miEnabled);
            menu.Items.Add(new ToolStripSeparator());

            var types = new ToolStripMenuItem("Color blindness type");
            miProtan = new ToolStripMenuItem("Protanopia (red-weak / red-blind)", null, delegate { settings.Type = CvdType.Protanopia; Commit(); });
            miDeutan = new ToolStripMenuItem("Deuteranopia (green-weak / green-blind)", null, delegate { settings.Type = CvdType.Deuteranopia; Commit(); });
            types.DropDownItems.AddRange(new ToolStripItem[] { miProtan, miDeutan });
            menu.Items.Add(types);

            var modes = new ToolStripMenuItem("Mode");
            miCorrection = new ToolStripMenuItem("Color correction (iPhone-style)", null, delegate { SetMode(FilterMode.Correction); });
            miPinkPop = new ToolStripMenuItem("Pink Pop (pinks/reds become vivid purple)", null, delegate { SetMode(FilterMode.PinkPop); });
            miCustom = new ToolStripMenuItem("Custom (from Advanced settings)", null, delegate { SetMode(FilterMode.Custom); });
            miSimulate = new ToolStripMenuItem("Simulate color blindness (show others what you see)", null, delegate { SetMode(FilterMode.Simulate); });
            modes.DropDownItems.AddRange(new ToolStripItem[] { miCorrection, miPinkPop, miCustom, new ToolStripSeparator(), miSimulate });
            menu.Items.Add(modes);

            miIntensity = new ToolStripMenuItem("Intensity");
            foreach (int v in new[] { 25, 50, 75, 100 })
            {
                int val = v;
                var it = new ToolStripMenuItem(v + "%", null, delegate { settings.Intensity = val; Commit(); });
                it.Tag = v;
                miIntensity.DropDownItems.Add(it);
            }
            menu.Items.Add(miIntensity);

            menu.Items.Add(new ToolStripMenuItem("Advanced mode...", null, delegate { ShowAdvanced(); }));
            menu.Items.Add(new ToolStripSeparator());
            miStartup = new ToolStripMenuItem("Launch on startup", null, delegate
            {
                try { Startup.Set(!Startup.IsEnabled()); } catch (Exception ex) { MessageBox.Show(ex.Message, "ColorAssist"); }
                RefreshMenu();
            });
            menu.Items.Add(miStartup);
            miStartMenu = new ToolStripMenuItem("Show in Start menu / Windows Search", null, delegate
            {
                try { if (StartMenu.Exists()) StartMenu.Remove(); else StartMenu.Create(); } catch (Exception ex) { MessageBox.Show(ex.Message, "ColorAssist"); }
                RefreshMenu();
            });
            menu.Items.Add(miStartMenu);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("About (made by Ahmed Asker)", null, delegate { ShowAbout(); }));
            menu.Items.Add(new ToolStripMenuItem("Exit", null, delegate { ExitApp(); }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("GitHub (github.com/exexeon)", null, delegate { Credits.OpenGitHub(); }));

            menu.Opening += delegate { RefreshMenu(); };
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) SetEnabled(!settings.Enabled); };
            tray.Visible = true;

            SystemEvents.DisplaySettingsChanged += delegate { ApplyFilter(); };
            SystemEvents.SessionSwitch += delegate { ApplyFilter(); };
            SystemEvents.PowerModeChanged += delegate { ApplyFilter(); };

            try { Startup.Refresh(); } catch { }
            try { if (!settings.StartMenuOffered || StartMenu.Exists()) { StartMenu.Create(); if (!settings.StartMenuOffered) { settings.StartMenuOffered = true; settings.Save(); } } } catch { }
            RefreshMenu();
            ApplyFilter();
            IntPtr force = Handle; // create the hidden window now so the hotkey gets registered
        }

        protected override void SetVisibleCore(bool value) { base.SetVisibleCore(false); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RegisterHotKey(Handle, HOTKEY_ID, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, (uint)Keys.F);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID) SetEnabled(!settings.Enabled);
            base.WndProc(ref m);
        }

        public Settings Settings { get { return settings; } }

        // Windows 11 puts new tray icons in the hidden overflow (^), so say where we are
        public void Announce(bool alreadyRunning)
        {
            tray.BalloonTipTitle = alreadyRunning ? "ColorAssist is already running" : "ColorAssist is running";
            tray.BalloonTipText = "It lives in the system tray. If you don't see the icon, click the ^ arrow next to the clock. Ctrl+Alt+F toggles the filter.";
            tray.BalloonTipIcon = ToolTipIcon.Info;
            tray.ShowBalloonTip(5000);
        }

        void SetEnabled(bool on) { settings.Enabled = on; Commit(); }
        void SetMode(FilterMode m) { settings.Mode = m; settings.Enabled = true; Commit(); }

        public void Commit() { settings.Save(); RefreshMenu(); ApplyFilter(); }

        public void ApplyFilter() { ApplyMatrix(settings.Enabled ? ColorMath.ForSettings(settings) : ColorMath.Identity()); }

        public static void ApplyMatrix(double[,] D)
        {
            var eff = new Native.MAGCOLOREFFECT { transform = ColorMath.ToMag(D) };
            Native.MagSetFullscreenColorEffect(ref eff);
        }

        void RefreshMenu()
        {
            miEnabled.Checked = settings.Enabled;
            miProtan.Checked = settings.Type == CvdType.Protanopia;
            miDeutan.Checked = settings.Type == CvdType.Deuteranopia;
            miCorrection.Checked = settings.Mode == FilterMode.Correction;
            miPinkPop.Checked = settings.Mode == FilterMode.PinkPop;
            miCustom.Checked = settings.Mode == FilterMode.Custom;
            miSimulate.Checked = settings.Mode == FilterMode.Simulate;
            miIntensity.Enabled = settings.Mode == FilterMode.Correction || settings.Mode == FilterMode.PinkPop;
            foreach (ToolStripMenuItem it in miIntensity.DropDownItems) it.Checked = (int)it.Tag == settings.Intensity;
            try { miStartup.Checked = Startup.IsEnabled(); } catch { }
            miStartMenu.Checked = StartMenu.Exists();
            tray.Icon = settings.Enabled ? iconOn : iconOff;
            string mode = settings.Mode == FilterMode.Correction ? "Correction" : settings.Mode == FilterMode.PinkPop ? "Pink Pop" : settings.Mode == FilterMode.Custom ? "Custom" : "Simulate";
            string tip = "ColorAssist: " + (settings.Enabled ? settings.Type + " / " + mode : "Off") + "\nCtrl+Alt+F toggles";
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip; // older .NET caps tray text at 63 chars
        }

        void ShowAdvanced()
        {
            if (advanced != null && !advanced.IsDisposed) { advanced.Activate(); return; }
            advanced = new AdvancedForm(this);
            advanced.Show();
        }

        AboutForm about;
        void ShowAbout()
        {
            if (about != null && !about.IsDisposed) { about.Activate(); return; }
            about = new AboutForm();
            about.Show();
        }

        void ExitApp()
        {
            tray.Visible = false;
            ApplyMatrix(ColorMath.Identity());
            Native.MagUninitialize();
            Native.UnregisterHotKey(Handle, HOTKEY_ID);
            Application.Exit();
        }

        public static Icon AppIcon(Size size)
        {
            using (var st = typeof(TrayApp).Assembly.GetManifestResourceStream("ColorAssist.ico"))
                return st != null ? new Icon(st, size) : SystemIcons.Application;
        }

        static Icon MakeIcon(bool on)
        {
            Icon baseIcon = AppIcon(SystemInformation.SmallIconSize);
            if (on) return baseIcon;
            // "off" state: grayscale (fully opaque) app icon with a red slash
            Size sz = SystemInformation.SmallIconSize;
            using (var src = new Bitmap(sz.Width, sz.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (var bmp = new Bitmap(sz.Width, sz.Height))
            {
                // DrawIcon decodes PNG-compressed icon frames correctly (Icon.ToBitmap does not)
                using (var gs = Graphics.FromImage(src)) { gs.Clear(Color.Transparent); gs.DrawIcon(baseIcon, new Rectangle(0, 0, sz.Width, sz.Height)); }
                using (var g = Graphics.FromImage(bmp))
                using (var ia = new System.Drawing.Imaging.ImageAttributes())
                {
                    ia.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix(new float[][] {
                        new float[] { .3f, .3f, .3f, 0, 0 }, new float[] { .59f, .59f, .59f, 0, 0 },
                        new float[] { .11f, .11f, .11f, 0, 0 }, new float[] { 0, 0, 0, 1f, 0 },
                        new float[] { .12f, .12f, .12f, 0, 1 } }));
                    g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
                    // bold red "off" slash so the disabled state is obvious in the tray
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    float w = src.Width, t = Math.Max(2f, w / 8f);
                    using (var outline = new Pen(Color.White, t + 2) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    using (var red = new Pen(Color.FromArgb(235, 40, 40), t) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(outline, w * 0.18f, w * 0.82f, w * 0.82f, w * 0.18f);
                        g.DrawLine(red, w * 0.18f, w * 0.82f, w * 0.82f, w * 0.18f);
                    }
                }
                IntPtr h = bmp.GetHicon();
                var ico = (Icon)Icon.FromHandle(h).Clone();
                Native.DestroyIcon(h);
                return ico;
            }
        }
    }

    // ---------------------------------------------------------------- presets
    class Preset
    {
        public string Name;
        public double Strength, RedToGreen, RedToBlue, RedBoost;
        public bool BuiltIn;
        public override string ToString() { return BuiltIn ? Name + "  (built-in)" : Name; }

        static string FilePath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ColorAssist", "presets.txt"); } }
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static List<Preset> BuiltIns()
        {
            return new List<Preset> {
                new Preset { Name = "iPhone-style", Strength = 1.0, RedToGreen = 0.7, RedToBlue = 0.7, RedBoost = 0.0, BuiltIn = true },
                new Preset { Name = "Pink Pop", Strength = 1.2, RedToGreen = -0.5, RedToBlue = 1.6, RedBoost = 0.3, BuiltIn = true } };
        }

        public static List<Preset> All() { var l = BuiltIns(); l.AddRange(LoadUser()); return l; }

        public static List<Preset> LoadUser()
        {
            var l = new List<Preset>();
            try
            {
                if (!File.Exists(FilePath)) return l;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var f = line.Split('|');
                    if (f.Length != 5) continue;
                    l.Add(new Preset { Name = f[0], Strength = double.Parse(f[1], Inv), RedToGreen = double.Parse(f[2], Inv),
                                       RedToBlue = double.Parse(f[3], Inv), RedBoost = double.Parse(f[4], Inv) });
                }
            }
            catch { }
            return l;
        }

        public static void SaveUser(List<Preset> l)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var lines = new List<string>();
                foreach (var p in l)
                    lines.Add(string.Join("|", new[] { p.Name, p.Strength.ToString(Inv), p.RedToGreen.ToString(Inv), p.RedToBlue.ToString(Inv), p.RedBoost.ToString(Inv) }));
                File.WriteAllLines(FilePath, lines.ToArray());
            }
            catch (Exception ex) { MessageBox.Show("Could not save presets: " + ex.Message, "ColorAssist"); }
        }
    }

    static class Prompt
    {
        public static string Ask(IWin32Window owner, string title, string text)
        {
            using (var f = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                                      StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(320, 112), Font = new Font("Segoe UI", 9.5f), TopMost = true, ShowInTaskbar = false })
            {
                var l = new Label { Text = text, Location = new Point(12, 12), AutoSize = true };
                var tb = new TextBox { Location = new Point(12, 36), Size = new Size(296, 26), MaxLength = 40 };
                var ok = new Button { Text = "Save", Location = new Point(146, 72), Size = new Size(78, 30), DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", Location = new Point(230, 72), Size = new Size(78, 30), DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { l, tb, ok, cancel });
                f.AcceptButton = ok; f.CancelButton = cancel;
                return f.ShowDialog(owner) == DialogResult.OK ? tb.Text : null;
            }
        }
    }

    // ---------------------------------------------------------------- advanced window
    class AdvancedForm : Form
    {
        readonly TrayApp app;
        readonly Settings s;
        readonly double origStrength, origRG, origRB, origBoost;
        readonly FilterMode origMode;
        readonly bool origEnabled;
        TrackBar tbStrength, tbRG, tbRB, tbBoost;
        Label lStrength, lRG, lRB, lBoost;
        Panel swatches;
        ComboBox cbPresets;
        Button btnDelete;
        bool saved, loadingPresets;

        void ReloadPresets(string select)
        {
            loadingPresets = true;
            cbPresets.Items.Clear();
            foreach (var p in Preset.All()) cbPresets.Items.Add(p);
            int idx = -1;
            if (select != null)
                for (int i = 0; i < cbPresets.Items.Count; i++)
                    if (((Preset)cbPresets.Items[i]).Name == select) idx = i;
            cbPresets.SelectedIndex = idx;
            btnDelete.Enabled = idx >= 0 && !((Preset)cbPresets.Items[idx]).BuiltIn;
            loadingPresets = false;
        }

        void SaveNewPreset()
        {
            string name = Prompt.Ask(this, "Save preset", "Name for the new preset:");
            if (name == null) return;
            name = name.Replace("|", "/").Trim();
            if (name.Length == 0) return;
            foreach (var p in Preset.BuiltIns())
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show(this, "That name is used by a built-in preset.", "ColorAssist");
                    return;
                }
            var list = Preset.LoadUser();
            var existing = list.Find(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                if (MessageBox.Show(this, "Overwrite preset \"" + existing.Name + "\"?", "ColorAssist", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                list.Remove(existing);
            }
            list.Add(new Preset { Name = name, Strength = s.Strength, RedToGreen = s.RedToGreen, RedToBlue = s.RedToBlue, RedBoost = s.RedBoost });
            Preset.SaveUser(list);
            ReloadPresets(name);
        }

        void DeletePreset()
        {
            var p = cbPresets.SelectedItem as Preset;
            if (p == null || p.BuiltIn) return;
            if (MessageBox.Show(this, "Delete preset \"" + p.Name + "\"?", "ColorAssist", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            var list = Preset.LoadUser();
            list.RemoveAll(x => x.Name == p.Name);
            Preset.SaveUser(list);
            ReloadPresets(null);
        }

        static readonly Color[] SwatchColors = {
            Color.FromArgb(255, 192, 203), Color.FromArgb(255, 105, 180), Color.FromArgb(255, 20, 147), Color.FromArgb(219, 112, 147),
            Color.FromArgb(255, 0, 255),   Color.FromArgb(220, 20, 60),   Color.FromArgb(255, 0, 0),   Color.FromArgb(255, 140, 0),
            Color.FromArgb(0, 200, 0),     Color.FromArgb(128, 128, 0),   Color.FromArgb(0, 128, 255), Color.FromArgb(128, 0, 200),
            Color.FromArgb(150, 150, 150), Color.FromArgb(165, 42, 42),   Color.FromArgb(250, 128, 114), Color.FromArgb(173, 216, 230) };
        static readonly string[] SwatchNames = {
            "Light pink", "Hot pink", "Deep pink", "Pale violet red", "Magenta", "Crimson", "Red", "Orange",
            "Green", "Olive", "Blue", "Purple", "Gray", "Brown", "Salmon", "Light blue" };

        public AdvancedForm(TrayApp app)
        {
            this.app = app;
            s = app.Settings;
            origStrength = s.Strength; origRG = s.RedToGreen; origRB = s.RedToBlue; origBoost = s.RedBoost;
            origMode = s.Mode; origEnabled = s.Enabled;

            Text = "ColorAssist - Advanced mode";
            Icon = TrayApp.AppIcon(new Size(32, 32));
            Font = new Font("Segoe UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(560, 600);
            TopMost = true;

            var info = new Label
            {
                Text = "Changes apply live to the whole screen (" + s.Type + "). The filter takes the color information you " +
                       "can't see (red/green differences) and moves it into channels you can see.",
                Location = new Point(16, 12), Size = new Size(528, 40)
            };
            Controls.Add(info);

            int y = 60;
            tbStrength = AddSlider("Strength", "How strong the overall correction is.", 0, 300, ref y, out lStrength);
            tbRG = AddSlider("Red -> Green shift", "Positive: reds/pinks gain green (look yellower/lighter). Negative: they lose green.", -200, 200, ref y, out lRG);
            tbRB = AddSlider("Red -> Blue shift", "Positive: reds/pinks gain blue (look purple/violet - easiest to spot).", -200, 300, ref y, out lRB);
            tbBoost = AddSlider("Red brightness boost", "Brightens reds that normally look dark to you.", 0, 150, ref y, out lBoost);

            Controls.Add(new Label { Text = "Preset:", Location = new Point(16, y + 6), AutoSize = true });
            cbPresets = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(70, y + 2), Size = new Size(190, 28) };
            cbPresets.SelectedIndexChanged += delegate
            {
                var p = cbPresets.SelectedItem as Preset;
                btnDelete.Enabled = p != null && !p.BuiltIn;
                if (p != null && !loadingPresets) SetValues(p.Strength, p.RedToGreen, p.RedToBlue, p.RedBoost);
            };
            var pSave = new Button { Text = "Save as...", Location = new Point(268, y), Size = new Size(84, 30) };
            pSave.Click += delegate { SaveNewPreset(); };
            btnDelete = new Button { Text = "Delete", Location = new Point(358, y), Size = new Size(66, 30), Enabled = false };
            btnDelete.Click += delegate { DeletePreset(); };
            var pHold = new Button { Text = "Hold to compare", Location = new Point(430, y), Size = new Size(114, 30) };
            pHold.MouseDown += delegate { TrayApp.ApplyMatrix(ColorMath.Identity()); };
            pHold.MouseUp += delegate { Preview(); };
            Controls.AddRange(new Control[] { cbPresets, pSave, btnDelete, pHold });
            var tip = new ToolTip();
            tip.SetToolTip(pSave, "Save the current slider values as a new preset");
            tip.SetToolTip(btnDelete, "Delete the selected preset (only presets you created)");
            ReloadPresets(null);
            y += 42;

            Controls.Add(new Label { Text = "Test colors (as you see them with the filter):", Location = new Point(16, y), AutoSize = true });
            y += 24;
            swatches = new Panel { Location = new Point(16, y), Size = new Size(528, 150) };
            swatches.Paint += PaintSwatches;
            Controls.Add(swatches);
            y += 160;

            var save = new Button { Text = "Save as Custom mode", Location = new Point(250, y), Size = new Size(160, 32) };
            save.Click += delegate { saved = true; s.Mode = FilterMode.Custom; s.Enabled = true; app.Commit(); Close(); };
            var cancel = new Button { Text = "Cancel", Location = new Point(420, y), Size = new Size(124, 32) };
            cancel.Click += delegate { Close(); };
            Controls.AddRange(new Control[] { save, cancel });
            var credit = new LinkLabel { Text = "Made by Ahmed Asker  ·  github.com/exexeon", Location = new Point(16, y + 44), AutoSize = true };
            credit.LinkArea = new LinkArea(credit.Text.IndexOf("github"), "github.com/exexeon".Length);
            credit.LinkClicked += delegate { Credits.OpenGitHub(); };
            Controls.Add(credit);
            AcceptButton = save; CancelButton = cancel;
            ClientSize = new Size(560, y + 72);

            SetValues(s.Strength, s.RedToGreen, s.RedToBlue, s.RedBoost);
        }

        TrackBar AddSlider(string title, string hint, int min, int max, ref int y, out Label valueLabel)
        {
            Controls.Add(new Label { Text = title, Location = new Point(16, y), AutoSize = true, Font = new Font(Font, FontStyle.Bold) });
            valueLabel = new Label { Location = new Point(470, y), Size = new Size(74, 20), TextAlign = ContentAlignment.TopRight };
            Controls.Add(valueLabel);
            Controls.Add(new Label { Text = hint, Location = new Point(16, y + 20), Size = new Size(528, 20), ForeColor = SystemColors.GrayText });
            var tb = new TrackBar { Minimum = min, Maximum = max, TickFrequency = 25, SmallChange = 5, LargeChange = 25, Location = new Point(10, y + 40), Size = new Size(540, 40) };
            tb.ValueChanged += delegate { ReadValues(); Preview(); };
            Controls.Add(tb);
            y += 90;
            return tb;
        }

        void SetValues(double strength, double rg, double rb, double boost)
        {
            tbStrength.Value = Clamp(tbStrength, strength);
            tbRG.Value = Clamp(tbRG, rg);
            tbRB.Value = Clamp(tbRB, rb);
            tbBoost.Value = Clamp(tbBoost, boost);
            ReadValues(); Preview();
        }

        static int Clamp(TrackBar tb, double v) { return Math.Max(tb.Minimum, Math.Min(tb.Maximum, (int)Math.Round(v * 100))); }

        void ReadValues()
        {
            s.Strength = tbStrength.Value / 100.0;
            s.RedToGreen = tbRG.Value / 100.0;
            s.RedToBlue = tbRB.Value / 100.0;
            s.RedBoost = tbBoost.Value / 100.0;
            lStrength.Text = tbStrength.Value + "%";
            lRG.Text = tbRG.Value + "%";
            lRB.Text = tbRB.Value + "%";
            lBoost.Text = tbBoost.Value + "%";
        }

        double[,] Matrix() { return ColorMath.Daltonize(s.Type, s.Strength, s.RedBoost, s.RedToGreen, s.RedToBlue); }

        void Preview() { TrayApp.ApplyMatrix(Matrix()); if (swatches != null) swatches.Invalidate(); }

        void PaintSwatches(object sender, PaintEventArgs e)
        {
            // Swatches are drawn in their ORIGINAL colors; the live screen filter changes how they appear.
            var g = e.Graphics;
            int cols = 8, w = 66, h = 75;
            using (var f = new Font("Segoe UI", 7.5f))
                for (int i = 0; i < SwatchColors.Length; i++)
                {
                    int x = (i % cols) * w, yy = (i / cols) * h;
                    using (var b = new SolidBrush(SwatchColors[i])) g.FillRectangle(b, x + 2, yy, w - 4, h - 22);
                    g.DrawString(SwatchNames[i], f, SystemBrushes.ControlText, new RectangleF(x, yy + h - 22, w, 22),
                        new StringFormat { Alignment = StringAlignment.Center });
                }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (!saved)
            {
                s.Strength = origStrength; s.RedToGreen = origRG; s.RedToBlue = origRB; s.RedBoost = origBoost;
                s.Mode = origMode; s.Enabled = origEnabled;
                app.ApplyFilter();
            }
            base.OnFormClosed(e);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Crash(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Crash(e.ExceptionObject as Exception);

            bool created;
            using (var mutex = new Mutex(true, "ColorAssist_SingleInstance_Mutex", out created))
            using (var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "ColorAssist_ShowSignal"))
            {
                if (!created)
                {
                    // already running (often hidden in the tray overflow): tell that copy to announce itself
                    showSignal.Set();
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                TrayApp app;
                try { app = new TrayApp(); }
                catch (Exception ex) { Crash(ex); return; }
                ThreadPool.RegisterWaitForSingleObject(showSignal, delegate
                {
                    try { app.BeginInvoke((MethodInvoker)delegate { app.Announce(true); }); } catch { }
                }, null, -1, false);
                app.Announce(false);
                Application.Run(app);
                // safety net: always restore normal colors on exit
                TrayApp.ApplyMatrix(ColorMath.Identity());
            }
        }

        static void Crash(Exception ex)
        {
            string log = Path.Combine(Path.GetTempPath(), "ColorAssist-error.txt");
            try { File.WriteAllText(log, DateTime.Now + "\r\n" + ex); } catch { }
            try { TrayApp.ApplyMatrix(ColorMath.Identity()); } catch { }
            MessageBox.Show("ColorAssist hit an error and has to close:\n\n" + (ex != null ? ex.Message : "unknown error") +
                "\n\nDetails were saved to:\n" + log, "ColorAssist", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Environment.Exit(1);
        }
    }
}
