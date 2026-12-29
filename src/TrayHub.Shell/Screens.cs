using TrayHub.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;

namespace TrayHub.Shell;

public readonly record struct ScreenInfo(PixelRect Monitor, PixelRect Work, double Scale);

/// <summary>Monitor facts and the few window calls that WinUI has no equivalent for.</summary>
public static unsafe class Screens
{
    private const double BaseDpi = 96;

    public static ScreenInfo At(PixelRect target)
    {
        RECT rect = new(target.X, target.Y, target.Right, target.Bottom);
        HMONITOR monitor = PInvoke.MonitorFromRect(rect, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
        MONITORINFO info = new() { cbSize = (uint)sizeof(MONITORINFO) };
        PInvoke.GetMonitorInfo(monitor, ref info);
        PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out uint dpi, out _);
        return new ScreenInfo(Convert(info.rcMonitor), Convert(info.rcWork), dpi == 0 ? 1 : dpi / BaseDpi);
    }

    /// <summary>The bottom-right corner of the main work area, for when the icon's position is unknown.</summary>
    public static PixelRect DefaultAnchor()
    {
        PixelRect work = At(default).Work;
        return new PixelRect(work.Right - 1, work.Bottom - 1, 1, 1);
    }

    /// <summary>Hides a window from view while it still lays itself out and draws.</summary>
    public static void SetCloaked(nint window, bool cloaked)
    {
        BOOL value = cloaked;
        PInvoke.DwmSetWindowAttribute(new HWND((void*)window), DWMWINDOWATTRIBUTE.DWMWA_CLOAK, &value, (uint)sizeof(BOOL));
    }

    /// <summary>Fades the whole window, including its background. 0 is invisible and 1 is solid.</summary>
    public static void SetOpacity(nint window, double opacity)
    {
        nint style = LayeredWindow.GetWindowLongPtrW(window, LayeredWindow.GWL_EXSTYLE);
        if ((style & LayeredWindow.WS_EX_LAYERED) == 0)
        {
            LayeredWindow.SetWindowLongPtrW(window, LayeredWindow.GWL_EXSTYLE, style | LayeredWindow.WS_EX_LAYERED);
        }

        LayeredWindow.SetLayeredWindowAttributes(window, 0, (byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255), LayeredWindow.LWA_ALPHA);
    }

    /// <summary>Makes a window that is only for looking at: clicks go to whatever is behind it, and it never takes the focus.</summary>
    public static void LetEverythingThrough(nint window)
    {
        nint style = LayeredWindow.GetWindowLongPtrW(window, LayeredWindow.GWL_EXSTYLE);
        LayeredWindow.SetWindowLongPtrW(window, LayeredWindow.GWL_EXSTYLE,
            style | LayeredWindow.WS_EX_LAYERED | LayeredWindow.WS_EX_TRANSPARENT | LayeredWindow.WS_EX_NOACTIVATE);
        DWM_WINDOW_CORNER_PREFERENCE round = DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_ROUND;
        PInvoke.DwmSetWindowAttribute(new HWND((void*)window), DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, &round, sizeof(DWM_WINDOW_CORNER_PREFERENCE));
    }

    /// <summary>Lets what is behind the window show wherever the window draws nothing.</summary>
    public static void MakeClear(nint window)
    {
        // An empty area turns the blur itself off and leaves only the transparency.
        nint nothing = ClearWindow.CreateRectRgn(-2, -2, -1, -1);
        ClearWindow.DwmEnableBlurBehindWindow(window, new ClearWindow.DWM_BLURBEHIND
        {
            dwFlags = ClearWindow.DWM_BB_ENABLE | ClearWindow.DWM_BB_BLURREGION,
            fEnable = 1,
            hRgnBlur = nothing,
        });
        ClearWindow.DeleteObject(nothing);

        // Windows would otherwise outline the whole window, including the empty part.
        // Source: dwmapi.h, DWMWA_COLOR_NONE
        uint noColour = 0xFFFFFFFE;
        PInvoke.DwmSetWindowAttribute(new HWND((void*)window), DWMWINDOWATTRIBUTE.DWMWA_BORDER_COLOR, &noColour, sizeof(uint));
        DWM_WINDOW_CORNER_PREFERENCE square = DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_DONOTROUND;
        PInvoke.DwmSetWindowAttribute(new HWND((void*)window), DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, &square, sizeof(DWM_WINDOW_CORNER_PREFERENCE));
    }

    /// <summary>Cuts the window to one part of itself. Clicks anywhere else go to whatever is behind.</summary>
    public static void SetShape(nint window, PixelRect part)
    {
        nint region = ClearWindow.CreateRectRgn(part.X, part.Y, part.Right, part.Bottom);
        if (ClearWindow.SetWindowRgn(window, region, true) == 0)
        {
            ClearWindow.DeleteObject(region);   // Windows owns it only if the call worked.
        }
    }

    public static void BringToFront(nint window) => PInvoke.SetForegroundWindow(new HWND((void*)window));

    internal static uint TaskbarDpi() => (uint)(At(default).Scale * BaseDpi);

    private static PixelRect Convert(RECT r) => new(r.left, r.top, r.Width, r.Height);
}
