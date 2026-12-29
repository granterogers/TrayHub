namespace TrayHub.Core;

/// <summary>
/// Draws the tray icons other than the battery. Like it, they are flat, rounded and coloured by level, with no outline.
/// Shapes are on the 16-unit grid of <see cref="IconCanvas"/>.
/// </summary>
public static class StatusIcon
{
    private const double Middle = IconCanvas.Grid / 2;
    private static readonly Rgb Blue = new(0.20, 0.62, 1);
    private static readonly Rgb Red = new(0.92, 0.22, 0.20);

    public static uint[] Draw(int size, TrayReading reading, bool lightTaskbar)
    {
        Rgb metal = IconCanvas.Metal(lightTaskbar);
        Rgb unlit = IconCanvas.Unlit(lightTaskbar);
        Rgb needle = lightTaskbar ? new(0.16, 0.17, 0.20) : new(1, 1, 1);

        // These have no white number on them, so on a dark taskbar the colours can be brighter.
        Rgb lit = lightTaskbar ? IconCanvas.Level(reading.Level) : (IconCanvas.Level(reading.Level) * 1.15).Lighten(0.12);
        int level = reading.Off ? 0 : reading.Level;
        return IconCanvas.Draw(size, (x, y) =>
        {
            // Having no headphones on is normal, so those only turn grey.
            if (reading.Off && reading.Kind != TrayIconKind.Headphones)
            {
                // A red stroke from corner to corner, with a clear edge so that it stands out.
                double away = IconCanvas.FromLine(x, y, 2, 2, 14, 14);
                if (away <= 2.1)
                {
                    return away <= 1.1 ? Red : null;
                }
            }

            return reading.Kind switch
            {
                TrayIconKind.Wifi => Wifi(x, y, reading.Off ? 0 : level >= 80 ? 3 : level >= 40 ? 2 : 1, lit, unlit),
                TrayIconKind.Internet => Gauge(x, y, level / 100.0, reading.Off, lit, unlit, needle),
                TrayIconKind.Download => Arrow(x, y, level / 100.0, lit, unlit),
                TrayIconKind.Headphones => Headphones(x, y, reading.Off ? 0 : Math.Max(level / 100.0, 0.2), lit, unlit),
                _ => Speaker(x, y, level == 0 ? 0 : level < 50 ? 1 : 2, metal, unlit),
            };
        });
    }

    // A dot and two arcs with round ends. The colour tells strengths apart that light the same number of them.
    private static Rgb? Wifi(double x, double y, int parts, Rgb lit, Rgb unlit)
    {
        const double Bottom = 13.9;
        const double Spread = 40;
        return Distance(x - Middle, y - Bottom + 0.2) <= 1.9 ? (parts >= 1 ? lit : unlit)
            : OnArc(x, y, Middle, Bottom, 5.9, Spread, 1.25) ? (parts >= 2 ? lit : unlit)
            : OnArc(x, y, Middle, Bottom, 10.4, Spread, 1.25) ? (parts >= 3 ? lit : unlit)
            : null;
    }

    // A speedometer: an arc filled up to the level, and a needle.
    private static Rgb? Gauge(double x, double y, double level, bool off, Rgb lit, Rgb unlit, Rgb needle)
    {
        const double CentreY = 9.4;
        const double Sweep = 120;   // Degrees each way from straight up.
        if (!off)
        {
            double at = (level * 2 - 1) * Sweep * Math.PI / 180;
            if (Distance(x - Middle, y - CentreY) <= 1.7
                || IconCanvas.FromLine(x, y, Middle, CentreY, Middle + 3.9 * Math.Sin(at), CentreY - 3.9 * Math.Cos(at)) <= 0.75)
            {
                return needle;
            }
        }

        if (!OnArc(x, y, Middle, CentreY, 6.6, Sweep, 1.35))
        {
            return null;
        }

        double angle = Math.Atan2(x - Middle, CentreY - y) * 180 / Math.PI;
        return !off && (angle / Sweep + 1) / 2 <= Math.Max(level, 0.12) ? lit : unlit;
    }

    // Fills from the top, the way the data comes.
    private static Rgb? Arrow(double x, double y, double level, Rgb lit, Rgb unlit)
    {
        const double HeadTop = 7;
        const double Tip = 15.2;
        double across = Math.Abs(x - Middle);
        bool inside = IconCanvas.InBox(x, y, Middle - 2.8, 0.6, Middle + 2.8, HeadTop + 1, 1)
            || y >= HeadTop && y <= Tip && across <= 7 * (Tip - y) / (Tip - HeadTop)
            || IconCanvas.FromLine(across, y, 0, HeadTop + 0.3, 6.6, HeadTop + 0.3) <= 0.8;
        return !inside ? null : level > 0 && y <= Math.Max(level, 0.2) * Tip ? lit : unlit;
    }

    // A thick band and two fat cups, filled from the bottom.
    private static Rgb? Headphones(double x, double y, double level, Rgb lit, Rgb unlit)
    {
        const double BandY = 8.4;
        const double Bottom = 15.4;
        double across = Math.Abs(x - Middle);
        bool inside = y <= BandY && Distance(across, y - BandY) is >= 5.2 and <= 7.5
            || IconCanvas.InBox(across, y, 3.1, 8, 7.8, Bottom, 1.8);
        return !inside ? null : level > 0 && y >= Bottom - level * (Bottom - 0.9) ? lit : unlit;
    }

    private static Rgb? Speaker(double x, double y, int waves, Rgb metal, Rgb unlit)
    {
        const double WaveX = 5.4;
        double up = Math.Abs(y - Middle);
        if (IconCanvas.InBox(x, y, 0.4, 5.2, 5, 10.8, 1) || x is > 3.4 and <= 8 && up <= 2.6 + (x - 3.4) / 4.6 * 3.9)
        {
            return metal;
        }

        return OnArc(y, x, Middle, WaveX, -5.4, 38, 0.9) ? (waves >= 1 ? Blue : unlit)
            : OnArc(y, x, Middle, WaveX, -9.2, 40, 0.9) ? (waves >= 2 ? Blue : unlit)
            : null;
    }

    /// <summary>Whether a point is on an arc with round ends that opens upwards, or downwards if the radius is negative.</summary>
    private static bool OnArc(double x, double y, double centreX, double centreY, double radius, double spread, double halfWidth)
    {
        double limit = spread * Math.PI / 180;
        double angle = Math.Clamp(Math.Atan2(x - centreX, (centreY - y) * Math.Sign(radius)), -limit, limit);
        return Distance(x - centreX - Math.Abs(radius) * Math.Sin(angle), y - centreY + radius * Math.Cos(angle)) <= halfWidth;
    }

    private static double Distance(double dx, double dy) => Math.Sqrt(dx * dx + dy * dy);
}
