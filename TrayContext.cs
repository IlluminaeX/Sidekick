namespace Sidekick;

internal sealed class TrayContext : ApplicationContext
{
    readonly AppConfig config;
    readonly AppMonitor monitor;
    readonly NotifyIcon tray;
    readonly ContextMenuStrip menu;
    readonly ToolStripMenuItem statusItem, pauseItem;
    readonly Control invoker;
    readonly RegisteredWaitHandle showRegistration;
    MainForm form;

    public TrayContext(bool startHidden, EventWaitHandle showSignal)
    {
        config = AppConfig.Load();
        monitor = new AppMonitor(config);

        // Hidden control used to marshal the "show window" signal back onto the UI thread.
        invoker = new Control();
        _ = invoker.Handle;

        statusItem = new ToolStripMenuItem("Starting…") { Enabled = false };
        var openItem = new ToolStripMenuItem("Open Sidekick", null, (_, _) => ShowWindow()) { Font = Theme.ButtonFont };
        pauseItem = new ToolStripMenuItem("Pause everything", null, (_, _) => monitor.SetPaused(!config.Paused));
        var exitItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitApp());

        menu = new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            Font = Theme.Body,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Padding = new Padding(2, 4, 2, 4),
        };
        menu.Items.AddRange(new ToolStripItem[]
        {
            statusItem, new ToolStripSeparator(), openItem, pauseItem, new ToolStripSeparator(), exitItem,
        });
        foreach (ToolStripItem item in menu.Items)
            if (item is ToolStripMenuItem) item.Padding = new Padding(4, 5, 4, 5);

        tray = new NotifyIcon
        {
            Icon = AppIcons.Idle,
            Text = "Sidekick",
            ContextMenuStrip = menu,
            Visible = true,
        };
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowWindow(); };

        monitor.Changed += UpdateTray;
        showRegistration = ThreadPool.RegisterWaitForSingleObject(showSignal, (_, _) =>
        {
            try { invoker.BeginInvoke(new Action(ShowWindow)); } catch { }
        }, null, Timeout.Infinite, false);

        StartupRegistration.Refresh();

        monitor.Start();
        if (!startHidden || config.Rules.Count == 0) ShowWindow();

        string testPage = Environment.GetEnvironmentVariable("SIDEKICK_TEST_PAGE");
        if (AppConfig.IsTestProfile && form != null && testPage != null)
        {
            if (testPage.StartsWith("rule:") && int.TryParse(testPage[5..], out int idx))
                form.OpenRule(idx);
            else if (testPage.StartsWith("picker:") && int.TryParse(testPage[7..], out int pidx))
            {
                form.OpenRule(pidx);
                form.OpenTriggerPicker();
            }
        }
    }

    void ShowWindow()
    {
        if (form == null || form.IsDisposed)
        {
            form = new MainForm(config, monitor);
            form.HiddenToTray += (_, _) => ShowTrayHintOnce();
        }
        if (!form.Visible) form.Show();
        if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
        form.Activate();
    }

    void ShowTrayHintOnce()
    {
        if (config.TrayHintShown) return;
        config.TrayHintShown = true;
        config.Save();
        tray.ShowBalloonTip(4000, "Sidekick is still running",
            "It keeps watching your apps from the tray. Right-click the icon to exit.", ToolTipIcon.None);
    }

    void UpdateTray()
    {
        bool paused = monitor.Paused;
        int open = 0, active = 0;
        SidekickRule closing = null;
        foreach (var rule in config.Rules)
        {
            var st = monitor.Get(rule);
            if (st.CompanionRunning) open++;
            if (RuleStatus.IsActive(rule, st, paused)) active++;
            if (st.Countdown != null) closing ??= rule;
        }

        var icon = paused ? AppIcons.Paused : active > 0 ? AppIcons.Active : AppIcons.Idle;
        if (!ReferenceEquals(tray.Icon, icon)) tray.Icon = icon;

        int total = config.Rules.Count;
        string status = paused ? "Paused"
            : closing != null ? $"Closing {closing.Companion.Name} in {monitor.Get(closing).Countdown}s"
            : total == 0 ? "No sidekicks set up"
            : $"{open} of {total} sidekick{(total == 1 ? "" : "s")} open";

        statusItem.Text = status;
        pauseItem.Checked = paused;
        string tip = "Sidekick\n" + status;
        tray.Text = tip.Length > 127 ? tip[..127] : tip;
    }

    void ExitApp()
    {
        monitor.Changed -= UpdateTray;
        monitor.Dispose();
        showRegistration.Unregister(null);
        tray.Visible = false;
        tray.Dispose();
        if (form != null && !form.IsDisposed)
        {
            form.AllowClose = true;
            form.Close();
            form.Dispose();
        }
        invoker.Dispose();
        ExitThread();
    }
}

internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() { RoundedEdges = false; }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var b = new SolidBrush(Theme.Surface);
        e.Graphics.FillRectangle(b, e.AffectedBounds);
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
    {
        using var b = new SolidBrush(Theme.Surface);
        e.Graphics.FillRectangle(b, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var p = new Pen(Theme.BorderStrong);
        e.Graphics.DrawRectangle(p, new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1));
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled) return;
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = Theme.RoundRect(new RectangleF(4, 1, e.Item.Width - 8, e.Item.Height - 2), 5);
        using var b = new SolidBrush(Theme.SurfaceRaised);
        g.FillPath(b, path);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        int y = e.Item.Height / 2;
        using var p = new Pen(Theme.Border);
        e.Graphics.DrawLine(p, 10, y, e.Item.Width - 10, y);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Theme.Text : Theme.TextDim;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        TextRenderer.DrawText(e.Graphics, "", Theme.GlyphSmall, e.ImageRectangle, Theme.Accent2,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}
