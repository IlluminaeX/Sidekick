using System.Diagnostics;

namespace Sidekick;

internal sealed class RuleState
{
    public HashSet<string> RunningTriggers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool CompanionRunning { get; set; }
    public int? Countdown { get; set; }
    volatile string error;
    public string Error { get => error; set => error = value; }

    internal bool Armed;              // a trigger app has been open since the sidekick was last closed
    internal DateTime? EmptySince;    // when the last trigger app closed
    internal volatile bool Stopping;  // the sidekick is being closed on a background thread
    internal bool LaunchedByUs;       // we opened it (vs. it was already running)
    public DateTime? LaunchedAt { get; internal set; }

    /// <summary>We just launched it and its process hasn't shown up yet.</summary>
    public bool Opening => !CompanionRunning && LaunchedAt is DateTime t && DateTime.UtcNow - t < TimeSpan.FromSeconds(15);
}

/// <summary>
/// Polls running processes once a second and drives every sidekick rule independently:
/// open the sidekick when its first trigger app appears, close it once the last one has been
/// gone for the rule's close delay.
/// </summary>
internal sealed class AppMonitor : IDisposable
{
    readonly AppConfig config;
    readonly Dictionary<string, RuleState> states = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 1000 };

    public bool Paused => config.Paused;
    public event Action Changed;

    public AppMonitor(AppConfig config)
    {
        this.config = config;
        timer.Tick += (_, _) => Tick();
    }

    public void Start()
    {
        Tick();
        timer.Start();
    }

    public RuleState Get(SidekickRule rule)
    {
        if (!states.TryGetValue(rule.Id, out var state))
            states[rule.Id] = state = new RuleState();
        return state;
    }

    public void SetPaused(bool paused)
    {
        if (config.Paused == paused) return;
        config.Paused = paused;
        config.Save();
        Tick();
    }

    public void ClearError(SidekickRule rule) => Get(rule).Error = null;

    public void Tick()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            try { names.Add(p.ProcessName); }
            catch { }
            finally { p.Dispose(); }
        }

        var now = DateTime.UtcNow;
        foreach (var rule in config.Rules)
        {
            var st = Get(rule);
            var running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in rule.Triggers)
                if (names.Contains(t.ExeName)) running.Add(t.ExeName);

            st.RunningTriggers = running;
            st.CompanionRunning = names.Contains(rule.Companion.ExeName);
            st.Countdown = null;

            // Paused or switched off: forget history so resuming behaves like a fresh start.
            if (config.Paused || !rule.Enabled)
            {
                st.Armed = false;
                st.EmptySince = null;
                continue;
            }
            if (st.Stopping) continue;

            if (running.Count > 0)
            {
                st.EmptySince = null;
                if (!st.Armed)
                {
                    st.Armed = true;
                    st.LaunchedByUs = false;
                    if (!st.CompanionRunning) Launch(rule, st);
                }
            }
            else if (st.Armed)
            {
                bool shouldClose = rule.CloseWhenDone && (!rule.KeepIfAlreadyOpen || st.LaunchedByUs);
                if (!shouldClose)
                {
                    st.Armed = false;
                    continue;
                }

                st.EmptySince ??= now;
                double left = rule.CloseDelaySeconds - (now - st.EmptySince.Value).TotalSeconds;
                if (left > 0)
                {
                    st.Countdown = (int)Math.Ceiling(left);
                }
                else
                {
                    st.Armed = false;
                    st.EmptySince = null;
                    if (st.CompanionRunning) Close(rule, st);
                }
            }
        }

        // Drop state for sidekicks that were removed.
        foreach (var id in states.Keys.Where(id => config.Rules.All(r => r.Id != id)).ToList())
            states.Remove(id);

        Changed?.Invoke();
    }

    static void Launch(SidekickRule rule, RuleState st)
    {
        try
        {
            AppLauncher.Start(rule.Companion);
            st.LaunchedByUs = true;
            st.LaunchedAt = DateTime.UtcNow;
            st.Error = null;
        }
        catch (Exception ex)
        {
            st.Error = $"Couldn't open {rule.Companion.Name}: {ex.Message}";
        }
    }

    static void Close(SidekickRule rule, RuleState st)
    {
        st.Stopping = true;
        string exe = rule.Companion.ExeName, name = rule.Companion.Name;
        Task.Run(() =>
        {
            try
            {
                string error = AppLauncher.Stop(exe);
                st.Error = error == null ? null : $"Couldn't close {name}: {error}";
            }
            finally
            {
                st.Stopping = false;
            }
        });
    }

    public void Dispose()
    {
        timer.Stop();
        timer.Dispose();
    }
}
