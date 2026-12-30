using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using TrayHub.Core;
using static TrayHub.Shell.Pausing;

namespace TrayHub.Shell;

/// <summary>Says which program's window comes to the front. Windows sends this to a thread with a message loop, so it has its own.</summary>
internal sealed unsafe class ForegroundWatch : IDisposable
{
    private static readonly ConcurrentDictionary<nint, Action<int>> Came = [];   // By hook, as the callback from Windows can reach only something static.
    private readonly uint _thread;

    /// <param name="came">Gets the process number, on the thread of this watch.</param>
    public ForegroundWatch(Action<int> came)
    {
        uint id = 0;
        using ManualResetEventSlim ready = new();
        new Thread(() =>
        {
            id = GetCurrentThreadId();
            nint hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, &Noticed, 0, 0, WINEVENT_OUTOFCONTEXT);
            if (hook == 0)
            {
                Log.Info("Apps", "Windows will not say which window comes to the front");
            }
            else
            {
                Came[hook] = came;   // Windows calls back on this thread, so not before the loop below.
            }

            ready.Set();
            MSG message;
            while (GetMessageW(&message, 0, 0, 0) > 0)
            {
                DispatchMessageW(&message);
            }

            UnhookWinEvent(hook);
            Came.TryRemove(hook, out _);
        })
        { IsBackground = true, Name = "Foreground" }.Start();
        ready.Wait();
        _thread = id;
    }

    public void Dispose() => PostThreadMessageW(_thread, WM_QUIT, 0, 0);

    [UnmanagedCallersOnly]
    private static void Noticed(nint hook, uint e, nint window, int obj, int child, uint thread, uint time)
    {
        if (OtherWindows.GetWindowThreadProcessId(window, out uint process) != 0 && Came.TryGetValue(hook, out Action<int>? came))
        {
            came((int)process);
        }
    }
}
