namespace Sidekick;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // A test profile gets its own instance names so it can run beside the real app.
        string suffix = AppConfig.IsTestProfile ? ".Test" : "";
        string mutexName = @"Local\Sidekick.Instance" + suffix;
        string showEventName = @"Local\Sidekick.Show" + suffix;

        using var mutex = new Mutex(true, mutexName, out bool firstInstance);
        if (!firstInstance)
        {
            // Already running: ask the existing instance to show its window.
            try
            {
                using var existing = EventWaitHandle.OpenExisting(showEventName);
                existing.Set();
            }
            catch { }
            return;
        }

        using var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, showEventName);

        ApplicationConfiguration.Initialize();
        bool startHidden = args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        Application.Run(new TrayContext(startHidden, showSignal));

        GC.KeepAlive(mutex);
    }
}
