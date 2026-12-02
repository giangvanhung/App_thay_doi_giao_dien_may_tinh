using System;
using System.Diagnostics;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed partial class Dock
{
    SystemBar systemBar;
    bool showSystemBar = true;
    Stopwatch trayAccess;
    readonly ContextMenuStrip backgroundAppsMenu = new ContextMenuStrip();

    void ConfigureBackgroundAppsMenu()
    {
        backgroundAppsMenu.Items.Add("Mở bảng điều khiển UniKey", null, delegate { SystemBar.UniKeyShortcut(); });
        backgroundAppsMenu.Items.Add("Mở khay icon của Windows…", null, delegate { SetTrayAccess(trayAccess == null); });
    }

    void ToggleBackgroundAppsMenu(Control anchor)
    {
        if (backgroundAppsMenu.Visible) backgroundAppsMenu.Close();
        else backgroundAppsMenu.Show(anchor, Point.Empty, ToolStripDropDownDirection.AboveRight);
    }

    void ShowSystemBar()
    {
        if (systemBar == null) systemBar = new SystemBar(this);
        systemBar.RefreshStatus();
        systemBar.RefreshNetwork();
        systemBar.PlaceAboveDock();
        if (Visible && !systemBar.Visible) systemBar.Show();
    }

    void RefreshSystemBar()
    {
        if (systemBar == null) return;
        if (trayAccess != null && trayAccess.ElapsedMilliseconds >= 30000) SetTrayAccess(false);
        if (systemBar.Visible) systemBar.RefreshStatus();
    }

    void CloseSystemBar()
    {
        trayAccess = null;
        if (systemBar == null) return;
        systemBar.Dispose();
        systemBar = null;
        UpdateGear();
    }

    void SetTrayAccess(bool show)
    {
        if (tray == null)
        {
            if (show)
            {
                HideSystemControls();
                SystemBar.WindowsShortcut(0x42);
            }
            return;
        }
        if (show)
        {
            tray.Set();
            trayAccess = Stopwatch.StartNew();
            HideSystemControls();
            PlaceDock();
            if (systemBar != null) systemBar.FocusTray();
        }
        else
        {
            tray.Reset();
            trayAccess = null;
            pointerDwell.Reset();
            PlaceDock();
        }
        if (systemBar != null) systemBar.RefreshStatus();
    }

    void HideSystemControls()
    {
        if (systemBar != null) systemBar.Hide();
        UpdateGear();
    }

    sealed class SystemBar : Form
    {
        const int BarHeight = 30;
        const int GapAboveDock = 4;
        // Windows handles the notification history and input picker.
        [DllImport("user32.dll")]
        static extern void keybd_event(byte key, byte scanCode, uint flags, UIntPtr extraInfo);

        readonly Dock dock;
        readonly FlowLayoutPanel controls;
        readonly GlassBackdrop backdrop;
        readonly Button network;
        string networkPage = "ms-settings:network-status";
        readonly Button clock;
        readonly Button battery;
        readonly Button trayButton;
        readonly Timer trayFocus = new Timer { Interval = 150 };
        readonly ToolTip hints = new ToolTip();
        readonly Font iconFont = new Font("Segoe MDL2 Assets", 12);
        readonly ContextMenuStrip keyboardMenu = new ContextMenuStrip();
        public bool KeyboardMenuOpen { get { return keyboardMenu.Visible; } }
        string lastTime;
        bool hasBattery;

        public SystemBar(Dock dock)
        {
            this.dock = dock;
            Text = "Điều khiển hệ thống WaveDock";
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = GlassKey;
            TransparencyKey = GlassKey;
            ForeColor = GlassInk;
            Font = new Font("Segoe UI", 9);
            backdrop = GlassBackdrop.Attach(this);
            SizeChanged += RoundGlassPanel;
            RoundGlassPanel(this, EventArgs.Empty);
            AutoScaleMode = AutoScaleMode.Dpi;
            controls = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(5, 3, 5, 3) };
            Controls.Add(controls);
            network = CreateButton("\uE968", "Cài đặt mạng", delegate { RefreshNetwork(); dock.Launch(networkPage); });
            controls.Controls.Add(network);
            controls.Controls.Add(CreateButton("\uE702", "Thiết bị Bluetooth", delegate { dock.Launch("ms-settings:bluetooth"); }));
            controls.Controls.Add(CreateButton("\uE767", "Bộ trộn âm lượng Windows", delegate { dock.Launch("sndvol.exe"); }));
            var keyboard = CreateButton("\uE765", "Bộ gõ và bàn phím", null);
            keyboardMenu.Items.Add("Cài đặt bàn phím Windows", null, delegate { dock.Launch("ms-settings:typing"); });
            keyboardMenu.Items.Add("Mở bảng điều khiển UniKey", null, delegate { UniKeyShortcut(); });
            keyboard.Click += delegate
            {
                if (keyboardMenu.Visible) keyboardMenu.Close();
                else keyboardMenu.Show(keyboard, Point.Empty, ToolStripDropDownDirection.AboveRight);
            };
            controls.Controls.Add(keyboard);
            battery = CreateButton("\uE850", "Cài đặt nguồn và pin", delegate { dock.Launch("ms-settings:batterysaver"); });
            controls.Controls.Add(battery);
            trayButton = CreateButton("\uE70E", "Ứng dụng chạy nền", null);
            trayButton.Click += delegate { dock.ToggleBackgroundAppsMenu(trayButton); };
            controls.Controls.Add(trayButton);
            clock = CreateButton("\uE7E7", "Mở thông báo và thao tác nhanh Windows", delegate { WindowsShortcut(0x41); });
            controls.Controls.Add(clock);
            trayFocus.Tick += delegate
            {
                if (dock.trayAccess == null || dock.trayAccess.ElapsedMilliseconds > 1800)
                {
                    trayFocus.Stop();
                    return;
                }
                var taskbar = Native.FindTaskbar();
                if (taskbar == IntPtr.Zero || !Native.IsWindowVisible(taskbar)) return;
                trayFocus.Stop();
                WindowsShortcut(0x42);
            };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                const int ToolWindow = 0x00000080;
                const int AppWindow = 0x00040000;
                var parameters = base.CreateParams;
                parameters.ExStyle = (parameters.ExStyle | ToolWindow) & ~AppWindow;
                return parameters;
            }
        }

        Button CreateButton(string glyph, string accessibleName, Action action)
        {
            var button = new DockButton();
            Configure(button, "", 36);
            button.Height = BarHeight - 6;
            button.Margin = new Padding(2, 0, 2, 0);
            button.Tag = glyph;
            button.Font = iconFont;
            button.AccessibleName = accessibleName;
            button.OverlayPaint += DrawSystemGlyph;
            hints.SetToolTip(button, accessibleName);
            if (action != null) button.Click += delegate { action(); };
            return button;
        }

        public void RefreshStatus()
        {
            var now = DateTime.Now;
            string time = now.ToString("HH:mm");
            if (time != lastTime)
            {
                lastTime = time;
                if (Visible) RefreshNetwork();
                clock.AccessibleName = time + " · " + now.ToString("dd/MM/yyyy") + " · Mở thông báo Windows";
                hints.SetToolTip(clock, clock.AccessibleName);
                var status = SystemInformation.PowerStatus;
                hasBattery = (status.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0
                    && status.BatteryChargeStatus != BatteryChargeStatus.Unknown
                    && status.BatteryLifePercent >= 0 && status.BatteryLifePercent <= 1;
                battery.Visible = hasBattery;
                if (hasBattery)
                {
                    int percent = (int)Math.Round(status.BatteryLifePercent * 100);
                    int level = (int)Math.Round(percent / 10.0);
                    battery.Tag = ((char)(level == 10 ? 0xE83F : 0xE850 + level)).ToString();
                    battery.Invalidate();
                    battery.AccessibleName = "Pin " + percent + "% · Cài đặt nguồn và pin";
                    hints.SetToolTip(battery, battery.AccessibleName);
                }
            }

        }

        public void RefreshNetwork()
        {
            bool wifi = false, ethernet = false, ethernetWithGateway = false;
            try
            {
                foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    switch (adapter.NetworkInterfaceType)
                    {
                        case NetworkInterfaceType.Wireless80211:
                            wifi = true;
                            break;
                        case NetworkInterfaceType.Ethernet:
                        case NetworkInterfaceType.Ethernet3Megabit:
                        case NetworkInterfaceType.FastEthernetFx:
                        case NetworkInterfaceType.FastEthernetT:
                        case NetworkInterfaceType.GigabitEthernet:
                            ethernet = true;
                            if (adapter.OperationalStatus == OperationalStatus.Up && adapter.GetIPProperties().GatewayAddresses.Count > 0)
                                ethernetWithGateway = true;
                            break;
                    }
                }
            }
            catch (NetworkInformationException) { }

            bool wired = ethernetWithGateway || (ethernet && !wifi);
            string name = wired ? "Cài đặt Ethernet (LAN)" : wifi ? "Cài đặt Wi-Fi" : "Cài đặt mạng";
            networkPage = "ms-settings:network-" + (wired ? "ethernet" : wifi ? "wifi" : "status");
            if (network.AccessibleName == name) return;
            network.AccessibleName = name;
            network.Tag = wired ? "\uE839" : wifi ? "\uE701" : "\uE968";
            hints.SetToolTip(network, name);
            network.Invalidate();
        }

        public void ApplyPalette()
        {
            backdrop.ApplyPalette();
            foreach (Button button in controls.Controls) StyleGlassButton(button);
            RefreshStatus();
            Invalidate(true);
        }

        public void PlaceAboveDock()
        {
            var area = Screen.FromControl(dock).Bounds;
            int width = (battery.Width + battery.Margin.Horizontal) * (hasBattery ? 7 : 6) + controls.Padding.Horizontal;
            int right = Math.Min(area.Right, Math.Max(dock.Right, area.Left + width));
            int left = right - width;
            Bounds = new Rectangle(left, dock.Top - BarHeight - GapAboveDock, width, BarHeight);
        }

        public void FocusTray() { trayFocus.Start(); }

        public static void UniKeyShortcut() { SendKeyChord(0x74, 0x11, 0x10); }

        public static void WindowsShortcut(byte key) { SendKeyChord(key, 0x5B); }

        static void SendKeyChord(byte key, byte modifier, byte secondModifier = 0)
        {
            const uint keyUp = 2;
            keybd_event(modifier, 0, 0, UIntPtr.Zero);
            if (secondModifier != 0) keybd_event(secondModifier, 0, 0, UIntPtr.Zero);
            keybd_event(key, 0, 0, UIntPtr.Zero);
            keybd_event(key, 0, keyUp, UIntPtr.Zero);
            if (secondModifier != 0) keybd_event(secondModifier, 0, keyUp, UIntPtr.Zero);
            keybd_event(modifier, 0, keyUp, UIntPtr.Zero);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                trayFocus.Dispose();
                keyboardMenu.Dispose();
                hints.Dispose();
            }
            base.Dispose(disposing);
            if (disposing) iconFont.Dispose();
        }
    }
}
