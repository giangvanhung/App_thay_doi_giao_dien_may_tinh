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
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr window, uint command);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr window, StringBuilder text, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr window, StringBuilder text, int capacity);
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

    public static bool IsTaskbar(IntPtr window)
    {
        var name = new StringBuilder(128);
        GetClassName(window, name, name.Capacity);
        return name.ToString() == "Shell_TrayWnd";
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

        bool first;
        using (var singleInstance = new Mutex(true, @"Local\WaveDock", out first))
        {
            if (!first) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Dock());
        }
    }

    static void Watch(int owner, string channel)
    {
        var hidden = new Dictionary<IntPtr, int>();
        try
        {
            using (var parent = Process.GetProcessById(owner))
            using (var stop = EventWaitHandle.OpenExisting(channel + "-stop"))
            using (var pulse = EventWaitHandle.OpenExisting(channel + "-pulse"))
            {
                var heartbeat = Stopwatch.StartNew();
                while (!parent.HasExited && !stop.WaitOne(500))
                {
                    if (pulse.WaitOne(0)) heartbeat.Restart();
                    if (heartbeat.ElapsedMilliseconds > 5000) break;
                    foreach (var window in Native.Windows())
                    {
                        if (!Native.IsTaskbar(window) || !Native.IsWindowVisible(window)) continue;
                        hidden[window] = Native.Owner(window);
                        Native.ShowWindowAsync(window, 0);
                    }
                }
            }
        }
        finally
        {
            foreach (var entry in hidden)
                if (Native.Owner(entry.Key) == entry.Value && Native.IsTaskbar(entry.Key))
                    Native.ShowWindowAsync(entry.Key, 8);
        }
    }
}

sealed partial class Dock : Form
{
    sealed class AppWindow
    {
        public IntPtr Handle;
        public string Title;
        public string Path;
    }

    readonly FlowLayoutPanel apps = new FlowLayoutPanel();
    readonly Button mode = new Button();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly List<string> pins = new List<string>();
    readonly Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<int, string> processPaths = new Dictionary<int, string>();
    readonly ToolTip tips = new ToolTip();
    readonly string pinFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WaveDock", "pins.txt");
    readonly int processId = Process.GetCurrentProcess().Id;
    Process watcher;
    EventWaitHandle stop, pulse;
    List<AppWindow> windows = new List<AppWindow>();
    string layout;

    public Dock()
    {
        Text = "WaveDock";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Surface;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(420, 80);
        Padding = new Padding(16, 12, 16, 12);
        AutoScaleMode = AutoScaleMode.Dpi;
        KeyPreview = true;
        try
        {
            if (File.Exists(pinFile)) pins.AddRange(File.ReadAllLines(pinFile).Where(File.Exists));
            else pins.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        Configure(mode, "Bật Dock", 116);
        mode.Dock = DockStyle.Right;
        mode.Click += delegate { Toggle(); };
        apps.Dock = DockStyle.Fill;
        apps.WrapContents = false;
        apps.AutoScroll = true;
        Controls.Add(apps);
        Controls.Add(mode);
        var commands = new ContextMenuStrip();
        commands.Items.Add("Tìm ứng dụng", null, delegate { OpenLauncher(0); });
        commands.Items.Add("Cửa sổ đang mở", null, delegate { OpenLauncher(1); });
        commands.Items.Add("Công cụ Windows", null, delegate { OpenLauncher(2); });
        commands.Items.Add("Ghim ứng dụng...", null, delegate { Browse(); });
        commands.Items.Add("Về giao diện Windows", null, delegate { Restore(); });
        commands.Items.Add("Thoát WaveDock", null, delegate { Close(); });
        ContextMenuStrip = commands;
        KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Restore(); };

        timer.Interval = 1000;
        timer.Tick += delegate
        {
            if (watcher != null && watcher.HasExited) Restore();
            if (pulse != null) pulse.Set();
            RefreshApps();
            PlaceDock();
        };
        Shown += delegate { RefreshApps(); PlaceDock(); timer.Start(); };
        FormClosing += delegate { timer.Stop(); Restore(); };
        FormClosed += delegate
        {
            foreach (var icon in icons.Values) if (icon != null) icon.Dispose();
            tips.Dispose();
            timer.Dispose();
            commands.Dispose();
        };
    }

