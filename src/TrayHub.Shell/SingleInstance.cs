using Windows.Win32;
using Windows.Win32.Foundation;

namespace TrayHub.Shell;

/// <summary>Lets one copy run per signed-in user. A second copy asks the first to open its flyout, then exits.</summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;

    private SingleInstance(Mutex mutex) => _mutex = mutex;

    /// <summary>Returns null when another copy is already running, after asking it to open.</summary>
    public static SingleInstance? TryClaim()
    {
        Mutex mutex = new(true, @"Local\TrayHub.SingleInstance", out bool first);
        if (first)
        {
            return new SingleInstance(mutex);
        }

        mutex.Dispose();
        HWND window = PInvoke.FindWindow(TrayIcon.WindowClass, null);
        if (!window.IsNull)
        {
            // This process was just started by the user, so it may hand on the right to come to the front.
            PInvoke.GetWindowThreadProcessId(window, out uint process);
            PInvoke.AllowSetForegroundWindow(process);
            PInvoke.PostMessage(window, TrayIcon.OpenMessage, default, default);
        }

        return null;
    }

    public void Dispose()
    {
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
