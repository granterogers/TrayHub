using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class TrayIconChooserTests
{
    private readonly TrayIconChooser _chooser = new();

    [Fact]
    public void Shows_the_battery_while_unplugged_then_goes_back()
    {
        Assert.Equal(TrayIconKind.Wifi, _chooser.Shown(TrayIconKind.Wifi));
        _chooser.PowerChanged(pluggedIn: false);
        Assert.Equal(TrayIconKind.Battery, _chooser.Shown(TrayIconKind.Wifi));
        _chooser.PowerChanged(pluggedIn: true);
        Assert.Equal(TrayIconKind.Wifi, _chooser.Shown(TrayIconKind.Wifi));
    }

    [Fact]
    public void A_choice_made_while_unplugged_wins_until_the_next_time()
    {
        _chooser.PowerChanged(pluggedIn: false);
        _chooser.Picked();
        Assert.Equal(TrayIconKind.Volume, _chooser.Shown(TrayIconKind.Volume));
        _chooser.PowerChanged(pluggedIn: true);
        Assert.Equal(TrayIconKind.Volume, _chooser.Shown(TrayIconKind.Volume));
        _chooser.PowerChanged(pluggedIn: false);
        Assert.Equal(TrayIconKind.Battery, _chooser.Shown(TrayIconKind.Volume));
    }
}
