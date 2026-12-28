using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class LevelMeterTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.0001, 0)]      // -80 dB is as good as silent
    [InlineData(0.0316, 0.5)]    // -30 dB is half-way
    [InlineData(1, 1)]
    [InlineData(1.5, 1)]
    public void Follows_loudness_in_decibels(float peak, double expected) =>
        Assert.Equal(expected, LevelMeter.Scale(peak), 2);

    [Fact]
    public void Jumps_up_and_falls_gently()
    {
        TimeSpan frame = TimeSpan.FromMilliseconds(33);
        Assert.Equal(0.9, LevelMeter.Next(0.1, 0.9, frame));
        Assert.InRange(LevelMeter.Next(0.9, 0.1, frame), 0.8, 0.89);
        Assert.Equal(0, LevelMeter.Next(0.9, 0, TimeSpan.FromSeconds(5)));
    }
}
