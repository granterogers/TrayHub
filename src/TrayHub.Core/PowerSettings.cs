namespace TrayHub.Core;

/// <summary>Every Windows setting that power saving can change, in the order they are changed.</summary>
/// <remarks>
/// Energy Saver goes back before the brightness, as Windows undoes its own dimming then. Radios come last, as they are slow.
/// Source: crates/core/src/catalog.rs in github.com/granterogers/EnergySaverSwitch
/// </remarks>
public enum PowerSettingId
{
    EnergySaverThreshold, ProcessorPreference, ProcessorPreferenceFast, ProcessorBoost, LongTaskCores, ShortTaskCores, LinkPower,
    ScreenTimeout, WifiPowerSaving, SleepTimeout, PowerMode, Brightness, RefreshRate, WifiRadio, BluetoothRadio, AppEfficiency,
}

public static class PowerSettings
{
    /// <summary>Windows keeps one value for battery and one for mains.</summary>
    public static bool HasTwoValues(this PowerSettingId id) => id <= PowerSettingId.PowerMode;

    /// <summary>Windows stores "never" as zero, which is the longest time.</summary>
    public static bool IsTime(this PowerSettingId id) => id is PowerSettingId.ScreenTimeout or PowerSettingId.SleepTimeout;

    public static bool IsRadio(this PowerSettingId id) => id is PowerSettingId.WifiRadio or PowerSettingId.BluetoothRadio;
}

/// <param name="AtMost">Only lowers a higher value, rather than setting it whatever it was.</param>
public readonly record struct PowerRule(PowerSettingId Setting, uint Value, bool AtMost = false)
{
    /// <param name="original">The user's own value, so that repeating this never adds up.</param>
    public uint Resolve(uint original) => !AtMost || (Setting.IsTime() && original == 0) ? Value : Math.Min(original, Value);
}

public enum PowerOptionKind { WifiOff, BluetoothOff, DimScreen, ScreenOff, Sleep, RefreshRate, SlowProcessor, SlowApps, EnergySaver }

/// <summary>One thing that power saving can change.</summary>
/// <param name="Detail">The amount, such as "30%", or nothing.</param>
public sealed record PowerOption(PowerOptionKind Kind, string Name, string Hint, string Detail, bool IsTicked);

/// <summary>The tick boxes and what each one changes. Nothing is changed that has no box.</summary>
public static class PowerChoices
{
    private sealed record Choice(PowerOptionKind Kind, string Thing, string Name, string Hint, string Detail, PowerRule[] Rules);

    private static readonly Choice[] All =
    [
        new(PowerOptionKind.WifiOff, "Wi-Fi", "Turn off Wi-Fi", "Wi-Fi comes back when you turn power saving off", "", [new(PowerSettingId.WifiRadio, 0)]),
        new(PowerOptionKind.BluetoothOff, "Bluetooth", "Turn off Bluetooth", "Also stops a Bluetooth mouse, keyboard or headset. Bluetooth comes back when you turn power saving off.", "", [new(PowerSettingId.BluetoothRadio, 0)]),
        new(PowerOptionKind.DimScreen, "screen brightness", "Dim the screen", "The screen is one of the biggest users of power. You can still change the brightness yourself.", "to 30%", [new(PowerSettingId.Brightness, 30, AtMost: true)]),
        new(PowerOptionKind.ScreenOff, "when the screen turns off", "Screen off when idle", "Turns the screen off when you haven't touched anything for a while. Films keep it on.", "1 min", [new(PowerSettingId.ScreenTimeout, 60, AtMost: true)]),
        new(PowerOptionKind.Sleep, "when the PC sleeps", "Sleep when idle", "Puts the PC to sleep when nobody uses it. This can interrupt downloads.", "10 min", [new(PowerSettingId.SleepTimeout, 600, AtMost: true)]),
        new(PowerOptionKind.RefreshRate, "refresh rate", "Lower refresh rate", "Draws the screen less often, if yours can", "48 Hz", [new(PowerSettingId.RefreshRate, 48, AtMost: true)]),   // An even multiple of film's 24 pictures a second.
        new(PowerOptionKind.SlowProcessor, "processor speed", "Slow the processor", "Heavy work takes longer. Films and browsing are fine.", "",
        [
            new(PowerSettingId.PowerMode, 0), new(PowerSettingId.ProcessorPreference, 100), new(PowerSettingId.ProcessorPreferenceFast, 100),
            new(PowerSettingId.ProcessorBoost, 0), new(PowerSettingId.LongTaskCores, 4), new(PowerSettingId.ShortTaskCores, 4),
            new(PowerSettingId.LinkPower, 2), new(PowerSettingId.WifiPowerSaving, 3),
        ]),
        new(PowerOptionKind.SlowApps, "background apps", "Slow background apps", "Leaves alone the app you are using and anything playing sound", "", [new(PowerSettingId.AppEfficiency, 1)]),
        new(PowerOptionKind.EnergySaver, "Energy Saver", "Windows Energy Saver", "Windows' own saver, which holds back background work and some visual effects", "", [new(PowerSettingId.EnergySaverThreshold, 100)]),
    ];

    /// <summary>Ticked until the user says otherwise. Sleep is not, as it can interrupt running work.</summary>
    public static IReadOnlyList<PowerOptionKind> Usual { get; } = [.. All.Select(c => c.Kind).Where(k => k != PowerOptionKind.Sleep)];

    public static IReadOnlyList<PowerOption> Options(IReadOnlyCollection<PowerOptionKind> ticked) =>
        [.. All.Select(c => new PowerOption(c.Kind, c.Name, c.Hint, c.Detail, ticked.Contains(c.Kind)))];

    /// <summary>In the order they are to be changed.</summary>
    public static IReadOnlyList<PowerRule> Rules(IReadOnlyCollection<PowerOptionKind> ticked) =>
        [.. All.Where(c => ticked.Contains(c.Kind)).SelectMany(c => c.Rules).OrderBy(r => r.Setting)];

    /// <summary>The box that a setting belongs to.</summary>
    public static PowerOptionKind KindOf(PowerSettingId setting) => Of(setting).Kind;

    /// <summary>What it is, for use in a sentence.</summary>
    public static string NameOf(PowerSettingId setting) => Of(setting).Thing;

    private static Choice Of(PowerSettingId setting) => All.First(c => c.Rules.Any(r => r.Setting == setting));
}
