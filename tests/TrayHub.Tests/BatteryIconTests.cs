using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class BatteryIconTests
{
    private static (uint R, uint G) Parts(uint colour) => (colour >> 16 & 0xFF, colour >> 8 & 0xFF);

    [Fact]
    public void Runs_from_red_to_green()
    {
        Assert.True(Parts(BatteryIcon.Colour(0, false)) is { R: > 200, G: < 80 });
        Assert.True(Parts(BatteryIcon.Colour(50, false)) is { R: > 200, G: > 150 });
        Assert.True(Parts(BatteryIcon.Colour(100, false)) is { R: < 80, G: > 200 });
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
        foreach (int percent in (int[])[0, 50, 75, 100])
        {
            uint colour = BatteryIcon.Colour(percent, false);
            int filled = BatteryIcon.Draw(size, new BatteryState(percent, true), false).Count(p => p == colour);
            Assert.True(filled > last, $"{percent}% at {size}px has {filled} filled pixels, no more than the {last} before it");
            last = filled;
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(100)]
    public void Shows_a_bolt_only_when_plugged_in(int percent)
    {
        // The middle of the battery is the middle of the bolt.
        uint Middle(bool pluggedIn) => BatteryIcon.Draw(20, new BatteryState(percent, pluggedIn), false)[12 * 20 + 10];
        Assert.Equal(0xFFFFFFFF, Middle(true));
        Assert.NotEqual(0xFFFFFFFF, Middle(false));
    }

    [Fact]
    public void Turns_wholly_red_only_when_low_and_unplugged()
    {
        const uint White = 0xFFFFFFFF;
        Assert.DoesNotContain(White, BatteryIcon.Draw(20, new BatteryState(10, false), false));
        Assert.Contains(White, BatteryIcon.Draw(20, new BatteryState(10, true), false));
        Assert.Contains(White, BatteryIcon.Draw(20, new BatteryState(11, false), false));
    }
}
