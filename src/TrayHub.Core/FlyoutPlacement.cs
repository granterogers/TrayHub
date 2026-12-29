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
    public const int WidthDips = 260;
    public const int MenuWidthDips = 204;
    private const int MarginDips = 8;

    // A standard scroll bar is 17 wide, so this keeps clear of one in a maximised window.
    private const int RightMarginDips = 24;

    /// <summary>
    /// Tucks the flyout into the corner of the work area where the clock is: bottom right, or the matching
    /// corner when the taskbar is on another side. It is as tall as its content, limited only by the screen.
    /// </summary>
    public static PixelRect Place(PixelRect monitor, PixelRect work, double scale, double widthDips, double contentHeightDips)
    {
        int margin = Scale(MarginDips, scale);
        int right = Scale(RightMarginDips, scale);
        int width = Math.Min(Scale(widthDips, scale), work.Width - margin - right);
        int height = Math.Min((int)Math.Ceiling(contentHeightDips * scale), work.Height - 2 * margin);

        // The taskbar is on whichever side the work area falls short of the monitor.
        bool taskbarOnTop = work.Y > monitor.Y;
        bool taskbarOnLeft = !taskbarOnTop && work.X > monitor.X;
        return new PixelRect(
            taskbarOnLeft ? work.X + margin : work.Right - right - width,
            taskbarOnTop ? work.Y + margin : work.Bottom - margin - height,
            width, height);
    }

    /// <summary>
    /// Puts a panel next to the icon: above it, or below when there is no room, or at its side when the taskbar runs
    /// down the side of the screen. The icon may also be in the overflow window, which lies inside the work area.
    /// </summary>
    public static PixelRect Beside(PixelRect icon, PixelRect work, double scale, double widthDips, double heightDips)
    {
        int margin = Scale(MarginDips, scale);
        int width = (int)Math.Ceiling(widthDips * scale);
        int height = (int)Math.Ceiling(heightDips * scale);
        int x = icon.X + (icon.Width - width) / 2;
        int y = Math.Min(icon.Y, work.Bottom) - margin - height;
        if (icon.Right <= work.X || icon.X >= work.Right)
        {
            x = icon.Right <= work.X ? work.X + margin : work.Right - margin - width;
            y = icon.Y + (icon.Height - height) / 2;
        }
        else if (y < work.Y)
        {
            y = Math.Max(icon.Bottom, work.Y) + margin;
        }

        return new PixelRect(
            Math.Max(work.X + margin, Math.Min(x, work.Right - margin - width)),
            Math.Max(work.Y + margin, Math.Min(y, work.Bottom - margin - height)),
            width, height);
    }

    private static int Scale(double dips, double scale) => (int)Math.Round(dips * scale);
}
