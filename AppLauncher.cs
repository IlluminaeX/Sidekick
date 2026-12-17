using System.Diagnostics;

namespace Sidekick;

internal static class AppLauncher
{
    public static void Start(AppRef app)
    {
        if (string.IsNullOrWhiteSpace(app.Path) || !File.Exists(app.Path))
            throw new FileNotFoundException($"can't find {Path.GetFileName(app.Path ?? app.ExeName + ".exe")}");
        using var _ = Process.Start(new ProcessStartInfo(app.Path)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(app.Path),
        });
    }

    /// <summary>
    /// Quits every process with this name: asks politely (WM_CLOSE to its windows, which also lets
    /// tray apps exit cleanly), then force-quits whatever is still running. Blocking — call off the UI thread.
    /// Returns an error message, or null on success.
    /// </summary>
    public static string Stop(string exeName)
    {
        var processes = Process.GetProcessesByName(exeName);
        string error = null;
        try
        {
            foreach (var p in processes)
            {
                try { Native.CloseProcessWindows(p.Id); } catch { }
            }

            var deadline = DateTime.UtcNow.AddSeconds(4);
            foreach (var p in processes)
            {
                try
                {
                    int wait = Math.Max(0, (int)(deadline - DateTime.UtcNow).TotalMilliseconds);
                    if (!p.WaitForExit(wait))
                    {
                        p.Kill();
                        p.WaitForExit(3000);
                    }
                }
                catch (Exception ex)
                {
                    bool exited;
                    try { exited = p.HasExited; } catch { exited = false; }
                    if (!exited) error = ex.Message;
                }
            }
        }
        finally
        {
            foreach (var p in processes) p.Dispose();
        }
        return error;
    }
}
