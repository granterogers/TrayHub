using System.Globalization;

namespace TrayHub.Core;

/// <summary>
/// The shape of a number of up to three digits, for an icon. Upright and level strokes fill whole pixels, because
/// smoothed ones are a blur at tray size. Only the corners and slopes are smoothed.
/// </summary>
public sealed class IconNumber
{
    private readonly List<(double X1, double Y1, double X2, double Y2)> _strokes = [];
    private readonly double _reach;

    /// <param name="size">The icon's width in pixels, which sets how thick and wide the digits are.</param>
    /// <param name="width">The pixels from the left edge that the number is centred in.</param>
    public IconNumber(int number, int size, int width, int top, int height)
    {
        string digits = number.ToString(CultureInfo.InvariantCulture);
        int stroke = Math.Max(2, (int)Math.Round(size / 10.0));
        int gap = Math.Max(1, size / 20);
        bool squeeze = digits.Length > 2;
        int usual = (int)Math.Round(size * 0.31);
        int wide = Math.Max(stroke * 2 + 1, squeeze ? Math.Min(usual, (width - 1 - stroke - 2 * gap) / 2) : usual);
        int Width(char d) => d != '1' ? wide : squeeze ? stroke : stroke * 2 - 1;

        _reach = stroke / 2.0;
        int left = (width - digits.Sum(Width) - gap * (digits.Length - 1) + 1) / 2;
        foreach (char d in digits)
        {
            foreach ((double X, double Y)[] line in Lines(d, Width(d) - stroke, height - stroke))
            {
                for (int i = 1; i < line.Length; i++)
                {
                    _strokes.Add((left + _reach + line[i - 1].X, top + _reach + line[i - 1].Y, left + _reach + line[i].X, top + _reach + line[i].Y));
                }
            }

            left += Width(d) + gap;
        }
    }

    public bool Covers(double x, double y) => _strokes.Any(s => IconCanvas.FromLine(x, y, s.X1, s.Y1, s.X2, s.Y2) <= _reach);

    // The middle of each stroke, from 0 to w and 0 to h.
    private static (double, double)[][] Lines(char digit, double w, double h)
    {
        double m = h / 2;
        double c = Math.Min(w, m) * 0.34;   // How far each corner is cut.
        return digit switch
        {
            '0' => [Ring(0, h)],
            '1' => w < 1 ? [[(0, 0), (0, h)]] : [[(0, w), (w, 0), (w, h)]],
            '2' => [[(0, c), (c, 0), (w - c, 0), (w, c), (w, m * 0.8), (0, h), (w, h)]],
            '3' => [[(0, 0), (w - c, 0), (w, c), (w, m - c), (w - c, m), (w * 0.35, m)], [(w - c, m), (w, m + c), (w, h - c), (w - c, h), (0, h)]],
            '4' => [[(w, h), (w, 0), (0, Math.Round(h * 0.7)), (w, Math.Round(h * 0.7))]],
            '5' => [[(w, 0), (0, 0), (0, m), (w - c, m), (w, m + c), (w, h - c), (w - c, h), (0, h)]],
            '6' => [[(w, 0), (c, 0), (0, c), (0, h - c), (c, h), (w - c, h), (w, h - c), (w, m + c), (w - c, m), (0, m)]],
            '7' => [[(0, 0), (w, 0), (w * 0.3, h)]],
            '8' => [Ring(0, m), Ring(m, h)],
            _ => [[(0, h), (w - c, h), (w, h - c), (w, c), (w - c, 0), (c, 0), (0, c), (0, m - c), (c, m), (w, m)]],
        };

        (double, double)[] Ring(double t, double b) => [(c, t), (w - c, t), (w, t + c), (w, b - c), (w - c, b), (c, b), (0, b - c), (0, t + c), (c, t)];
    }
}
