using System.Runtime.InteropServices;

namespace TrayHub.Shell;

/// <summary>Whole-window opacity, and windows that take no clicks or focus. Source: winuser.h, Windows SDK 10.0.26100.0</summary>
internal static partial class LayeredWindow
{
    public const int GWL_EXSTYLE = -20;
    public const nint WS_EX_LAYERED = 0x00080000;
    public const nint WS_EX_TRANSPARENT = 0x00000020;
    public const nint WS_EX_NOACTIVATE = 0x08000000;
    public const uint LWA_ALPHA = 0x00000002;

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getwindowlongptrw
    [LibraryImport("user32.dll")]
    public static partial nint GetWindowLongPtrW(nint window, int index);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowlongptrw
    [LibraryImport("user32.dll")]
    public static partial nint SetWindowLongPtrW(nint window, int index, nint value);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setlayeredwindowattributes
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetLayeredWindowAttributes(nint window, uint colourKey, byte alpha, uint flags);
}
