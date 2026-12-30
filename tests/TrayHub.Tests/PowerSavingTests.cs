using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class PowerSavingTests
{
    private static PowerLine Line(PowerSettingId id, PowerOutcome outcome) => new(new PowerKey(id, PowerScope.Device, ""), outcome, 0);

    [Fact]
    public void Succeeds_when_windows_did_what_was_asked()
    {
        PowerLine[] fine = [Line(PowerSettingId.PowerMode, PowerOutcome.Applied), Line(PowerSettingId.Brightness, PowerOutcome.KeptYourChange), Line(PowerSettingId.RefreshRate, PowerOutcome.Skipped)];
        Assert.Equal((true, "Power saving is on"), (PowerSavingText.Outcome(true, fine).Succeeded, PowerSavingText.Outcome(true, fine).Message));
        Assert.Equal((true, "Power saving is off"), (PowerSavingText.Outcome(false, fine).Succeeded, PowerSavingText.Outcome(false, fine).Message));
    }

    [Fact]
    public void Names_the_box_of_whatever_failed_once()
    {
        OperationResult on = PowerSavingText.Outcome(true, [Line(PowerSettingId.PowerMode, PowerOutcome.Failed), Line(PowerSettingId.ProcessorBoost, PowerOutcome.Failed), Line(PowerSettingId.Brightness, PowerOutcome.Applied)]);
        Assert.Equal((false, "Power saving is on, but Windows did not change this: processor speed."), (on.Succeeded, on.Message));
        OperationResult off = PowerSavingText.Outcome(false, [Line(PowerSettingId.WifiRadio, PowerOutcome.Unresolved)]);
        Assert.Equal((false, "Not back to your own setting yet: Wi-Fi. TrayHub keeps trying."), (off.Succeeded, off.Message));
    }

    [Fact]
    public void Every_setting_belongs_to_one_box_and_only_sleep_starts_unticked()
    {
        PowerOptionKind[] kinds = Enum.GetValues<PowerOptionKind>();
        Assert.Equal(Enum.GetValues<PowerSettingId>(), PowerChoices.Rules(kinds).Select(r => r.Setting));
        Assert.Equal(kinds, PowerChoices.Options([]).Select(o => o.Kind));
        Assert.Equal([PowerOptionKind.Sleep], PowerChoices.Options(PowerChoices.Usual).Where(o => !o.IsTicked).Select(o => o.Kind));
    }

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
