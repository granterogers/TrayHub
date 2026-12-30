using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class PowerSavingTests
{
    [Theory]
    [InlineData(true, PowerSaving.On, true, SettingsPage.None)]
    [InlineData(false, PowerSaving.Off, true, SettingsPage.None)]
    [InlineData(true, PowerSaving.Off, false, SettingsPage.None)]
    [InlineData(false, PowerSaving.On, false, SettingsPage.None)]
    [InlineData(true, PowerSaving.TurningOn, false, SettingsPage.None)]
    [InlineData(false, PowerSaving.TurningOff, false, SettingsPage.None)]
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

    [Theory]
    [InlineData(true, true, "This turns off Wi-Fi and Bluetooth, including any Bluetooth mouse or keyboard.")]
    [InlineData(true, false, "This turns off Wi-Fi.")]
    [InlineData(false, true, "This turns off Bluetooth, including any Bluetooth mouse or keyboard.")]
    [InlineData(false, false, "")]
    public void Warns_about_what_would_be_cut_off(bool wifi, bool bluetooth, string text) =>
        Assert.Equal(text, PowerSavingText.Warning(
        [
            new(PowerOptionKind.WifiOff, "", "", "", wifi), new(PowerOptionKind.BluetoothOff, "", "", "", bluetooth), new(PowerOptionKind.DimScreen, "", "", "", true),
        ]));
}
