using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RandomCursorSetup
{
    internal static class SetupTheme
    {
        public static readonly Color PrimaryPink = Color.FromArgb(248, 190, 215);        // #F8BED7
        public static readonly Color PrimaryPinkHover = Color.FromArgb(242, 166, 200);   // #F2A6C8
        public static readonly Color PrimaryPinkPressed = Color.FromArgb(234, 143, 184); // #EA8FB8
        public static readonly Color PrimaryPinkBorder = Color.FromArgb(232, 154, 190);  // #E89ABE

        public static readonly Color BgForm = Color.FromArgb(255, 246, 250);             // #FFF6FA
        public static readonly Color BgCard = Color.FromArgb(255, 255, 255);             // #FFFFFF
        public static readonly Color BorderCard = Color.FromArgb(242, 210, 224);         // #F2D2E0

        public static readonly Color TextPrimary = Color.FromArgb(53, 25, 38);           // #351926
        public static readonly Color TextSecondary = Color.FromArgb(122, 86, 104);       // #7A5668
        public static readonly Color TextAccent = Color.FromArgb(174, 62, 114);          // #AE3E72
        public static readonly Color TextSuccess = Color.FromArgb(30, 126, 72);          // #1E7E48
        public static readonly Color TextError = Color.FromArgb(180, 35, 60);            // #B4233C

        public static readonly Color BtnSecondaryBg = Color.FromArgb(255, 255, 255);
        public static readonly Color BtnSecondaryHover = Color.FromArgb(255, 240, 246);
        public static readonly Color BtnSecondaryPressed = Color.FromArgb(252, 226, 238);
        public static readonly Color BtnSecondaryBorder = Color.FromArgb(236, 197, 215);

        public static readonly Color PillInactiveBg = Color.FromArgb(252, 238, 244);
        public static readonly Color PillDoneBg = Color.FromArgb(230, 247, 236);
        public static readonly Color PillDoneBorder = Color.FromArgb(170, 224, 190);
        public static readonly Color InfoBannerBg = Color.FromArgb(253, 238, 245);

        public static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            if (d > bounds.Width) d = bounds.Width;
            if (d > bounds.Height) d = bounds.Height;
            if (d <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal static class NativeCursorHelper
    {
        public const int WM_SETCURSOR = 0x0020;
        public const int IDC_HAND = 32649;

        [DllImport("user32.dll")]
        public static extern IntPtr LoadCursor(IntPtr hInstance, int lpCursorName);

        [DllImport("user32.dll")]
        public static extern IntPtr SetCursor(IntPtr hCursor);

        public static bool ApplySystemHandCursor()
        {
            IntPtr hCursor = LoadCursor(IntPtr.Zero, IDC_HAND);
            if (hCursor != IntPtr.Zero)
            {
                SetCursor(hCursor);
                return true;
            }
            return false;
        }
    }

    internal class SetupButton : Control
    {
        private bool _hovered;
        private bool _pressed;
        private bool _isPrimary;
        private int _radius = 11;

        public bool IsPrimary
        {
            get { return _isPrimary; }
            set { _isPrimary = value; Invalidate(); }
        }

        public int CornerRadius
        {
            get { return _radius; }
            set { _radius = value; Invalidate(); }
        }

        public SetupButton()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            Size = new Size(124, 38);
            TabStop = true;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeCursorHelper.WM_SETCURSOR && Enabled)
            {
                if (NativeCursorHelper.ApplySystemHandCursor())
                {
                    m.Result = (IntPtr)1;
                    return;
                }
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                _pressed = true;
                Focus();
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_pressed)
            {
                _pressed = false;
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color bg;
            Color border;
            Color fg;

            if (!Enabled)
            {
                bg = Color.FromArgb(245, 236, 240);
                border = Color.FromArgb(232, 218, 225);
                fg = Color.FromArgb(175, 155, 165);
            }
            else if (_isPrimary)
            {
                bg = _pressed ? SetupTheme.PrimaryPinkPressed : (_hovered ? SetupTheme.PrimaryPinkHover : SetupTheme.PrimaryPink);
                border = SetupTheme.PrimaryPinkBorder;
                fg = SetupTheme.TextPrimary;
            }
            else
            {
                bg = _pressed ? SetupTheme.BtnSecondaryPressed : (_hovered ? SetupTheme.BtnSecondaryHover : SetupTheme.BtnSecondaryBg);
                border = SetupTheme.BtnSecondaryBorder;
                fg = SetupTheme.TextPrimary;
            }

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = SetupTheme.CreateRoundedRect(rect, _radius))
            using (SolidBrush fill = new SolidBrush(bg))
            using (Pen pen = new Pen(border, 1.2f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                ClientRectangle,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    internal class RoundedCard : Panel
    {
        public Color CardBackColor { get; set; }
        public Color BorderColor { get; set; }
        public int CornerRadius { get; set; }

        public RoundedCard()
        {
            CardBackColor = SetupTheme.BgCard;
            BorderColor = SetupTheme.BorderCard;
            CornerRadius = 14;
            BackColor = Color.Transparent;
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = SetupTheme.CreateRoundedRect(rect, CornerRadius))
            using (SolidBrush fill = new SolidBrush(CardBackColor))
            using (Pen pen = new Pen(BorderColor, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
        }
    }

    internal class RoundedProgressBar : Control
    {
        private int _value;
        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(0, Math.Min(100, value));
                if (_value != clamped)
                {
                    _value = clamped;
                    Invalidate();
                }
            }
        }

        public RoundedProgressBar()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            Size = new Size(400, 18);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle track = new Rectangle(0, 0, Width - 1, Height - 1);
            int radius = Height / 2;

            using (GraphicsPath trackPath = SetupTheme.CreateRoundedRect(track, radius))
            using (SolidBrush trackBrush = new SolidBrush(Color.FromArgb(250, 232, 240)))
            using (Pen trackPen = new Pen(SetupTheme.BorderCard, 1f))
            {
                g.FillPath(trackBrush, trackPath);

                if (_value > 0)
                {
                    int fillW = (int)Math.Round((Width - 2) * (_value / 100.0));
                    if (fillW < Height) fillW = Math.Min(Width - 2, Height);
                    Rectangle fillRect = new Rectangle(1, 1, fillW, Height - 3);
                    using (GraphicsPath fillPath = SetupTheme.CreateRoundedRect(fillRect, Math.Max(4, (Height - 2) / 2)))
                    using (LinearGradientBrush fillBrush = new LinearGradientBrush(
                        fillRect,
                        Color.FromArgb(248, 190, 215),
                        Color.FromArgb(236, 138, 182),
                        LinearGradientMode.Horizontal))
                    {
                        g.SetClip(trackPath);
                        g.FillPath(fillBrush, fillPath);
                        g.ResetClip();
                    }
                }

                g.DrawPath(trackPen, trackPath);
            }
        }
    }

    internal class HandCheckBox : CheckBox
    {
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeCursorHelper.WM_SETCURSOR && Enabled)
            {
                if (NativeCursorHelper.ApplySystemHandCursor())
                {
                    m.Result = (IntPtr)1;
                    return;
                }
            }
            base.WndProc(ref m);
        }
    }

    internal sealed class InstallOptions
    {
        public string InstallDir;
        public bool CreateStartMenuAndUninstall;
        public bool CreateDesktopShortcut;
        public bool EnableStartup;
    }

    internal static class InstallerEngine
    {
        public const string AppVersion = "1.3.0";
        public const string ResourceName = "RandomCursor.exe";
        public const string LicenseResourceName = "LICENSE";
        private const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\RandomCursor";
        private const string StartupApprovedRegPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

        public static string DefaultInstallDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    Path.Combine("Programs", "RandomCursor"));
            }
        }

        public static string GetExistingInstallDir()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallRegPath))
                {
                    if (key != null)
                    {
                        string loc = key.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrEmpty(loc) && Directory.Exists(loc))
                        {
                            return loc.TrimEnd('\\');
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static long GetEmbeddedPayloadSize()
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName))
            {
                return s != null ? s.Length : 0;
            }
        }

        public static string ValidateTargetDirectory(string rawPath, out string normalizedPath)
        {
            normalizedPath = "";
            if (string.IsNullOrEmpty(rawPath) || rawPath.Trim().Length == 0)
            {
                return "Vui lòng nhập hoặc chọn thư mục cài đặt.";
            }

            try
            {
                string trimmed = rawPath.Trim();
                if (trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                {
                    return "Đường dẫn chứa ký tự không hợp lệ.";
                }
                if (!Path.IsPathRooted(trimmed))
                {
                    return "Vui lòng nhập đường dẫn đầy đủ (ví dụ: D:\\RandomCursor).";
                }
                normalizedPath = Path.GetFullPath(trimmed).TrimEnd('\\');
                string root = Path.GetPathRoot(normalizedPath);
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
                {
                    return "Ổ đĩa đích không tồn tại: " + root;
                }
                if (normalizedPath.Equals(root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                {
                    return "Không nên cài trực tiếp vào thư mục gốc ổ đĩa. Hãy chọn một thư mục con (ví dụ: " + root + "RandomCursor).";
                }
                return null;
            }
            catch (Exception ex)
            {
                return "Đường dẫn không hợp lệ: " + ex.Message;
            }
        }

        public static string CheckWritePermission(string targetDir)
        {
            try
            {
                string probeDir = targetDir;
                while (!string.IsNullOrEmpty(probeDir) && !Directory.Exists(probeDir))
                {
                    probeDir = Path.GetDirectoryName(probeDir);
                }
                if (string.IsNullOrEmpty(probeDir))
                {
                    return "Không tìm thấy thư mục cha hợp lệ để kiểm tra quyền ghi.";
                }

                string probeFile = Path.Combine(probeDir, ".rc_setup_probe_" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(probeFile, "ok");
                File.Delete(probeFile);
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return "Thư mục này yêu cầu quyền Quản trị viên (Administrator).\n\nBạn có thể chọn thư mục khác (ví dụ: " + DefaultInstallDir + " hoặc D:\\RandomCursor), hoặc bấm chuột phải vào trình cài đặt và chọn 'Run as administrator'.";
            }
            catch (Exception ex)
            {
                return "Không thể ghi vào thư mục đã chọn: " + ex.Message;
            }
        }

        public static Process[] FindRunningTargetInstances(string targetExePath)
        {
            var matches = new System.Collections.Generic.List<Process>();
            try
            {
                foreach (Process p in Process.GetProcessesByName("RandomCursor"))
                {
                    try
                    {
                        string path = p.MainModule != null ? p.MainModule.FileName : null;
                        if (!string.IsNullOrEmpty(path) &&
                            path.Equals(targetExePath, StringComparison.OrdinalIgnoreCase))
                        {
                            matches.Add(p);
                        }
                        else
                        {
                            p.Dispose();
                        }
                    }
                    catch
                    {
                        p.Dispose();
                    }
                }
            }
            catch
            {
            }
            return matches.ToArray();
        }

        public static void CloseProcesses(Process[] procs)
        {
            if (procs == null) return;
            foreach (Process p in procs)
            {
                try
                {
                    if (!p.HasExited)
                    {
                        p.CloseMainWindow();
                        if (!p.WaitForExit(2500))
                        {
                            p.Kill();
                            p.WaitForExit(2000);
                        }
                    }
                }
                catch
                {
                }
                finally
                {
                    p.Dispose();
                }
            }
        }

        public static string Install(InstallOptions opts, Action<int, string> onProgress)
        {
            if (onProgress == null) onProgress = delegate { };

            string targetDir = opts.InstallDir;
            string targetExe = Path.Combine(targetDir, "RandomCursor.exe");

            onProgress(15, "Tạo thư mục riêng cho ứng dụng: " + targetDir);
            Directory.CreateDirectory(targetDir);

            string cursorsDir = Path.Combine(targetDir, "Cursors");
            onProgress(25, "Tạo thư mục lưu bộ con trỏ mặc định: " + cursorsDir);
            Directory.CreateDirectory(cursorsDir);

            onProgress(40, "Giải nén RandomCursor.exe...");
            using (Stream resStream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName))
            {
                if (resStream == null)
                {
                    throw new InvalidOperationException("Không tìm thấy gói RandomCursor.exe nhúng bên trong trình cài đặt.");
                }
                using (FileStream fs = new FileStream(targetExe, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    resStream.CopyTo(fs);
                }
            }

            onProgress(50, "Tạo tệp hướng dẫn (README.txt) và giấy phép (LICENSE.txt)...");
            WriteBundledDocs(targetDir);

            // Pre-initialize config.ini only for fresh installs so upgrades keep user settings
            onProgress(60, "Khởi tạo tệp cấu hình (config.ini)...");
            string configPath = Path.Combine(targetDir, "config.ini");
            if (!File.Exists(configPath))
            {
                var sb = new StringBuilder();
                sb.AppendLine("# User-chosen folder containing cursor subfolders");
                sb.AppendLine("CursorFolder=" + cursorsDir);
                sb.AppendLine();
                sb.AppendLine("# Avoid picking the exact same cursor scheme twice in a row (true / false)");
                sb.AppendLine("AvoidRepeat=true");
                sb.AppendLine();
                sb.AppendLine("# Automatically skip built-in Windows default cursor schemes (true / false)");
                sb.AppendLine("SkipDefaultSchemes=true");
                sb.AppendLine();
                sb.AppendLine("# Optional: only pick from these schemes (comma-separated)");
                sb.AppendLine("IncludeSchemes=");
                sb.AppendLine();
                sb.AppendLine("# Optional: skip these schemes when randomizing (comma-separated)");
                sb.AppendLine("ExcludeSchemes=");
                sb.AppendLine();
                sb.AppendLine("# Internal flag: whether first-run startup prompt was already shown (true / false)");
                sb.AppendLine("StartupPrompted=true");
                File.WriteAllText(configPath, sb.ToString(), Encoding.UTF8);
            }

            if (opts.CreateStartMenuAndUninstall)
            {
                onProgress(70, "Tạo lối tắt Start Menu & đăng ký trong Windows Installed Apps...");
                string smPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "RandomCursor.lnk");
                CreateShortcut(smPath, targetExe, "", targetDir, "Quản lý và đổi ngẫu nhiên con trỏ chuột Windows");
                RegisterUninstallEntry(targetExe, targetDir);
            }

            if (opts.CreateDesktopShortcut)
            {
                onProgress(82, "Tạo lối tắt ngoài màn hình nền (Desktop)...");
                string deskPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    "RandomCursor.lnk");
                CreateShortcut(deskPath, targetExe, "", targetDir, "Quản lý và đổi ngẫu nhiên con trỏ chuột Windows");
            }

            if (opts.EnableStartup)
            {
                onProgress(92, "Bật tự động đổi con trỏ khi khởi động Windows...");
                string startupPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                    "RandomCursor.lnk");
                CreateShortcut(startupPath, targetExe, "--silent", targetDir, "Randomly pick a mouse cursor on Windows startup");
                ClearStartupApprovedFlag();
            }

            onProgress(100, "Cài đặt hoàn tất!");
            return targetExe;
        }

        private static void WriteBundledDocs(string targetDir)
        {
            string readmePath = Path.Combine(targetDir, "README.txt");
            var sb = new StringBuilder();
            sb.AppendLine("RandomCursor v" + AppVersion);
            sb.AppendLine("===================");
            sb.AppendLine();
            sb.AppendLine("Huong dan su dung nhanh:");
            sb.AppendLine("  1. Mo RandomCursor tu Start Menu, Desktop hoac file RandomCursor.exe trong thu muc nay.");
            sb.AppendLine("  2. Cho cac bo con tro chuot (.zip hoac thu muc) vao thu muc 'Cursors' hoac nhan 'Chon thu muc...' de doi thu muc khac.");
            sb.AppendLine("  3. Keo tha file .zip / thu muc / .inf / .crs truc tiep vao cua so app de nhap nhanh.");
            sb.AppendLine("  4. Nhan F5 (hoac nut Lam moi) sau khi them con tro moi.");
            sb.AppendLine("  5. Bat cong tac 'Tu doi khi mo may' de tu dong random con tro moi lan khoi dong Windows.");
            sb.AppendLine();
            sb.AppendLine("Go cai dat:");
            sb.AppendLine("  Mo Windows Settings -> Apps -> Installed apps -> RandomCursor -> Uninstall");
            sb.AppendLine("  (hoac chay: RandomCursor.exe --uninstall)");
            sb.AppendLine();
            sb.AppendLine("Trang chu & cap nhat: https://github.com/HanzakiYuri/RandomCursor");
            File.WriteAllText(readmePath, sb.ToString(), Encoding.UTF8);

            using (Stream licStream = Assembly.GetExecutingAssembly().GetManifestResourceStream(LicenseResourceName))
            {
                if (licStream != null)
                {
                    string licPath = Path.Combine(targetDir, "LICENSE.txt");
                    using (FileStream fs = new FileStream(licPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        licStream.CopyTo(fs);
                    }
                }
            }
        }

        private static void CreateShortcut(string lnkPath, string targetExe, string arguments, string workingDir, string description)
        {
            Type wshType = Type.GetTypeFromProgID("WScript.Shell");
            object wsh = Activator.CreateInstance(wshType);
            object sc = wshType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, wsh, new object[] { lnkPath });
            Type scType = sc.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { targetExe });
            if (!string.IsNullOrEmpty(arguments))
            {
                scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { arguments });
            }
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workingDir });
            scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { targetExe + ",0" });
            scType.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { description });
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }

        private static void RegisterUninstallEntry(string exePath, string installDir)
        {
            int sizeKb = 120;
            try { sizeKb = Math.Max(64, (int)(new FileInfo(exePath).Length / 1024)); } catch { }

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallRegPath))
            {
                if (key != null)
                {
                    key.SetValue("DisplayName", "RandomCursor", RegistryValueKind.String);
                    key.SetValue("DisplayVersion", AppVersion, RegistryValueKind.String);
                    key.SetValue("Publisher", "RandomCursor", RegistryValueKind.String);
                    key.SetValue("DisplayIcon", exePath + ",0", RegistryValueKind.String);
                    key.SetValue("InstallLocation", installDir.TrimEnd('\\'), RegistryValueKind.String);
                    key.SetValue("UninstallString", "\"" + exePath + "\" --uninstall", RegistryValueKind.String);
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    key.SetValue("EstimatedSize", sizeKb, RegistryValueKind.DWord);
                }
            }
        }

        private static void ClearStartupApprovedFlag()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupApprovedRegPath, true))
                {
                    if (key != null && key.GetValue("RandomCursor.lnk") != null)
                    {
                        key.DeleteValue("RandomCursor.lnk", false);
                    }
                }
            }
            catch
            {
            }
        }
    }

    internal class SetupForm : Form
    {
        private int _step = 0; // 0 = Welcome, 1 = Location & Options, 2 = Installing / Done
        private bool _isInstalling;
        private bool _installSucceeded;
        private string _installedExePath;

        // Header controls
        private PictureBox _picIcon;
        private Label _lblHeaderTitle;
        private Label _lblHeaderSub;
        private Panel _pnlSteps;

        // Pages
        private Panel _pageWelcome;
        private Panel _pageOptions;
        private Panel _pageProgress;

        // Page 1 controls
        private Label _lblExistingInfo;

        // Page 2 controls
        private TextBox _txtPath;
        private Label _lblDiskInfo;
        private HandCheckBox _chkStartMenu;
        private HandCheckBox _chkDesktop;
        private HandCheckBox _chkStartup;

        // Page 3 controls
        private Label _lblProgressStatus;
        private RoundedProgressBar _progressBar;
        private TextBox _txtLog;
        private HandCheckBox _chkLaunchAfter;

        // Footer controls
        private SetupButton _btnBack;
        private SetupButton _btnCancel;
        private SetupButton _btnOpenFolder;
        private SetupButton _btnNext;

        public SetupForm()
        {
            Text = "Cài đặt RandomCursor " + InstallerEngine.AppVersion;
            ClientSize = new Size(580, 468);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = SetupTheme.BgForm;
            Font = new Font("Segoe UI", 9.5f);

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            }
            catch
            {
            }

            BuildHeader();
            BuildFooter();
            BuildPageWelcome();
            BuildPageOptions();
            BuildPageProgress();

            GoToStep(0);
        }

        private void BuildHeader()
        {
            var header = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(ClientSize.Width, 96),
                BackColor = SetupTheme.BgCard
            };
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(SetupTheme.BorderCard, 1f))
                {
                    e.Graphics.DrawLine(p, 0, header.Height - 1, header.Width, header.Height - 1);
                }
            };

            _picIcon = new PictureBox
            {
                Location = new Point(22, 16),
                Size = new Size(42, 42),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent
            };
            if (Icon != null)
            {
                _picIcon.Image = Icon.ToBitmap();
            }

            _lblHeaderTitle = new Label
            {
                Location = new Point(74, 14),
                Size = new Size(480, 26),
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = SetupTheme.TextPrimary,
                BackColor = Color.Transparent
            };

            _lblHeaderSub = new Label
            {
                Location = new Point(75, 40),
                Size = new Size(480, 20),
                Font = new Font("Segoe UI", 9f),
                ForeColor = SetupTheme.TextSecondary,
                BackColor = Color.Transparent
            };

            _pnlSteps = new Panel
            {
                Location = new Point(22, 66),
                Size = new Size(536, 24),
                BackColor = Color.Transparent
            };
            _pnlSteps.Paint += PaintStepPills;

            header.Controls.Add(_picIcon);
            header.Controls.Add(_lblHeaderTitle);
            header.Controls.Add(_lblHeaderSub);
            header.Controls.Add(_pnlSteps);
            Controls.Add(header);
        }

        private void PaintStepPills(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            string[] labels = new string[] { "1. Xác nhận", "2. Vị trí & Tùy chọn", "3. Cài đặt" };
            int x = 0;
            using (Font pillFont = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            {
                for (int i = 0; i < labels.Length; i++)
                {
                    bool done = (i < _step) || (i == 2 && _installSucceeded);
                    bool active = (i == _step) && !done;
                    string text = done ? ("✓ " + labels[i].Substring(3)) : labels[i];
                    Size sz = TextRenderer.MeasureText(text, pillFont);
                    int w = sz.Width + 16;
                    Rectangle r = new Rectangle(x, 1, w, 21);

                    Color bg = done ? SetupTheme.PillDoneBg : (active ? SetupTheme.PrimaryPink : SetupTheme.PillInactiveBg);
                    Color border = done ? SetupTheme.PillDoneBorder : (active ? SetupTheme.PrimaryPinkBorder : SetupTheme.BorderCard);
                    Color fg = done ? SetupTheme.TextSuccess : (active ? SetupTheme.TextPrimary : SetupTheme.TextSecondary);

                    using (GraphicsPath path = SetupTheme.CreateRoundedRect(r, 10))
                    using (SolidBrush br = new SolidBrush(bg))
                    using (Pen pen = new Pen(border, 1f))
                    {
                        g.FillPath(br, path);
                        g.DrawPath(pen, path);
                    }
                    TextRenderer.DrawText(g, text, pillFont, r, fg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

                    x += w + 8;
                    if (i < labels.Length - 1)
                    {
                        TextRenderer.DrawText(g, "›", pillFont, new Rectangle(x - 4, 0, 12, 22), SetupTheme.TextSecondary,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                        x += 12;
                    }
                }
            }
        }

        private void BuildFooter()
        {
            var footer = new Panel
            {
                Location = new Point(0, ClientSize.Height - 66),
                Size = new Size(ClientSize.Width, 66),
                BackColor = SetupTheme.BgCard
            };
            footer.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(SetupTheme.BorderCard, 1f))
                {
                    e.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
                }
            };

            _btnBack = new SetupButton
            {
                Text = "←  Quay lại",
                Location = new Point(22, 14),
                Size = new Size(110, 38),
                IsPrimary = false
            };
            _btnBack.Click += delegate { if (!_isInstalling && _step > 0) GoToStep(_step - 1); };

            _btnOpenFolder = new SetupButton
            {
                Text = "Mở thư mục",
                Location = new Point(22, 14),
                Size = new Size(122, 38),
                IsPrimary = false,
                Visible = false
            };
            _btnOpenFolder.Click += delegate
            {
                if (!string.IsNullOrEmpty(_installedExePath))
                {
                    string dir = Path.GetDirectoryName(_installedExePath);
                    if (Directory.Exists(dir))
                    {
                        try { Process.Start("explorer.exe", dir); } catch { }
                    }
                }
            };

            _btnCancel = new SetupButton
            {
                Text = "Hủy",
                Location = new Point(ClientSize.Width - 268, 14),
                Size = new Size(96, 38),
                IsPrimary = false
            };
            _btnCancel.Click += delegate { Close(); };

            _btnNext = new SetupButton
            {
                Text = "Tiếp tục  →",
                Location = new Point(ClientSize.Width - 160, 14),
                Size = new Size(138, 38),
                IsPrimary = true
            };
            _btnNext.Click += OnNextClicked;

            footer.Controls.Add(_btnBack);
            footer.Controls.Add(_btnOpenFolder);
            footer.Controls.Add(_btnCancel);
            footer.Controls.Add(_btnNext);
            Controls.Add(footer);
        }

        private Panel CreatePageContainer()
        {
            return new Panel
            {
                Location = new Point(0, 96),
                Size = new Size(ClientSize.Width, ClientSize.Height - 96 - 66),
                BackColor = SetupTheme.BgForm,
                Visible = false
            };
        }

        private void BuildPageWelcome()
        {
            _pageWelcome = CreatePageContainer();

            var card = new RoundedCard
            {
                Location = new Point(22, 18),
                Size = new Size(536, 212)
            };

            var lblIntro = new Label
            {
                Location = new Point(20, 18),
                Size = new Size(496, 42),
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = SetupTheme.TextPrimary,
                Text = "Trình cài đặt sẽ tự động giải nén và thiết lập đầy đủ các tệp cần thiết của RandomCursor " + InstallerEngine.AppVersion + " vào một thư mục riêng do bạn chọn."
            };

            var lblBullets = new Label
            {
                Location = new Point(24, 68),
                Size = new Size(488, 130),
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = SetupTheme.TextSecondary,
                Text =
                    "•  Tự tạo thư mục riêng gồm: RandomCursor.exe, config.ini, thư mục Cursors\\\r\n" +
                    "•  Tự động đổi ngẫu nhiên con trỏ chuột mỗi khi khởi động Windows\r\n" +
                    "•  Chọn thư mục con trỏ tùy ý, kéo thả .zip / .inf / .crs, xem trước 17 con trỏ\r\n" +
                    "•  Gọn nhẹ (~160 KB), không cần quyền Admin, gỡ cài đặt sạch từ Settings"
            };

            card.Controls.Add(lblIntro);
            card.Controls.Add(lblBullets);
            _pageWelcome.Controls.Add(card);

            var infoBanner = new RoundedCard
            {
                Location = new Point(22, 240),
                Size = new Size(536, 48),
                CardBackColor = SetupTheme.InfoBannerBg,
                BorderColor = SetupTheme.PrimaryPinkBorder,
                CornerRadius = 11
            };

            string existing = InstallerEngine.GetExistingInstallDir();
            _lblExistingInfo = new Label
            {
                Location = new Point(14, 7),
                Size = new Size(508, 34),
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = SetupTheme.TextAccent,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = existing != null
                    ? ("Phát hiện bản cài đặt trước tại: " + existing + " (bạn có thể cập nhật đè hoặc chọn thư mục mới).")
                    : "Nhấn \"Tiếp tục\" để chọn thư mục cài đặt và tùy chỉnh lối tắt."
            };
            infoBanner.Controls.Add(_lblExistingInfo);
            _pageWelcome.Controls.Add(infoBanner);

            Controls.Add(_pageWelcome);
        }

        private void BuildPageOptions()
        {
            _pageOptions = CreatePageContainer();

            // Card 1: Destination folder
            var cardPath = new RoundedCard
            {
                Location = new Point(22, 16),
                Size = new Size(536, 114)
            };

            var lblDirTitle = new Label
            {
                Location = new Point(18, 14),
                Size = new Size(400, 20),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = SetupTheme.TextPrimary,
                Text = "Thư mục cài đặt (nơi lưu file ứng dụng)"
            };

            string initialDir = InstallerEngine.GetExistingInstallDir() ?? InstallerEngine.DefaultInstallDir;

            var txtBorder = new RoundedCard
            {
                Location = new Point(18, 40),
                Size = new Size(396, 36),
                CardBackColor = Color.White,
                BorderColor = SetupTheme.BtnSecondaryBorder,
                CornerRadius = 9
            };

            _txtPath = new TextBox
            {
                Location = new Point(10, 8),
                Size = new Size(376, 22),
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = SetupTheme.TextPrimary,
                BackColor = Color.White,
                Text = initialDir
            };
            _txtPath.TextChanged += delegate { UpdateDiskInfo(); };
            txtBorder.Controls.Add(_txtPath);

            var btnBrowse = new SetupButton
            {
                Text = "Duyệt...",
                Location = new Point(422, 40),
                Size = new Size(96, 36),
                CornerRadius = 9,
                IsPrimary = false
            };
            btnBrowse.Click += OnBrowseClicked;

            _lblDiskInfo = new Label
            {
                Location = new Point(18, 84),
                Size = new Size(500, 20),
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = SetupTheme.TextSecondary
            };

            cardPath.Controls.Add(lblDirTitle);
            cardPath.Controls.Add(txtBorder);
            cardPath.Controls.Add(btnBrowse);
            cardPath.Controls.Add(_lblDiskInfo);
            _pageOptions.Controls.Add(cardPath);

            // Card 2: Shortcuts & Startup options
            var cardOpts = new RoundedCard
            {
                Location = new Point(22, 142),
                Size = new Size(536, 146)
            };

            var lblOptsTitle = new Label
            {
                Location = new Point(18, 14),
                Size = new Size(400, 20),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = SetupTheme.TextPrimary,
                Text = "Tùy chọn cài đặt"
            };

            _chkStartMenu = new HandCheckBox
            {
                Location = new Point(20, 42),
                Size = new Size(496, 26),
                Checked = true,
                ForeColor = SetupTheme.TextPrimary,
                Text = "Tạo lối tắt trong Start Menu && đăng ký Windows Installed Apps"
            };

            _chkDesktop = new HandCheckBox
            {
                Location = new Point(20, 72),
                Size = new Size(496, 26),
                Checked = true,
                ForeColor = SetupTheme.TextPrimary,
                Text = "Tạo lối tắt ngoài màn hình nền (Desktop)"
            };

            _chkStartup = new HandCheckBox
            {
                Location = new Point(20, 102),
                Size = new Size(496, 26),
                Checked = true,
                ForeColor = SetupTheme.TextPrimary,
                Text = "Tự động đổi ngẫu nhiên con trỏ chuột mỗi khi mở Windows"
            };

            cardOpts.Controls.Add(lblOptsTitle);
            cardOpts.Controls.Add(_chkStartMenu);
            cardOpts.Controls.Add(_chkDesktop);
            cardOpts.Controls.Add(_chkStartup);
            _pageOptions.Controls.Add(cardOpts);

            Controls.Add(_pageOptions);
            UpdateDiskInfo();
        }

        private void BuildPageProgress()
        {
            _pageProgress = CreatePageContainer();

            var card = new RoundedCard
            {
                Location = new Point(22, 16),
                Size = new Size(536, 234)
            };

            _lblProgressStatus = new Label
            {
                Location = new Point(20, 16),
                Size = new Size(496, 24),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = SetupTheme.TextPrimary,
                Text = "Chuẩn bị cài đặt..."
            };

            _progressBar = new RoundedProgressBar
            {
                Location = new Point(20, 46),
                Size = new Size(496, 18),
                Value = 0
            };

            _txtLog = new TextBox
            {
                Location = new Point(20, 76),
                Size = new Size(496, 140),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(255, 250, 252),
                ForeColor = SetupTheme.TextSecondary,
                Font = new Font("Consolas", 8.8f)
            };

            card.Controls.Add(_lblProgressStatus);
            card.Controls.Add(_progressBar);
            card.Controls.Add(_txtLog);
            _pageProgress.Controls.Add(card);

            _chkLaunchAfter = new HandCheckBox
            {
                Location = new Point(28, 260),
                Size = new Size(420, 28),
                Checked = true,
                Visible = false,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = SetupTheme.TextPrimary,
                Text = "Mở RandomCursor ngay sau khi hoàn tất"
            };
            _pageProgress.Controls.Add(_chkLaunchAfter);

            Controls.Add(_pageProgress);
        }

        private void UpdateDiskInfo()
        {
            long payloadBytes = InstallerEngine.GetEmbeddedPayloadSize();
            double needKb = Math.Max(100, Math.Ceiling(payloadBytes / 1024.0));
            string path = _txtPath != null ? _txtPath.Text.Trim() : "";

            try
            {
                if (path.Length >= 2 && Path.IsPathRooted(path))
                {
                    string root = Path.GetPathRoot(path);
                    if (!string.IsNullOrEmpty(root) && root.Length >= 2 && root[1] == ':')
                    {
                        var drive = new DriveInfo(root.Substring(0, 1));
                        if (drive.IsReady)
                        {
                            double freeGb = drive.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                            _lblDiskInfo.ForeColor = SetupTheme.TextSecondary;
                            _lblDiskInfo.Text = string.Format("Dung lượng cần thiết: ~{0:0} KB   •   Ổ đĩa {1} còn trống: {2:0.0} GB",
                                needKb, drive.Name.TrimEnd('\\'), freeGb);
                            return;
                        }
                    }
                }
            }
            catch
            {
            }

            _lblDiskInfo.ForeColor = SetupTheme.TextSecondary;
            _lblDiskInfo.Text = string.Format("Dung lượng cần thiết: ~{0:0} KB", needKb);
        }

        private void OnBrowseClicked(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Chọn thư mục để cài đặt RandomCursor";
                dlg.ShowNewFolderButton = true;
                try
                {
                    string cur = _txtPath.Text.Trim();
                    while (!string.IsNullOrEmpty(cur) && !Directory.Exists(cur))
                    {
                        cur = Path.GetDirectoryName(cur);
                    }
                    if (!string.IsNullOrEmpty(cur) && Directory.Exists(cur))
                    {
                        dlg.SelectedPath = cur;
                    }
                }
                catch
                {
                }

                if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                {
                    string picked = dlg.SelectedPath.TrimEnd('\\');
                    string leaf = Path.GetFileName(picked);
                    if (!string.Equals(leaf, "RandomCursor", StringComparison.OrdinalIgnoreCase) &&
                        !File.Exists(Path.Combine(picked, "RandomCursor.exe")))
                    {
                        picked = Path.Combine(picked, "RandomCursor");
                    }
                    _txtPath.Text = picked;
                }
            }
        }

        private void GoToStep(int step)
        {
            _step = step;
            _pageWelcome.Visible = (step == 0);
            _pageOptions.Visible = (step == 1);
            _pageProgress.Visible = (step == 2);

            if (step == 0)
            {
                _lblHeaderTitle.Text = "Cài đặt RandomCursor";
                _lblHeaderSub.Text = "Phiên bản " + InstallerEngine.AppVersion + " • Xác nhận trước khi cài đặt";
                _btnBack.Visible = false;
                _btnOpenFolder.Visible = false;
                _btnCancel.Visible = true;
                _btnCancel.Enabled = true;
                _btnNext.Text = "Tiếp tục  →";
                _btnNext.Enabled = true;
            }
            else if (step == 1)
            {
                _lblHeaderTitle.Text = "Chọn vị trí lưu file & Tùy chọn";
                _lblHeaderSub.Text = "Tùy chỉnh thư mục cài đặt và lối tắt theo ý bạn";
                _btnBack.Visible = true;
                _btnBack.Enabled = true;
                _btnOpenFolder.Visible = false;
                _btnCancel.Visible = true;
                _btnCancel.Enabled = true;
                _btnNext.Text = "Cài đặt ngay";
                _btnNext.Enabled = true;
            }
            else
            {
                _lblHeaderTitle.Text = _installSucceeded ? "Cài đặt hoàn tất!" : "Đang cài đặt RandomCursor...";
                _lblHeaderSub.Text = _installSucceeded
                    ? ("RandomCursor " + InstallerEngine.AppVersion + " đã sẵn sàng sử dụng")
                    : "Vui lòng đợi trong giây lát";
            }

            _pnlSteps.Invalidate();
        }

        private void OnNextClicked(object sender, EventArgs e)
        {
            if (_isInstalling) return;

            if (_step == 0)
            {
                GoToStep(1);
                return;
            }

            if (_step == 1)
            {
                StartInstallation();
                return;
            }

            if (_step == 2 && !_installSucceeded)
            {
                StartInstallation();
                return;
            }

            if (_step == 2 && _installSucceeded)
            {
                if (_chkLaunchAfter.Checked && !string.IsNullOrEmpty(_installedExePath) && File.Exists(_installedExePath))
                {
                    try
                    {
                        var psi = new ProcessStartInfo
                        {
                            FileName = _installedExePath,
                            WorkingDirectory = Path.GetDirectoryName(_installedExePath),
                            UseShellExecute = true
                        };
                        Process.Start(psi);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, "Không thể mở RandomCursor: " + ex.Message, "Thông báo",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
                Close();
            }
        }

        private void StartInstallation()
        {
            string targetDir;
            string pathError = InstallerEngine.ValidateTargetDirectory(_txtPath.Text, out targetDir);
            if (pathError != null)
            {
                MessageBox.Show(this, pathError, "Thư mục không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtPath.Focus();
                return;
            }

            string permError = InstallerEngine.CheckWritePermission(targetDir);
            if (permError != null)
            {
                MessageBox.Show(this, permError, "Không đủ quyền ghi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string targetExe = Path.Combine(targetDir, "RandomCursor.exe");
            Process[] running = InstallerEngine.FindRunningTargetInstances(targetExe);
            if (running.Length > 0)
            {
                DialogResult dr = MessageBox.Show(
                    this,
                    "RandomCursor hiện đang chạy tại thư mục đích.\nBạn có muốn đóng ứng dụng để trình cài đặt tiếp tục cập nhật không?",
                    "Ứng dụng đang chạy",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (dr != DialogResult.Yes)
                {
                    foreach (Process p in running) p.Dispose();
                    return;
                }
                InstallerEngine.CloseProcesses(running);
            }

            var opts = new InstallOptions
            {
                InstallDir = targetDir,
                CreateStartMenuAndUninstall = _chkStartMenu.Checked,
                CreateDesktopShortcut = _chkDesktop.Checked,
                EnableStartup = _chkStartup.Checked
            };

            _isInstalling = true;
            _installSucceeded = false;
            _txtLog.Clear();
            _progressBar.Value = 5;
            _chkLaunchAfter.Visible = false;
            _lblProgressStatus.ForeColor = SetupTheme.TextPrimary;
            _lblProgressStatus.Text = "Đang cài đặt...";

            GoToStep(2);
            _btnBack.Visible = false;
            _btnOpenFolder.Visible = false;
            _btnCancel.Enabled = false;
            _btnNext.Enabled = false;
            _btnNext.Text = "Đang cài đặt...";

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string exePath = InstallerEngine.Install(opts, delegate(int pct, string msg)
                    {
                        if (!IsDisposed)
                        {
                            BeginInvoke((MethodInvoker)delegate
                            {
                                _progressBar.Value = pct;
                                _lblProgressStatus.Text = msg;
                                _txtLog.AppendText("[" + pct + "%] " + msg + Environment.NewLine);
                            });
                        }
                    });

                    if (!IsDisposed)
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            _isInstalling = false;
                            _installSucceeded = true;
                            _installedExePath = exePath;
                            _lblProgressStatus.ForeColor = SetupTheme.TextSuccess;
                            _lblProgressStatus.Text = "Cài đặt hoàn tất tại: " + opts.InstallDir;
                            _txtLog.AppendText(Environment.NewLine + "✓ Đã cài đặt thành công: " + exePath + Environment.NewLine);
                            _chkLaunchAfter.Visible = true;
                            _btnCancel.Visible = false;
                            _btnOpenFolder.Visible = true;
                            _btnNext.Text = "Hoàn tất";
                            _btnNext.Enabled = true;
                            GoToStep(2);
                        });
                    }
                }
                catch (Exception ex)
                {
                    if (!IsDisposed)
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            _isInstalling = false;
                            _installSucceeded = false;
                            _lblHeaderTitle.Text = "Cài đặt gặp lỗi";
                            _lblHeaderSub.Text = "Bạn có thể quay lại để chọn thư mục khác và thử lại";
                            _lblProgressStatus.ForeColor = SetupTheme.TextError;
                            _lblProgressStatus.Text = "Lỗi: " + ex.Message;
                            _txtLog.AppendText(Environment.NewLine + "✗ LỖI: " + ex.Message + Environment.NewLine);
                            _btnBack.Visible = true;
                            _btnBack.Enabled = true;
                            _btnCancel.Visible = true;
                            _btnCancel.Enabled = true;
                            _btnNext.Text = "Thử lại";
                            _btnNext.Enabled = true;
                            _pnlSteps.Invalidate();
                        });
                    }
                }
            });
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_isInstalling)
            {
                e.Cancel = true;
                return;
            }
            base.OnFormClosing(e);
        }
    }

    internal static class SetupProgram
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // Automated verification mode: --test-extract <dir>
            if (args.Length >= 2 && args[0].Equals("--test-extract", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string targetDir;
                    string err = InstallerEngine.ValidateTargetDirectory(args[1], out targetDir);
                    if (err != null) { Console.Error.WriteLine(err); return 1; }
                    var opts = new InstallOptions
                    {
                        InstallDir = targetDir,
                        CreateStartMenuAndUninstall = false,
                        CreateDesktopShortcut = false,
                        EnableStartup = false
                    };
                    string exe = InstallerEngine.Install(opts, null);
                    Console.WriteLine("EXTRACTED=" + exe);
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex.ToString());
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
            return 0;
        }
    }
}
