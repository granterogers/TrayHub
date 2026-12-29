namespace TrayHub.Core;

/// <summary>
/// Writes a number of up to three digits across the bottom of an icon. The strokes sit on whole pixels, because
/// smoothed ones are a blur at tray size.
/// </summary>
public static class IconNumber
{
    private const uint White = 0xFFFFFFFF;
    private const double Shade = 0.3;   // Round the digits, so that they stand out from any colour.

    // The strokes of each digit, as on a calculator: top, upper left, upper right, middle, lower left, lower right, bottom.
    private static readonly string[] Strokes = ["1110111", "0010010", "1011101", "1011011", "0111010", "1101011", "1101111", "1010010", "1111111", "1111011"];

    /// <param name="pixels">An icon from <see cref="IconCanvas"/>, changed in place.</param>
    public static void Write(uint[] pixels, int size, int number)
    {
        string digits = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        int stroke = Math.Max(2, size / 10);
        int gap = Math.Max(1, size / 20);
        int height = Math.Max(stroke * 3 + 2, (int)Math.Round(size * 0.52));
        height -= (height - stroke * 3) % 2;   // Equal halves above and below the middle stroke.
        int room = size - 2 * (size / 16 + 1);
        int ones = digits.Length > 2 ? digits.Count(d => d == '1') : 0;   // Only a third digit has to squeeze the 1.
        int width = Math.Min((room - gap * (digits.Length - 1) - ones * stroke) / Math.Max(1, digits.Length - ones), (int)Math.Round(size * 0.36));
        width = Math.Max(width, stroke * 2 + 1);   // Or a 0 has no hole in it.
        int Wide(char d) => ones > 0 && d == '1' ? stroke : width;

        bool[] ink = new bool[size * size];
        int left = (size - digits.Sum(Wide) - gap * (digits.Length - 1)) / 2;
        int top = size - height - Math.Max(1, size / 16);
        foreach (char d in digits)
        {
            Fill(ink, size, left, top, Wide(d), height, stroke, Strokes[d - '0']);
            left += Wide(d) + gap;
        }

        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = ink[i] ? White : IsBeside(ink, size, i) ? Darken(pixels[i]) : pixels[i];
        }
    }

    private static void Fill(bool[] ink, int size, int left, int top, int width, int height, int stroke, string on)
    {
        int middle = (height - stroke) / 2;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool upper = y < middle + stroke, lower = y >= middle, atLeft = x < stroke, atRight = x >= width - stroke;
                if (on[0] == '1' && y < stroke || on[3] == '1' && y >= middle && y < middle + stroke || on[6] == '1' && y >= height - stroke
                    || on[1] == '1' && atLeft && upper || on[2] == '1' && atRight && upper
                    || on[4] == '1' && atLeft && lower || on[5] == '1' && atRight && lower)
                {
                    ink[(top + y) * size + left + x] = true;
                }
            }
        }
    }

    private static bool IsBeside(bool[] ink, int size, int i)
    {
        (int x, int y) = (i % size, i / size);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (x + dx >= 0 && x + dx < size && y + dy >= 0 && y + dy < size && ink[(y + dy) * size + x + dx])
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static uint Darken(uint pixel)
    {
        uint Channel(int shift) => (uint)((pixel >> shift & 0xFF) * Shade) << shift;
        return pixel & 0xFF000000 | Channel(16) | Channel(8) | Channel(0);
    }
}
