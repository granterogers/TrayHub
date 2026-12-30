namespace TrayHub.Core;

/// <summary>
/// Draws the battery tray icon: the percentage, over a slim battery filled to the current level in green, amber or
/// red. A bolt sits beside the number while it charges; at 100% there is no room for one, and nothing left to charge.
/// The edges sit on whole pixels, so that they stay sharp.
/// </summary>
public static class BatteryIcon
{
    // In a box one unit high.
    private const double BoltWidth = 0.62;
    private static readonly (double X, double Y)[] Bolt = [(0.40, 0), (0, 0.57), (0.27, 0.57), (0.20, 1), (0.62, 0.40), (0.34, 0.40), (0.46, 0)];

    /// <param name="noInternet">Puts a red exclamation mark beside the number, in place of the bolt.</param>
    /// <summary>Returns size x size pixels, top row first, as 0xAARRGGBB without premultiplied alpha.</summary>
    public static uint[] Draw(int size, BatteryState battery, bool lightTaskbar, bool noInternet = false)
    {
        int percent = Math.Clamp(battery.Percent, 0, 100);
        int bar = Math.Max(3, (int)Math.Round(size * 0.2));
        int barTop = size - bar;
        int right = size - Math.Max(1, (int)Math.Round(size / 20.0));   // The rest is the tip.
        double filled = Math.Max(bar, right * percent / 100.0);         // Never less than a dot, to show the colour.

        int height = barTop - Math.Max(2, (int)Math.Round(size * 0.1));
        bool charging = battery.PluggedIn && percent < 100 && !noInternet;
        double boltHeight = size * 0.4;
        double markLeft = percent == 100 ? 14 : IconCanvas.MarkLeft;   // Three digits need all the room they can get.
        int besideNumber = noInternet ? size - (int)Math.Floor(size * markLeft / IconCanvas.Grid) + 1
            : charging ? (int)Math.Ceiling(boltHeight * BoltWidth) + 1 : 0;
        double boltLeft = size - boltHeight * BoltWidth;
        double boltTop = (height - boltHeight) / 2;
        IconNumber number = new(percent, size, size - besideNumber, 0, height);

        Rgb level = IconCanvas.Level(percent, lightTaskbar);
        Rgb ink = battery.IsLow ? level : IconCanvas.Ink(lightTaskbar);
        Rgb red = IconCanvas.Level(0, lightTaskbar);
        Rgb unlit = IconCanvas.Unlit(lightTaskbar);
        Rgb spark = lightTaskbar ? new(0.85, 0.52, 0) : new(1, 0.80, 0.20);

        return IconCanvas.Draw(size, (gridX, gridY) =>
        {
            double x = gridX * size / IconCanvas.Grid;
            double y = gridY * size / IconCanvas.Grid;
            if (y < barTop)
            {
                return number.Covers(x, y) ? ink
                    : noInternet && IconCanvas.InMark(gridX, gridY, markLeft, 0, height * IconCanvas.Grid / size) ? red
                    : charging && InBolt((x - boltLeft) / boltHeight, (y - boltTop) / boltHeight) ? spark
                    : null;
            }

            if (x >= right)
            {
                return Math.Abs(y - barTop - bar / 2.0) <= bar / 4.0 ? (percent == 100 ? level : unlit) : null;
            }

            double corner = bar * 0.35;
            return !IconCanvas.InBox(x, y, 0, barTop, right, size, corner) ? null : x <= filled ? level : unlit;
        });
    }

    private static bool InBolt(double x, double y)
    {
        bool inside = false;
        (double X, double Y) b = Bolt[^1];
        foreach ((double X, double Y) a in Bolt)
        {
            inside ^= a.Y > y != b.Y > y && x < (b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X;
            b = a;
        }

        return inside;
    }
}
