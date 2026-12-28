namespace TrayHub.Core;

/// <summary>A rectangle in physical screen pixels.</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;
}

public static class FlyoutPlacement
{
    public const int WidthDips = 360;
    private const int MarginDips = 12;
    private const double MaxShareOfWorkArea = 0.7;

    /// <summary>Places the flyout beside the taskbar, centred on the icon and kept inside the work area.</summary>
    public static PixelRect Place(PixelRect icon, PixelRect monitor, PixelRect work, double scale, double contentHeightDips)
    {
        int margin = Scale(MarginDips, scale);
        int width = Math.Min(Scale(WidthDips, scale), work.Width - 2 * margin);
        int height = Math.Min((int)Math.Ceiling(contentHeightDips * scale), (int)(work.Height * MaxShareOfWorkArea));
        int iconX = icon.X + icon.Width / 2;
        int iconY = icon.Y + icon.Height / 2;

        // The taskbar is on whichever side the work area falls short of the monitor. With an
        // auto-hidden taskbar no side does, so Windows 11's default of the bottom is used.
        (int x, int y) =
            work.Y > monitor.Y ? (iconX - width / 2, work.Y + margin)
            : work.X > monitor.X ? (work.X + margin, iconY - height / 2)
            : work.Right < monitor.Right ? (work.Right - margin - width, iconY - height / 2)
            : (iconX - width / 2, work.Bottom - margin - height);

        x = Math.Clamp(x, work.X + margin, Math.Max(work.X + margin, work.Right - margin - width));
        y = Math.Clamp(y, work.Y + margin, Math.Max(work.Y + margin, work.Bottom - margin - height));
        return new PixelRect(x, y, width, height);
    }

    private static int Scale(int dips, double scale) => (int)Math.Round(dips * scale);
}
