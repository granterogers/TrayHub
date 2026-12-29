namespace TrayHub.Core;

/// <summary>A colour whose parts run from 0 to 1.</summary>
public readonly record struct Rgb(double R, double G, double B)
{
    public static Rgb operator *(Rgb c, double k) => new(c.R * k, c.G * k, c.B * k);

    /// <summary>Moves towards white; 0 leaves it alone and 1 is white.</summary>
    public Rgb Lighten(double by) => new(R + (1 - R) * by, G + (1 - G) * by, B + (1 - B) * by);
}

/// <summary>
/// Draws the tray icon: a fat upright battery, shaded as a cylinder, filled to the current level, with the
/// percentage on it and a bolt when plugged in. Shapes are on a 16-unit grid. There is no outline, because at this size it only costs room.
/// </summary>
public static class BatteryIcon
{
    private const double Grid = IconCanvas.Grid;

    // The body, the ellipse that rounds its ends, and the metal terminal on top.
    private const double Middle = Grid / 2;
    private const double HalfWidth = 7;
    private const double Top = 2;
    private const double Bottom = Grid;
    private const double Curve = 1.7;
    private const double TerminalHalfWidth = 3;
    private const double TerminalCurve = 0.8;
    private const double TerminalBottom = Top + Curve + 0.6;

    private const double SmallestFill = 0.15;   // Enough to see the colour.
    private const double BoltEdge = 0.75;       // A dark edge, so the bolt stands out from any colour.
    private static readonly Rgb Yellow = new(1, 0.88, 0.15);
    // Small and at the top, above the number.
    private static readonly (double X, double Y)[] Bolt = [(9.6, 0), (4.6, 4.2), (7.3, 4.2), (5.9, 7.4), (11.4, 3), (8.5, 3)];

    /// <summary>Returns size x size pixels, top row first, as 0xAARRGGBB without premultiplied alpha.</summary>
    public static uint[] Draw(int size, BatteryState battery, bool lightTaskbar)
    {
        uint[] pixels = DrawWithoutNumber(size, battery, lightTaskbar);
        IconNumber.Write(pixels, size, Math.Clamp(battery.Percent, 0, 100));
        return pixels;
    }

    public static uint[] DrawWithoutNumber(int size, BatteryState battery, bool lightTaskbar)
    {
        Rgb metal = IconCanvas.Metal(lightTaskbar);
        Rgb empty = battery.IsLow ? new(0.62, 0.16, 0.13) : IconCanvas.Unlit(lightTaskbar);
        Rgb fill = Colour(battery.Percent);
        double level = Math.Clamp(battery.Percent / 100.0, SmallestFill, 1);
        double fillTop = level >= 1 ? 0 : Bottom - (Bottom - Top) * level;

        return IconCanvas.Draw(size, (x, y) => At(x, y, fillTop, fill, empty, metal, battery.PluggedIn));
    }

    /// <summary>Red when empty, through amber at half, to green when full.</summary>
    public static Rgb Colour(int percent)
    {
        const double Amber = 46;
        const double Green = 130;
        const double Brightest = 0.93;
        const double Darkest = 0.13;
        double level = Math.Clamp(percent, 0, 100) / 100.0;
        double hue = level <= 0.5 ? Amber * level * 2 : Amber + (Green - Amber) * (level * 2 - 1);

        // The usual hue-to-RGB rule, needed here only from red (0) to just past green (120).
        return new Rgb(
            Darkest + (Brightest - Darkest) * Math.Clamp((120 - hue) / 60, 0, 1),
            Darkest + (Brightest - Darkest) * Math.Clamp(hue / 60, 0, 1),
            Darkest + (Brightest - Darkest) * Math.Clamp((hue - 120) / 60, 0, 1));
    }

    private static Rgb? At(double x, double y, double fillTop, Rgb fill, Rgb empty, Rgb metal, bool pluggedIn)
    {
        Rgb colour;
        if (InCylinder(x, y, TerminalHalfWidth, 0, TerminalBottom, TerminalCurve))
        {
            colour = Round(metal, (x - Middle) / TerminalHalfWidth);
        }
        else if (InCylinder(x, y, HalfWidth, Top, Bottom, Curve))
        {
            double across = (x - Middle) / HalfWidth;
            double bulge = Curve * Math.Sqrt(1 - across * across);
            colour = Round(y >= fillTop + bulge - Curve ? fill : empty, across);
            if (y < Top + Curve + bulge)
            {
                colour = colour.Lighten(0.2);   // The flat top catches the light.
            }
        }
        else
        {
            return null;
        }

        if (!pluggedIn)
        {
            return colour;
        }

        double bolt = OutsideBolt(x, y);
        return bolt <= 0 ? Yellow : bolt <= BoltEdge ? colour * 0.35 : colour;
    }

    /// <summary>Lights a cylinder from the upper left. Across runs from -1 at the left edge to 1 at the right.</summary>
    private static Rgb Round(Rgb colour, double across)
    {
        double shadow = 1 - 0.42 * Math.Pow((across + 0.25) / 1.25, 2);
        double shine = 0.42 * Math.Exp(-Math.Pow((across + 0.42) / 0.2, 2));
        return (colour * shadow).Lighten(shine);
    }

    private static bool InCylinder(double x, double y, double halfWidth, double top, double bottom, double curve)
    {
        double across = (x - Middle) / halfWidth;
        if (Math.Abs(across) > 1)
        {
            return false;
        }

        double bulge = curve * Math.Sqrt(1 - across * across);
        return y >= top + curve - bulge && y <= bottom - curve + bulge;
    }

    // Distance outside the bolt; negative inside.
    private static double OutsideBolt(double x, double y)
    {
        double nearest = double.MaxValue;
        bool inside = false;
        (double X, double Y) b = Bolt[^1];
        foreach ((double X, double Y) a in Bolt)
        {
            (double dx, double dy) = (b.X - a.X, b.Y - a.Y);
            double along = Math.Clamp(((x - a.X) * dx + (y - a.Y) * dy) / (dx * dx + dy * dy), 0, 1);
            nearest = Math.Min(nearest, Math.Sqrt(Math.Pow(x - a.X - along * dx, 2) + Math.Pow(y - a.Y - along * dy, 2)));
            inside ^= a.Y > y != b.Y > y && x < dx * (y - a.Y) / dy + a.X;
            b = a;
        }

        return inside ? -nearest : nearest;
    }
}
