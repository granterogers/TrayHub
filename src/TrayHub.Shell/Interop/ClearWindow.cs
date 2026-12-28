using System.Runtime.InteropServices;

namespace TrayHub.Shell;

/// <summary>A see-through window cut to a shape. Source: dwmapi.h, wingdi.h and winuser.h, Windows SDK 10.0.26100.0</summary>
internal static partial class ClearWindow
{
    public const uint DWM_BB_ENABLE = 0x00000001;
    public const uint DWM_BB_BLURREGION = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    public struct DWM_BLURBEHIND
    {
        public uint dwFlags;
        public int fEnable;
        public nint hRgnBlur;
        public int fTransitionOnMaximized;
    }

    // https://learn.microsoft.com/en-us/windows/win32/api/dwmapi/nf-dwmapi-dwmenableblurbehindwindow
    [LibraryImport("dwmapi.dll")]
    public static partial int DwmEnableBlurBehindWindow(nint window, in DWM_BLURBEHIND blurBehind);

    // https://learn.microsoft.com/en-us/windows/win32/api/wingdi/nf-wingdi-createrectrgn
    [LibraryImport("gdi32.dll")]
    public static partial nint CreateRectRgn(int left, int top, int right, int bottom);

    // https://learn.microsoft.com/en-us/windows/win32/api/wingdi/nf-wingdi-deleteobject
    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteObject(nint handle);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowrgn
    [LibraryImport("user32.dll")]
    public static partial int SetWindowRgn(nint window, nint region, [MarshalAs(UnmanagedType.Bool)] bool redraw);
}