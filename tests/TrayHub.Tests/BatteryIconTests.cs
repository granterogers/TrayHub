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

    private static bool IsYellow(uint pixel) => (pixel >> 16 & 0xFF) > 240 && (pixel >> 8 & 0xFF) is > 190 and < 215 && (pixel & 0xFF) is > 40 and < 60;

    [Fact]
    public void Runs_from_red_to_green()
    {
        Assert.All(new[] { true, false }, light =>
        {
            Rgb[] levels = [IconCanvas.Level(20, light), IconCanvas.Level(50, light), IconCanvas.Level(51, light)];
            Assert.True(levels[0].R > levels[0].G * 2, "red");
            Assert.True(levels[1].R > levels[1].G && levels[1].G > levels[1].B * 2, "amber");
            Assert.True(levels[2].G > levels[2].R * 2, "green");
        });
    }

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    [InlineData(32)]
    [InlineData(48)]
    public void Fill_grows_with_the_level_and_never_disappears(int size)
    {
        int row = size - 2;   // Through the bar under the number.
        int[] filled = [.. new[] { 0, 30, 50, 75, 100 }.Select(p => Draw(size, p).Skip(row * size).Take(size).Count(IsColoured))];
        Assert.True(filled[0] > 0 && filled.Zip(filled.Skip(1)).All(p => p.First < p.Second), string.Join(", ", filled));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(99, true)]
    [InlineData(100, false)]   // Full, so not charging.
    public void Shows_a_bolt_while_charging(int percent, bool bolt)
    {
        Assert.Equal(bolt, Draw(20, percent, true).Any(IsYellow));
        Assert.DoesNotContain(Draw(20, percent), IsYellow);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    [InlineData(28)]
    [InlineData(32)]
    [InlineData(40)]
    [InlineData(48)]
    public void The_bolt_never_touches_the_number(int size)
    {
        for (int percent = 1; percent < 100; percent++)
        {
            uint[] pixels = Draw(size, percent, true);
            bool[] ink = [.. pixels.Take(size * (size - (int)Math.Round(size * 0.2) - 1)).Select(p => p >> 24 > 100)];
            Assert.Equal(percent > 9 ? 3 : 2, Islands([.. ink, .. new bool[size * size - ink.Length]], size));
        }
    }

    [Fact]
    public void The_number_turns_red_only_when_low_and_unplugged()
    {
        static bool IsRed(int percent, bool pluggedIn) =>
            Draw(20, percent, pluggedIn).Take(20 * 14).Any(p => p >> 24 > 128 && (p >> 16 & 0xFF) > (p >> 8 & 0xFF) + 90);
        Assert.True(IsRed(10, false));
        Assert.False(IsRed(10, true));
        Assert.False(IsRed(11, false));
    }

    [Theory]
    [InlineData(16, 16)]
    [InlineData(20, 20)]
    [InlineData(24, 24)]
    [InlineData(28, 28)]
    [InlineData(32, 32)]
    [InlineData(40, 40)]
    [InlineData(48, 48)]
    public void Every_percentage_fits_and_looks_different(int size, int width)
    {
        HashSet<string> seen = [];
        for (int percent = 0; percent <= 100; percent++)
        {
            IconNumber number = new(percent, size, width, 0, size * 7 / 10);
            bool[] ink = [.. Enumerable.Range(0, size * size).Select(i => number.Covers(i % size + 0.5, i / size + 0.5))];
            Assert.True(seen.Add(string.Concat(ink.Select(i => i ? '#' : '.'))), $"{percent}% at {size}px looks like another number");
            Assert.False(Enumerable.Range(0, size).Any(y => number.Covers(-0.1, y + 0.5) || number.Covers(width + 0.1, y + 0.5)), $"{percent}% at {size}px is cut off");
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
