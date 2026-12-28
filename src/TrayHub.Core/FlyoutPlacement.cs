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
    public const int MenuWidthDips = 220;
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

    private static int Scale(double dips, double scale) => (int)Math.Round(dips * scale);
}
