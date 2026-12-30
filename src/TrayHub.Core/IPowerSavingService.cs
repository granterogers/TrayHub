namespace TrayHub.Core;

public enum PowerSaving
{
    /// <summary>Travel Mode, the program that does the saving, is not on this PC.</summary>
    NotInstalled,
    Off,
    TurningOn,
    On,

    /// <summary>Off, but some original settings are not back yet. Travel Mode keeps trying by itself.</summary>
    TurningOff,
}

/// <summary>Switches power saving. Another program, Travel Mode, changes the settings and puts them back.</summary>
public interface IPowerSavingService : IDisposable
{
    PowerSaving State { get; }

    /// <summary>Raised on a background thread.</summary>
    event Action? Changed;

    /// <summary>Reads the state again, as Travel Mode does not announce changes.</summary>
    void Refresh();

    /// <summary>Reads whether power is being saved right now. It reads a file, so not on the UI thread.</summary>
    bool IsSaving();

    /// <summary>Done once Travel Mode has finished, which can take many seconds when it switches radios.</summary>
    Task<OperationResult> SetAsync(bool on);

    /// <summary>What power saving changes, or null when that cannot be read.</summary>
    IReadOnlyList<PowerOption>? Options { get; }

    /// <summary>Saves a choice. While power saving is on, it takes effect straight away.</summary>
    Task<OperationResult> SetOptionAsync(PowerOptionKind kind, bool on);
}

public static class PowerSavingText
{
    public static string Describe(PowerSaving state) => state switch
    {
        PowerSaving.NotInstalled => "Power saving needs Travel Mode",
        PowerSaving.TurningOn => "Power saving: turning on…",
        PowerSaving.On => "Power saving is on",
        PowerSaving.TurningOff => "Power saving: putting your settings back…",
        _ => "Power saving is off",
    };

    /// <summary>What turning it on would cut off, given the ticked choices. Empty when nothing.</summary>
    public static string Warning(IEnumerable<PowerOption> options)
    {
        PowerOptionKind[] ticked = [.. options.Where(o => o.IsTicked).Select(o => o.Kind)];
        return (ticked.Contains(PowerOptionKind.WifiOff), ticked.Contains(PowerOptionKind.BluetoothOff)) switch
        {
            (true, true) => "This turns off Wi-Fi and Bluetooth, including any Bluetooth mouse or keyboard.",
            (true, false) => "This turns off Wi-Fi.",
            (false, true) => "This turns off Bluetooth, including any Bluetooth mouse or keyboard.",
            _ => "",
        };
    }

    /// <summary>What to tell the user after asking for a change, given what Travel Mode ended up doing.</summary>
    public static OperationResult Outcome(bool asked, PowerSaving now) => (asked, now) switch
    {
        (true, PowerSaving.On) or (false, PowerSaving.Off) => OperationResult.Success(Describe(now)),
        (_, PowerSaving.NotInstalled) => OperationResult.Failure("Power saving needs Travel Mode, which isn't installed.", SettingsPage.TravelMode),
        (true, PowerSaving.TurningOn) => OperationResult.Failure("Power saving is taking longer than usual to turn on.", SettingsPage.None),
        (false, PowerSaving.TurningOff) => OperationResult.Failure("Travel Mode is still putting your settings back.", SettingsPage.None),
        (true, _) => OperationResult.Failure("Travel Mode didn't turn power saving on.", SettingsPage.None),
        _ => OperationResult.Failure("Travel Mode didn't turn power saving off.", SettingsPage.None),
    };
}
