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
    static readonly Color Surface = Color.FromArgb(38, 39, 48);
    static readonly Color Tile = Color.FromArgb(53, 55, 67);
    static readonly Color HoverSurface = Color.FromArgb(71, 74, 88);
    static readonly Color Accent = Color.FromArgb(189, 209, 255);
    static readonly Color Muted = Color.FromArgb(206, 210, 224);
    const int SearchHotkey = 1;
    bool shortcutRegistered;
    Launcher launcher;

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window, int id);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        shortcutRegistered = RegisterHotKey(Handle, SearchHotkey, 0x4003, (uint)Keys.Space);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (shortcutRegistered) UnregisterHotKey(Handle, SearchHotkey);
        shortcutRegistered = false;
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x0312 && message.WParam.ToInt32() == SearchHotkey)
            OpenLauncher(0);
        base.WndProc(ref message);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 40 || Height < 40) return;
        const int diameter = 36;
        using (var shape = new GraphicsPath())
        {
            shape.AddArc(0, 0, diameter, diameter, 180, 90);
            shape.AddArc(Width - diameter, 0, diameter, diameter, 270, 90);
            shape.AddArc(Width - diameter, Height - diameter, diameter, diameter, 0, 90);
            shape.AddArc(0, Height - diameter, diameter, diameter, 90, 90);
            shape.CloseFigure();
            var old = Region;
            Region = new Region(shape);
            if (old != null) old.Dispose();
        }
    }

    void OpenLauncher(int section)
    {
        if (!Visible) RevealDock();
        if (launcher == null || launcher.IsDisposed)
            launcher = new Launcher(this, section);
        else launcher.SelectSection(section);
        if (!launcher.Visible) launcher.Show(this);
        launcher.Activate();
        launcher.FocusSearch();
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
        readonly TextBox query = new TextBox();
        readonly ListBox results = new ListBox();
        readonly Label status = new Label();
        readonly Label heading = new Label();
        readonly string[] searches = { "", "", "" };
        bool changingSection;
        readonly Button[] sections = new Button[3];
        readonly Button pin = new Button();
        readonly Button open = new Button();
        readonly List<Entry> installed = new List<Entry>();
        List<Entry> visibleEntries = new List<Entry>();
        int section;

        public Launcher(Dock owner, int initialSection)
        {
            dock = owner;
            Text = "WaveDock · Trình mở ứng dụng";
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Surface;
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Dpi;
            KeyPreview = true;
            var area = Screen.FromControl(owner).WorkingArea;
            ClientSize = new Size(Math.Min(648, area.Width - 24), Math.Min(428, Math.Max(290, owner.Top - area.Top - 40)));
            Location = new Point(area.Left + (area.Width - Width) / 2, Math.Max(area.Top, owner.Top - Height - 12));

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20, 14, 20, 12), RowCount = 6, ColumnCount = 1 };
            foreach (int height in new[] { 36, 40, 56 }) grid.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            Controls.Add(grid);
            heading.Font = new Font(Font.FontFamily, 16, FontStyle.Bold);
            heading.Dock = DockStyle.Fill;
            grid.Controls.Add(heading, 0, 0);
            query.AccessibleName = "Tìm ứng dụng hoặc cửa sổ";
            query.Dock = DockStyle.Fill;
            query.BackColor = Tile;
            query.ForeColor = Color.White;
            query.Font = new Font(Font.FontFamily, 13);
            grid.Controls.Add(query, 0, 1);

            var filters = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            string[] labels = { "Ứng dụng", "Cửa sổ", "Công cụ" };
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                var button = sections[i] = new Button();
                dock.Configure(button, labels[i], 104);
                button.Height = 44;
                button.Click += delegate { SelectSection(index); FocusSearch(); };
                filters.Controls.Add(button);
            }
            grid.Controls.Add(filters, 0, 2);

            results.Dock = DockStyle.Fill;
            results.BackColor = Tile;
            results.ForeColor = Color.White;
            results.BorderStyle = BorderStyle.None;
            results.IntegralHeight = false;
            results.DrawMode = DrawMode.OwnerDrawFixed;
            results.ItemHeight = 38;
            results.AccessibleName = "Kết quả tìm kiếm";
            results.DrawItem += DrawEntry;
            results.SelectedIndexChanged += delegate { UpdateActions(); };
            results.DoubleClick += delegate { OpenSelected(); };
            grid.Controls.Add(results, 0, 3);
            status.Dock = DockStyle.Fill;
            status.ForeColor = Muted;
            status.TextAlign = ContentAlignment.MiddleLeft;
            grid.Controls.Add(status, 0, 4);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.RightToLeft };
            dock.Configure(open, "Mở", 84);
            open.Height = 44;
            open.Click += delegate { OpenSelected(); };
            dock.Configure(pin, "Ghim vào Dock", 126);
            pin.Height = 44;
            pin.Click += delegate
            {
                var entry = Selected;
                if (entry == null || !File.Exists(entry.Target)) return;
                dock.ChangePin(entry.Target, dock.pins.Any(path => Same(path, entry.Target)));
                UpdateActions();
                results.Invalidate();
            };
            var browse = new Button();
            dock.Configure(browse, "Chọn tệp…", 100);
            browse.Height = 44;
            browse.Click += delegate { dock.Browse(this); RefreshResults(); };
            actions.Controls.AddRange(new Control[] { open, pin, browse });
            grid.Controls.Add(actions, 0, 5);
            query.TextChanged += delegate { if (!changingSection) RefreshResults(); };
            KeyDown += HandleKeys;
            LoadCatalog();
            SelectSection(initialSection);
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
                sections[i].BackColor = i == value ? Accent : Tile;
                sections[i].ForeColor = i == value ? Surface : Color.White;
                sections[i].FlatAppearance.MouseOverBackColor = i == value ? Accent : HoverSurface;
                sections[i].FlatAppearance.MouseDownBackColor = i == value ? Accent : HoverSurface;
                sections[i].FlatAppearance.BorderColor = i == value ? Accent : Muted;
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
            return new Entry { Name = Path.GetFileNameWithoutExtension(path), Target = path, Detail = detail, Open = delegate { dock.Launch(path); } };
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
                entries = dock.pins.Select(path => FileEntry(path, "Đã ghim")).Concat(installed.OrderBy(entry => entry.Name))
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
            status.Text = visibleEntries.Count == 0 ? "Không tìm thấy kết quả" : visibleEntries.Count + " kết quả  ·  ↑ ↓ để chọn  ·  Enter để mở";
            UpdateActions();
        }

        void UpdateActions()
        {
            var entry = Selected;
            open.Enabled = entry != null;
            pin.Enabled = entry != null && File.Exists(entry.Target);
            pin.Text = pin.Enabled && dock.pins.Any(path => Same(path, entry.Target)) ? "Bỏ ghim" : "Ghim vào Dock";
        }

        void DrawEntry(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= visibleEntries.Count) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            var entry = visibleEntries[e.Index];
            using (var brush = new SolidBrush(selected ? HoverSurface : Tile)) e.Graphics.FillRectangle(brush, e.Bounds);
            var detail = dock.pins.Any(path => Same(path, entry.Target)) ? "Đã ghim" : entry.Detail;
            var nameBounds = new Rectangle(e.Bounds.X + 12, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 112), e.Bounds.Height);
            var detailBounds = new Rectangle(e.Bounds.Right - 96, e.Bounds.Y, 84, e.Bounds.Height);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics, entry.Name, Font, nameBounds, Color.White, flags);
            TextRenderer.DrawText(e.Graphics, detail, Font, detailBounds, Muted, flags | TextFormatFlags.Right);
            if (selected)
            {
                using (var brush = new SolidBrush(Accent)) e.Graphics.FillRectangle(brush, e.Bounds.X, e.Bounds.Y + 7, 3, e.Bounds.Height - 14);
                e.DrawFocusRectangle();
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
            if (e.KeyCode == Keys.Escape) Close();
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
            entry.Open();
            Close();
        }
    }
}
