using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class HoverSummaryTests
{
    private static readonly HoverReadings Everything = new(new BatteryState(64, false), TimeSpan.FromMinutes(200),
        new SoundState(new([new("o", "Speakers", true), new("x", "Other", false)], 0.48f, false), new([new("i", "Microphone", true)], 1, true)),
        new BluetoothState(RadioStatus.On,
        [
            new("h", "Buds", DeviceKind.Headphones, true, 45, true),
            new("away", "Old buds", DeviceKind.Headphones, false, 90, true),
            new("m", "Mouse", DeviceKind.Mouse, true, 80, false),
            new("k", "Keyboard", DeviceKind.Keyboard, true, null, false),
        ]),
        new WifiState(RadioStatus.On, "home", false, WifiListStatus.NotScanned, [], 4), TrayReading.Internet(23), 12.4);

    private static string[] Text(HoverReadings now, params HoverKind[] kinds) =>
        [.. HoverSummary.Build(now, k => kinds.Length == 0 || kinds.Contains(k), (id, name) => id == "o" ? "Desk" : name).Select(l => $"{l.Label}: {l.Value}")];

    [Fact]
    public void Lists_everything_in_order() => Assert.Equal(
        ["Battery: 64%", "Time left: About 3 h 20 min", "Buds: 45%", "Mouse: 80%", "Wi-Fi: home, 4 of 5 bars", "Internet: Good, 23 ms",
            "Downloading: 12 Mbps", "Volume: 48%", "Sound output: Desk", "Sound input: Microphone, muted"], Text(Everything));

    [Fact]
    public void Lists_only_what_was_chosen() => Assert.Equal(["Wi-Fi: home, 4 of 5 bars", "Volume: 48%"], Text(Everything, HoverKind.Volume, HoverKind.Wifi));

    [Fact]
    public void Leaves_out_what_does_not_apply() =>
        Assert.Equal(["Internet: Checking…", "Downloading: Checking…"], Text(new(null, null, SoundState.Empty, BluetoothState.Empty, WifiState.Empty, null, null)));

    [Fact]
    public void Time_left_shows_only_on_battery()
    {
        Assert.Equal(["Battery: 64%, plugged in"], Text(Everything with { Battery = new(64, true) }, HoverKind.Battery, HoverKind.TimeLeft));
        Assert.Equal(["Time left: Working it out…"], Text(Everything with { TimeLeft = null }, HoverKind.TimeLeft));
        Assert.Equal(["Time left: About 45 min"], Text(Everything with { TimeLeft = TimeSpan.FromMinutes(45.5) }, HoverKind.TimeLeft));
        Assert.Equal(["Time left: About 2 h"], Text(Everything with { TimeLeft = TimeSpan.FromHours(2) }, HoverKind.TimeLeft));
    }

    [Theory]
    [InlineData(100, "Fair, 100 ms")]
    [InlineData(450, "Slow, 450 ms")]
    [InlineData(null, "No reply")]
    public void Describes_the_internet(int? milliseconds, string text) =>
        Assert.Equal([$"Internet: {text}"], Text(Everything with { Internet = TrayReading.Internet(milliseconds) }, HoverKind.Internet));

    [Fact]
    public void Says_when_wifi_is_off_or_unconnected()
    {
        Assert.Equal(["Wi-Fi: Off"], Text(Everything with { Wifi = Everything.Wifi with { Radio = RadioStatus.Off } }, HoverKind.Wifi));
        Assert.Equal(["Wi-Fi: Not connected"], Text(Everything with { Wifi = Everything.Wifi with { CurrentName = null } }, HoverKind.Wifi));
    }

    [Fact]
    public void Wifi_without_internet_is_always_listed()
    {
        HoverReadings cutOff = Everything with { Wifi = Everything.Wifi with { NoInternet = true } };
        Assert.Equal(["Wi-Fi: home, no internet", "Volume: 48%"], Text(cutOff, HoverKind.Volume));
        Assert.Equal(["Wi-Fi: home, sign-in needed"], Text(cutOff with { Wifi = cutOff.Wifi with { NeedsSignIn = true } }, HoverKind.Wifi));
    }

    [Fact]
    public void Settings_remember_the_lines()
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            Assert.False(new AppSettings().ShowsOnHover(HoverKind.Download));
            Assert.True(new AppSettings().ShowsOnHover(HoverKind.Battery));
            new AppSettings().WithHover(HoverKind.Download, true).WithHover(HoverKind.Volume, false).Save(path);
            AppSettings loaded = AppSettings.Load(path);
            Assert.True(loaded.ShowsOnHover(HoverKind.Download));
            Assert.False(loaded.ShowsOnHover(HoverKind.Volume));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(1700, 1040, 1602, 852)]    // Taskbar at the bottom: centred above the icon.
    [InlineData(1900, 1040, 1692, 852)]    // Kept on the screen.
    [InlineData(1700, 800, 1602, 612)]     // In the overflow window, above the taskbar.
    [InlineData(1700, 10, 1602, 48)]       // No room above, so below.
    public void The_panel_sits_beside_the_icon(int iconX, int iconY, int x, int y) =>
        Assert.Equal(new PixelRect(x, y, 220, 180), FlyoutPlacement.Beside(new(iconX, iconY, 24, 30), new(0, 0, 1920, 1040), 1, 220, 180));

    [Fact]
    public void The_panel_sits_at_the_side_of_an_upright_taskbar() =>
        Assert.Equal(new PixelRect(56, 725, 220, 180), FlyoutPlacement.Beside(new(10, 800, 24, 30), new(48, 0, 1872, 1080), 1, 220, 180));
}
