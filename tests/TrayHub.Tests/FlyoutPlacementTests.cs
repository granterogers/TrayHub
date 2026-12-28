using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class FlyoutPlacementTests
{
    private static readonly PixelRect Monitor = new(0, 0, 1920, 1200);
    private static readonly PixelRect BottomBar = new(0, 0, 1920, 1140);

    [Theory]
    [InlineData(360)]
    [InlineData(220)]
    public void Sits_bottom_right_but_clear_of_a_scroll_bar(double width)
    {
        PixelRect p = FlyoutPlacement.Place(Monitor, BottomBar, 1.25, width, 400);
        Assert.Equal((1920 - 30, 1140 - 10), (p.Right, p.Bottom));
        Assert.Equal(((int)(width * 1.25), 500), (p.Width, p.Height));
    }

    [Theory]
    [InlineData(0, 60, 1920, 1140, false, true)]    // taskbar on top
    [InlineData(60, 0, 1860, 1200, true, false)]    // left
    [InlineData(0, 0, 1860, 1200, false, false)]    // right
    [InlineData(0, 0, 1920, 1140, false, false)]    // bottom
    [InlineData(0, 0, 1920, 1200, false, false)]    // auto-hidden
    public void Uses_the_corner_by_the_clock_and_never_leaves_the_screen(int x, int y, int width, int height, bool left, bool top)
    {
        PixelRect work = new(x, y, width, height);
        foreach (double scale in (double[])[1, 1.25, 1.5, 1.75, 2, 2.25])
        {
            foreach (double content in (double[])[200, 5000])
            {
                PixelRect p = FlyoutPlacement.Place(Monitor, work, scale, 360, content);
                Assert.True(p.X >= work.X && p.Y >= work.Y && p.Right <= work.Right && p.Bottom <= work.Bottom, $"{scale}: {p}");
                Assert.Equal((int)Math.Round((left ? 8 : 24) * scale), left ? p.X - work.X : work.Right - p.Right);
                Assert.Equal((int)Math.Round(8 * scale), top ? p.Y - work.Y : work.Bottom - p.Bottom);
            }
        }
    }

    [Fact]
    public void Content_that_fits_the_screen_is_never_cut_short() =>
        Assert.Equal(1100, FlyoutPlacement.Place(Monitor, BottomBar, 1, 360, 1100).Height);

    [Fact]
    public void Works_on_a_monitor_left_of_the_main_one() =>
        Assert.Equal(new PixelRect(-384, 784, 360, 400), FlyoutPlacement.Place(new(-2560, -200, 2560, 1440), new(-2560, -200, 2560, 1392), 1, 360, 400));
}
