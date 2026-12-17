using System.Diagnostics;

namespace Sidekick;

internal sealed record AppCandidate(AppRef App, Bitmap Icon, bool Windowed);

/// <summary>Pick one or more apps from what's running now, or browse for an .exe.</summary>
internal sealed class ProcessPickerForm : Form
{
    readonly HashSet<string> exclude;
    readonly bool multi;
    readonly SearchBox search;
    readonly AppListPanel list;
    readonly FlatButton addButton;
    readonly List<string> selected = new();   // ordered, so picks come back in click order
    List<AppCandidate> candidates = new();
    List<AppRef> browsed;

    public List<AppRef> SelectedApps => browsed ?? selected
        .Select(exe => candidates.FirstOrDefault(c => AppInfo.Same(c.App.ExeName, exe))?.App)
        .Where(a => a != null)
        .ToList();

    public ProcessPickerForm(string title, string subtitle, IEnumerable<string> excludeExes, bool multiSelect)
    {
        exclude = new HashSet<string>(excludeExes ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        multi = multiSelect;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = title;
        Icon = AppIcons.Window;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        ClientSize = new Size(470, 600);
        MinimumSize = new Size(420, 460);
        Padding = new Padding(20, 16, 20, 10);

        var heading = new TextBlock { Dock = DockStyle.Top, Height = 50, Text = title, Subtitle = subtitle };
        search = new SearchBox { Dock = DockStyle.Top, Height = 40 };
        list = new AppListPanel { Dock = DockStyle.Fill, EmptyTitle = "Looking for apps…", EmptyGlyph = "" };
        var footer = new SectionBar { Dock = DockStyle.Bottom, Height = 58 };
        var browseButton = new FlatButton { Text = "Browse…", Glyph = "" };
        var cancelButton = new FlatButton { Text = "Cancel" };
        addButton = new FlatButton { Text = multi ? "Add" : "Choose", Primary = true, Glyph = "", Enabled = false };
        footer.AddLeftButton(browseButton);
        footer.AddButton(cancelButton);
        footer.AddButton(addButton);

        Controls.Add(list);
        Controls.Add(footer);
        Controls.Add(Spacer.Top(12));
        Controls.Add(search);
        Controls.Add(Spacer.Top(14));
        Controls.Add(heading);
        ResumeLayout(false);
        PerformLayout();

        browseButton.Click += (_, _) => Browse();
        cancelButton.Click += (_, _) => DialogResult = DialogResult.Cancel;
        addButton.Click += (_, _) => { if (selected.Count > 0) DialogResult = DialogResult.OK; };
        search.Box.TextChanged += (_, _) => Filter();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.StyleWindow(Handle, Theme.Bg);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            DialogResult = DialogResult.Cancel;
            return true;
        }
        if (keyData == Keys.Enter && selected.Count > 0)
        {
            DialogResult = DialogResult.OK;
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        search.Box.Focus();
        var found = await Task.Run(() => ProcessScanner.Scan(exclude));
        if (IsDisposed)
        {
            foreach (var c in found) c.Icon?.Dispose();
            return;
        }
        candidates = found;
        Filter();
    }

    void Browse()
    {
        using var dialog = new OpenFileDialog
        {
            Title = multi ? "Choose apps" : "Choose an app",
            Filter = "Programs (*.exe)|*.exe",
            Multiselect = multi,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        browsed = dialog.FileNames.Select(AppInfo.FromPath).ToList();
        DialogResult = DialogResult.OK;
    }

    void Filter()
    {
        string q = search.Box.Text.Trim();
        var rows = new List<Control>();
        foreach (var c in candidates)
        {
            if (q.Length > 0
                && !c.App.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                && !c.App.ExeName.Contains(q, StringComparison.OrdinalIgnoreCase))
                continue;

            var row = new AppRow
            {
                Title = c.App.Name,
                Subtitle = c.App.ExeName + ".exe" + (c.Windowed ? "" : "   ·   background"),
                AppIcon = c.Icon,
                Selectable = true,
                Item = c,
            };
            row.SetSelected(selected.Contains(c.App.ExeName, StringComparer.OrdinalIgnoreCase));
            row.SelectedChanged += (_, _) => OnRowSelected(row, c);
            row.DoubleClick += (_, _) =>
            {
                if (multi) return;
                SelectOnly(row, c);
                DialogResult = DialogResult.OK;
            };
            rows.Add(row);
        }

        list.EmptyGlyph = q.Length == 0 ? "" : "";
        list.EmptyTitle = q.Length == 0 ? "No apps found" : $"Nothing matches “{q}”";
        list.EmptySubtitle = "Open the app first, or use Browse to pick its .exe.";
        list.SetRows(rows);
    }

    void OnRowSelected(AppRow row, AppCandidate c)
    {
        if (!multi)
        {
            if (row.Selected) SelectOnly(row, c);
            else selected.Clear();
        }
        else if (row.Selected)
        {
            if (!selected.Contains(c.App.ExeName, StringComparer.OrdinalIgnoreCase)) selected.Add(c.App.ExeName);
        }
        else
        {
            selected.RemoveAll(s => AppInfo.Same(s, c.App.ExeName));
        }
        UpdateFooter();
    }

    void SelectOnly(AppRow row, AppCandidate c)
    {
        selected.Clear();
        selected.Add(c.App.ExeName);
        foreach (var other in list.Controls.OfType<AppRow>())
            other.SetSelected(other == row);
        UpdateFooter();
    }

    void UpdateFooter()
    {
        int n = selected.Count;
        addButton.Enabled = n > 0;
        addButton.Text = !multi ? "Choose" : n > 1 ? $"Add {n} apps" : "Add";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // Rows draw these bitmaps; dispose the rows first.
            list.SetRows(Array.Empty<Control>());
            foreach (var c in candidates) c.Icon?.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal static class ProcessScanner
{
    // Windows plumbing nobody wants as a sidekick or trigger.
    static readonly HashSet<string> Ignore = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer", "dwm", "sihost", "ctfmon", "conhost", "RuntimeBroker", "SearchHost", "SearchApp",
        "StartMenuExperienceHost", "ShellExperienceHost", "TextInputHost", "ApplicationFrameHost",
        "LockApp", "Widgets", "WidgetService", "SecurityHealthSystray", "dllhost", "taskhostw",
        "smartscreen", "svchost", "fontdrvhost", "PhoneExperienceHost", "CrossDeviceService",
        "msedgewebview2", "backgroundTaskHost", "UserOOBEBroker", "ShellHost", "Idle", "System",
        "OpenConsole", "dotnet", "tailscaled",
    };

    public static List<AppCandidate> Scan(HashSet<string> exclude)
    {
        int session = Process.GetCurrentProcess().SessionId;
        string windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var found = new Dictionary<string, (string Path, bool Windowed)>(StringComparer.OrdinalIgnoreCase);

        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    if (p.SessionId != session) continue;
                    string name = p.ProcessName;
                    if (Ignore.Contains(name) || exclude.Contains(name) || AppInfo.Same(name, AppInfo.SelfExeName)) continue;

                    bool windowed = p.MainWindowHandle != IntPtr.Zero;
                    if (found.TryGetValue(name, out var existing))
                    {
                        if (windowed && !existing.Windowed) found[name] = (existing.Path, true);
                        continue;
                    }

                    string path = Native.GetProcessPath(p.Id);
                    if (path == null) continue;
                    found[name] = (path, windowed);
                }
                catch { }
            }
        }

        return found
            // System processes are noise unless they show a window (e.g. Remote Desktop).
            .Where(kv => kv.Value.Windowed || !kv.Value.Path.StartsWith(windowsDir, StringComparison.OrdinalIgnoreCase))
            .Select(kv => new AppCandidate(AppInfo.FromPath(kv.Value.Path), AppInfo.LoadIcon(kv.Value.Path), kv.Value.Windowed))
            .OrderByDescending(c => c.Windowed)
            .ThenBy(c => c.App.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
