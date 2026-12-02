using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Native
{
    public delegate bool EnumWindow(IntPtr window, IntPtr state);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindow callback, IntPtr state);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool PostMessage(IntPtr window, uint message, IntPtr parameter, IntPtr data);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr window, StringBuilder text, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr window, StringBuilder text, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string className, string title);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int process);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int length);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    public static List<IntPtr> Windows()
    {
        var windows = new List<IntPtr>();
        EnumWindows(delegate(IntPtr window, IntPtr state) { windows.Add(window); return true; }, IntPtr.Zero);
        return windows;
    }

    public static int Owner(IntPtr window)
    {
        int process;
        GetWindowThreadProcessId(window, out process);
        return process;
    }

    public static string ImagePath(int process)
    {
        const uint queryLimitedInformation = 0x1000;
        var handle = OpenProcess(queryLimitedInformation, false, process);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var path = new StringBuilder(1024);
            int length = path.Capacity;
            return QueryFullProcessImageName(handle, 0, path, ref length) ? path.ToString() : null;
        }
        finally { CloseHandle(handle); }
    }

    public static IntPtr FindTaskbar()
    {
        return FindWindow("Shell_TrayWnd", null);
    }
}

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        int owner;
        if (args.Length == 2 && int.TryParse(args[0], out owner))
        {
            Watch(owner, args[1]);
            return;
        }

        using (var singleInstance = new Mutex(false, @"Local\WaveDock"))
        {
            if (!AcquireInstance(singleInstance, 0))
            {
                // A login shortcut must never replace a version that is already open.
                if (args.Length != 0 || !CloseOlderInstance()) return;
                if (!AcquireInstance(singleInstance, 8000))
                {
                    MessageBox.Show("WaveDock cũ vẫn đang đóng. Hãy thử mở bản mới lại sau.", "WaveDock");
                    return;
                }
            }
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Dock(args.Length == 1 && args[0] == StartupSettings.LoginArgument));
            }
            finally { singleInstance.ReleaseMutex(); }
        }
    }

    static bool AcquireInstance(Mutex instance, int timeout)
    {
        try { return instance.WaitOne(timeout); }
        catch (AbandonedMutexException) { return true; }
    }

    static int ReleaseNumber(string executable)
    {
        string name = Path.GetFileNameWithoutExtension(executable);
        int version;
        if (string.Equals(name, "WaveDock", StringComparison.OrdinalIgnoreCase)) return 0;
        if (name != null && name.StartsWith("WaveDock-v", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(name.Substring(10), out version) && version > 0) return version;
        return -1;
    }

    static bool CloseOlderInstance()
    {
        int currentVersion = ReleaseNumber(Application.ExecutablePath);
        if (currentVersion <= 0) return false;

        var title = new StringBuilder(32);
        foreach (var window in Native.Windows())
        {
            if (Native.GetWindowText(window, title, title.Capacity) != 8 || title.ToString() != "WaveDock") continue;
            int olderVersion = ReleaseNumber(Native.ImagePath(Native.Owner(window)));
            if (olderVersion >= 0 && olderVersion < currentVersion)
                return Native.PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE
        }
        return false;
    }

    static void Watch(int owner, string channel)
    {
        IntPtr hidden = IntPtr.Zero;
        int explorer = 0;
        try
        {
            using (var parent = Process.GetProcessById(owner))
            using (var stop = EventWaitHandle.OpenExisting(channel + "-stop"))
            using (var pulse = EventWaitHandle.OpenExisting(channel + "-pulse"))
            using (var tray = EventWaitHandle.OpenExisting(channel + "-tray"))
            {
                var heartbeat = Stopwatch.StartNew();
                while (!parent.HasExited && !stop.WaitOne(500))
                {
                    if (pulse.WaitOne(0)) heartbeat.Restart();
                    if (heartbeat.ElapsedMilliseconds > 5000) break;
                    if (tray.WaitOne(0))
                    {
                        ShowTaskbar(hidden, explorer);
                        continue;
                    }
                    var window = Native.FindTaskbar();
                    if (window == IntPtr.Zero || !Native.IsWindowVisible(window)) continue;
                    int ownerId = Native.Owner(window);
                    if (Native.ShowWindowAsync(window, 0))
                    {
                        hidden = window;
                        explorer = ownerId;
                    }
                }
            }
        }
        finally
        {
            ShowTaskbar(hidden, explorer);
        }
    }
    static void ShowTaskbar(IntPtr hidden, int explorer)
    {
        if (hidden != IntPtr.Zero && hidden == Native.FindTaskbar() && Native.Owner(hidden) == explorer && !Native.IsWindowVisible(hidden))
            Native.ShowWindowAsync(hidden, 8);
    }
}

