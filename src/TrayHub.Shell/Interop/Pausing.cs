using System.Runtime.InteropServices;

namespace TrayHub.Shell;

/// <summary>Pausing other programs, and noticing when the user wants one back.</summary>
internal static unsafe partial class Pausing
{
    // winnt.h, Windows SDK 10.0.26100.0
    public const uint PROCESS_SET_INFORMATION = 0x0200;
    public const uint PROCESS_SUSPEND_RESUME = 0x0800;

    // Windows 11 has these two in ntdll.dll, but Microsoft does not document them.
    // Source: https://ntdoc.m417z.com/ntchangeprocessstate and phnt/include/ntpsapi.h in github.com/winsiderss/systeminformer.
    // Checked on build 26300: closing the handle wakes the program, and so does the end of the program that holds it.
    public const uint PROCESS_STATE_CHANGE_STATE = 0x0001;
    public const int ProcessStateChangeSuspend = 0;
    public const int ProcessStateChangeResume = 1;

    // WinUser.h, Windows SDK 10.0.26100.0
    public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    public const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    public const uint WM_QUIT = 0x0012;
    public const int SW_SHOWNOACTIVATE = 4;
    public const uint INPUT_MOUSE = 0;
    public const uint INPUT_KEYBOARD = 1;
    public const uint MOUSEEVENTF_MOVE = 0x0001;
    public const uint KEYEVENTF_KEYUP = 0x0002;

    // Unassigned, so no program acts on it. Source: https://learn.microsoft.com/en-us/windows/win32/inputdev/virtual-key-codes
    public const ushort UnassignedKey = 0xE8;

    [LibraryImport("ntdll.dll")]
    public static partial int NtCreateProcessStateChange(out nint state, uint access, nint attributes, nint process, uint reserved);

    [LibraryImport("ntdll.dll")]
    public static partial int NtChangeProcessState(nint state, nint process, int change, nint information, nuint length, uint reserved);

    [StructLayout(LayoutKind.Sequential)]
    public struct MSG
    {
        public nint hwnd;
        public uint message;
        public nint wParam;
        public nint lParam;
        public uint time;
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputData
    {
        [FieldOffset(0)]
        public MOUSEINPUT mi;
        [FieldOffset(0)]
        public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public InputData data;
    }

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput
    [LibraryImport("user32.dll")]
    public static partial uint SendInput(uint count, INPUT* inputs, int size);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwineventhook
    [LibraryImport("user32.dll")]
    public static partial nint SetWinEventHook(uint first, uint last, nint module, delegate* unmanaged<nint, uint, nint, int, int, uint, uint, void> callback, uint process, uint thread, uint flags);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-unhookwinevent
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnhookWinEvent(nint hook);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getmessagew
    [LibraryImport("user32.dll")]
    public static partial int GetMessageW(MSG* message, nint window, uint first, uint last);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-dispatchmessagew
    [LibraryImport("user32.dll")]
    public static partial nint DispatchMessageW(MSG* message);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-postthreadmessagew
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PostThreadMessageW(uint thread, uint message, nint wParam, nint lParam);

    // https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getcurrentthreadid
    [LibraryImport("kernel32.dll")]
    public static partial uint GetCurrentThreadId();

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getforegroundwindow
    [LibraryImport("user32.dll")]
    public static partial nint GetForegroundWindow();

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-isiconic
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsIconic(nint window);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-showwindowasync
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ShowWindowAsync(nint window, int show);
}
