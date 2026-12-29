namespace TrayHub.Core;

/// <summary>
/// Draws the battery tray icon: a flat, rounded battery on its side, filled to the current level, with the
/// percentage on it and a bolt above when plugged in. The edges sit on whole pixels, so that they stay sharp.
/// </summary>
public static class BatteryIcon
{
    private const double SmallestFill = 0.12;   // Enough to see the colour.
    private const double BoltEdge = 0.8;        // A clear gap between the bolt and the battery.
    private static readonly Rgb White = new(1, 1, 1);

    // On the 16-unit grid.
    private static readonly (double X, double Y)[] Bolt = [(9.3, 0), (5.2, 3.2), (7.4, 3.2), (6.3, 5.8), (10.6, 2.4), (8.3, 2.4)];

    /// <summary>Returns size x size pixels, top row first, as 0xAARRGGBB without premultiplied alpha.</summary>
    public static uint[] Draw(int size, BatteryState battery, bool lightTaskbar)
    {
        int percent = Math.Clamp(battery.Percent, 0, 100);
        int height = (int)Math.Round(size * (battery.PluggedIn ? 0.68 : 0.76));
        int top = battery.PluggedIn ? size - height : (size - height) / 2;
        int right = size - Math.Max(1, (int)Math.Round(size / 14.0));   // The rest is the tip.
        double middle = top + height / 2.0;
        double corner = height * 0.27;

        int stroke = Math.Max(2, (int)Math.Round(size / 10.0));
        int digits = Math.Max(size / 2, height - 2 * Math.Max(2, (int)Math.Round(size * 0.1)));
        digits -= (digits - stroke) % 2;   // Equal halves above and below the middle stroke.
        IconNumber number = new(percent, size, right, top + (height - digits) / 2, digits);

        Rgb fill = IconCanvas.Level(percent);
        Rgb empty = lightTaskbar ? new(0.50, 0.52, 0.56) : new(0.34, 0.36, 0.40);
        Rgb spark = lightTaskbar ? new(0.93, 0.58, 0) : new(1, 0.78, 0.10);
        Rgb tip = IconCanvas.Metal(lightTaskbar);
        double filled = battery.IsLow ? right : right * Math.Max(SmallestFill, percent / 100.0);

        return IconCanvas.Draw(size, (gridX, gridY) =>
        {
            if (battery.PluggedIn && OutsideBolt(gridX, gridY) is <= BoltEdge and double away)
            {
                return away <= 0 ? spark : null;
            }

            double x = gridX * size / IconCanvas.Grid;
            double y = gridY * size / IconCanvas.Grid;
            if (x >= right)
            {
                return Math.Abs(y - middle) <= height * 0.2 ? tip : null;
            }

            return !IconCanvas.InBox(x, y, 0, top, right, top + height, corner) ? null
                : number.Covers(x, y) ? White
                : x <= filled ? fill : empty;
        });
    }

    // Distance outside the bolt; negative inside.
    private static double OutsideBolt(double x, double y)
    {
        double nearest = double.MaxValue;
        bool inside = false;
        (double X, double Y) b = Bolt[^1];
        foreach ((double X, double Y) a in Bolt)
        {
            nearest = Math.Min(nearest, IconCanvas.FromLine(x, y, a.X, a.Y, b.X, b.Y));
            inside ^= a.Y > y != b.Y > y && x < (b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X;
            b = a;
        }

        return inside ? -nearest : nearest;
    }
}