    void Toggle()
    {
        if (watcher != null) { Restore(); return; }
        var channel = @"Local\WaveDock-" + Guid.NewGuid().ToString("N");
        try
        {
            stop = new EventWaitHandle(false, EventResetMode.ManualReset, channel + "-stop");
            pulse = new EventWaitHandle(true, EventResetMode.AutoReset, channel + "-pulse");
            watcher = Process.Start(new ProcessStartInfo(Application.ExecutablePath, processId + " " + channel)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            });
            mode.Text = "Về Windows";
            PlaceDock();
        }
        catch (Exception error)
        {
            Restore();
            MessageBox.Show(this, error.Message, Text);
        }
    }

    void Restore()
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
        stop = pulse = null;
        mode.Text = "Bật Dock";
        PlaceDock();
    }

    void PlaceDock()
    {
        var screen = Screen.PrimaryScreen;
        var area = watcher == null ? screen.WorkingArea : screen.Bounds;
        int width = Math.Min(area.Width, Math.Max(330, apps.Controls.Count * 56 + 226));
        Bounds = new Rectangle(area.Left + (area.Width - width) / 2, area.Bottom - Height - 10, width, Height);
    }

    void Configure(Button button, string label, int width)
    {
        button.Text = label;
        button.Size = new Size(width, 52);
        button.FlatAppearance.MouseOverBackColor = HoverSurface;
        button.FlatAppearance.MouseDownBackColor = Color.FromArgb(49, 83, 92);
        button.Margin = new Padding(3, 0, 3, 0);
        button.FlatStyle = FlatStyle.Flat;
        button.Cursor = Cursors.Hand;
        button.FlatAppearance.BorderColor = Color.FromArgb(81, 107, 132);
        button.BackColor = Tile;
        button.ForeColor = Color.White;
    }

    void RefreshApps()
    {
        var current = new List<AppWindow>();
        var liveProcesses = new HashSet<int>();
        foreach (var window in Native.Windows())
        {
            if (!Native.IsWindowVisible(window) || Native.GetWindow(window, 4) != IntPtr.Zero) continue;
            int id = Native.Owner(window);
            if (id == processId) continue;
            var title = new StringBuilder(512);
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
            current.Add(new AppWindow { Handle = window, Title = title.ToString(), Path = path });
        }
        foreach (int id in processPaths.Keys.Where(id => !liveProcesses.Contains(id)).ToArray()) processPaths.Remove(id);
        windows = current;
        var keys = pins.Concat(windows.Select(Key)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var signature = string.Join("\n", keys.Select(key => key + "|" + windows.Count(window => Same(Key(window), key))));
        if (signature == layout || ContextMenuStrip.Visible || apps.Controls.Cast<Control>().Any(control => control.ContextMenuStrip != null && control.ContextMenuStrip.Visible)) return;
        layout = signature;
        apps.SuspendLayout();
        try
        {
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
            var search = new Button { Name = "SearchApps" };
            Configure(search, "Ứng dụng", 88);
            search.BackColor = Color.FromArgb(22, 72, 74);
            tips.SetToolTip(search, shortcutRegistered ? "Tìm ứng dụng (Ctrl+Alt+Space)" : "Tìm ứng dụng");
            search.Click += delegate { OpenLauncher(0); };
            apps.Controls.Add(search);
            foreach (var key in keys) AddApp(key);
        }
        finally { apps.ResumeLayout(); }
    }

    static string Key(AppWindow window) { return window.Path ?? "#" + window.Handle; }
    static bool Same(string first, string second) { return StringComparer.OrdinalIgnoreCase.Equals(first, second); }

    void AddApp(string key)
    {
        var matching = windows.Where(window => Same(Key(window), key)).ToList();
        bool launchable = !key.StartsWith("#", StringComparison.Ordinal);
        string label = launchable ? Path.GetFileNameWithoutExtension(key) : matching[0].Title;
        var button = new Button();
        Configure(button, label.Substring(0, 1).ToUpperInvariant(), 48);
        button.AccessibleName = label;
        tips.SetToolTip(button, label);
        if (launchable)
        {
            Bitmap bitmap;
            if (!icons.TryGetValue(key, out bitmap))
            {
                try { using (var icon = Icon.ExtractAssociatedIcon(key)) bitmap = icon == null ? null : icon.ToBitmap(); }
                catch (ArgumentException) { }
                catch (System.ComponentModel.Win32Exception) { }
                icons[key] = bitmap;
            }
            if (bitmap != null)
            {
                button.Text = "";
                bool hover = false;
                button.MouseEnter += delegate { hover = true; button.Invalidate(); };
                button.MouseLeave += delegate { hover = false; button.Invalidate(); };
                button.Paint += delegate(object sender, PaintEventArgs e)
                {
                    int size = hover ? 34 : 28;
                    e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    e.Graphics.DrawImage(bitmap, new Rectangle((button.Width - size) / 2, (button.Height - size) / 2 - 2, size, size));
                };
            }
        }
        if (matching.Count != 0)
        {
            button.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var mark = new SolidBrush(Accent))
                    e.Graphics.FillEllipse(mark, (button.Width - 6) / 2, button.Height - 8, 6, 6);
            };
            button.AccessibleDescription = "Đang chạy";
        }
        var menu = new ContextMenuStrip();
        menu.Opening += delegate
        {
            foreach (ToolStripItem item in menu.Items.Cast<ToolStripItem>().ToArray()) item.Dispose();
            foreach (var window in windows.Where(item => Same(Key(item), key)))
                menu.Items.Add(window.Title, null, delegate { ActivateWindow(window.Handle); });
            if (launchable)
            {
                menu.Items.Add("Mở cửa sổ mới", null, delegate { Launch(key); });
                bool pinned = pins.Any(pin => Same(pin, key));
                menu.Items.Add(pinned ? "Bỏ ghim" : "Ghim vào dock", null, delegate { ChangePin(key, pinned); });
            }
        };
        button.ContextMenuStrip = menu;
        button.Click += delegate
        {
            var active = windows.Where(window => Same(Key(window), key)).ToList();
            if (active.Count == 1) ActivateWindow(active[0].Handle);
            else if (active.Count > 1) menu.Show(button, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
            else if (launchable) Launch(key);
        };
        apps.Controls.Add(button);
    }

    static void ActivateWindow(IntPtr window)
    {
        if (Native.IsIconic(window)) Native.ShowWindowAsync(window, 9);
        Native.SetForegroundWindow(window);
    }

    void Launch(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception error) { MessageBox.Show(this, error.Message, Text); }
    }

    void Browse() { Browse(this); }

    void Browse(IWin32Window owner)
    {
        using (var dialog = new OpenFileDialog { Filter = "Ứng dụng và lối tắt (*.exe;*.lnk)|*.exe;*.lnk" })
            if (dialog.ShowDialog(owner) == DialogResult.OK) ChangePin(dialog.FileName, false);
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
