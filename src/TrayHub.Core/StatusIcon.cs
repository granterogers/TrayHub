namespace TrayHub.Core;

/// <summary>
/// Draws the tray icons other than the battery. Like it, they are fat, shaded and coloured by level, with no outline.
/// Shapes are on the 16-unit grid of <see cref="IconCanvas"/>.
/// </summary>
public static class StatusIcon
{
    private const double Middle = IconCanvas.Grid / 2;
    private static readonly Rgb Blue = new(0.20, 0.62, 1);
    private static readonly Rgb Red = new(0.93, 0.18, 0.15);

    public static uint[] Draw(int size, TrayReading reading, bool lightTaskbar)
    {
        Rgb metal = IconCanvas.Metal(lightTaskbar);
        Rgb unlit = IconCanvas.Unlit(lightTaskbar);
        Rgb needle = lightTaskbar ? new(0.16, 0.17, 0.20) : new(1, 1, 1);
        Rgb lit = BatteryIcon.Colour(reading.Level);
        int level = reading.Off ? 0 : reading.Level;
        return IconCanvas.Draw(size, (x, y) =>
        {
            // Having no headphones on is normal, so those only turn grey.
            if (reading.Off && reading.Kind != TrayIconKind.Headphones)
            {
                // A red stroke from corner to corner, with a clear edge so that it stands out.
                double away = FromLine(x, y, 2, 2, 14, 14);
                if (away <= 2.2)
                {
                    return away <= 1.3 ? Red : null;
                }
            }

            Rgb? colour = reading.Kind switch
            {
                TrayIconKind.Wifi => Wifi(x, y, reading.Off ? 0 : level >= 80 ? 3 : level >= 40 ? 2 : 1, lit, unlit),
                TrayIconKind.Internet => Gauge(x, y, level / 100.0, reading.Off, lit, unlit, needle),
                TrayIconKind.Download => Arrow(x, y, level / 100.0, lit, unlit),
                TrayIconKind.Headphones => Headphones(x, y, reading.Off ? 0 : Math.Max(level / 100.0, 0.2), lit, unlit),
                _ => Speaker(x, y, level == 0 ? 0 : level < 50 ? 1 : 2, metal, unlit),
            };
            return colour is Rgb c ? Shade(c, y) : null;
        });
    }

    // A dot and two broad arcs. The colour tells strengths apart that light the same number of them.
    private static Rgb? Wifi(double x, double y, int parts, Rgb lit, Rgb unlit)
    {
        const double Bottom = 14.8;
        const double Spread = 36.5 * Math.PI / 180;
        if (Distance(x - Middle, y - 13) <= 2.6)
        {
            return parts >= 1 ? lit : unlit;
        }

        double r = Distance(x - Middle, Bottom - y);
        if (Math.Abs(Math.Atan2(x - Middle, Bottom - y)) > Spread)
        {
            return null;
        }

        return r is >= 5.8 and <= 8.8 ? (parts >= 2 ? lit : unlit)
            : r is >= 10.4 and <= 13.6 ? (parts >= 3 ? lit : unlit)
            : null;
    }

    // A speedometer: a broad arc filled up to the level, and a needle.
    private static Rgb? Gauge(double x, double y, double level, bool off, Rgb lit, Rgb unlit, Rgb needle)
    {
        const double CentreY = 9.6;
        const double Sweep = 120 * Math.PI / 180;   // Each way from straight up.
        double r = Distance(x - Middle, CentreY - y);
        if (!off)
        {
            double at = (level * 2 - 1) * Sweep;
            if (r <= 2 || FromLine(x, y, Middle, CentreY, Middle + 5.6 * Math.Sin(at), CentreY - 5.6 * Math.Cos(at)) <= 0.8)
            {
                return needle;
            }
        }

        double angle = Math.Atan2(x - Middle, CentreY - y);
        if (r is < 4.6 or > 8 || Math.Abs(angle) > Sweep)
        {
            return null;
        }

        return !off && (angle / Sweep + 1) / 2 <= Math.Max(level, 0.12) ? lit : unlit;
    }

    // Fills from the top, the way the data comes.
    private static Rgb? Arrow(double x, double y, double level, Rgb lit, Rgb unlit)
    {
        const double HeadTop = 7;
        const double Tip = 15.8;
        double across = Math.Abs(x - Middle);
        bool inside = y < HeadTop ? y >= 0.4 && across <= 3.2 : y <= Tip && across <= 7.8 * (Tip - y) / (Tip - HeadTop);
        return !inside ? null : level > 0 && y <= Math.Max(level, 0.2) * Tip ? lit : unlit;
    }

    // A thick band and two fat cups, filled from the bottom like the battery.
    private static Rgb? Headphones(double x, double y, double level, Rgb lit, Rgb unlit)
    {
        const double BandY = 8.4;
        const double CupTop = 8;
        const double Bottom = 15.8;
        const double Corner = 1.6;
        double across = Math.Abs(x - Middle);
        double r = Distance(across, y - BandY);
        bool band = y <= BandY && r is >= 5 and <= 7.6;
        bool cup = Distance(Math.Max(0, Math.Abs(across - 5.4) - (2.5 - Corner)),
            Math.Max(0, Math.Abs(y - (CupTop + Bottom) / 2) - ((Bottom - CupTop) / 2 - Corner))) <= Corner;
        return !band && !cup ? null : level > 0 && y >= Bottom - level * (Bottom - 0.8) ? lit : unlit;
    }

    private static Rgb? Speaker(double x, double y, int waves, Rgb metal, Rgb unlit)
    {
        const double WaveX = 5.6;
        double up = Math.Abs(y - Middle);
        if (x is >= 0.2 and <= 3.6 && up <= 3 || x is > 3.6 and <= 8.4 && up <= 3 + (x - 3.6) / 4.8 * 4.4)
        {
            return metal;
        }

        double r = Distance(x - WaveX, y - Middle);
        if (Math.Abs(Math.Atan2(y - Middle, x - WaveX)) > 48 * Math.PI / 180)
        {
            return null;
        }

        return r is >= 4.6 and <= 6.5 ? (waves >= 1 ? Blue : unlit)
            : r is >= 8.2 and <= 10.3 ? (waves >= 2 ? Blue : unlit)
            : null;
    }

    private static Rgb Shade(Rgb colour, double y) => (colour * (1.02 - 0.24 * y / IconCanvas.Grid)).Lighten(0.22 * (1 - y / IconCanvas.Grid));

    private static double Distance(double dx, double dy) => Math.Sqrt(dx * dx + dy * dy);

    private static double FromLine(double x, double y, double x1, double y1, double x2, double y2)
    {
        (double dx, double dy) = (x2 - x1, y2 - y1);
        double along = Math.Clamp(((x - x1) * dx + (y - y1) * dy) / (dx * dx + dy * dy), 0, 1);
        return Distance(x - x1 - along * dx, y - y1 - along * dy);
    }
}
