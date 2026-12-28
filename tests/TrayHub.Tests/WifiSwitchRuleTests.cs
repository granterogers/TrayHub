using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class WifiSwitchRuleTests
{
    private static WifiSwitchOption Net(string name, int quality, bool secured = true) => new(name, name, quality, secured);

    private static WifiSwitchView View(int current, params WifiSwitchOption[] others) => new(Net("home", current), others);

    private static TimeSpan M(double minutes) => TimeSpan.FromMinutes(minutes);

    [Fact]
    public void Moves_to_the_strongest_after_two_checks_running()
    {
        WifiSwitchRule rule = new();
        WifiSwitchView view = View(40, Net("a", 60), Net("b", 90));
        Assert.Null(rule.Next(M(0), view));
        Assert.Equal("b", rule.Next(M(1), view)?.Profile);
    }

    [Theory]
    [InlineData(54, false)]
    [InlineData(55, true)]
    public void Needs_a_clear_lead(int other, bool moves)
    {
        WifiSwitchRule rule = new();
        rule.Next(M(0), View(40, Net("a", other)));
        Assert.Equal(moves, rule.Next(M(1), View(40, Net("a", other))) is not null);
    }

    [Fact]
    public void A_brief_spike_is_ignored()
    {
        WifiSwitchRule rule = new();
        Assert.Null(rule.Next(M(0), View(40, Net("a", 90))));
        Assert.Null(rule.Next(M(1), View(40, Net("a", 45))));
        Assert.Null(rule.Next(M(2), View(40, Net("a", 90))));
    }

    [Fact]
    public void Never_leaves_a_secured_network_for_an_open_one()
    {
        WifiSwitchRule rule = new();
        WifiSwitchView view = View(10, Net("cafe", 100, secured: false));
        Assert.All(Enumerable.Range(0, 5), i => Assert.Null(rule.Next(M(i), view)));
    }

    [Fact]
    public void Stays_put_when_not_connected_or_not_on_an_automatic_network() => Assert.Null(new WifiSwitchRule().Next(M(0), null));

    [Fact]
    public void Rests_after_switching_so_it_cannot_bounce()
    {
        WifiSwitchRule rule = new();
        rule.Attempted(M(0), "home", worked: true);
        WifiSwitchView view = View(40, Net("a", 90));
        Assert.Null(rule.Next(M(3), view));
        Assert.Null(rule.Next(M(4), view));
        Assert.Null(rule.Next(M(5), view));
        Assert.NotNull(rule.Next(M(6), view));
    }

    [Fact]
    public void Avoids_a_network_that_failed_for_half_an_hour()
    {
        WifiSwitchRule rule = new();
        rule.Attempted(M(0), "a", worked: false);
        WifiSwitchView view = View(40, Net("a", 90), Net("b", 70));
        rule.Next(M(6), view);
        Assert.Equal("b", rule.Next(M(7), view)?.Profile);
        rule.Next(M(30), view);
        Assert.Equal("a", rule.Next(M(31), view)?.Profile);
    }

    [Fact]
    public void Respects_a_network_the_user_picked()
    {
        WifiSwitchRule rule = new();
        rule.ChosenByUser(M(0), "home");
        WifiSwitchView view = View(40, Net("a", 90));
        Assert.All(Enumerable.Range(0, 30), i => Assert.Null(rule.Next(M(i), view)));
        rule.Next(M(30), view);
        Assert.NotNull(rule.Next(M(31), view));
    }
}
