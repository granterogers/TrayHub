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

    public static void RoundCorners(nint window)
    {
        DWM_WINDOW_CORNER_PREFERENCE value = DWM_WINDOW_CORNER_PREFERENCE.DWMWCP_ROUND;
        PInvoke.DwmSetWindowAttribute(new HWND((void*)window), DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, &value, sizeof(DWM_WINDOW_CORNER_PREFERENCE));
    }

    public static void BringToFront(nint window) => PInvoke.SetForegroundWindow(new HWND((void*)window));

    internal static uint TaskbarDpi() => (uint)(At(default).Scale * BaseDpi);

    private static PixelRect Convert(RECT r) => new(r.left, r.top, r.Width, r.Height);
}
