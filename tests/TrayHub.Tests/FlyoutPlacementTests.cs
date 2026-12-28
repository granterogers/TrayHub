using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class FlyoutPlacementTests
{
    private static readonly PixelRect Monitor = new(0, 0, 1920, 1200);
    private static readonly PixelRect BottomBar = new(0, 0, 1920, 1140);

    [Fact]
    public void Sits_above_a_bottom_taskbar_centred_on_the_icon()
    {
        PixelRect place = FlyoutPlacement.Place(new(1200, 1150, 32, 40), Monitor, BottomBar, 1.25, 400);
        Assert.Equal(new PixelRect(1216 - 225, 1140 - 15 - 500, 450, 500), place);
    }

    [Theory]
    [InlineData(0, 60, 1920, 1140, 1800, 10)]     // top
    [InlineData(60, 0, 1860, 1200, 10, 1100)]     // left
    [InlineData(0, 0, 1860, 1200, 1880, 1100)]    // right
    [InlineData(0, 0, 1920, 1140, 1900, 1150)]    // bottom
    [InlineData(0, 0, 1920, 1200, 1900, 1190)]    // auto-hidden
    public void Stays_inside_the_work_area_on_every_side(int x, int y, int width, int height, int iconX, int iconY)
    {
        PixelRect work = new(x, y, width, height);
        foreach (double scale in (double[])[1, 1.25, 1.5, 1.75, 2, 2.25])
        {
            PixelRect p = FlyoutPlacement.Place(new(iconX, iconY, 24, 24), Monitor, work, scale, 2000);
            Assert.True(p.X >= work.X && p.Y >= work.Y && p.Right <= work.Right && p.Bottom <= work.Bottom, $"{scale}: {p}");
            Assert.True(p.Height <= work.Height * 0.7, $"{scale}: {p}");
        }
    }

    [Fact]
    public void Works_on_a_monitor_left_of_the_main_one()
    {
        PixelRect monitor = new(-2560, -200, 2560, 1440);
        PixelRect work = new(-2560, -200, 2560, 1392);
        PixelRect p = FlyoutPlacement.Place(new(-60, 1200, 24, 40), monitor, work, 1, 400);
        Assert.Equal(new PixelRect(-372, 780, 360, 400), p);
    }

    [Fact]
    public void An_icon_in_the_overflow_area_still_gives_a_flyout_above_the_taskbar()
    {
        PixelRect p = FlyoutPlacement.Place(new(1500, 900, 40, 40), Monitor, BottomBar, 1, 400);
        Assert.Equal(1140 - 12, p.Bottom);
    }
}
