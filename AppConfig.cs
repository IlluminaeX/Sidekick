using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;

namespace Sidekick;

/// <summary>A program on disk, matched against running processes by <see cref="ExeName"/>.</summary>
internal sealed class AppRef
{
    public string Name { get; set; } = "";
    /// <summary>Process name without ".exe".</summary>
    public string ExeName { get; set; } = "";
    public string Path { get; set; }
}

/// <summary>A sidekick app plus the trigger apps that open and close it.</summary>
internal sealed class SidekickRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public AppRef Companion { get; set; }
    public List<AppRef> Triggers { get; set; } = new();
    public bool Enabled { get; set; } = true;
    /// <summary>Close the sidekick once every trigger app has exited. Off = only ever open it.</summary>
    public bool CloseWhenDone { get; set; } = true;
    /// <summary>Leave the sidekick running if it was already open before a trigger app started.</summary>
    public bool KeepIfAlreadyOpen { get; set; }
    /// <summary>Grace period so quickly restarting a trigger app doesn't bounce the sidekick.</summary>
    public int CloseDelaySeconds { get; set; } = 5;
}

internal sealed class AppConfig
{
    public List<SidekickRule> Rules { get; set; } = new();
    public bool Paused { get; set; }
    public bool TrayHintShown { get; set; }

    static string AppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    /// <summary>Test hook: a separate config folder, with no v1 migration and no startup-entry changes.</summary>
    public static string OverrideDir { get; } = Environment.GetEnvironmentVariable("SIDEKICK_CONFIG_DIR");
    public static bool IsTestProfile => !string.IsNullOrWhiteSpace(OverrideDir);

    static string Dir => IsTestProfile ? OverrideDir : Path.Combine(AppData, "Sidekick");
    public static string FilePath => Path.Combine(Dir, "config.json");
    static string LegacyFilePath => IsTestProfile ? Path.Combine(OverrideDir, "legacy.json") : Path.Combine(AppData, "TailscaleManager", "config.json");

    public static AppConfig Load()
    {
        AppConfig config = null;
        try
        {
            if (File.Exists(FilePath))
                config = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(FilePath));
        }
        catch { }
        config ??= FromLegacy() ?? new AppConfig();

        // Repair anything a hand-edited file might have broken.
        config.Rules ??= new();
        config.Rules.RemoveAll(r => r?.Companion == null || string.IsNullOrWhiteSpace(r.Companion.ExeName));
        foreach (var rule in config.Rules)
        {
            rule.Id = string.IsNullOrWhiteSpace(rule.Id) ? Guid.NewGuid().ToString("N") : rule.Id;
            rule.Triggers ??= new();
            rule.Triggers.RemoveAll(t => t == null || string.IsNullOrWhiteSpace(t.ExeName));
            rule.CloseDelaySeconds = Math.Max(0, rule.CloseDelaySeconds);
        }
        return config;
    }

    /// <summary>Turns a Tailscale Manager (v1) config into a single Tailscale sidekick.</summary>
    static AppConfig FromLegacy()
    {
        try
        {
            if (!File.Exists(LegacyFilePath)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(LegacyFilePath));
            var root = doc.RootElement;
            var config = new AppConfig
            {
                Paused = root.TryGetProperty("Paused", out var p) && p.ValueKind == JsonValueKind.True,
                TrayHintShown = root.TryGetProperty("TrayHintShown", out var h) && h.ValueKind == JsonValueKind.True,
            };

            var triggers = root.TryGetProperty("Apps", out var apps) && apps.ValueKind == JsonValueKind.Array
                ? apps.Deserialize<List<AppRef>>() ?? new()
                : new List<AppRef>();
            if (triggers.Count > 0)
            {
                string tsPath = root.TryGetProperty("TailscalePath", out var tp) && tp.ValueKind == JsonValueKind.String
                    ? tp.GetString()
                    : null;
                tsPath ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tailscale", "tailscale-ipn.exe");
                int delay = root.TryGetProperty("CloseDelaySeconds", out var d) && d.TryGetInt32(out int dv) ? dv : 5;

                config.Rules.Add(new SidekickRule
                {
                    Companion = new AppRef { Name = "Tailscale", ExeName = "tailscale-ipn", Path = tsPath },
                    Triggers = triggers,
                    CloseDelaySeconds = delay,
                });
            }
            config.Save();
            return config;
        }
        catch
        {
            return null;
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, FilePath, true);
        }
        catch { }
    }
}

internal static class AppInfo
{
    static readonly Dictionary<string, Bitmap> iconCache = new(StringComparer.OrdinalIgnoreCase);

    public static string SelfExeName { get; } = Process.GetCurrentProcess().ProcessName;

    public static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    public static AppRef FromPath(string path)
    {
        string exe = Path.GetFileNameWithoutExtension(path);
        string name = null;
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            name = new[] { info.FileDescription, info.ProductName }
                .Select(s => s?.Trim())
                .FirstOrDefault(s => !string.IsNullOrEmpty(s));
        }
        catch { }
        return new AppRef { Name = name ?? exe, ExeName = exe, Path = path };
    }

    /// <summary>Cached icon lookup — UI thread only.</summary>
    public static Bitmap GetIcon(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (iconCache.TryGetValue(path, out var cached)) return cached;
        var bmp = LoadIcon(path);
        iconCache[path] = bmp;
        return bmp;
    }

    /// <summary>Uncached icon extraction — safe from a background thread.</summary>
    public static Bitmap LoadIcon(string path)
    {
        try
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            using var icon = Icon.ExtractAssociatedIcon(path);
            return icon?.ToBitmap();
        }
        catch
        {
            return null;
        }
    }
}

internal static class StartupRegistration
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "Sidekick";
    const string LegacyValueName = "TailscaleManager";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string;
        }
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --minimized");
        else
            key.DeleteValue(ValueName, false);
    }

    /// <summary>Replaces a v1 "TailscaleManager" startup entry and keeps ours pointing at this exe.</summary>
    public static void Refresh()
    {
        if (AppConfig.IsTestProfile) return;
        try
        {
            bool legacy;
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                legacy = key?.GetValue(LegacyValueName) is string;
                if (legacy) key.DeleteValue(LegacyValueName, false);
            }
            if (legacy || IsEnabled) Set(true);
        }
        catch { }
    }
}
