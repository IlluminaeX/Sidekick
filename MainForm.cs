namespace Sidekick;

internal sealed class MainForm : Form
{
    readonly AppConfig config;
    readonly AppMonitor monitor;

    // Overview page
    readonly Panel overviewPage;
    readonly HeaderControl header;
    readonly StatusCard card;
    readonly SectionBar sidekickSection;
    readonly AppListPanel ruleList;
    readonly ToggleSwitch startupToggle, pauseToggle;
    readonly Dictionary<string, RuleCard> ruleCards = new();

    // Detail page
    readonly Panel rulePage;
    readonly RuleHeader ruleHeader;
    readonly SectionBar triggerSection;
    readonly AppListPanel triggerList;
    readonly ToggleSwitch enabledToggle, closeToggle, keepToggle;
    readonly DelayStepper delayStepper;
    readonly FlatButton removeButton;
    readonly Dictionary<string, AppRow> triggerRows = new(StringComparer.OrdinalIgnoreCase);
    readonly System.Windows.Forms.Timer confirmTimer = new() { Interval = 3000 };

    SidekickRule current;
    bool confirmingRemove;

    public bool AllowClose { get; set; }
    public event EventHandler HiddenToTray;

    public MainForm(AppConfig config, AppMonitor monitor)
    {
        this.config = config;
        this.monitor = monitor;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Sidekick";
        Icon = AppIcons.Window;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(500, 740);
        MinimumSize = new Size(460, 640);
        Padding = new Padding(22, 18, 22, 12);
        DoubleBuffered = true;

        // ── Overview ───────────────────────────────────────────
        overviewPage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        header = new HeaderControl
        {
            Dock = DockStyle.Top,
            Height = 60,
            Text = "Sidekick",
            Subtitle = "Opens your helper apps alongside the apps that need them",
        };
        card = new StatusCard { Dock = DockStyle.Top, Height = 104 };
        sidekickSection = new SectionBar { Dock = DockStyle.Top, Height = 40, Label = "SIDEKICKS" };
        var addSidekickButton = new FlatButton { Text = "Add sidekick", Glyph = "", Primary = true };
        sidekickSection.AddButton(addSidekickButton);
        ruleList = new AppListPanel
        {
            Dock = DockStyle.Fill,
            EmptyTitle = "No sidekicks yet",
            EmptySubtitle = "A sidekick is an app, like a VPN or a chat app, that opens when any of its trigger apps start and closes once they've all exited.",
        };
        var overviewFooter = new FooterPanel { Dock = DockStyle.Bottom, Height = 108, Padding = new Padding(0, 12, 0, 0) };
        startupToggle = new ToggleSwitch { Dock = DockStyle.Top, Height = 46, Text = "Start with Windows", Description = "Launch quietly into the tray when you sign in" };
        pauseToggle = new ToggleSwitch { Dock = DockStyle.Top, Height = 46, Text = "Pause everything", Description = "Don't open or close any sidekicks until you resume" };
        overviewFooter.Controls.Add(pauseToggle);
        overviewFooter.Controls.Add(startupToggle);

        // Fill first, then edges; Top-docked controls are added bottom-most first.
        overviewPage.Controls.Add(ruleList);
        overviewPage.Controls.Add(overviewFooter);
        overviewPage.Controls.Add(Spacer.Top(8));
        overviewPage.Controls.Add(sidekickSection);
        overviewPage.Controls.Add(Spacer.Top(16));
        overviewPage.Controls.Add(card);
        overviewPage.Controls.Add(Spacer.Top(18));
        overviewPage.Controls.Add(header);

        // ── Sidekick detail ────────────────────────────────────
        rulePage = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Visible = false };
        var topBar = new SectionBar { Dock = DockStyle.Top, Height = 40 };
        var backButton = new FlatButton { Text = "All sidekicks", Glyph = "" };
        removeButton = new FlatButton { Text = "Remove", Glyph = "", Danger = true };
        topBar.AddLeftButton(backButton);
        topBar.AddButton(removeButton);
        ruleHeader = new RuleHeader { Dock = DockStyle.Top, Height = 92 };
        triggerSection = new SectionBar { Dock = DockStyle.Top, Height = 40, Label = "OPENS WITH" };
        var addTriggersButton = new FlatButton { Text = "Add apps", Glyph = "", Primary = true };
        triggerSection.AddButton(addTriggersButton);
        triggerList = new AppListPanel
        {
            Dock = DockStyle.Fill,
            EmptyGlyph = "",
            EmptyTitle = "No trigger apps yet",
            EmptySubtitle = "Add the apps that should open this sidekick. It opens when the first one starts and closes after the last one exits.",
        };
        var settings = new FooterPanel { Dock = DockStyle.Bottom, Height = 196, Padding = new Padding(0, 10, 0, 0) };
        enabledToggle = new ToggleSwitch { Dock = DockStyle.Top, Height = 46, Text = "Enabled", Description = "Open and close this sidekick automatically" };
        closeToggle = new ToggleSwitch { Dock = DockStyle.Top, Height = 46, Text = "Close when the last app exits", Description = "Turn off to only ever open it" };
        keepToggle = new ToggleSwitch { Dock = DockStyle.Top, Height = 46, Text = "Leave it open if it was already running", Description = "Only close it if Sidekick was the one that opened it" };
        delayStepper = new DelayStepper { Dock = DockStyle.Top, Height = 46, Text = "Close delay", Description = "Wait in case you reopen an app" };
        settings.Controls.Add(delayStepper);
        settings.Controls.Add(keepToggle);
        settings.Controls.Add(closeToggle);
        settings.Controls.Add(enabledToggle);

