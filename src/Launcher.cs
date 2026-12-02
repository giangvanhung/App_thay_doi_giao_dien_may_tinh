using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed partial class Dock
{
    static readonly Color Accent = Color.FromArgb(189, 209, 255);
    const int SearchHotkey = 1;
    bool shortcutRegistered;
    int shellMessage;
    Launcher launcher;

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool DeregisterShellHookWindow(IntPtr window);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int message = RegisterWindowMessage("SHELLHOOK");
        if (message != 0 && RegisterShellHookWindow(Handle)) shellMessage = message;
        shortcutRegistered = RegisterHotKey(Handle, SearchHotkey, 0x4003, (uint)Keys.Space);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (shellMessage != 0) DeregisterShellHookWindow(Handle);
        shellMessage = 0;
        if (shortcutRegistered) UnregisterHotKey(Handle, SearchHotkey);
        shortcutRegistered = false;
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x001A && themeChoice == 0 && IsHandleCreated)
            BeginInvoke((Action)ApplyPalette);
        if (message.Msg == 0x0312 && message.WParam.ToInt32() == SearchHotkey)
            OpenLauncher(0);
        const int ShellFlash = 0x8006;
        if (shellMessage != 0 && message.Msg == shellMessage && message.WParam.ToInt64() == ShellFlash)
            RequestAttention(message.LParam);
        base.WndProc(ref message);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        RoundGlassPanel(this, EventArgs.Empty);
    }

    static void RoundGlassPanel(object sender, EventArgs e)
    {
        var panel = (Control)sender;
        int width = panel.Width;
        int height = panel.Height;
        if (width < 8 || height < 8) return;
        using (var shape = GlassOutline(new Rectangle(0, 0, width, height), panel is Button ? 28 : 48))
        {
            var old = panel.Region;
            panel.Region = new Region(shape);
            if (old != null) old.Dispose();
        }
    }

    static GraphicsPath GlassOutline(Rectangle bounds, int diameter = 48)
    {
        float radius = Math.Min(diameter, Math.Min(bounds.Width, bounds.Height)) / 2f;
        float tangent = radius * 0.72f;
        float l = bounds.Left, t = bounds.Top, r = bounds.Right, b = bounds.Bottom;
        var shape = new GraphicsPath();
        shape.AddBezier(l, t + radius, l, t + radius - tangent, l + radius - tangent, t, l + radius, t);
        shape.AddBezier(r - radius, t, r - radius + tangent, t, r, t + radius - tangent, r, t + radius);
        shape.AddBezier(r, b - radius, r, b - radius + tangent, r - radius + tangent, b, r - radius, b);
        shape.AddBezier(l + radius, b, l + radius - tangent, b, l, b - radius + tangent, l, b - radius);
        shape.CloseFigure();
        return shape;
    }

    static void PaintGlassFrame(object sender, PaintEventArgs e)
    {
        var panel = (Control)sender;
        if (panel.ClientSize.Width < 12 || panel.ClientSize.Height < 12) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var border = GlassOutline(Rectangle.Inflate(panel.ClientRectangle, -2, -2)))
        using (var borderPen = new Pen(DarkPalette ? Color.FromArgb(101, 118, 147) : Color.FromArgb(121, 137, 163), 1.25f))
            e.Graphics.DrawPath(borderPen, border);
    }

    sealed class GlassBackdrop : Form
    {
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        GlassBackdrop()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            ApplyPalette();
            SizeChanged += RoundGlassPanel;
            Paint += PaintGlassFrame;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                // Tool window, never takes focus.
                parameters.ExStyle |= 0x08000080;
                return parameters;
            }
        }

        public void ApplyPalette()
        {
            BackColor = GlassSurface;
            Opacity = DarkPalette ? 0.72 : GlassOpacity;
            Invalidate();
        }

        public static GlassBackdrop Attach(Form surface)
        {
            var backdrop = new GlassBackdrop();
            EventHandler sync = delegate
            {
                if (!surface.Visible)
                {
                    backdrop.Hide();
                    return;
                }
                backdrop.Bounds = surface.Bounds;
                if (!backdrop.Visible) backdrop.Show();
                const uint noMoveSizeOrActivate = 0x0013;
                SetWindowPos(backdrop.Handle, surface.Handle, 0, 0, 0, 0, noMoveSizeOrActivate);
            };
            backdrop.MouseUp += delegate(object sender, MouseEventArgs e)
            {
                Point screen = backdrop.PointToScreen(e.Location);
                Control control = surface;
                while (true)
                {
                    var child = control.GetChildAtPoint(control.PointToClient(screen), GetChildAtPointSkip.Invisible);
                    if (child == null) break;
                    control = child;
                }
                var button = control as Button;
                if (e.Button == MouseButtons.Left && button != null && button.Enabled)
                {
                    var dockButton = button as DockButton;
                    if (dockButton != null) dockButton.MarkPointerFocus();
                    button.PerformClick();
                }
                if (e.Button == MouseButtons.Right)
                {
                    var menu = control.ContextMenuStrip ?? surface.ContextMenuStrip;
                    if (menu != null) menu.Show(screen);
                }
            };
            surface.VisibleChanged += sync;
            surface.LocationChanged += sync;
            surface.SizeChanged += sync;
            surface.Activated += sync;
            surface.Disposed += delegate { backdrop.Dispose(); };
            return backdrop;
        }
    }

    void OpenLauncher(int section)
    {
        if (!Visible) RevealDock();
        if (launcher == null || launcher.IsDisposed)
            launcher = new Launcher(this, section);
        else launcher.SelectSection(section);
        launcher.PlaceAboveDock();
        if (!launcher.Visible) launcher.Show(this);
        launcher.Activate();
        launcher.FocusSearch();
    }

    sealed class SearchResults : ListBox
    {
        public event EventHandler ViewChanged;

        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (ViewChanged != null && (message.Msg == 0x0115 || message.Msg == 0x020A
                || message.Msg == 0x0100 || message.Msg == 0x0197 || message.Msg == 0x0005))
                ViewChanged(this, EventArgs.Empty);
        }
    }

    sealed class ScrollRail : Control
    {
        const int TrackMargin = 5;
        readonly SearchResults list;
        int dragOffset;

        public ScrollRail(SearchResults list)
        {
            this.list = list;
            Width = SystemInformation.VerticalScrollBarWidth;
            TabStop = false;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            SetStyle(ControlStyles.Selectable, false);
            list.ViewChanged += delegate { Invalidate(); };
            list.SizeChanged += delegate { UpdateTrack(); };
            list.SelectedIndexChanged += delegate { Invalidate(); };
        }

        int Rows { get { return Math.Max(1, list.ClientSize.Height / list.ItemHeight); } }
        int Maximum { get { return Math.Max(0, list.Items.Count - Rows); } }
        int TrackHeight { get { return Math.Max(1, Height - TrackMargin * 2); } }
        int ThumbHeight { get { return Math.Min(TrackHeight, Math.Max(22, TrackHeight * Rows / Math.Max(1, list.Items.Count))); } }
        int ThumbTop { get { return TrackMargin + (TrackHeight - ThumbHeight) * Math.Max(0, list.TopIndex) / Math.Max(1, Maximum); } }

        public void UpdateTrack()
        {
            Visible = Maximum != 0;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(list.BackColor);
            if (Maximum == 0) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int left = (Width - 5) / 2;
            using (var track = new SolidBrush(GlassHover))
            using (var thumb = new SolidBrush(ActiveInk))
            using (var shape = GlassOutline(new Rectangle(left, ThumbTop, 5, ThumbHeight), 5))
            {
                e.Graphics.FillRectangle(track, left + 1, TrackMargin, 3, TrackHeight);
                e.Graphics.FillPath(thumb, shape);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || Maximum == 0) return;
            int offset = e.Y - ThumbTop;
            dragOffset = offset >= 0 && offset < ThumbHeight ? offset : ThumbHeight / 2;
            Capture = true;
            ScrollTo(e.Y);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture) ScrollTo(e.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Capture = false;
        }

        void ScrollTo(int y)
        {
            int maxTravel = Math.Max(1, TrackHeight - ThumbHeight);
            int position = Math.Max(0, Math.Min(maxTravel, y - dragOffset - TrackMargin));
            list.TopIndex = (position * Maximum + maxTravel / 2) / maxTravel;
            Invalidate();
        }
    }

    sealed class Launcher : Form
    {
        sealed class Entry
        {
            public string Name;
            public string Target;
            public string Detail;
            public Action Open;
        }

        readonly Dock dock;
        readonly Timer pointerTimer = new Timer { Interval = 100 };
        readonly System.Diagnostics.Stopwatch pointerAway = new System.Diagnostics.Stopwatch();
        readonly Dictionary<string, Bitmap> fileIcons = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        bool pointerEntered;
        readonly TextBox query = new TextBox();
        readonly SearchResults results = new SearchResults();
        readonly ScrollRail scrollRail;
        readonly Bitmap genericIcon = SystemIcons.Application.ToBitmap();
        readonly Label status = new Label();
        readonly Label heading = new Label();
        readonly string[] searches = { "", "", "" };
        bool changingSection;
        readonly Button[] sections = new Button[3];
        readonly Button pin = new DockButton();
        readonly Button open = new DockButton();
        readonly List<Entry> installed = new List<Entry>();
        List<Entry> visibleEntries = new List<Entry>();
        int section;

        public Launcher(Dock owner, int initialSection)
        {
            dock = owner;
            Text = "WaveDock · Trình mở ứng dụng";
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            SizeChanged += RoundGlassPanel;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = GlassSurface;
            Opacity = 0.97;
            ForeColor = GlassInk;
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Dpi;
            KeyPreview = true;
            var area = Screen.FromControl(owner).WorkingArea;
            ClientSize = new Size(Math.Min(584, area.Width - 24), Math.Min(428, Math.Max(290, owner.Top - area.Top - 40)));

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18, 13, 18, 12), RowCount = 6, ColumnCount = 1 };
            foreach (int height in new[] { 40, 40, 39 }) grid.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            Controls.Add(grid);
            var header = new Panel { Dock = DockStyle.Fill };
            heading.Font = new Font(Font.FontFamily, 15, FontStyle.Bold);
            heading.TextAlign = ContentAlignment.MiddleLeft;
            heading.Dock = DockStyle.Fill;
            var dismiss = new DockButton();
            ConfigureLauncherButton(dismiss, "×", 34);
            dismiss.Dock = DockStyle.Right;
            dismiss.AccessibleName = "Đóng bảng ứng dụng";
            dismiss.Click += delegate { Hide(); };
            header.Controls.Add(heading);
            header.Controls.Add(dismiss);
            grid.Controls.Add(header, 0, 0);
            query.AccessibleName = "Tìm ứng dụng hoặc cửa sổ";
            query.Dock = DockStyle.Fill;
            query.BackColor = DarkPalette ? GlassHover : Color.White;
            query.ForeColor = GlassInk;
            query.Font = new Font(Font.FontFamily, 13);
            grid.Controls.Add(query, 0, 1);

            var filters = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            string[] labels = { "Ứng dụng", "Cửa sổ", "Công cụ" };
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                var button = sections[i] = new DockButton();
                ConfigureLauncherButton(button, labels[i], 87);
                button.Height = 32;
                button.Click += delegate { SelectSection(index); FocusSearch(); };
                filters.Controls.Add(button);
            }
            grid.Controls.Add(filters, 0, 2);

            results.Dock = DockStyle.Fill;
            results.BackColor = DarkPalette ? GlassSurface : Color.White;
            results.ForeColor = GlassInk;
            results.BorderStyle = BorderStyle.None;
            results.IntegralHeight = false;
            results.DrawMode = DrawMode.OwnerDrawFixed;
            results.ItemHeight = 42;
            results.AccessibleName = "Kết quả tìm kiếm";
            results.DrawItem += DrawEntry;
            results.SelectedIndexChanged += delegate { UpdateActions(); };
            results.DoubleClick += delegate { OpenSelected(); };
            var listSurface = new Panel { Dock = DockStyle.Fill };
            scrollRail = new ScrollRail(results) { Dock = DockStyle.Right };
            listSurface.Controls.Add(results);
            listSurface.Controls.Add(scrollRail);
            scrollRail.BringToFront();
            grid.Controls.Add(listSurface, 0, 3);
            status.Dock = DockStyle.Fill;
            status.ForeColor = GlassInk;
            status.TextAlign = ContentAlignment.MiddleLeft;
            grid.Controls.Add(status, 0, 4);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.RightToLeft };
            ConfigureLauncherButton(open, "Mở", 66);
            open.Height = 32;
            open.BackColor = GlassPressed;
            open.Click += delegate { OpenSelected(); };
            ConfigureLauncherButton(pin, "Ghim vào Dock", 112);
            pin.Height = 32;
            pin.Click += delegate
            {
                var entry = Selected;
                if (entry == null || !File.Exists(entry.Target)) return;
                dock.ChangePin(entry.Target, dock.pins.Any(path => Same(path, entry.Target)));
                UpdateActions();
                results.Invalidate();
            };
            var browse = new DockButton();
            ConfigureLauncherButton(browse, "Chọn tệp…", 88);
            browse.Height = 32;
            browse.Click += delegate { dock.Browse(this); RefreshResults(); };
            actions.Controls.AddRange(new Control[] { open, pin, browse });
            grid.Controls.Add(actions, 0, 5);
            query.TextChanged += delegate { if (!changingSection) RefreshResults(); };
            KeyDown += HandleKeys;
            pointerTimer.Tick += CheckPointer;
            VisibleChanged += delegate
            {
                pointerEntered = Visible && PointerZone().Contains(Cursor.Position);
                pointerAway.Reset();
                pointerTimer.Enabled = Visible;
                if (!Visible) ClearFileIcons();
            };
            LoadCatalog();
            SelectSection(initialSection);
        }

        static void ConfigureLauncherButton(Button button, string label, int width)
        {
            Configure(button, label, width);
            button.Paint += delegate(object sender, PaintEventArgs e)
            {
                var bounds = Rectangle.Inflate(button.ClientRectangle, -1, -1);
                if (bounds.Width < 8 || bounds.Height < 8) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Color tone = DarkPalette ? Color.FromArgb(98, 118, 146) : Color.FromArgb(150, 169, 195);
                using (var outline = GlassOutline(bounds, 26))
                using (var pen = new Pen(button.Enabled ? tone : GlassPressed))
                    e.Graphics.DrawPath(pen, outline);
            };
        }

        Rectangle PointerZone()
        {
            var zone = Rectangle.Union(Bounds, dock.Bounds);
            if (dock.systemBar != null && dock.systemBar.Visible)
                zone = Rectangle.Union(zone, dock.systemBar.Bounds);
            return Rectangle.Inflate(zone, 8, 8);
        }

        void CheckPointer(object sender, EventArgs e)
        {
            if (PointerZone().Contains(Cursor.Position) || dock.ownedDialogOpen)
            {
                pointerEntered = true;
                pointerAway.Reset();
                return;
            }
            if (!pointerEntered) return;
            if (!pointerAway.IsRunning) pointerAway.Start();
            if (pointerAway.ElapsedMilliseconds >= 550) Hide();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                pointerTimer.Dispose();
                ClearFileIcons();
                genericIcon.Dispose();
            }
            base.Dispose(disposing);
        }

        void ClearFileIcons()
        {
            foreach (var bitmap in fileIcons.Values)
                if (bitmap != null) bitmap.Dispose();
            fileIcons.Clear();
        }

        public void PlaceAboveDock()
        {
            var area = Screen.FromControl(dock).WorkingArea;
            int top = dock.systemBar != null && dock.systemBar.Visible ? dock.systemBar.Top : dock.Top;
            Location = new Point(area.Left + (area.Width - Width) / 2, Math.Max(area.Top, top - Height - 8));
        }

        Entry Selected { get { return results.SelectedIndex < 0 ? null : visibleEntries[results.SelectedIndex]; } }

        public void FocusSearch() { query.Focus(); }

        public void SelectSection(int value)
        {
            searches[section] = query.Text;
            section = value;
            if (value == 1) dock.RefreshApps();
            heading.Text = new[] { "Tìm ứng dụng", "Cửa sổ đang mở", "Công cụ Windows" }[section];
            query.AccessibleName = heading.Text;
            changingSection = true;
            try { query.Text = searches[section]; }
            finally { changingSection = false; }
            for (int i = 0; i < sections.Length; i++)
            {
                sections[i].BackColor = i == value ? GlassPressed : Color.Transparent;
                sections[i].FlatAppearance.MouseOverBackColor = i == value ? Accent : GlassHover;
                sections[i].FlatAppearance.MouseDownBackColor = i == value ? Accent : GlassHover;
                sections[i].AccessibleDescription = i == value ? "Đang chọn" : "";
            }
            RefreshResults();
        }

        void LoadCatalog()
        {
            foreach (var root in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
            {
                var pending = new Stack<string>();
                pending.Push(Environment.GetFolderPath(root));
                while (pending.Count != 0)
                {
                    var folder = pending.Pop();
                    if (!Directory.Exists(folder)) continue;
                    try
                    {
                        foreach (var subfolder in Directory.GetDirectories(folder))
                            if ((File.GetAttributes(subfolder) & FileAttributes.ReparsePoint) == 0) pending.Push(subfolder);
                        foreach (var path in Directory.GetFiles(folder, "*.lnk"))
                            installed.Add(FileEntry(path, "Start"));
                    }
                    catch (UnauthorizedAccessException) { }
                    catch (IOException) { }
                }
            }
        }

        Entry FileEntry(string path, string detail)
        {
            return new Entry { Name = Same(path, ExplorerPath) ? "File Explorer" : Path.GetFileNameWithoutExtension(path), Target = path, Detail = detail, Open = delegate { dock.Launch(path); } };
        }

        Entry Tool(string name, string command)
        {
            return new Entry { Name = name, Detail = "Windows", Open = delegate { dock.Launch(command); } };
        }

        static string SearchKey(string text)
        {
            var decomposed = text.ToLowerInvariant().Replace('đ', 'd').Normalize(System.Text.NormalizationForm.FormD);
            return new string(decomposed.Where(character => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(character) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
        }

        void RefreshResults()
        {
            IEnumerable<Entry> entries;
            if (section == 1)
                entries = dock.windows.Select(window => new Entry { Name = window.Title, Target = window.Path, Detail = "Đang mở", Open = delegate { ActivateWindow(window.Handle); } });
            else if (section == 2)
                entries = new[] { Tool("Cài đặt Windows", "ms-settings:"), Tool("Cài đặt thanh tác vụ", "ms-settings:taskbar"), Tool("File Explorer", "explorer.exe"),
                    Tool("Trình quản lý tác vụ", "taskmgr.exe"), Tool("Máy tính", "calc.exe"), Tool("Bảng điều khiển", "control.exe") };
            else
                entries = new[] { FileEntry(ExplorerPath, "File Explorer") }.Concat(dock.pins.Where(path => !Same(path, ExplorerPath)).Select(path => FileEntry(path, "Đã ghim"))).Concat(installed.OrderBy(entry => entry.Name))
                    .GroupBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase).Select(group => group.First());

            string term = SearchKey(query.Text.Trim());
            var words = term.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var matches = entries.Select(entry => new { Entry = entry, Key = SearchKey(entry.Name) })
                .Where(item => words.All(word => item.Key.Contains(word)));
            if (term.Length != 0) matches = matches.OrderBy(item => item.Key.StartsWith(term, StringComparison.Ordinal) ? 0 : 1).ThenBy(item => item.Key);
            results.BeginUpdate();
            try
            {
                results.Items.Clear();
                visibleEntries = matches.Select(item => item.Entry).ToList();
                results.Items.AddRange(visibleEntries.Select(entry => (object)entry.Name).ToArray());
                if (results.Items.Count != 0) results.SelectedIndex = 0;
            }
            finally { results.EndUpdate(); }
            scrollRail.UpdateTrack();
            status.Text = visibleEntries.Count == 0 ? "Không tìm thấy kết quả" : visibleEntries.Count + " kết quả  ·  ↑ ↓ để chọn  ·  Enter để mở";
            UpdateActions();
        }

        void UpdateActions()
        {
            var entry = Selected;
            open.Enabled = entry != null;
            pin.Enabled = entry != null && !Same(entry.Target, ExplorerPath) && File.Exists(entry.Target);
            pin.Text = pin.Enabled && dock.pins.Any(path => Same(path, entry.Target)) ? "Bỏ ghim" : "Ghim vào Dock";
        }

        void DrawEntry(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= visibleEntries.Count) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            var entry = visibleEntries[e.Index];
            using (var brush = new SolidBrush(selected ? GlassHover : results.BackColor)) e.Graphics.FillRectangle(brush, e.Bounds);
            var detail = dock.pins.Any(path => Same(path, entry.Target)) ? "Đã ghim" : entry.Detail;
            var badge = new Rectangle(e.Bounds.X + 10, e.Bounds.Y + 8, 26, 26);
            Bitmap bitmap = null;
            if (entry.Target != null && !fileIcons.TryGetValue(entry.Target, out bitmap))
            {
                if (fileIcons.Count >= 24) ClearFileIcons();
                fileIcons[entry.Target] = bitmap = LoadFileIcon(entry.Target);
            }
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(bitmap ?? genericIcon, badge);
            var nameBounds = new Rectangle(e.Bounds.X + 46, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 146), e.Bounds.Height);
            var detailBounds = new Rectangle(e.Bounds.Right - 96, e.Bounds.Y, 84, e.Bounds.Height);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics, entry.Name, Font, nameBounds, GlassInk, flags);
            TextRenderer.DrawText(e.Graphics, detail, Font, detailBounds, GlassInk, flags | TextFormatFlags.Right);
            if (selected)
            {
                int markerWidth = (e.State & DrawItemState.Focus) != 0 ? 4 : 3;
                using (var brush = new SolidBrush(ActiveInk)) e.Graphics.FillRectangle(brush, e.Bounds.X, e.Bounds.Y + 7, markerWidth, e.Bounds.Height - 14);
            }
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Tab) || keyData == (Keys.Control | Keys.Shift | Keys.Tab))
            {
                SelectSection((section + ((keyData & Keys.Shift) != 0 ? 2 : 1)) % sections.Length);
                FocusSearch();
                return true;
            }
            return base.ProcessCmdKey(ref message, keyData);
        }

        void HandleKeys(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Hide();
            else if (e.KeyCode == Keys.Enter && (query.Focused || results.Focused)) OpenSelected();
            else if (query.Focused && (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up) && results.Items.Count > 0)
                results.SelectedIndex = Math.Max(0, Math.Min(results.Items.Count - 1, results.SelectedIndex + (e.KeyCode == Keys.Down ? 1 : -1)));
            else return;
            e.SuppressKeyPress = true;
        }

        void OpenSelected()
        {
            var entry = Selected;
            if (entry == null) return;
            Hide();
            entry.Open();
        }
    }
}
