namespace TrayHub.Core;

/// <summary>A colour whose parts run from 0 to 1.</summary>
public readonly record struct Rgb(double R, double G, double B)
{
    public static Rgb operator *(Rgb c, double k) => new(c.R * k, c.G * k, c.B * k);

    /// <summary>Moves towards white; 0 leaves it alone and 1 is white.</summary>
    public Rgb Lighten(double by) => Towards(new(1, 1, 1), by);

    public Rgb Towards(Rgb other, double by) => new(R + (other.R - R) * by, G + (other.G - G) * by, B + (other.B - B) * by);
}

/// <summary>Turns a drawing on a 16-unit grid into smooth-edged icon pixels.</summary>
public static class IconCanvas
{
    public const double Grid = 16;
    private const int Samples = 8;   // Per pixel, each way.

    /// <summary>Returns size x size pixels, top row first, as 0xAARRGGBB without premultiplied alpha.</summary>
    /// <param name="at">The colour at a point, or null where the icon is clear.</param>
    public static uint[] Draw(int size, Func<double, double, Rgb?> at)
    {
        uint[] pixels = new uint[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            int hits = 0;
            double red = 0, green = 0, blue = 0;
            for (int s = 0; s < Samples * Samples; s++)
            {
                double x = (i % size + (s % Samples + 0.5) / Samples) * Grid / size;
                double y = (i / size + (s / Samples + 0.5) / Samples) * Grid / size;
                if (at(x, y) is Rgb c)
                {
                    hits++;
                    (red, green, blue) = (red + c.R, green + c.G, blue + c.B);
                }
            }

            pixels[i] = hits == 0 ? 0
                : (uint)(hits * 255 / (Samples * Samples)) << 24 | Channel(red / hits) << 16 | Channel(green / hits) << 8 | Channel(blue / hits);
        }

        return pixels;

        static uint Channel(double v) => (uint)Math.Round(Math.Clamp(v, 0, 1) * 255);
    }

    // Deep enough for white digits to stand out on every one.
    private static readonly (int Percent, Rgb Colour)[] Levels =
        [(10, new(0.86, 0.17, 0.17)), (30, new(0.86, 0.40, 0.05)), (50, new(0.82, 0.55, 0.01)), (60, new(0.38, 0.62, 0.12)), (85, new(0.10, 0.61, 0.28))];

    /// <summary>Red when low, through orange and amber, to green when high.</summary>
    public static Rgb Level(int percent)
    {
        for (int i = 1; i < Levels.Length; i++)
        {
            if (percent < Levels[i].Percent)
            {
                (int from, Rgb colour) = Levels[i - 1];
                return colour.Towards(Levels[i].Colour, Math.Max(0, percent - from) / (double)(Levels[i].Percent - from));
            }
        }

        return Levels[^1].Colour;
    }

    /// <summary>Whether a point is in a box with rounded corners.</summary>
    public static bool InBox(double x, double y, double left, double top, double right, double bottom, double corner)
    {
        double dx = Math.Max(0, Math.Max(left + corner - x, x - right + corner));
        double dy = Math.Max(0, Math.Max(top + corner - y, y - bottom + corner));
        return dx * dx + dy * dy <= corner * corner;
    }

    public static double FromLine(double x, double y, double x1, double y1, double x2, double y2)
    {
        (double dx, double dy) = (x2 - x1, y2 - y1);
        double length = dx * dx + dy * dy;
        double along = length == 0 ? 0 : Math.Clamp(((x - x1) * dx + (y - y1) * dy) / length, 0, 1);
        return Math.Sqrt(Math.Pow(x - x1 - along * dx, 2) + Math.Pow(y - y1 - along * dy, 2));
    }

    /// <summary>The metal parts, light enough to show on a dark taskbar and dark enough on a light one.</summary>
    public static Rgb Metal(bool lightTaskbar) => lightTaskbar ? new(0.50, 0.52, 0.56) : new(0.80, 0.82, 0.86);

    /// <summary>The parts of an icon that the current level does not reach.</summary>
    public static Rgb Unlit(bool lightTaskbar) => lightTaskbar ? new(0.72, 0.74, 0.77) : new(0.34, 0.36, 0.39);
}
