using System.Runtime.InteropServices;

namespace TrayHub.Shell;

/// <summary>Asking Windows to run a program efficiently. Source: processthreadsapi.h and minwinbase.h, Windows SDK 10.0.26100.0</summary>
internal static unsafe partial class Throttling
{
    public const int ProcessPowerThrottling = 4;   // PROCESS_INFORMATION_CLASS
    public const uint PROCESS_POWER_THROTTLING_CURRENT_VERSION = 1;
    public const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_POWER_THROTTLING_STATE
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    // https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getprocessinformation
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetProcessInformation(nint process, int kind, PROCESS_POWER_THROTTLING_STATE* state, uint size);

    // https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-setprocessinformation
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetProcessInformation(nint process, int kind, PROCESS_POWER_THROTTLING_STATE* state, uint size);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-enumchildwindows
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool EnumChildWindows(nint parent, delegate* unmanaged<nint, nint, int> each, nint parameter);
}
