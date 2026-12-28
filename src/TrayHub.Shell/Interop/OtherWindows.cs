using System.Runtime.InteropServices;

namespace TrayHub.Shell;

/// <summary>Finding and closing other apps' windows. Source: winuser.h and dwmapi.h, Windows SDK 10.0.26100.0</summary>
internal static partial class OtherWindows
{
    public const uint GW_OWNER = 4;
    public const uint WM_CLOSE = 0x0010;
    public const int DWMWA_CLOAKED = 14;
    public const nint WS_EX_TRANSPARENT = 0x00000020;

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-findwindowexw
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint FindWindowExW(nint parent, nint after, string className, string? title);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-iswindowvisible
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindowVisible(nint window);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getwindow
    [LibraryImport("user32.dll")]
    public static partial nint GetWindow(nint window, uint relation);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getwindowthreadprocessid
    [LibraryImport("user32.dll")]
    public static partial uint GetWindowThreadProcessId(nint window, out uint process);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-postmessagew
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

    // https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmgetwindowattribute
    [LibraryImport("dwmapi.dll")]
    public static partial int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);
}
