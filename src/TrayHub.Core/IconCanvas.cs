namespace TrayHub.Core;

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

    /// <summary>The metal parts, light enough to show on a dark taskbar and dark enough on a light one.</summary>
    public static Rgb Metal(bool lightTaskbar) => lightTaskbar ? new(0.50, 0.52, 0.56) : new(0.80, 0.82, 0.86);

    /// <summary>The parts of an icon that the current level does not reach.</summary>
    public static Rgb Unlit(bool lightTaskbar) => lightTaskbar ? new(0.66, 0.68, 0.72) : new(0.36, 0.38, 0.42);
}