sealed partial class Dock : Form
{
    const int DockHeight = 42;
    const double GlassOpacity = 0.48;
    static readonly Color GlassKey = Color.FromArgb(234, 238, 243);
    const int DockButtonHeight = 36;
    const int DockIconSize = 26;
    static readonly string ExplorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
    static Color GlassSurface;
    static Color GlassInk;
    static Color GlassHover;
    static Color GlassPressed;
    static Color ActiveInk;
    static bool DarkPalette;
    int themeChoice;
    readonly GlassBackdrop backdrop;
    readonly DockButton gear = new DockButton();
    readonly Font gearFont = new Font("Segoe MDL2 Assets", 12);

    sealed class AppWindow
    {
        public IntPtr Handle;
        public int ProcessId;
        public string Title;
        public string Path;
    }

    readonly FlowLayoutPanel apps = new FlowLayoutPanel();
    readonly DockButton mode = new DockButton();
    readonly System.Windows.Forms.Timer edgeTimer = new System.Windows.Forms.Timer();
    readonly Stopwatch pointerDwell = new Stopwatch();
    bool autoHide = true;
    readonly StartupSettings startup;
    Stopwatch loginWait;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly List<string> pins = new List<string>();
    readonly Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<int, string> processPaths = new Dictionary<int, string>();
    readonly ToolTip tips = new ToolTip();
    readonly string pinFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WaveDock", "pins.txt");
    readonly int processId = Process.GetCurrentProcess().Id;
    Process watcher;
    EventWaitHandle stop, pulse, tray;
    List<AppWindow> windows = new List<AppWindow>();
    string layout;
    IntPtr foregroundApp;
    readonly HashSet<IntPtr> attentionWindows = new HashSet<IntPtr>();
    static readonly Color AttentionFill = Color.FromArgb(255, 216, 155);
    static readonly Color AttentionInk = Color.FromArgb(139, 67, 10);
    readonly Dictionary<string, int> appStates = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<Button, string> appButtons = new Dictionary<Button, string>();

    public Dock(bool login = false, StartupSettings startupSettings = null)
    {
        ReadThemeChoice();
        SetPalette(ResolveDarkPalette());
        startup = startupSettings ?? new StartupSettings(Application.ExecutablePath);
        Text = "WaveDock";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = GlassKey;
        TransparencyKey = GlassKey;
        ForeColor = GlassInk;
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(420, DockHeight);
        Padding = new Padding(8, 3, 8, 3);
        AutoScaleMode = AutoScaleMode.Dpi;
        KeyPreview = true;
        try
        {
            if (File.Exists(pinFile)) pins.AddRange(File.ReadAllLines(pinFile).Where(File.Exists));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        Configure(mode, "", 44);
        mode.FlatAppearance.BorderSize = 0;
        mode.OverlayPaint += DrawModeIcon;
        UpdateModeButton();
        mode.Dock = DockStyle.Right;
        mode.Click += delegate { Toggle(); };
        apps.Dock = DockStyle.Fill;
        apps.WrapContents = false;
        apps.AutoScroll = true;
        Configure(gear, "", 40);
        gear.Tag = "\uE713";
        gear.OverlayPaint += DrawSystemGlyph;
        gear.Font = gearFont;
        gear.Dock = DockStyle.Right;
        ConfigureBackgroundAppsMenu();
        gear.ContextMenuStrip = backgroundAppsMenu;
        gear.Click += delegate
        {
            if (systemBar != null && systemBar.Visible) systemBar.Hide();
            else ShowSystemBar();
            UpdateGear();
        };
        UpdateGear();
        Controls.Add(apps);
        Controls.Add(gear);
        Controls.Add(mode);
        backdrop = GlassBackdrop.Attach(this);
        var commands = new ContextMenuStrip();
        commands.Items.Add("Tìm ứng dụng", null, delegate { OpenLauncher(0); });
        commands.Items.Add("Cửa sổ đang mở", null, delegate { OpenLauncher(1); });
        commands.Items.Add("Công cụ Windows", null, delegate { OpenLauncher(2); });
        commands.Items.Add("Ghim ứng dụng...", null, delegate { Browse(); });
        var hideOption = new ToolStripMenuItem("Ghim Dock luôn hiện") { CheckOnClick = true };
        hideOption.CheckedChanged += delegate
        {
            autoHide = !hideOption.Checked;
            pointerDwell.Reset();
            edgeTimer.Enabled = autoHide && watcher != null;
            if (!autoHide) RevealDock();
        };
        commands.Items.Add(hideOption);
        var systemBarOption = new ToolStripMenuItem("Hiện nút điều khiển hệ thống") { Checked = true, CheckOnClick = true };
        systemBarOption.CheckedChanged += delegate
        {
            showSystemBar = systemBarOption.Checked;
            gear.Visible = showSystemBar;
            if (!showSystemBar)
            {
                if (trayAccess != null) SetTrayAccess(false);
                CloseSystemBar();
            }
            PlaceDock();
        };
        commands.Items.Add(systemBarOption);
        var themeMenu = new ToolStripMenuItem("Giao diện");
        string[] themes = { "Theo Windows", "Sáng", "Tối" };
        for (int i = 0; i < themes.Length; i++)
        {
            int choice = i;
            themeMenu.DropDownItems.Add(themes[i], null, delegate
            {
                themeChoice = choice;
                ApplyPalette();
                ApplyStartupChange(SaveThemeChoice);
            });
        }
        themeMenu.DropDownOpening += delegate
        {
            for (int i = 0; i < themes.Length; i++)
                ((ToolStripMenuItem)themeMenu.DropDownItems[i]).Checked = i == themeChoice;
        };
        commands.Items.Add(themeMenu);
        var launchAtLogin = new ToolStripMenuItem("Khởi động cùng Windows");
        launchAtLogin.Click += delegate { ApplyStartupChange(delegate { startup.LaunchAtLogin = !startup.LaunchAtLogin; }); };
        var autoDock = new ToolStripMenuItem("Tự bật Dock khi đăng nhập");
        autoDock.Click += delegate { ApplyStartupChange(delegate { startup.AutoDock = !startup.AutoDock; }); };
        commands.Items.Add(new ToolStripSeparator());
        commands.Items.Add(launchAtLogin);
        commands.Items.Add(autoDock);
        commands.Opening += delegate
        {
            ReportSettingsError(delegate
            {
                launchAtLogin.Checked = startup.LaunchAtLogin;
                autoDock.Checked = startup.AutoDock;
            });
        };
        commands.Items.Add("Về giao diện Windows", null, delegate { ReturnToWindows(); });
        commands.Items.Add("Thoát WaveDock", null, delegate { Close(); });
        ContextMenuStrip = commands;
        KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Escape && (watcher != null || loginWait != null)) ReturnToWindows(); };

