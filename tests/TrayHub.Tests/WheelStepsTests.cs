using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class WheelStepsTests
{
    [Theory]
    [InlineData(120, 2)]
    [InlineData(-120, -2)]
    [InlineData(20, 0)]
    public void A_notch_is_two_percent(int delta, int expected) => Assert.Equal(expected, new WheelSteps().Add(delta));

    [Fact]
    public void Small_touchpad_movements_add_up()
    {
        WheelSteps wheel = new();
        Assert.Equal(1, Enumerable.Range(0, 4).Sum(_ => wheel.Add(15)));
    }
}
