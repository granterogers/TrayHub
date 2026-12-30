namespace TrayHub.Core;

/// <summary>
/// Draws the tray icons other than the battery. Like it, they are plain white (or dark) shapes with one part coloured
/// by level, and every line has the same thickness and round ends. Shapes are on the 16-unit grid of <see cref="IconCanvas"/>.
/// </summary>
public static class StatusIcon
{
    private const double Middle = IconCanvas.Grid / 2;
    private const double Half = 1;   // Half the thickness of every line.

    // The small cross in the corner when there is no connection, and the clear edge around it.
    private const double CrossAt = 12.6;
    private const double CrossReach = 2.2;
    private const double CrossHalf = 0.85;
    private const double CrossEdge = 1.3;

    // The exclamation mark in the same corner, when there is Wi-Fi but no internet.
    private const double MarkTop = 6.4;

    /// <param name="noInternet">Wi-Fi is connected but leads nowhere, which matters whatever the icon shows.</param>
    public static uint[] Draw(int size, TrayReading reading, bool lightTaskbar, bool noInternet = false)
    {
        Rgb ink = IconCanvas.Ink(lightTaskbar);
        Rgb unlit = IconCanvas.Unlit(lightTaskbar);
        Rgb lit = IconCanvas.Level(reading.Level, lightTaskbar);
        Rgb red = IconCanvas.Level(0, lightTaskbar);
        Rgb blue = lightTaskbar ? new(0, 0.42, 0.80) : new(0.33, 0.70, 1);
        int level = reading.Level;
        bool off = reading.Off;
        bool hasCross = off && reading.Kind is not (TrayIconKind.Headphones or TrayIconKind.Volume);
        bool marked = noInternet && !hasCross;
        double markEdge = reading.Kind == TrayIconKind.Headphones ? 1.9 : 1.2;   // Hides the whole of the right cup.
        if (marked && reading.Kind == TrayIconKind.Wifi)
        {
            lit = ink;   // Green would say that all is well.
        }

        return IconCanvas.Draw(size, (x, y) =>
        {
            // Having no headphones on is normal, so those only turn grey. The muted speaker has a cross of its own.
            if (marked && x >= IconCanvas.MarkLeft - markEdge && y >= MarkTop - markEdge)
            {
                return IconCanvas.InMark(x, y, IconCanvas.MarkLeft, MarkTop, 15.8) ? red : null;
            }

            if (hasCross)
            {
                double away = FromCross(x, y, CrossAt, CrossAt, CrossReach);
                if (away <= CrossHalf + CrossEdge)
                {
                    return away <= CrossHalf ? red : null;
                }
            }

            return reading.Kind switch
            {
                TrayIconKind.Wifi => Wifi(x, y, off ? 0 : level >= 80 ? 3 : level >= 40 ? 2 : 1, lit, unlit),
                TrayIconKind.Internet => Gauge(x, y, level / 100.0, off, lit, unlit, ink),
                TrayIconKind.Download => Arrow(x, y, level / 100.0, ink, lit, unlit),
                TrayIconKind.Headphones => Headphones(x, y, off, level / 100.0, ink, lit, unlit),
                _ => Speaker(x, y, off, level == 0 ? 0 : level < 50 ? 1 : 2, off ? unlit : ink, blue, unlit, red, marked),
            };
        });
    }

    private static Rgb? Wifi(double x, double y, int parts, Rgb lit, Rgb unlit)
    {
        const double Bottom = 13;
        const double Spread = 45;
        return Distance(x - Middle, y - Bottom) <= 1.7 ? (parts >= 1 ? lit : unlit)
            : OnArc(x, y, Middle, Bottom, 5.6, Spread) ? (parts >= 2 ? lit : unlit)
            : OnArc(x, y, Middle, Bottom, 9.8, Spread) ? (parts >= 3 ? lit : unlit)
            : null;
    }

    // A speedometer: an arc filled up to the level, and a needle.
    private static Rgb? Gauge(double x, double y, double level, bool off, Rgb lit, Rgb unlit, Rgb ink)
    {
        const double CentreY = 9;
        const double Radius = 6.8;
        const double Sweep = 125;   // Degrees each way from straight up.
        double at = (level * 2 - 1) * Sweep;
        double needle = at * Math.PI / 180;
        if (!off && (Distance(x - Middle, y - CentreY) <= 1.35
            || IconCanvas.FromLine(x, y, Middle, CentreY, Middle + 4 * Math.Sin(needle), CentreY - 4 * Math.Cos(needle)) <= 0.7))
        {
            return ink;
        }

        return !off && OnArc(x, y, Middle, CentreY, Radius, -Sweep, Math.Max(at, -Sweep * 0.8)) ? lit
            : OnArc(x, y, Middle, CentreY, Radius, Sweep) ? unlit
            : null;
    }

