namespace TrayHub.Core;

public enum PowerSaving
{
    Off,
    TurningOn,
    On,

    /// <summary>The user's own settings are being put back.</summary>
    TurningOff,
}

/// <summary>Switches power saving: changes the ticked settings, and later puts the user's own back.</summary>
public interface IPowerSavingService : IDisposable
{
    PowerSaving State { get; }

    IReadOnlyList<PowerOption> Options { get; }

    /// <summary>A setting that could not be put back yet, in words, or nothing.</summary>
    string Leftovers { get; }

    /// <summary>A new refresh rate. It goes back by itself unless the user soon says that the screen looks right.</summary>
    uint? RateToConfirm { get; }

    /// <summary>Raised on a background thread.</summary>
    event Action? Changed;

    /// <summary>Something the user did not just ask for. Raised on a background thread.</summary>
    event Action<OperationResult>? Told;

    /// <summary>Carries on where the last run stopped.</summary>
    void Start();

    /// <summary>The PC woke up, or its screens changed, either of which can undo or free a setting.</summary>
    void Recheck();

    bool IsSaving();

    /// <summary>Done once every setting has been changed, which takes many seconds when it switches radios.</summary>
    Task<OperationResult> SetAsync(bool on);

    /// <summary>Saves a choice. While power saving is on, it takes effect straight away.</summary>
    Task<OperationResult> SetOptionAsync(PowerOptionKind kind, bool on);

    Task ConfirmRateAsync(bool looksRight);

    /// <summary>
    /// Windows is about to sign out or restart, or to close only TrayHub so that it can be updated or removed. This puts the user's
    /// settings back, unless TrayHub starts again by itself at the next sign-in.
    /// </summary>
    void SessionEnding(bool onlyThisApp);
}

public static class PowerSavingText
{
    public static string Describe(PowerSaving state) => state switch
    {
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

    /// <summary>What to tell the user, given what happened to each setting. Only what Windows confirmed counts as done.</summary>
    public static OperationResult Outcome(bool on, IReadOnlyCollection<PowerLine> report)
    {
        string failed = Names(report.Where(l => l.Outcome is PowerOutcome.Failed or PowerOutcome.Unresolved).Select(l => l.Key.Setting));
        return failed.Length == 0 ? OperationResult.Success(Describe(on ? PowerSaving.On : PowerSaving.Off))
            : OperationResult.Failure(on ? $"Power saving is on, but Windows did not change this: {failed}." : $"Not back to your own setting yet: {failed}. TrayHub keeps trying.", SettingsPage.None);
    }

    public static string Names(IEnumerable<PowerSettingId> settings) => string.Join(", ", settings.Select(PowerChoices.NameOf).Distinct());
}