        rulePage.Controls.Add(triggerList);
        rulePage.Controls.Add(settings);
        rulePage.Controls.Add(Spacer.Top(6));
        rulePage.Controls.Add(triggerSection);
        rulePage.Controls.Add(Spacer.Top(14));
        rulePage.Controls.Add(ruleHeader);
        rulePage.Controls.Add(Spacer.Top(12));
        rulePage.Controls.Add(topBar);

        Controls.Add(rulePage);
        Controls.Add(overviewPage);
        ResumeLayout(false);
        PerformLayout();

        // ── Wiring ─────────────────────────────────────────────
        addSidekickButton.Click += (_, _) => AddSidekick();
        backButton.Click += (_, _) => ShowOverview();
        removeButton.Click += (_, _) => RemoveCurrent();
        addTriggersButton.Click += (_, _) => AddTriggers();
        confirmTimer.Tick += (_, _) => ResetRemoveConfirm();

        startupToggle.SetCheckedSilently(StartupRegistration.IsEnabled);
        startupToggle.CheckedChanged += (_, _) =>
        {
            try
            {
                StartupRegistration.Set(startupToggle.Checked);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Couldn't change the startup setting:\n" + ex.Message, "Sidekick",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                startupToggle.SetCheckedSilently(StartupRegistration.IsEnabled);
            }
        };

        pauseToggle.SetCheckedSilently(config.Paused);
        pauseToggle.CheckedChanged += (_, _) => monitor.SetPaused(pauseToggle.Checked);

        enabledToggle.CheckedChanged += (_, _) => EditCurrent(r => r.Enabled = enabledToggle.Checked);
        closeToggle.CheckedChanged += (_, _) => EditCurrent(r => r.CloseWhenDone = closeToggle.Checked);
        keepToggle.CheckedChanged += (_, _) => EditCurrent(r => r.KeepIfAlreadyOpen = keepToggle.Checked);
        delayStepper.ValueChanged += (_, _) => EditCurrent(r => r.CloseDelaySeconds = delayStepper.Value);

