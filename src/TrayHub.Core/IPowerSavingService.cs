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

    /// <summary>Opens Travel Mode's own window, where the user chooses what power saving does.</summary>
    Task<OperationResult> OpenSettingsAsync();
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

    /// <summary>What to tell the user after asking for a change, given what Travel Mode ended up doing.</summary>
    public static OperationResult Outcome(bool asked, PowerSaving now) => (asked, now) switch
    {
        (true, PowerSaving.On) or (false, PowerSaving.Off) => OperationResult.Success(Describe(now)),
        (_, PowerSaving.NotInstalled) => OperationResult.Failure("Power saving needs Travel Mode, which isn't installed.", SettingsPage.TravelMode),
        (true, PowerSaving.TurningOn) => OperationResult.Failure("Power saving is taking longer than usual to turn on.", SettingsPage.PowerSaving),
        (false, PowerSaving.TurningOff) => OperationResult.Failure("Travel Mode is still putting your settings back.", SettingsPage.PowerSaving),
        (true, _) => OperationResult.Failure("Travel Mode didn't turn power saving on.", SettingsPage.PowerSaving),
        _ => OperationResult.Failure("Travel Mode didn't turn power saving off.", SettingsPage.PowerSaving),
    };
}
