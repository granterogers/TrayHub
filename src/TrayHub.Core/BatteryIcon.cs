namespace TrayHub.Core;

/// <summary>
/// Draws the tray icon: a battery with three terminals, for Bluetooth, Wi-Fi and sound, and a bolt when plugged in.
/// Laid out on a 16-unit grid, with straight edges on whole pixels so it stays sharp at every scaling.
/// </summary>
public static class BatteryIcon
{
    private const double Grid = 16;
    private const int Samples = 8;   // Per pixel, each way.
    private const uint Clear = 0;

    /// <summary>Returns size x size pixels, top row first, as 0xAARRGGBB without premultiplied alpha.</summary>
    public static uint[] Draw(int size, BatteryState battery, bool lightTaskbar)
    {
        Layout layout = new(size, Math.Clamp(battery.Percent, 0, 100) / 100.0, battery.PluggedIn);
        uint fill = Colour(battery.Percent, lightTaskbar);
        uint ink = battery.IsLow ? fill : lightTaskbar ? 0xFF1F1F1F : 0xFFFFFFFF;
        uint[] pixels = new uint[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = Pixel(layout, i % size, i / size, ink, fill);
        }

        return pixels;
    }

    /// <summary>Red when empty, through amber at half, to green when full. Darker on a light taskbar.</summary>
    public static uint Colour(int percent, bool lightTaskbar)
    {
        const double Amber = 48;
        const double Green = 130;
        double level = Math.Clamp(percent, 0, 100) / 100.0;
        double hue = level <= 0.5 ? Amber * level * 2 : Amber + (Green - Amber) * (level * 2 - 1);
        double value = lightTaskbar ? 0.78 : 0.95;
        double chroma = value * (lightTaskbar ? 0.95 : 0.78);

        // The usual hue-to-RGB rule, needed here only from red (0) to just past green (120).
        double red = hue < 60 ? chroma : Math.Max(0, chroma * (120 - hue) / 60);
        double green = hue < 60 ? chroma * hue / 60 : chroma;
        double blue = Math.Max(0, chroma * (hue - 120) / 60);
        double rest = value - chroma;
        return 0xFF000000 | Channel(red + rest) << 16 | Channel(green + rest) << 8 | Channel(blue + rest);

        static uint Channel(double v) => (uint)Math.Round(v * 255);
    }

    private static uint Pixel(Layout layout, int column, int row, uint ink, uint fill)
    {
        int hits = 0;
        double red = 0, green = 0, blue = 0;
        for (int i = 0; i < Samples * Samples; i++)
        {
            Part part = layout.At(column + (i % Samples + 0.5) / Samples, row + (i / Samples + 0.5) / Samples);
            if (part != Part.None)
            {
                uint colour = part == Part.Fill ? fill : ink;
                hits++;
                red += colour >> 16 & 0xFF;
                green += colour >> 8 & 0xFF;
                blue += colour & 0xFF;
            }
        }

        return hits == 0 ? Clear
            : (uint)(hits * 255 / (Samples * Samples)) << 24 | (uint)(red / hits) << 16 | (uint)(green / hits) << 8 | (uint)(blue / hits);
    }

    private enum Part { None, Ink, Fill }

    private sealed class Layout
    {
        // A lightning bolt around its own centre, in grid units.
        private static readonly (double X, double Y)[] BoltShape = [(1.2, -5.2), (-3.2, 0.9), (-0.4, 0.9), (-1.2, 5.2), (3.2, -0.9), (0.4, -0.9)];
        private const double BoltGap = 0.8;   // Clear space around the bolt, so it stands out from any colour.

        private readonly double _unit, _size, _studTop, _studWidth, _top, _line, _fillTop;
        private readonly double[] _studs;
        private readonly (double X, double Y)[]? _bolt;

        public Layout(int size, double level, bool pluggedIn)
        {
            _size = size;
            _unit = size / Grid;
            _line = Math.Max(1, Math.Round(1.5 * _unit));
            _top = Math.Round(3 * _unit);
            _studTop = Math.Round(0.6 * _unit);
            _studWidth = Math.Round(3 * _unit);
            double edge = Math.Round(1.6 * _unit);
            _studs = [edge, Math.Round((size - _studWidth) / 2), size - edge - _studWidth];

            // Whole pixels, and never so few that the colour can't be seen.
            double room = size - _top - 2 * _line;
            _fillTop = size - _line - Math.Clamp(Math.Round(room * level), Math.Max(2, Math.Round(1.6 * _unit)), room);
            double middle = (_top + size) / 2;
            _bolt = pluggedIn ? [.. BoltShape.Select(p => (size / 2.0 + p.X * _unit, middle + p.Y * _unit))] : null;
        }

        public Part At(double x, double y)
        {
            if (y < _top)
            {
                return y >= _studTop && _studs.Any(s => x >= s && x < s + _studWidth) ? Part.Ink : Part.None;
            }

            double shell = OutsideBox(x, y, 0, _top, _size, _size, 2 * _unit);
            if (shell > 0)
            {
                return Part.None;
            }

            double bolt = _bolt is null ? double.MaxValue : OutsideShape(x, y, _bolt);
            if (shell > -_line || bolt <= 0)
            {
                return Part.Ink;
            }

            return y >= _fillTop && bolt > BoltGap * _unit ? Part.Fill : Part.None;
        }

        // Distance outside a rounded rectangle; negative inside.
        private static double OutsideBox(double x, double y, double left, double top, double right, double bottom, double radius)
        {
            double dx = Math.Abs(x - (left + right) / 2) - (right - left) / 2 + radius;
            double dy = Math.Abs(y - (top + bottom) / 2) - (bottom - top) / 2 + radius;
            return Math.Sqrt(Math.Pow(Math.Max(dx, 0), 2) + Math.Pow(Math.Max(dy, 0), 2)) + Math.Min(Math.Max(dx, dy), 0) - radius;
        }

        // Distance outside a polygon; negative inside.
        private static double OutsideShape(double x, double y, (double X, double Y)[] shape)
        {
            double nearest = double.MaxValue;
            bool inside = false;
            (double X, double Y) b = shape[^1];
            foreach ((double X, double Y) a in shape)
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
}
