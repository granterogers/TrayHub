using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class BatteryIconTests
{
    private const uint White = 0xFFFFFFFF;

    private static uint[] Draw(int size, int percent, bool pluggedIn) => BatteryIcon.DrawWithoutNumber(size, new BatteryState(percent, pluggedIn), false);

    // The fill is strongly coloured; the empty part and metal are greys.
    private static bool IsColoured(uint pixel)
    {
        uint[] parts = [pixel >> 16 & 0xFF, pixel >> 8 & 0xFF, pixel & 0xFF];
        return pixel >> 24 > 128 && parts.Max() - parts.Min() > 90;
    }

    [Fact]
    public void Runs_from_red_to_green()
    {
        Assert.True(BatteryIcon.Colour(0) is { R: > 0.8, G: < 0.3 });
        Assert.True(BatteryIcon.Colour(50) is { R: > 0.8, G: > 0.6 });
        Assert.True(BatteryIcon.Colour(100) is { R: < 0.3, G: > 0.8 });
    }

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    [InlineData(32)]
    [InlineData(48)]
    public void Fill_grows_with_the_level_and_never_disappears(int size)
    {
        int last = 0;
        foreach (int percent in (int[])[11, 25, 50, 75, 100])
        {
            int filled = Draw(size, percent, false).Count(IsColoured);
            Assert.True(filled > last, $"{percent}% at {size}px has {filled} filled pixels, no more than the {last} before it");
            last = filled;
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(100)]
    public void Shows_a_bolt_only_when_plugged_in(int percent)
    {
        static bool IsYellow(uint pixel) => (pixel >> 16 & 0xFF) > 240 && (pixel >> 8 & 0xFF) is > 200 and < 240 && (pixel & 0xFF) < 80;
        Assert.Contains(Draw(20, percent, true), IsYellow);
        Assert.DoesNotContain(Draw(20, percent, false), IsYellow);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    [InlineData(28)]
    [InlineData(32)]
    [InlineData(40)]
    [InlineData(48)]
    public void Every_percentage_fits_and_looks_different(int size)
    {
        HashSet<string> seen = [];
        for (int percent = 0; percent <= 100; percent++)
        {
            uint[] pixels = new uint[size * size];
            IconNumber.Write(pixels, size, percent);
            bool[] ink = [.. pixels.Select(p => p == White)];
            Assert.True(seen.Add(string.Concat(ink.Select(i => i ? '#' : '.'))), $"{percent}% at {size}px looks like another number");
            Assert.DoesNotContain(Enumerable.Range(0, size), y => ink[y * size] || ink[y * size + size - 1]);
        }
    }

    // Rows of a 16-pixel icon at 100%: the holes in both zeros must be there.
    [Fact]
    public void A_hundred_is_readable_at_the_smallest_size()
    {
        uint[] pixels = BatteryIcon.Draw(16, new BatteryState(100, false), false);
        Assert.Contains(Enumerable.Range(0, 16), y =>
            string.Concat(pixels.Skip(y * 16).Take(16).Select(p => p == White ? '#' : ' ')).Split(' ', StringSplitOptions.RemoveEmptyEntries).Length == 5);
    }

    [Fact]
    public void Turns_wholly_red_only_when_low_and_unplugged()
    {
        // A point in the empty part, clear of the bolt.
        static bool IsRed(int percent, bool pluggedIn) => IsColoured(Draw(20, percent, pluggedIn)[8 * 20 + 3]);
        Assert.True(IsRed(10, false));
        Assert.False(IsRed(10, true));
        Assert.False(IsRed(11, false));
    }
}
