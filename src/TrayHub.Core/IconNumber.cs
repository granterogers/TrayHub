using System.Globalization;

namespace TrayHub.Core;

/// <summary>
/// The shape of a number of up to three digits, for an icon. The digits have true curves and round ends. Each starts
/// on a whole pixel and has a whole width, so that the upright strokes stay sharp.
/// </summary>
public sealed class IconNumber
{
    private const int CurveSteps = 6;   // Per quarter turn: smooth even at 48 pixels.
    private readonly List<(double X1, double Y1, double X2, double Y2)> _strokes = [];
    private readonly double _reach;

    /// <param name="size">The icon's width in pixels, which sets how thick and wide the digits are.</param>
    /// <param name="width">The pixels from the left edge that the number is centred in.</param>
    public IconNumber(int number, int size, int width, int top, int height)
    {
        string digits = number.ToString(CultureInfo.InvariantCulture);
        double stroke = Thickness(size);
        int gap = Math.Max(1, (int)Math.Round(size / (digits.Length > 2 ? 20.0 : 13.0)));
        int one = (int)Math.Round(size * (digits.Length > 2 ? 0.17 : 0.22));
        int ones = digits.Count(d => d == '1');
        int room = (width - gap * (digits.Length - 1) - one * ones) / Math.Max(1, digits.Length - ones);
        int wide = Math.Min(room, (int)Math.Round(size * 0.41));

        _reach = stroke / 2;
        int left = (width - ones * one - (digits.Length - ones) * wide - gap * (digits.Length - 1)) / 2;
        foreach (char d in digits)
        {
            int across = d == '1' ? one : wide;
            foreach ((double X, double Y)[] line in Lines(d, across - stroke, height - stroke))
            {
                for (int i = 1; i < line.Length; i++)
                {
                    _strokes.Add((left + _reach + line[i - 1].X, top + _reach + line[i - 1].Y, left + _reach + line[i].X, top + _reach + line[i].Y));
                }
            }

            left += across + gap;
        }
    }

    /// <summary>How thick a stroke is, to the nearest half pixel.</summary>
    public static double Thickness(int size) => Math.Round(size * 0.2) / 2;

    public bool Covers(double x, double y)
    {
        foreach ((double x1, double y1, double x2, double y2) in _strokes)
        {
            // The quick checks rule out nearly every stroke; without them, drawing takes many times longer.
            if (x >= Math.Min(x1, x2) - _reach && x <= Math.Max(x1, x2) + _reach
                && y >= Math.Min(y1, y2) - _reach && y <= Math.Max(y1, y2) + _reach
                && IconCanvas.FromLine(x, y, x1, y1, x2, y2) <= _reach)
            {
                return true;
            }
        }

        return false;
    }

    // The middle of each stroke, from 0 to w and 0 to h.
    private static (double, double)[][] Lines(char digit, double w, double h)
    {
        double r = w / 2;
        double bowl = h * 0.31;   // Half the height of the loop in 5, 6 and 9.
        return digit switch
        {
            '0' => [[.. Curve(r, r, r, r, 180, 360), .. Curve(r, h - r, r, r, 0, 180), (0, r)]],
            '1' => [[(0, h * 0.2), (w, 0), (w, h)]],
            '2' => [[.. Curve(r, h * 0.29, r, h * 0.29, 190, 390), (0, h), (w, h)]],
            '3' => [[.. Curve(r, h * 0.24, r * 0.94, h * 0.24, 200, 450), (r * 0.8, h * 0.48)], [.. Curve(r, h * 0.74, r, h * 0.26, 270, 520)]],
            '4' => [[(w * 0.74, h), (w * 0.74, 0), (0, h * 0.7), (w, h * 0.7)]],
            '5' => [[(w * 0.92, 0), (w * 0.1, 0), (0, h * 0.47), .. Curve(r, h - bowl, r, bowl, 235, 510)]],
            '6' => [Six()],
            '7' => [[(0, 0), (w, 0), (w * 0.32, h)]],
            '8' => [Curve(r, h * 0.235, r * 0.9, h * 0.235, 0, 360), Curve(r, h * 0.735, r, h * 0.265, 0, 360)],
            _ => [[.. Six().Select(p => (w - p.X, h - p.Y))]],   // A 6 upside down.
        };

        (double X, double Y)[] Six() => [.. Curve(w * 0.95, h - bowl, w * 0.95, h - bowl, 265, 180), .. Curve(r, h - bowl, r, bowl, 180, -180)];
    }

    // Part of an ellipse. 0 degrees is right and 90 is down.
    private static (double X, double Y)[] Curve(double centreX, double centreY, double across, double down, double from, double to)
    {
        int steps = (int)Math.Ceiling(Math.Abs(to - from) / 90 * CurveSteps);
        (double, double)[] points = new (double, double)[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            (double sin, double cos) = Math.SinCos((from + (to - from) * i / steps) * Math.PI / 180);
            points[i] = (centreX + across * cos, centreY + down * sin);
        }

        return points;
    }
}