        timer.Interval = 1000;
        timer.Tick += delegate
        {
            if (watcher != null && watcher.HasExited) Restore();
            if (pulse != null) pulse.Set();
            TryActivateAtLogin();
            RefreshSystemBar();
            if (Visible)
            {
                RefreshApps();
                RefreshAppIndicators();
            }
            PlaceDock();
        };
        edgeTimer.Interval = 100;
        edgeTimer.Tick += delegate { UpdateAutoHide(Cursor.Position); };
        Shown += delegate
        {
            RefreshApps();
            PlaceDock();
            RefreshAppIndicators();
            timer.Start();
            edgeTimer.Enabled = autoHide && watcher != null;
            if (login) ReportSettingsError(delegate
            {
                if (startup.ShouldActivate(true)) loginWait = Stopwatch.StartNew();
            });
        };
        VisibleChanged += delegate
        {
            if (!Visible && systemBar != null) systemBar.Hide();
            UpdateGear();
        };
        FormClosing += delegate { timer.Stop(); edgeTimer.Stop(); RestoreTaskbar(); };
        FormClosed += delegate
        {
            foreach (var icon in icons.Values) if (icon != null) icon.Dispose();
            backgroundAppsMenu.Dispose();
            gearFont.Dispose();
            tips.Dispose();
            timer.Dispose();
            edgeTimer.Dispose();
            commands.Dispose();
        };
    }

    void UpdateModeButton()
    {
        string label = watcher == null ? "Bật Dock" : "Về Windows";
        mode.AccessibleName = label;
        tips.SetToolTip(mode, label);
        mode.Invalidate();
    }

    void DrawModeIcon(object sender, PaintEventArgs e)
    {
        using (var divider = new Pen(GlassPressed))
            e.Graphics.DrawLine(divider, 2, 11, 2, mode.Height - 11);
        int x = (mode.Width - 20) / 2 + 2;
        int y = (mode.Height - 16) / 2;
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var pen = new Pen(watcher == null ? mode.ForeColor : ActiveInk, 1.6f))
        {
            e.Graphics.DrawRectangle(pen, x + 1, y + 1, 18, 14);
            e.Graphics.DrawLine(pen, x + 1, y + 11, x + 19, y + 11);
            if (watcher != null)
            {
                e.Graphics.DrawLine(pen, x + 7, y + 6, x + 13, y + 6);
                e.Graphics.DrawLines(pen, new[] { new Point(x + 10, y + 3), new Point(x + 7, y + 6), new Point(x + 10, y + 9) });
            }
        }
    }

    void ReportSettingsError(Action change)
    {
        try { change(); }
        catch (UnauthorizedAccessException error) { ShowSettingsError(error); }
        catch (System.Security.SecurityException error) { ShowSettingsError(error); }
        catch (IOException error) { ShowSettingsError(error); }
        catch (COMException error) { ShowSettingsError(error); }
        catch (InvalidOperationException error) { ShowSettingsError(error); }
    }

    void ShowSettingsError(Exception error)
    {
        MessageBox.Show(this, "Không thể cập nhật cài đặt khởi động. " + error.Message, Text,
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    void ApplyStartupChange(Action change)
    {
        loginWait = null;
        ReportSettingsError(change);
    }

    void TryActivateAtLogin()
    {
        if (loginWait == null) return;
        if (loginWait.ElapsedMilliseconds >= 25000) { loginWait = null; return; }
        if (Native.FindTaskbar() == IntPtr.Zero) return;
        loginWait = null;
        Toggle();
    }

    void ReturnToWindows()
    {
        Restore();
        ApplyStartupChange(delegate { if (startup.AutoDock) startup.AutoDock = false; });
    }

    void Toggle()
    {
        loginWait = null;
        if (watcher != null) { ReturnToWindows(); return; }
        var channel = @"Local\WaveDock-" + Guid.NewGuid().ToString("N");
        try
        {
            stop = new EventWaitHandle(false, EventResetMode.ManualReset, channel + "-stop");
            pulse = new EventWaitHandle(true, EventResetMode.AutoReset, channel + "-pulse");
            tray = new EventWaitHandle(false, EventResetMode.ManualReset, channel + "-tray");
            watcher = Process.Start(new ProcessStartInfo(Application.ExecutablePath, processId + " " + channel)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            });
            UpdateModeButton();
            pointerDwell.Reset();
            PlaceDock();
            edgeTimer.Enabled = autoHide;
        }
        catch (Exception error)
        {
            Restore();
            MessageBox.Show(this, error.Message, Text);
        }
    }

    void Restore()
    {
        RestoreTaskbar();
        if (watcher != null) return;
        edgeTimer.Stop();
        RevealDock();
    }

    void RestoreTaskbar()
    {
        if (stop != null) stop.Set();
        if (watcher != null)
        {
            if (!watcher.WaitForExit(2000)) return;
            watcher.Dispose();
            watcher = null;
        }
        if (stop != null) stop.Dispose();
        if (pulse != null) pulse.Dispose();
        if (tray != null) tray.Dispose();
        stop = pulse = tray = null;
        CloseSystemBar();
        UpdateModeButton();
        PlaceDock();
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    void RevealDock()
    {
        pointerDwell.Reset();
        if (!Visible) RefreshApps();
        PlaceDock();
        if (!Visible) Show();
        RefreshAppIndicators();
    }

    void UpdateAutoHide(Point cursor)
    {
        if (watcher == null || !autoHide || trayAccess != null) return;
        var screen = Screen.PrimaryScreen.Bounds;
        const int sideMargin = 32;
        const int edgeDepth = 12;
        int left = Math.Max(screen.Left, Left - sideMargin);
        int right = Math.Min(screen.Right, Right + sideMargin);
        var dockZone = Rectangle.FromLTRB(left, Top - 8, right, screen.Bottom);
        var edgeZone = Rectangle.FromLTRB(left, screen.Bottom - edgeDepth, right, screen.Bottom);
        if (systemBar != null && systemBar.Visible)
            dockZone = Rectangle.Union(dockZone, Rectangle.Inflate(systemBar.Bounds, 6, 4));
        bool shouldChange = Visible
            ? attentionWindows.Count == 0 && !dockZone.Contains(cursor) && !ownedDialogOpen && (launcher == null || !launcher.Visible)
                && (systemBar == null || !systemBar.KeyboardMenuOpen)
                && !backgroundAppsMenu.Visible && !ContextMenuStrip.Visible && !apps.Controls.Cast<Control>().Any(control => control.ContextMenuStrip != null && control.ContextMenuStrip.Visible)
            : edgeZone.Contains(cursor);
        if (!shouldChange) { pointerDwell.Reset(); return; }
        if (!pointerDwell.IsRunning) pointerDwell.Start();
        if (pointerDwell.ElapsedMilliseconds < (Visible ? 550 : 150)) return;
        pointerDwell.Reset();
        if (Visible) Hide();
        else RevealDock();
    }

    void PlaceDock()
    {
        var screen = Screen.PrimaryScreen;
        var area = watcher == null || trayAccess != null ? screen.WorkingArea : screen.Bounds;
        int contentWidth = apps.Controls.Cast<Control>().Sum(control => control.Width + control.Margin.Horizontal);
        int requiredWidth = contentWidth + mode.Width + (showSystemBar ? gear.Width : 0) + Padding.Horizontal;
        int width = Math.Min(area.Width, Math.Max(156, requiredWidth + 4));
        int height = DockHeight + (requiredWidth > width ? SystemInformation.HorizontalScrollBarHeight : 0);
        Bounds = new Rectangle(area.Left + (area.Width - width) / 2, area.Bottom - height - 6, width, height);
        if (systemBar != null) systemBar.PlaceAboveDock();
    }

    string ThemeFile { get { return Path.Combine(Path.GetDirectoryName(pinFile), "theme.txt"); } }

    void ReadThemeChoice()
    {
        try
        {
            int saved;
            if (File.Exists(ThemeFile) && int.TryParse(File.ReadAllText(ThemeFile), out saved) && saved >= 0 && saved <= 2)
                themeChoice = saved;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    void SaveThemeChoice()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ThemeFile));
        File.WriteAllText(ThemeFile, themeChoice.ToString());
    }

    bool ResolveDarkPalette()
    {
        if (themeChoice != 0) return themeChoice == 2;
        const string key = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        try { return Equals(Microsoft.Win32.Registry.GetValue(key, "SystemUsesLightTheme", 1), 0); }
        catch (System.Security.SecurityException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    static void SetPalette(bool dark)
    {
        DarkPalette = dark;
        GlassSurface = dark ? Color.FromArgb(27, 34, 49) : Color.FromArgb(240, 245, 253);
        GlassInk = dark ? Color.FromArgb(239, 244, 252) : Color.FromArgb(27, 40, 61);
        GlassHover = dark ? Color.FromArgb(50, 64, 85) : Color.FromArgb(204, 222, 247);
        GlassPressed = dark ? Color.FromArgb(62, 82, 111) : Color.FromArgb(183, 209, 243);
        ActiveInk = dark ? Color.FromArgb(151, 205, 255) : Color.FromArgb(32, 84, 161);
    }

    void ApplyPalette()
    {
        bool dark = ResolveDarkPalette();
        if (dark == DarkPalette || IsDisposed || Disposing) return;
        SetPalette(dark);
        backdrop.ApplyPalette();
        StyleGlassButton(mode);
        StyleGlassButton(gear);
        foreach (Button button in apps.Controls)
        {
            StyleGlassButton(button);
            button.AccessibleDescription = "";
            button.Invalidate();
        }
        RefreshAppIndicators();
        UpdateGear();
        Invalidate(true);
        if (systemBar != null) systemBar.ApplyPalette();
        if (launcher != null) { launcher.Dispose(); launcher = null; }
    }

    void UpdateGear()
    {
        bool open = systemBar != null && systemBar.Visible;
        gear.AccessibleName = open ? "Đóng điều khiển hệ thống" : "Mở điều khiển hệ thống";
        gear.BackColor = open ? GlassHover : Color.Transparent;
        tips.SetToolTip(gear, gear.AccessibleName);
    }

    static void Configure(Button button, string label, int width)
    {
        button.Text = label;
        button.Size = new Size(width, DockButtonHeight);
        button.Margin = new Padding(3, 0, 3, 0);
        button.FlatStyle = FlatStyle.Flat;
        button.Cursor = Cursors.Hand;
        button.FlatAppearance.BorderSize = 0;
        button.UseVisualStyleBackColor = false;
        button.AutoEllipsis = true;
        StyleGlassButton(button);
        button.SizeChanged += RoundGlassPanel;
        RoundGlassPanel(button, EventArgs.Empty);
    }

    sealed class DockButton : Button
    {
        bool pointerFocus;
        public event PaintEventHandler OverlayPaint;

        public void MarkPointerFocus()
        {
            pointerFocus = true;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            MarkPointerFocus();
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            pointerFocus = false;
            Invalidate();
            base.OnKeyDown(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            pointerFocus = false;
            base.OnLostFocus(e);
        }
        protected override bool ShowFocusCues { get { return false; } }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (OverlayPaint == null) base.OnPaintBackground(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (OverlayPaint == null) base.OnPaint(e);
            else
            {
                using (var background = new SolidBrush(GlassKey))
                    e.Graphics.FillRectangle(background, e.ClipRectangle);
                if (Text.Length != 0)
                    TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                OverlayPaint(this, e);
            }
            if (pointerFocus || !Focused || !base.ShowFocusCues || Width < 8 || Height < 8) return;
            using (var pen = new Pen(ActiveInk))
            using (var outline = GlassOutline(Rectangle.Inflate(ClientRectangle, -3, -3), 22))
                e.Graphics.DrawPath(pen, outline);
        }
    }

    static void DrawSystemGlyph(object sender, PaintEventArgs e)
    {
        var button = (Button)sender;
        var glyph = button.Tag as string;
        if (string.IsNullOrEmpty(glyph)) return;
        var tile = new Rectangle((button.Width - 24) / 2, (button.Height - 22) / 2, 24, 22);
        Color background = button.BackColor.A == 0 ? GlassSurface : button.BackColor;
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
        using (var edge = GlassOutline(tile, 10))
        using (var fill = new SolidBrush(background))
            e.Graphics.FillPath(fill, edge);
        e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        using (var brush = new SolidBrush(button.ForeColor))
            e.Graphics.DrawString(glyph, button.Font, brush, button.ClientRectangle, format);
    }

    static void StyleGlassButton(Button button)
    {
        button.BackColor = Color.Transparent;
        button.ForeColor = GlassInk;
        button.FlatAppearance.MouseOverBackColor = GlassHover;
        button.FlatAppearance.MouseDownBackColor = GlassPressed;
    }

    static void DrawLauncherIcon(object sender, PaintEventArgs e)
    {
        var button = (Button)sender;
        int x = (button.Width - 18) / 2;
        int y = (button.Height - 18) / 2;
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
        using (var pen = new Pen(button.ForeColor, 1f))
        {
            for (int row = 0; row < 2; row++)
                for (int column = 0; column < 2; column++)
                    e.Graphics.DrawRectangle(pen, x + column * 11, y + row * 11, 6, 6);
        }
    }

    void RefreshApps(bool updateLayout = true)
    {
        var current = new List<AppWindow>();
        var liveProcesses = new HashSet<int>();
        var title = new StringBuilder(512);
        var windowClass = new StringBuilder(64);
        foreach (var window in Native.Windows())
        {
            if (!Native.IsWindowVisible(window) || Native.GetWindow(window, 4) != IntPtr.Zero) continue;
            int id = Native.Owner(window);
            if (id == processId) continue;
            if (Native.GetWindowText(window, title, title.Capacity) == 0) continue;
            int cloaked;
            if (Native.DwmGetWindowAttribute(window, 14, out cloaked, sizeof(int)) == 0 && cloaked != 0) continue;
            string path;
            liveProcesses.Add(id);
            if (!processPaths.TryGetValue(id, out path))
            {
                path = Native.ImagePath(id);
                processPaths[id] = path;
            }
            if (Same(path, ExplorerPath))
            {
                Native.GetClassName(window, windowClass, windowClass.Capacity);
                if (windowClass.ToString() != "CabinetWClass" && windowClass.ToString() != "ExploreWClass") continue;
            }
            var entry = new AppWindow { Handle = window, ProcessId = id, Title = title.ToString(), Path = path };
            current.Add(entry);
        }
        foreach (int id in processPaths.Keys.Where(id => !liveProcesses.Contains(id)).ToArray()) processPaths.Remove(id);
        windows = current;
        if (!updateLayout) return;
        var keys = new[] { ExplorerPath }.Concat(pins).Concat(windows.Select(Key)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var signature = string.Join("\n", keys);
        if (signature == layout || ContextMenuStrip.Visible || apps.Controls.Cast<Control>().Any(control => control.ContextMenuStrip != null && control.ContextMenuStrip.Visible)) return;
        layout = signature;
        apps.SuspendLayout();
        try
        {
            appButtons.Clear();
            foreach (Control control in apps.Controls.Cast<Control>().ToArray())
            {
                if (control.ContextMenuStrip != null) control.ContextMenuStrip.Dispose();
                tips.SetToolTip(control, null);
                control.Dispose();
            }
            var retained = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
            foreach (var key in icons.Keys.Where(key => !retained.Contains(key)).ToArray())
            {
                if (icons[key] != null) icons[key].Dispose();
                icons.Remove(key);
            }
            var search = new DockButton { Name = "SearchApps" };
            Configure(search, "", 44);
            search.AccessibleName = "Tìm ứng dụng";
            search.OverlayPaint += DrawLauncherIcon;
            tips.SetToolTip(search, shortcutRegistered ? "Tìm ứng dụng (Ctrl+Alt+Space)" : "Tìm ứng dụng");
            var searchMenu = new ContextMenuStrip();
            searchMenu.Items.Add("Ghim ứng dụng…", null, delegate { Browse(); });
            search.ContextMenuStrip = searchMenu;
            search.Click += delegate
            {
                if (launcher != null && launcher.Visible) launcher.Hide();
                else OpenLauncher(0);
            };
            apps.Controls.Add(search);
            foreach (var key in keys) AddApp(key);
        }
        finally { apps.ResumeLayout(); }
    }

    static string Key(AppWindow window) { return window.Path ?? "#" + window.Handle; }
    static bool Same(string first, string second) { return StringComparer.OrdinalIgnoreCase.Equals(first, second); }

    void AddApp(string key)
    {
        bool launchable = !key.StartsWith("#", StringComparison.Ordinal);
        bool isExplorer = Same(key, ExplorerPath);
        string label = isExplorer ? "File Explorer" : launchable ? Path.GetFileNameWithoutExtension(key) : windows.Find(window => Same(Key(window), key)).Title;
        var button = new DockButton();
        Configure(button, label.Substring(0, 1).ToUpperInvariant(), 44);
        button.AccessibleName = label;
        tips.SetToolTip(button, label);
        if (launchable)
        {
            Bitmap bitmap;
            if (!icons.TryGetValue(key, out bitmap))
            {
                bitmap = LoadDockIcon(key);
                icons[key] = bitmap;
            }
            if (bitmap != null)
            {
                button.Text = "";
                button.OverlayPaint += delegate(object sender, PaintEventArgs e)
                {
                    int x = (button.Width - bitmap.Width) / 2;
                    int y = (button.Height - bitmap.Height) / 2 - 2;
                    // Blend soft icon edges against a real color instead of the window's transparency key.
                    var tile = Rectangle.Inflate(new Rectangle(x, y, bitmap.Width, bitmap.Height), 2, 1);
                    string status = button.AccessibleDescription;
                    Color background = status == "Cần xem" ? AttentionFill : status == "Đang dùng" ? GlassHover : GlassSurface;
                    e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                    using (var shape = GlassOutline(tile, 10))
                    using (var fill = new SolidBrush(background))
                        e.Graphics.FillPath(fill, shape);
                    e.Graphics.DrawImageUnscaled(bitmap, x, y);
                };
            }
        }
        button.Paint += DrawAppIndicator;
        appButtons.Add(button, key);
        var menu = new ContextMenuStrip();
        menu.Opening += delegate
        {
            foreach (ToolStripItem item in menu.Items.Cast<ToolStripItem>().ToArray()) item.Dispose();
            var active = windows.Where(item => Same(Key(item), key)).ToList();
            foreach (var window in active)
                menu.Items.Add(window.Title, null, delegate { ActivateWindow(window.Handle); });
            if (active.Count == 1)
                menu.Items.Add("Đóng cửa sổ", null, delegate { RequestClose(active[0]); });
            else if (active.Count > 1)
            {
                var closeMenu = new ToolStripMenuItem("Đóng cửa sổ");
                foreach (var window in active)
                    closeMenu.DropDownItems.Add(window.Title, null, delegate { RequestClose(window); });
                menu.Items.Add(closeMenu);
            }
            if (active.Count != 0 && launchable) menu.Items.Add(new ToolStripSeparator());
            if (launchable)
            {
                menu.Items.Add("Mở cửa sổ mới", null, delegate { Launch(key); });
                bool pinned = pins.Any(pin => Same(pin, key));
                if (!isExplorer) menu.Items.Add(pinned ? "Bỏ ghim" : "Ghim vào dock", null, delegate { ChangePin(key, pinned); });
            }
        };
        button.ContextMenuStrip = menu;
        button.Click += delegate
        {
            if (launcher != null && launcher.Visible) launcher.Hide();
            RefreshApps(false);
            var active = windows.Where(window => Same(Key(window), key)).OrderBy(window => window.Handle.ToInt64()).ToList();
            if (active.Count == 0)
            {
                if (launchable) Launch(key);
                return;
            }
            var pending = active.Find(window => attentionWindows.Contains(window.Handle));
            if (pending != null)
            {
                ActivateWindow(pending.Handle);
                RefreshAppIndicators();
                return;
            }
            int selected = active.FindIndex(window => window.Handle == foregroundApp);
            ActivateWindow(active[(selected + 1) % active.Count].Handle);
            RefreshAppIndicators();
        };
        apps.Controls.Add(button);
    }

    void RequestAttention(IntPtr window)
    {
        if (trayAccess != null || attentionWindows.Contains(window) || window == Native.GetForegroundWindow()) return;
        RefreshApps();
        if (!windows.Any(item => item.Handle == window)) return;
        if (attentionWindows.Add(window)) RevealDock();
    }

    void RefreshAppIndicators()
    {
        IntPtr foreground = Native.GetForegroundWindow();
        if (foreground != IntPtr.Zero && Native.Owner(foreground) != processId)
            foregroundApp = foreground;

        if (attentionWindows.Count != 0)
            attentionWindows.RemoveWhere(window => window == foregroundApp || !windows.Any(item => item.Handle == window));

        appStates.Clear();
        foreach (var window in windows)
        {
            string key = Key(window);
            int state = attentionWindows.Contains(window.Handle) ? 3 : window.Handle == foregroundApp ? 2 : 1;
            int previous;
            appStates.TryGetValue(key, out previous);
            if (state > previous) appStates[key] = state;
        }
        foreach (var entry in appButtons)
        {
            int state;
            appStates.TryGetValue(entry.Value, out state);
            string status = state == 3 ? "Cần xem" : state == 2 ? "Đang dùng" : state == 1 ? "Đang mở" : "Chưa mở";
            var button = entry.Key;
            if (button.AccessibleDescription == status) continue;
            button.AccessibleDescription = status;
            tips.SetToolTip(button, button.AccessibleName + " · " + status);
            button.Invalidate();
        }
    }

    static void DrawAppIndicator(object sender, PaintEventArgs e)
    {
        var button = (Button)sender;
        string status = button.AccessibleDescription;
        bool attention = status == "Cần xem";
        if (!attention && status != "Đang dùng" && status != "Đang mở") return;
        bool focused = status == "Đang dùng";
        int width = focused || attention ? 14 : 7;
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
        Color running = DarkPalette ? Color.FromArgb(126, 158, 195) : Color.FromArgb(75, 106, 143);
        using (var mark = new SolidBrush(attention ? AttentionInk : focused ? ActiveInk : running))
            e.Graphics.FillRectangle(mark, (button.Width - width) / 2, button.Height - 5, width, 3);
    }

    void RequestClose(AppWindow window)
    {
        const uint closeMessage = 0x0010;
        if (Native.Owner(window.Handle) != window.ProcessId) return;
        if (!Native.PostMessage(window.Handle, closeMessage, IntPtr.Zero, IntPtr.Zero))
            MessageBox.Show(this, "Windows không cho WaveDock gửi yêu cầu đóng. Hãy đóng từ chính cửa sổ ứng dụng.", Text,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    static void ActivateWindow(IntPtr window)
    {
        if (!Native.IsIconic(window))
        {
            Native.SetForegroundWindow(window);
            return;
        }
        Native.ShowWindowAsync(window, 9);
        Native.SetForegroundWindow(window);
        var retry = new System.Windows.Forms.Timer { Interval = 120 };
        IntPtr foreground = Native.GetForegroundWindow();
        retry.Tick += delegate
        {
            retry.Dispose();
            if (Native.GetForegroundWindow() == foreground && !Native.IsIconic(window))
                Native.SetForegroundWindow(window);
        };
        retry.Start();
    }

    static Bitmap LoadDockIcon(string path)
    {
        using (var source = LoadFileIcon(path))
        {
            if (source == null) return null;
            var icon = new Bitmap(DockIconSize, DockIconSize, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(icon))
            {
                graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(source, new Rectangle(0, 0, icon.Width, icon.Height));
            }

            return icon;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ShellFileInfo
    {
        public IntPtr Icon;
        public int IconIndex;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path, uint attributes, out ShellFileInfo info, uint size, uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);

    static Bitmap LoadFileIcon(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        ShellFileInfo info;
        const uint getIcon = 0x100;
        SHGetFileInfo(path, 0, out info, (uint)Marshal.SizeOf(typeof(ShellFileInfo)), getIcon);
        if (info.Icon == IntPtr.Zero) return null;
        try { using (var icon = Icon.FromHandle(info.Icon)) return icon.ToBitmap(); }
        catch (ArgumentException) { return null; }
        catch (System.ComponentModel.Win32Exception) { return null; }
        finally { DestroyIcon(info.Icon); }
    }

    void Launch(string path)
    {
        try
        {
            var start = new ProcessStartInfo(path) { UseShellExecute = true };
            if (Same(path, ExplorerPath)) start.Arguments = "/e";
            using (Process.Start(start)) { }
        }
        catch (System.ComponentModel.Win32Exception error) { MessageBox.Show(this, error.Message, Text); }
    }

    bool ownedDialogOpen;

    void Browse() { Browse(this); }

    void Browse(IWin32Window owner)
    {
        ownedDialogOpen = true;
        try
        {
            using (var dialog = new OpenFileDialog { Filter = "Ứng dụng và lối tắt (*.exe;*.lnk)|*.exe;*.lnk" })
                if (dialog.ShowDialog(owner) == DialogResult.OK) ChangePin(dialog.FileName, false);
        }
        finally { ownedDialogOpen = false; }
    }

    void ChangePin(string path, bool remove)
    {
        var updated = pins.Where(pin => !Same(pin, path)).ToList();
        if (!remove) updated.Add(path);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(pinFile));
            File.WriteAllLines(pinFile, updated);
            pins.Clear();
            pins.AddRange(updated);
            layout = null;
        }
        catch (IOException error) { MessageBox.Show(this, error.Message, Text); }
        catch (UnauthorizedAccessException error) { MessageBox.Show(this, error.Message, Text); }
    }
}
