using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class BatteryIconTests
{
    private const uint White = 0xFFFFFFFF;

    private static uint[] Draw(int size, int percent, bool pluggedIn) => BatteryIcon.Draw(size, new BatteryState(percent, pluggedIn), false);

    // The fill is strongly coloured; the empty part, metal and bolt are greys.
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
        Assert.Contains(White, Draw(20, percent, true));
        Assert.DoesNotContain(White, Draw(20, percent, false));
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