    // An arrow over a bar that shows the speed, like the one under the battery's number.
    private static Rgb? Arrow(double x, double y, double level, Rgb ink, Rgb lit, Rgb unlit)
    {
        const double BarTop = 12.8;
        const double Tip = 9.4;
        if (y >= BarTop)
        {
            return !IconCanvas.InBox(x, y, 0.8, BarTop, 15.2, IconCanvas.Grid, 1.1) ? null
                : level > 0 && x <= 0.8 + Math.Max(3.2, 14.4 * level) ? lit : unlit;
        }

        double across = Math.Abs(x - Middle);
        return Math.Min(IconCanvas.FromLine(across, y, 0, 1, 0, Tip), IconCanvas.FromLine(across, y, 0, Tip, 4, Tip - 4)) <= Half ? ink : null;
    }

    // A band, and two solid cups filled from the bottom.
    private static Rgb? Headphones(double x, double y, bool off, double level, Rgb ink, Rgb lit, Rgb unlit)
    {
        const double BandY = 7.8;
        const double CupTop = 8.6;
        const double Bottom = 15.4;
        double across = Math.Abs(x - Middle);
        if (IconCanvas.InBox(across, y, 3.6, CupTop, 7.8, Bottom, 1.5))
        {
            return !off && y >= Bottom - Math.Max(level, 0.25) * (Bottom - CupTop) ? lit : unlit;
        }

        return y <= CupTop && (y <= BandY ? Math.Abs(Distance(across, y - BandY) - 6.2) : Math.Abs(across - 6.2)) <= Half ? (off ? unlit : ink) : null;
    }

    private static Rgb? Speaker(double x, double y, bool muted, int waves, Rgb body, Rgb blue, Rgb unlit, Rgb red, bool marked)
    {
        const double WaveX = 5.6;
        const double Round = 0.8;

        // The body is a shape a little smaller than it looks, with a round edge added.
        double up = Math.Abs(y - Middle);
        double cone = IconCanvas.FromLine(x, up, 3.8, 1.9, 7.2, 5.2);
        if (x is >= 3.8 and <= 7.2 && up <= 1.9 + (x - 3.8) / 3.4 * 3.3 || cone <= Round
            || IconCanvas.FromLine(x, up, 7.2, 0, 7.2, 5.2) <= Round || IconCanvas.InBox(x, y, 0.4, 5.3, 4.6, 10.7, Round))
        {
            return body;
        }

        if (muted)
        {
            // Smaller when it has to share the space with the mark.
            return (marked ? FromCross(x, y, 10.2, Middle, 1.3) : FromCross(x, y, 12.6, Middle, CrossReach)) <= CrossHalf ? red : null;
        }

        return OnArc(y, x, Middle, WaveX, -5, 38) ? (waves >= 1 ? blue : unlit)
            : OnArc(y, x, Middle, WaveX, -9, 42) ? (waves >= 2 ? blue : unlit)
            : null;
    }

    /// <summary>Whether a point is on an arc with round ends that opens upwards, or downwards if the radius is negative.</summary>
    private static bool OnArc(double x, double y, double centreX, double centreY, double radius, double spread) =>
        OnArc(x, y, centreX, centreY, radius, -spread, spread);

    // Degrees from straight up.
    private static bool OnArc(double x, double y, double centreX, double centreY, double radius, double from, double to)
    {
        double angle = Math.Clamp(Math.Atan2(x - centreX, (centreY - y) * Math.Sign(radius)), from * Math.PI / 180, to * Math.PI / 180);
        return Distance(x - centreX - Math.Abs(radius) * Math.Sin(angle), y - centreY + radius * Math.Cos(angle)) <= Half;
    }

    private static double FromCross(double x, double y, double centreX, double centreY, double reach) =>
        IconCanvas.FromLine(Math.Abs(x - centreX), Math.Abs(y - centreY), 0, 0, reach, reach);

    private static double Distance(double dx, double dy) => Math.Sqrt(dx * dx + dy * dy);
}
