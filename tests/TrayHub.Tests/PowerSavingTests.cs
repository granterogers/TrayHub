using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class PowerSavingTests
{
    [Theory]
    [InlineData(true, PowerSaving.On, true, SettingsPage.None)]
    [InlineData(false, PowerSaving.Off, true, SettingsPage.None)]
    [InlineData(true, PowerSaving.Off, false, SettingsPage.PowerSaving)]
    [InlineData(false, PowerSaving.On, false, SettingsPage.PowerSaving)]
    [InlineData(true, PowerSaving.TurningOn, false, SettingsPage.PowerSaving)]
    [InlineData(false, PowerSaving.TurningOff, false, SettingsPage.PowerSaving)]
    [InlineData(true, PowerSaving.NotInstalled, false, SettingsPage.TravelMode)]
    public void Succeeds_only_when_travel_mode_did_what_was_asked(bool asked, PowerSaving now, bool succeeded, SettingsPage page)
    {
        OperationResult result = PowerSavingText.Outcome(asked, now);
        Assert.Equal((succeeded, page), (result.Succeeded, result.Settings));
        Assert.NotEmpty(result.Message);
    }

    [Fact]
    public void Still_busy_is_not_called_a_failure() =>
        Assert.Contains("still", PowerSavingText.Outcome(false, PowerSaving.TurningOff).Message);
}
