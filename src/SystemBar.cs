using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed partial class Dock
{
    SystemBar systemBar;
    bool showSystemBar = true;
    Stopwatch trayAccess;

    void ShowSystemBar()
    {
        if (systemBar == null) systemBar = new SystemBar(this);
        systemBar.RefreshStatus();
        systemBar.Show();
    }

    void RefreshSystemBar()
    {
        if (systemBar == null) return;
        if (trayAccess != null && trayAccess.ElapsedMilliseconds >= 30000) SetTrayAccess(false);
        systemBar.RefreshStatus();
    }

    void CloseSystemBar()
    {
        trayAccess = null;
        if (systemBar == null) return;
        systemBar.Dispose();
        systemBar = null;
    }

    void SetTrayAccess(bool show)
    {
        if (tray == null) return;
        if (show)
        {
            tray.Set();
            trayAccess = Stopwatch.StartNew();
            Hide();
        }
        else
        {
            tray.Reset();
            trayAccess = null;
            if (!autoHide) RevealDock();
        }
        if (systemBar != null) systemBar.RefreshStatus();
    }

    sealed class SystemBar : Form
    {
        // Windows handles the notification history and input picker.
        [DllImport("user32.dll")]
        static extern void keybd_event(byte key, byte scanCode, uint flags, UIntPtr extraInfo);

        readonly Dock dock;
        readonly Button clock;
        readonly Button battery;
        readonly Button trayButton;
        readonly ToolTip hints = new ToolTip();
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
            BackColor = Surface;
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 9);
            Opacity = 0.92;
            AutoScaleMode = AutoScaleMode.Dpi;
            var controls = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(5, 4, 5, 4) };
            Controls.Add(controls);
            controls.Controls.Add(CreateButton("Wi-Fi", "Cài đặt mạng Wi-Fi", 52, delegate { dock.Launch("ms-settings:network-wifi"); }));
            controls.Controls.Add(CreateButton("BT", "Thiết bị Bluetooth", 42, delegate { dock.Launch("ms-settings:bluetooth"); }));
            controls.Controls.Add(CreateButton("Âm", "Bộ trộn âm lượng Windows", 44, delegate { dock.Launch("sndvol.exe"); }));
            controls.Controls.Add(CreateButton("Gõ", "Chọn bộ gõ Windows. Dùng Khay để mở UniKey.", 42, delegate { WindowsShortcut(0x20); }));
            battery = CreateButton("", "Cài đặt nguồn và pin", 49, delegate { dock.Launch("ms-settings:batterysaver"); });
            controls.Controls.Add(battery);
            trayButton = CreateButton("Khay", "Hiện khay Windows để dùng UniKey và ứng dụng chạy nền", 50,
                delegate { dock.SetTrayAccess(dock.trayAccess == null); });
            controls.Controls.Add(trayButton);
            clock = CreateButton("", "Mở thông báo và thao tác nhanh Windows", 62, delegate { WindowsShortcut(0x41); });
            controls.Controls.Add(clock);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        Button CreateButton(string caption, string accessibleName, int width, Action action)
        {
            var button = new Button
            {
                Text = caption,
                AccessibleName = accessibleName,
                Size = new Size(width, 38),
                Margin = new Padding(2, 0, 2, 0),
                BackColor = Tile,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = HoverSurface;
            hints.SetToolTip(button, accessibleName);
            button.Click += delegate { action(); };
            return button;
        }

        public void RefreshStatus()
        {
            var now = DateTime.Now;
            string time = now.ToString("HH:mm");
            if (time != lastTime)
            {
                lastTime = clock.Text = time;
                hints.SetToolTip(clock, now.ToString("dd/MM/yyyy") + " · Mở thông báo Windows");
                var status = SystemInformation.PowerStatus;
                hasBattery = (status.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0
                    && status.BatteryChargeStatus != BatteryChargeStatus.Unknown
                    && status.BatteryLifePercent >= 0 && status.BatteryLifePercent <= 1;
                battery.Visible = hasBattery;
                if (hasBattery) battery.Text = Math.Round(status.BatteryLifePercent * 100) + "%";
            }
            trayButton.BackColor = dock.trayAccess == null ? Tile : Accent;
            trayButton.ForeColor = dock.trayAccess == null ? Color.White : Surface;
            trayButton.AccessibleDescription = dock.trayAccess == null ? "" : "Khay đang hiện. Bấm để ẩn lại.";
            var area = Screen.PrimaryScreen.Bounds;
            int width = hasBattery ? 383 : 330;
            Bounds = new Rectangle(area.Right - width - 12, area.Top + 10, width, 46);
        }

        static void WindowsShortcut(byte key)
        {
            const byte windows = 0x5B;
            const uint keyUp = 2;
            keybd_event(windows, 0, 0, UIntPtr.Zero);
            keybd_event(key, 0, 0, UIntPtr.Zero);
            keybd_event(key, 0, keyUp, UIntPtr.Zero);
            keybd_event(windows, 0, keyUp, UIntPtr.Zero);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) hints.Dispose();
            base.Dispose(disposing);
        }
    }
}
