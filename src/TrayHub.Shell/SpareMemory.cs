using System.Runtime.InteropServices;
using TrayHub.Core;

namespace TrayHub.Shell;

/// <summary>Hands back memory that is not needed while the app sits in the tray.</summary>
public static partial class SpareMemory
{
    /// <summary>
    /// Windows brings back whatever is used again, so this suits an app about to be idle. It frees real memory for other apps,
    /// but does not lower the "private bytes" total, which counts memory wherever it is kept.
    /// </summary>
    public static void GiveBack()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        if (!SetProcessWorkingSetSize(-1, -1, -1))
        {
            Log.Error("Shell", "Could not hand back spare memory", Marshal.GetLastPInvokeError());
        }
    }

    // -1 is the pseudo handle for this process. Source: https://learn.microsoft.com/en-us/windows/win32/api/memoryapi/nf-memoryapi-setprocessworkingsetsize
    // and https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getcurrentprocess
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetProcessWorkingSetSize(nint process, nint minimum, nint maximum);
}
