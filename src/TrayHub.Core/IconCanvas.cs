namespace TrayHub.Core;

/// <summary>A colour whose parts run from 0 to 1.</summary>
public readonly record struct Rgb(double R, double G, double B);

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

    /// <summary>Red when low, amber in the middle and green when high. A smooth blend passes through brown and olive.</summary>
    public static Rgb Level(int percent, bool lightTaskbar) => percent switch
    {
        <= 20 => lightTaskbar ? new(0.80, 0.16, 0.16) : new(1, 0.40, 0.39),
        <= 50 => lightTaskbar ? new(0.80, 0.44, 0) : new(1, 0.73, 0.24),
        _ => lightTaskbar ? new(0.06, 0.55, 0.26) : new(0.29, 0.87, 0.50),
    };

    /// <summary>The exclamation mark for Wi-Fi without internet. It fills the right edge, and as much of the height as is asked for.</summary>
    public static bool InMark(double x, double y, double left, double top, double bottom)
    {
        double corner = (Grid - 0.5 - left) * 0.43;
        return InBox(x, y, left, top, Grid - 0.5, bottom - 3.2, corner) || InBox(x, y, left, bottom - 2.1, Grid - 0.5, bottom, corner);
    }

    public const double MarkLeft = 13.4;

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
        (double offX, double offY) = (x - x1 - along * dx, y - y1 - along * dy);
        return Math.Sqrt(offX * offX + offY * offY);
    }

    /// <summary>The main shape of every icon, as Windows' own icons are.</summary>
    public static Rgb Ink(bool lightTaskbar) => lightTaskbar ? new(0.12, 0.12, 0.13) : new(1, 1, 1);

    /// <summary>The parts of an icon that the current level does not reach.</summary>
    public static Rgb Unlit(bool lightTaskbar) => lightTaskbar ? new(0.70, 0.71, 0.73) : new(0.40, 0.41, 0.43);
}
