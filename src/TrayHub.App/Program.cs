using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using TrayHub.Core;
using TrayHub.Shell;

namespace TrayHub.App;

public static class Program
{
    private static readonly TimeSpan ExitLimit = TimeSpan.FromSeconds(75);

    [STAThread]
    public static int Main(string[] args)
    {
        // The installer uses this before replacing files. Closing ends power saving first, which can take a while.
        if (args is ["--exit"])
        {
            return SingleInstance.AskToExit(ExitLimit) ? 0 : 1;
        }

        // Used before removing TrayHub, and by hand if it cannot start: it puts back the settings that power saving changed.
        if (args is ["--restore"])
        {
            bool closed = SingleInstance.AskToExit(ExitLimit);
            new PowerSavingService(Array.Empty<int>).Dispose();
            return closed ? 0 : 1;
        }

        using SingleInstance? instance = SingleInstance.TryClaim();
        if (instance is null)
        {
            return 0;
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Error("App", "Stopped by an unhandled error", (e.ExceptionObject as Exception)!);
        GraphicsChoice.PreferPowerSaving();   // Before anything loads the graphics driver.
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(parameters =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            new App();
        });
        return 0;
    }
}
