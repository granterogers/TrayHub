using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class BatteryIconTests
{
    private static uint[] Draw(int size, int percent, bool pluggedIn = false) => BatteryIcon.Draw(size, new BatteryState(percent, pluggedIn), false);

    // The fill is strongly coloured; the empty part, the tip and the number are greys.
    private static bool IsColoured(uint pixel)
    {
        uint[] parts = [pixel >> 16 & 0xFF, pixel >> 8 & 0xFF, pixel & 0xFF];
        return pixel >> 24 > 128 && parts.Max() - parts.Min() > 90;
    }

    private static bool IsYellow(uint pixel) => (pixel >> 16 & 0xFF) > 240 && (pixel >> 8 & 0xFF) is > 180 and < 220 && (pixel & 0xFF) < 60;

    [Fact]
    public void Runs_from_red_to_green()
    {
        Assert.True(IconCanvas.Level(0) is { R: > 0.8, G: < 0.3 });
        Assert.True(IconCanvas.Level(50) is { R: > 0.7, G: > 0.5, B: < 0.1 });
        Assert.True(IconCanvas.Level(100) is { R: < 0.3, G: > 0.6 });
    }

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    [InlineData(32)]
    [InlineData(48)]
    public void Fill_grows_with_the_level_and_never_disappears(int size)
    {
        // The top row of the battery, which no digit reaches.
        int row = (size - (int)Math.Round(size * 0.76)) / 2 + size / 16;
        int[] filled = [.. new[] { 11, 30, 50, 75, 100 }.Select(p => Draw(size, p).Skip(row * size).Take(size).Count(IsColoured))];
        Assert.True(filled[0] > 0 && filled.Zip(filled.Skip(1)).All(p => p.First < p.Second), string.Join(", ", filled));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(100)]
    public void Shows_a_bolt_only_when_plugged_in(int percent)
    {
        Assert.Contains(Draw(20, percent, true), IsYellow);
        Assert.DoesNotContain(Draw(20, percent), IsYellow);
    }

    [Fact]
    public void Turns_wholly_red_only_when_low_and_unplugged()
    {
        // Near the right-hand end, clear of the number.
        static bool IsRed(int percent, bool pluggedIn) => IsColoured(Draw(20, percent, pluggedIn)[13 * 20 + 17]);
        Assert.True(IsRed(10, false));
        Assert.False(IsRed(10, true));
        Assert.False(IsRed(11, false));
    }

    [Theory]
    [InlineData(16, 15)]
    [InlineData(20, 19)]
    [InlineData(24, 22)]
    [InlineData(28, 26)]
    [InlineData(32, 30)]
    [InlineData(40, 37)]
    [InlineData(48, 45)]
    public void Every_percentage_fits_and_looks_different(int size, int width)
    {
        HashSet<string> seen = [];
        for (int percent = 0; percent <= 100; percent++)
        {
            IconNumber number = new(percent, size, width, 4, size / 2);
            bool[] ink = [.. Enumerable.Range(0, size * size).Select(i => number.Covers(i % size + 0.5, i / size + 0.5))];
            Assert.True(seen.Add(string.Concat(ink.Select(i => i ? '#' : '.'))), $"{percent}% at {size}px looks like another number");
            Assert.DoesNotContain(Enumerable.Range(0, size), y => ink[y * size + width]);
            Assert.Equal(percent > 9 ? percent > 99 ? 3 : 2 : 1, Islands(ink, size));
        }
    }

    // Digits that touch would run together, and a digit in two parts could not be read.
    private static int Islands(bool[] ink, int size)
    {
        int count = 0;
        bool[] left = [.. ink];
        for (int start = 0; start < left.Length; start++)
        {
            if (!left[start])
            {
                continue;
            }

            count++;
            Stack<int> todo = new([start]);
            while (todo.TryPop(out int i))
            {
                if (!left[i])
                {
                    continue;
                }

                left[i] = false;
                for (int n = 0; n < 9; n++)
                {
                    (int x, int y) = (i % size + n % 3 - 1, i / size + n / 3 - 1);
                    if (x >= 0 && x < size && y >= 0 && y < size)
                    {
                        todo.Push(y * size + x);
                    }
                }
            }
        }

        return count;
    }
}
