using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using TrayHub.Core;
using TrayHub.Shell;

namespace TrayHub.App;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // The installer uses this before replacing or removing files.
        if (args is ["--exit"])
        {
            return SingleInstance.AskToExit(TimeSpan.FromSeconds(10)) ? 0 : 1;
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
