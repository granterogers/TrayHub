namespace TrayHub.Core;

/// <summary>
/// Draws the tray icon: a battery with three nodes wired to it, for Bluetooth, Wi-Fi and sound.
/// Laid out on a 16-unit grid, with the battery's edges on whole pixels so it stays sharp at every scaling.
/// </summary>
public static class BatteryIcon
{
    private const double Grid = 16;
    private const int Samples = 8;   // Per pixel, each way.
    private const uint Clear = 0;

    /// <summary>Returns size x size pixels, top row first, as 0xAARRGGBB without premultiplied alpha.</summary>
    public static uint[] Draw(int size, BatteryState battery, bool lightTaskbar)
    {
        Layout layout = new(size, Math.Clamp(battery.Percent, 0, 100) / 100.0);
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
        private readonly double _unit, _left, _top, _right, _bottom, _line, _inset, _fillTop, _nodeX, _nodeRadius;
        private readonly double[] _nodes;

        public Layout(int size, double level)
        {
            _unit = size / Grid;
            _line = Math.Max(1, Math.Round(1.1 * _unit));
            _inset = _line + Math.Max(1, Math.Round(0.6 * _unit));
            (_left, _top, _right, _bottom) = (0, Math.Round(2 * _unit), Math.Round(9 * _unit), size);

            // Whole pixels, and never so few that the colour can't be seen.
            double room = _bottom - _top - 2 * _inset;
            _fillTop = _bottom - _inset - Math.Clamp(Math.Round(room * level), Math.Max(2, Math.Round(1.5 * _unit)), room);

            double nodeSize = Math.Max(3, Math.Round(3.2 * _unit));
            _nodeRadius = nodeSize / 2;
            _nodeX = size - _nodeRadius;
            double first = _top + _line + _nodeRadius;   // Clear of the rounded corners.
            double last = _bottom - _line - _nodeRadius;
            _nodes = [first, Math.Round((first + last) / 2 - _nodeRadius) + _nodeRadius, last];
        }

        public Part At(double x, double y)
        {
            double middle = (_left + _right) / 2;
            bool cap = y < _top && Box(x, y, middle - 1.8 * _unit, 0, middle + 1.8 * _unit, _top + _unit, 0.6 * _unit) <= 0;
            if (cap || OnNode(x, y))
            {
                return Part.Ink;
            }

            double shell = Box(x, y, _left, _top, _right, _bottom, 2 * _unit);
            if (shell > 0)
            {
                return Part.None;
            }

            if (shell > -_line)
            {
                return Part.Ink;
            }

            bool inside = Box(x, y, _left + _inset, _top + _inset, _right - _inset, _bottom - _inset, 0.5 * _unit) <= 0;
            return inside && y >= _fillTop ? Part.Fill : Part.None;
        }

        private bool OnNode(double x, double y)
        {
            foreach (double node in _nodes)
            {
                bool wire = x >= _right - _line && x <= _nodeX && Math.Abs(y - node) <= _line / 2;
                if (wire || Math.Pow(x - _nodeX, 2) + Math.Pow(y - node, 2) <= _nodeRadius * _nodeRadius)
                {
                    return true;
                }
            }

            return false;
        }

        // Distance outside a rounded rectangle; negative inside.
        private static double Box(double x, double y, double left, double top, double right, double bottom, double radius)
        {
            double dx = Math.Abs(x - (left + right) / 2) - (right - left) / 2 + radius;
            double dy = Math.Abs(y - (top + bottom) / 2) - (bottom - top) / 2 + radius;
            return Math.Sqrt(Math.Pow(Math.Max(dx, 0), 2) + Math.Pow(Math.Max(dy, 0), 2)) + Math.Min(Math.Max(dx, dy), 0) - radius;
        }
    }
}
