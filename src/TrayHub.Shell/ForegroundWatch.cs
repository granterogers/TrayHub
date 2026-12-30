using System.Runtime.InteropServices;
using TrayHub.Core;
using static TrayHub.Shell.Pausing;

namespace TrayHub.Shell;

/// <summary>Says which program's window comes to the front. Windows sends this to a thread with a message loop, so it has its own.</summary>
internal sealed unsafe class ForegroundWatch : IDisposable
{
    private static Action<int>? _came;   // The callback from Windows can reach only something static.
    private readonly uint _thread;

    /// <param name="came">Gets the process number, on the thread of this watch.</param>
    public ForegroundWatch(Action<int> came)
    {
        _came = came;
        uint id = 0;
        using ManualResetEventSlim ready = new();
        new Thread(() =>
        {
            id = GetCurrentThreadId();
            nint hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, &Came, 0, 0, WINEVENT_OUTOFCONTEXT);
            if (hook == 0)
            {
                Log.Info("Apps", "Windows will not say which window comes to the front");
            }

            ready.Set();
            MSG message;
            while (GetMessageW(&message, 0, 0, 0) > 0)
            {
                DispatchMessageW(&message);
            }

            UnhookWinEvent(hook);
        })
        { IsBackground = true, Name = "Foreground" }.Start();
        ready.Wait();
        _thread = id;
    }

    public void Dispose()
    {
        _came = null;
        PostThreadMessageW(_thread, WM_QUIT, 0, 0);
    }

    [UnmanagedCallersOnly]
    private static void Came(nint hook, uint e, nint window, int obj, int child, uint thread, uint time)
    {
        if (OtherWindows.GetWindowThreadProcessId(window, out uint process) != 0)
        {
            _came?.Invoke((int)process);
        }
    }
}
