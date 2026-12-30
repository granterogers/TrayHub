using System.Text.Json;
using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class AppLoadTests
{
    private static readonly Func<double, TimeSpan> S = TimeSpan.FromSeconds;

    private static AppProcess P(int pid, int parent, string path, double busy, long created = 0) => new(pid, parent, created == 0 ? pid : created, path, S(busy));

    [Fact]
    public void Counts_helpers_under_their_app()
    {
        AppProcess[] all =
        [
            P(10, 1, @"C:\Apps\Chat\chat.exe", 1), P(11, 10, @"C:\Apps\Chat\chat.exe", 2), P(12, 10, @"C:\Edge\msedgewebview2.exe", 3), P(13, 12, @"C:\Edge\msedgewebview2.exe", 4),
            P(14, 10, @"C:\Apps\Chat\bin\helper.exe", 5), P(20, 10, @"C:\Other\viewer.exe", 6),
        ];
        var groups = AppLoad.Group(all);
        Assert.Equal([[10, 11, 12, 13, 14], [20]], groups.Select(g => g.Select(p => p.Pid).ToArray()));
    }

    [Fact]
    public void A_younger_parent_only_reuses_a_number() =>
        Assert.Equal(2, AppLoad.Group([P(10, 1, @"C:\A\a.exe", 0, created: 9), P(11, 10, @"C:\A\a.exe", 0, created: 5)]).Count);

    [Fact]
    public void Averages_over_minutes_so_a_burst_counts_for_little()
    {
        AppLoad load = new();
        double steady = 100, burst = 0;
        for (int minute = 0; minute <= 5; minute++)
        {
            load.Add(S(minute * 60), [P(1, 0, @"C:\A\steady.exe", steady), P(2, 0, @"C:\B\burst.exe", burst)]);
            steady += 12;
            burst = minute == 4 ? 6 : burst;
        }

        var busiest = load.Busiest();
        Assert.Equal([@"C:\A\steady.exe", @"C:\B\burst.exe"], busiest.Select(b => b.Path));
        Assert.Equal(0.2, busiest[0].Use.Cores, 3);
        Assert.Equal(0.02, busiest[1].Use.Cores, 3);
    }

    [Fact]
    public void Frequent_looks_keep_the_long_view()
    {
        AppLoad load = new();
        for (int i = 0; i <= 200; i++)
        {
            load.Add(S(i * 2), [P(1, 0, @"C:\A\a.exe", i < 100 ? 0 : (i - 100) * 2)]);
        }

        Assert.InRange(load.Busiest()[0].Use.Cores, 0.5, 0.75);   // 200 busy seconds in about five or six minutes.
    }

    [Fact]
    public void Forgets_what_came_before_sleep()
    {
        AppLoad load = new();
        load.Add(S(0), [P(1, 0, @"C:\A\a.exe", 0)]);
        load.Add(S(60), [P(1, 0, @"C:\A\a.exe", 60)]);
        load.Add(S(9000), [P(1, 0, @"C:\A\a.exe", 60)]);
        Assert.Empty(load.Busiest());
        load.Add(S(9002), [P(1, 0, @"C:\A\a.exe", 62)]);
        Assert.Equal(1, load.Busiest()[0].Use.Cores, 3);
    }

    [Fact]
    public void Counts_a_new_app_in_full_and_never_another_with_the_same_number()
    {
        AppLoad load = new();
        load.Add(S(0), [P(1, 0, @"C:\A\a.exe", 500, created: 1)]);
        load.Add(S(10), [P(1, 0, @"C:\B\b.exe", 5, created: 2)]);
        Assert.Equal((@"C:\B\b.exe", new AppUse(0.5)), load.Busiest().Single());
    }

    [Fact]
    public void Counts_graphics_for_the_whole_app_and_ranks_by_both()
    {
        AppLoad load = new();
        AppProcess game = P(1, 0, @"C:\G\game.exe", 0), helper = P(2, 1, @"C:\G\game.exe", 0), other = P(3, 0, @"C:\O\other.exe", 0);
        load.Add(S(0), [game with { Graphics = S(100) }, helper, other]);
        load.Add(S(10), [game with { Graphics = S(103), Busy = S(1) }, helper with { Graphics = S(1) }, other with { Busy = S(4) }]);
        var busiest = load.Busiest();
        Assert.Equal([@"C:\G\game.exe", @"C:\O\other.exe"], busiest.Select(b => b.Path));
        Assert.Equal((0.1, 0.4), (Math.Round(busiest[0].Use.Cores, 3), Math.Round(busiest[0].Use.Graphics, 3)));
    }

    [Fact]
    public void A_graphics_driver_that_starts_again_counts_as_nothing()
    {
        AppLoad load = new();
        load.Add(S(0), [P(1, 0, @"C:\A\a.exe", 0) with { Graphics = S(50) }]);
        load.Add(S(10), [P(1, 0, @"C:\A\a.exe", 0) with { Graphics = S(1) }]);
        Assert.Equal(0, load.Busiest()[0].Use.Graphics);
    }

    [Theory]
    [InlineData(0.6, 0, 0, "Very busy")]
    [InlineData(0.05, 0.3, 0, "Busy, mostly graphics")]
    [InlineData(0.05, 0.03, 0, "Light, some graphics")]
    [InlineData(0.01, 0, 4, "Holds graphics memory")]
    [InlineData(0.3, 0, 4, "Busy")]
    [InlineData(0.001, 0, 0.1, "Quiet")]
    public void Says_what_an_app_uses(double cores, double graphics, double gigabytes, string text) =>
        Assert.Equal(text, new AppUse(cores, graphics, (long)(gigabytes * (1L << 30))).Describe());

    [Fact]
    public void An_update_does_not_make_it_another_app()
    {
        Assert.Equal(AppLoad.KeyOf(@"C:\Program Files\WindowsApps\Chat_1.2.3.0_x64__abc\Chat.exe"), AppLoad.KeyOf(@"C:\Program Files\WindowsApps\Chat_1.10.0.0_x64__abc\chat.exe"));
        Assert.NotEqual(AppLoad.KeyOf(@"C:\A\app1.exe"), AppLoad.KeyOf(@"C:\A\app2.exe"));
    }

    [Theory]
    [InlineData(@"C:\x\python.exe", false)]
    [InlineData(@"C:\x\Chat.exe", true)]
    public void Does_not_offer_to_reopen_what_runs_something_else(string path, bool can) => Assert.Equal(can, AppLoad.CanReopen(path));

    [Fact]
    public void Remembers_ticks_and_what_was_closed()
    {
        AppToClose chat = new("key", "Chat");
        AppSettings settings = (new AppSettings().WithCloseToSave(chat, true).WithCloseToSave(chat, true)) with { ClosedToSave = [new(@"C:\a.exe", "id!App")] };
        AppSettings read = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!;
        Assert.Equal([chat], read.CloseToSave!);
        Assert.Equal([new ClosedApp(@"C:\a.exe", "id!App")], read.ClosedToSave!);
        Assert.Empty(read.WithCloseToSave(chat, false).CloseToSave!);
        Assert.Null(new AppSettings().ClosedToSave);
        Assert.True(JsonSerializer.Deserialize<AppSettings>("{}")!.PauseToSave);   // Also for settings saved before there was a choice.
    }
}