        monitor.Changed += OnMonitorChanged;
        RebuildRuleCards();
        OnMonitorChanged();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.StyleWindow(Handle, Theme.Bg);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        card.RefreshAnimation();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            HiddenToTray?.Invoke(this, EventArgs.Empty);
        }
        base.OnFormClosing(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is Keys.Escape or (Keys.Alt | Keys.Left) && rulePage.Visible)
        {
            ShowOverview();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ───────────────────────────────────────── Navigation

    void ShowOverview()
    {
        ResetRemoveConfirm();
        current = null;
        triggerRows.Clear();
        triggerList.SetRows(Array.Empty<Control>());
        RebuildRuleCards();
        SuspendLayout();
        rulePage.Visible = false;
        overviewPage.Visible = true;
        ResumeLayout();
        OnMonitorChanged();
    }

    void ShowRule(SidekickRule rule)
    {
        if (!config.Rules.Contains(rule)) return;
        ResetRemoveConfirm();
        current = rule;
        enabledToggle.SetCheckedSilently(rule.Enabled);
        closeToggle.SetCheckedSilently(rule.CloseWhenDone);
        keepToggle.SetCheckedSilently(rule.KeepIfAlreadyOpen);
        delayStepper.SetValueSilently(rule.CloseDelaySeconds);
        UpdateDependentSettings();
        RebuildTriggerRows();
        SuspendLayout();
        overviewPage.Visible = false;
        rulePage.Visible = true;
        ResumeLayout();
        OnMonitorChanged();
    }

    // ───────────────────────────────────────── Lists

    void RebuildRuleCards()
    {
        ruleCards.Clear();
        var cards = new List<Control>();
        foreach (var rule in config.Rules)
        {
            var c = new RuleCard
            {
                AppIcon = AppInfo.GetIcon(rule.Companion.Path),
                Title = rule.Companion.Name,
                Triggers = rule.Triggers.Select(t => new TriggerChip(AppInfo.GetIcon(t.Path), t.Name, t.ExeName)).ToList(),
            };
            var r = rule;
            // Defer: switching pages disposes this card.
            c.Click += (_, _) => BeginInvoke(new Action(() => ShowRule(r)));
            ruleCards[rule.Id] = c;
            cards.Add(c);
        }
        ruleList.SetRows(cards, 112);
        sidekickSection.Count = config.Rules.Count;
        sidekickSection.Invalidate();
    }

    void RebuildTriggerRows()
    {
        triggerRows.Clear();
        var rows = new List<Control>();
        if (current != null)
        {
            foreach (var t in current.Triggers)
            {
                var row = new AppRow
                {
                    Title = t.Name,
                    Subtitle = t.ExeName + ".exe",
                    AppIcon = AppInfo.GetIcon(t.Path),
                    Removable = true,
                };
                var captured = t;
                row.RemoveClicked += (_, _) => RemoveTrigger(captured);
                triggerRows[t.ExeName] = row;
                rows.Add(row);
            }
        }
        triggerList.SetRows(rows);
        triggerSection.Count = current?.Triggers.Count ?? 0;
        triggerSection.Invalidate();
    }

    // ───────────────────────────────────────── Live state

    void OnMonitorChanged()
    {
        if (IsDisposed) return;
        bool paused = monitor.Paused;

        int openCount = 0;
        var active = new List<SidekickRule>();
        SidekickRule errored = null, closing = null;
        foreach (var rule in config.Rules)
        {
            var st = monitor.Get(rule);
            if (st.CompanionRunning) openCount++;
            if (RuleStatus.IsActive(rule, st, paused)) active.Add(rule);
            if (st.Error != null) errored ??= rule;
            if (st.Countdown != null) closing ??= rule;

            if (ruleCards.TryGetValue(rule.Id, out var rc))
                rc.SetState(RuleStatus.Describe(rule, st, paused), st.RunningTriggers, !rule.Enabled);
        }

        // Header pill
        if (paused) header.SetPill("Paused", Theme.Amber, true);
        else if (active.Count > 0) header.SetPill($"{active.Count} active", Theme.Green, true);
        else header.SetPill("Idle", Theme.TextDim, false);

        // Overview card
        int total = config.Rules.Count;
        string caption = total == 1 ? "of 1 sidekick open" : $"of {total} sidekicks open";
        if (errored != null)
        {
            card.SetState(openCount, caption, monitor.Get(errored).Error, Theme.Red, Indicator.Error);
        }
        else if (paused)
        {
            card.SetState(openCount, caption, "Paused — nothing will be opened or closed", Theme.Amber, Indicator.Paused);
        }
        else if (closing != null)
        {
            int c = monitor.Get(closing).Countdown ?? 0;
            card.SetState(openCount, caption, $"Closing {closing.Companion.Name} in {c}s", Theme.Amber,
                Indicator.Countdown, c, closing.CloseDelaySeconds);
        }
        else if (total == 0)
        {
            card.SetState(0, caption, "Add a sidekick to get started", Theme.TextDim, Indicator.Idle);
        }
        else if (active.Count == 1)
        {
            var rule = active[0];
            var names = RuleStatus.RunningTriggerNames(rule, monitor.Get(rule));
            card.SetState(openCount, caption, $"{rule.Companion.Name} is open for {RuleStatus.Join(names, "and")}",
                Theme.TextDim, Indicator.Active);
        }
        else if (active.Count > 1)
        {
            var names = active.Select(r => r.Companion.Name).ToList();
            card.SetState(openCount, caption, $"{RuleStatus.Join(names, "and")} are open for your apps",
                Theme.TextDim, Indicator.Active);
        }
        else
        {
            card.SetState(openCount, caption, "Waiting for a trigger app to open", Theme.TextDim, Indicator.Idle);
        }

        if (pauseToggle.Checked != paused) pauseToggle.SetCheckedSilently(paused);

        // Detail page
        if (current != null)
        {
            var st = monitor.Get(current);
            ruleHeader.SetState(AppInfo.GetIcon(current.Companion.Path), current.Companion.Name, current.Companion.Path,
                RuleStatus.Describe(current, st, paused));
            foreach (var (exe, row) in triggerRows)
                row.SetStatus(st.RunningTriggers.Contains(exe) ? RowStatus.Running : RowStatus.Idle);
        }
    }

    // ───────────────────────────────────────── Editing

    void EditCurrent(Action<SidekickRule> change)
    {
        if (current == null) return;
        change(current);
        UpdateDependentSettings();
        monitor.ClearError(current);
        config.Save();
        monitor.Tick();
    }

    void UpdateDependentSettings()
    {
        bool closes = current?.CloseWhenDone ?? true;
        keepToggle.Enabled = closes;
        delayStepper.Enabled = closes;
    }

    void AddSidekick()
    {
        var exclude = config.Rules.Select(r => r.Companion.ExeName);
        AppRef app;
        using (var picker = new ProcessPickerForm("Add a sidekick",
                   "Pick the app that should open and close automatically.", exclude, multiSelect: false))
        {
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            app = picker.SelectedApps.FirstOrDefault();
        }
        if (app == null || !IsUsable(app)) return;

        var existing = config.Rules.FirstOrDefault(r => AppInfo.Same(r.Companion.ExeName, app.ExeName));
        if (existing != null)
        {
            ShowRule(existing);
            return;
        }

        var rule = new SidekickRule { Companion = app };
        config.Rules.Add(rule);
        config.Save();
        monitor.Tick();
        ShowRule(rule);
        // Go straight on to choosing what opens it.
        BeginInvoke(new Action(AddTriggers));
    }

    void AddTriggers()
    {
        if (current == null) return;
        var rule = current;
        var exclude = rule.Triggers.Select(t => t.ExeName).Append(rule.Companion.ExeName);
        List<AppRef> chosen;
        using (var picker = new ProcessPickerForm($"Open {rule.Companion.Name} with…",
                   "Pick the apps that should bring it up. Select as many as you like.", exclude, multiSelect: true))
        {
            if (picker.ShowDialog(this) != DialogResult.OK) return;
            chosen = picker.SelectedApps;
        }
        if (current != rule) return;

        int added = 0;
        foreach (var app in chosen)
        {
            if (!IsUsable(app)) continue;
            if (AppInfo.Same(app.ExeName, rule.Companion.ExeName)) continue;
            if (rule.Triggers.Any(t => AppInfo.Same(t.ExeName, app.ExeName))) continue;
            rule.Triggers.Add(app);
            added++;
        }
        if (added == 0) return;
        RebuildTriggerRows();
        EditCurrent(_ => { });
    }

    void RemoveTrigger(AppRef trigger)
    {
        if (current == null) return;
        current.Triggers.Remove(trigger);
        // Defer so the clicked row isn't disposed inside its own click handler.
        BeginInvoke(new Action(() =>
        {
            RebuildTriggerRows();
            EditCurrent(_ => { });
        }));
    }

    void RemoveCurrent()
    {
        if (current == null) return;
        if (!confirmingRemove)
        {
            confirmingRemove = true;
            removeButton.Text = "Click again to remove";
            confirmTimer.Start();
            return;
        }
        var rule = current;
        ResetRemoveConfirm();
        config.Rules.Remove(rule);
        config.Save();
        monitor.Tick();
        ShowOverview();
    }

    void ResetRemoveConfirm()
    {
        confirmTimer.Stop();
        confirmingRemove = false;
        removeButton.Text = "Remove";
    }

    static bool IsUsable(AppRef app) =>
        !string.IsNullOrWhiteSpace(app.ExeName) && !AppInfo.Same(app.ExeName, AppInfo.SelfExeName);

    /// <summary>Opens the detail page for a sidekick — used by the test harness and tray.</summary>
    public void OpenRule(int index)
    {
        if (index >= 0 && index < config.Rules.Count) ShowRule(config.Rules[index]);
    }

    public void OpenTriggerPicker() => BeginInvoke(new Action(AddTriggers));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            monitor.Changed -= OnMonitorChanged;
            confirmTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
