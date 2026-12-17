namespace Sidekick;

internal readonly record struct StatusView(string Pill, Color PillColor, bool Lit, string Line, Color LineColor);

internal static class RuleStatus
{
    public static string Join(IList<string> names, string conjunction) => names.Count switch
    {
        0 => "",
        1 => names[0],
        2 => $"{names[0]} {conjunction} {names[1]}",
        3 => $"{names[0]}, {names[1]} {conjunction} {names[2]}",
        _ => $"{names[0]}, {names[1]} {conjunction} {names.Count - 2} more",
    };

    public static List<string> RunningTriggerNames(SidekickRule rule, RuleState st) =>
        rule.Triggers.Where(t => st.RunningTriggers.Contains(t.ExeName)).Select(t => t.Name).ToList();

    /// <summary>True when the sidekick is open because its trigger apps need it.</summary>
    public static bool IsActive(SidekickRule rule, RuleState st, bool paused) =>
        !paused && rule.Enabled && st.CompanionRunning && st.RunningTriggers.Count > 0;

    public static StatusView Describe(SidekickRule rule, RuleState st, bool paused)
    {
        if (st.Error != null)
            return new("Error", Theme.Red, false, st.Error, Theme.Red);
        if (!rule.Enabled)
            return new("Off", Theme.TextFaint, false, "Turned off — won't open or close on its own", Theme.TextDim);
        if (paused)
            return new("Paused", Theme.Amber, false, "Sidekick is paused", Theme.Amber);
        if (rule.Triggers.Count == 0)
            return new("Set up", Theme.Amber, false, "Add the apps that should open it", Theme.Amber);
        if (st.Countdown is int c)
            return new($"Closing {c}s", Theme.Amber, true, $"Last app closed — closing in {c}s", Theme.Amber);

        var running = RunningTriggerNames(rule, st);
        if (running.Count > 0 && st.CompanionRunning)
            return new("Open", Theme.Green, true, $"Open for {Join(running, "and")}", Theme.TextDim);
        if (running.Count > 0 && st.Opening)
            return new("Opening", Theme.Accent2, true, $"Opening for {Join(running, "and")}…", Theme.TextDim);
        if (running.Count > 0)
            return new("Closed", Theme.TextDim, false, "Closed by you — opens again next time", Theme.TextDim);
        if (st.CompanionRunning)
            return new("Running", Theme.TextDim, false, "Running — no trigger apps open", Theme.TextDim);

        var all = rule.Triggers.Select(t => t.Name).ToList();
        return new("Idle", Theme.TextDim, false, $"Opens with {Join(all, "or")}", Theme.TextDim);
    }
}
