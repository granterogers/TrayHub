using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class TrayReadingTests
{
    private static uint[] Draw(TrayReading reading, int size = 20) => StatusIcon.Draw(size, reading, false);

    private static bool IsColoured(uint pixel)
    {
        uint[] parts = [pixel >> 16 & 0xFF, pixel >> 8 & 0xFF, pixel & 0xFF];
        return pixel >> 24 > 128 && parts.Max() - parts.Min() > 90;
    }

    [Theory]
    [InlineData(5, 100)]
    [InlineData(20, 100)]
    [InlineData(100, 50)]
    [InlineData(500, 0)]
    [InlineData(9000, 0)]
    public void Quick_replies_score_high(int milliseconds, int score) => Assert.Equal(score, TrayReading.ReplyScore(milliseconds));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 67)]
    [InlineData(100, 100)]
    [InlineData(900, 100)]
    public void Downloads_are_scored(double mbps, int level) => Assert.Equal(level, TrayReading.Download(mbps).Level);

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(32)]
    public void Better_readings_light_more_of_the_icon(int size)
    {
        TrayReading[][] rising =
        [
            [TrayReading.Wifi("a", 1), TrayReading.Wifi("a", 2), TrayReading.Wifi("a", 5)],
            [TrayReading.Internet(400), TrayReading.Internet(100), TrayReading.Internet(20)],
            [TrayReading.Download(0), TrayReading.Download(1), TrayReading.Download(100)],
            [TrayReading.Volume(0, false), TrayReading.Volume(20, false), TrayReading.Volume(90, false)],
            [TrayReading.Headphones("a", 15), TrayReading.Headphones("a", 50), TrayReading.Headphones("a", 100)],
        ];
        Assert.All(rising, readings =>
        {
            int[] lit = [.. readings.Select(r => Draw(r, size).Count(IsColoured))];
            Assert.True(lit[0] < lit[1] && lit[1] < lit[2], $"{readings[0].Kind} at {size}px: {string.Join(", ", lit)}");
        });
    }

    [Fact]
    public void A_missing_connection_has_a_red_cross()
    {
        TrayReading[] off = [TrayReading.Wifi(null, null), TrayReading.Internet(null), TrayReading.Volume(50, true)];
        Assert.All(off, r => Assert.Contains(Draw(r), IsRed));
        Assert.DoesNotContain(Draw(TrayReading.Volume(50, false)), IsRed);
    }

    private static bool IsRed(uint p) => p >> 24 > 128 && (p >> 16 & 0xFF) > (p >> 8 & 0xFF) + 120;

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    [InlineData(32)]
    public void Wifi_without_internet_marks_every_icon(int size)
    {
        TrayReading[] all = [TrayReading.Wifi("a", 5), TrayReading.Internet(20), TrayReading.Download(100), TrayReading.Volume(50, false), TrayReading.Headphones("a", 100)];
        Assert.All(all, r => Marked(StatusIcon.Draw(size, r, false), StatusIcon.Draw(size, r, false, true)));
        Assert.All([5, 64, 100], p => Marked(BatteryIcon.Draw(size, new(p, false), false), BatteryIcon.Draw(size, new(p, false), false, true)));

        // Down the right-hand side, where the mark goes. A low battery is red already.
        void Marked(uint[] plain, uint[] marked) => Assert.True(Red(marked) >= Red(plain) + 5);
        int Red(uint[] icon) => icon.Where((p, i) => i % size >= size * 13 / 16 && IsRed(p)).Count();
    }

    [Fact]
    public void Without_internet_the_wifi_icon_is_not_green() =>
        Assert.DoesNotContain(StatusIcon.Draw(20, TrayReading.Wifi("a", 5), false, true), p => IsColoured(p) && !IsRed(p));

    [Fact]
    public void No_headphones_is_plain_grey() => Assert.DoesNotContain(Draw(TrayReading.Headphones(null, null)), IsColoured);

    [Fact]
    public void Says_what_it_shows()
    {
        Assert.Equal("Wi-Fi: home, 3 of 5 bars", TrayReading.Wifi("home", 3).Description);
        Assert.Equal("Internet replies in 23 ms", TrayReading.Internet(23).Description);
        Assert.Equal("buds: 45%", TrayReading.Headphones("buds", 45).Description);
        Assert.Equal("Sound muted", TrayReading.Volume(40, true).Description);
    }

    [Fact]
    public void One_lost_reply_changes_nothing_but_two_do()
    {
        ReplyTimer timer = new();
        Assert.Equal(20, timer.Add(20));
        Assert.Equal(20, timer.Add(22));
        Assert.Equal(22, timer.Add(null));
        Assert.Null(timer.Add(null));
        Assert.Equal(21, timer.Add(21));   // Back at once.
        Assert.Equal(21, timer.Add(null));
    }

    [Theory]
    [InlineData(10, 30, 0, 40, 30)]        // The usual one answers, so the other is not asked.
    [InlineData(10, null, 10, 40, 40)]     // Only the other kind of internet works.
    [InlineData(5000, 30, 10, 40, 40)]     // The usual one hangs.
    [InlineData(300, 30, 10, null, 30)]    // Slow, but the only one that answers.
    [InlineData(10, null, 10, null, null)]
    public async Task Either_kind_of_internet_will_do(int firstAfter, int? first, int secondAfter, int? second, int? expected)
    {
        bool asked = false;
        double? reply = await ReplyTimer.FirstReplyAsync(() => After(firstAfter, first), () => { asked = true; return After(secondAfter, second); }, TimeSpan.FromMilliseconds(100));
        Assert.Equal(expected, (int?)reply);
        Assert.Equal(firstAfter != 10 || first is null, asked);

        static async Task<double?> After(int delay, int? value)
        {
            await Task.Delay(delay, TestContext.Current.CancellationToken);
            return value;
        }
    }

    [Fact]
    public void Download_speed_counts_a_vpn_once()
    {
        Dictionary<string, long> before = new() { ["wifi"] = 1_000_000, ["vpn"] = 0 };
        Dictionary<string, long> now = new() { ["wifi"] = 3_500_000, ["vpn"] = 2_400_000, ["new"] = 90_000_000 };
        Assert.Equal(10, DownloadMeter.Fastest(before, now, TimeSpan.FromSeconds(2)), 3);
        Assert.Equal(0, DownloadMeter.Fastest(before, now, TimeSpan.Zero));
        Assert.Equal(0, DownloadMeter.Fastest(now, before, TimeSpan.FromSeconds(2)));   // Counters start again after a reset.
    }

    [Fact]
    public void Settings_keep_the_icon_and_the_networks_left_out()
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        try
        {
            Assert.Equal(TrayIconKind.Battery, new AppSettings().TrayIcon);
            Assert.True(new AppSettings().AutoSwitchUses("phone"));
            (new AppSettings() with { TrayIcon = TrayIconKind.Internet }).WithAutoSwitchUse("phone", false).Save(path);
            AppSettings loaded = AppSettings.Load(path);
            Assert.Equal(TrayIconKind.Internet, loaded.TrayIcon);
            Assert.False(loaded.AutoSwitchUses("phone"));
            Assert.True(loaded.AutoSwitchUses("Phone"));
            Assert.True(loaded.WithAutoSwitchUse("phone", true).AutoSwitchUses("phone"));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
