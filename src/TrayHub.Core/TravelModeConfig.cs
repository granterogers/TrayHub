using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrayHub.Core;

public enum PowerOptionKind { WifiOff, BluetoothOff, DimScreen, ScreenOff, Sleep, RefreshRate, SlowProcessor, SlowApps, EnergySaver }

/// <summary>One thing that power saving can change.</summary>
/// <param name="Detail">The amount, such as "30%", or nothing.</param>
public sealed record PowerOption(PowerOptionKind Kind, string Name, string Hint, string Detail, bool IsTicked);

/// <summary>
/// Travel Mode's settings file, changed the way its own window changes it. Everything else in the file is kept as it is.
/// Source: crates/core/src/config.rs in github.com/granterogers/EnergySaverSwitch, version 0.10.0
/// </summary>
public sealed class TravelModeConfig
{
    /// <summary>The newest format known here, and the first Travel Mode that reads it.</summary>
    public const int Version = 5;
    public static readonly Version FirstProgram = new(0, 10);

    // Before this, one switch was a slider or several profiles.
    private const int OldestVersion = 3;
    private const string ModeId = "endurance";
    private const int TopLevel = 4;

    private sealed record Tick(PowerOptionKind Kind, string Name, string Hint, string[] Settings);

    private static readonly Tick[] Ticks =
    [
        new(PowerOptionKind.WifiOff, "Turn off Wi-Fi", "Wi-Fi comes back when you turn power saving off", ["wifi_radio"]),
        new(PowerOptionKind.BluetoothOff, "Turn off Bluetooth", "Also stops a Bluetooth mouse, keyboard or headset. Bluetooth comes back when you turn power saving off.", ["bluetooth_radio"]),
        new(PowerOptionKind.DimScreen, "Dim the screen", "The screen is one of the biggest users of power. You can still change the brightness yourself.", ["brightness"]),
        new(PowerOptionKind.ScreenOff, "Screen off when idle", "Turns the screen off when you haven't touched anything for a while. Films keep it on.", ["display_timeout"]),
        new(PowerOptionKind.Sleep, "Sleep when idle", "Puts the PC to sleep when nobody uses it. This can interrupt downloads.", ["sleep_timeout"]),
        new(PowerOptionKind.RefreshRate, "Lower refresh rate", "Draws the screen less often, if yours can", ["refresh_rate"]),
        new(PowerOptionKind.SlowProcessor, "Slow the processor", "Heavy work takes longer. Films and browsing are fine.",
            ["power_mode", "processor_epp", "processor_epp_class1", "processor_boost", "processor_max", "processor_max_class1",
             "scheduling_policy", "short_scheduling_policy", "pcie_link_power", "wifi_power_saving"]),
        new(PowerOptionKind.SlowApps, "Slow background apps", "Leaves alone the app you are using and anything playing sound", ["process_efficiency"]),
        new(PowerOptionKind.EnergySaver, "Windows Energy Saver", "Windows' own saver, which holds back background work and some visual effects", ["energy_saver_threshold"]),
    ];

    // What Travel Mode starts with. "set" is a fixed value, and "at_most" lowers a higher one.
    private static readonly (string Setting, string Rule, int Value)[] Usual =
    [
        ("power_mode", "set", 0), ("brightness", "at_most", 30), ("display_timeout", "at_most", 60), ("energy_saver_threshold", "set", 100),
        ("processor_epp", "set", 100), ("processor_epp_class1", "set", 100), ("processor_boost", "set", 0), ("pcie_link_power", "set", 2),
        ("wifi_power_saving", "set", 3), ("wifi_radio", "set", 0), ("bluetooth_radio", "set", 0), ("refresh_rate", "at_most", 48),
        ("scheduling_policy", "set", 4), ("short_scheduling_policy", "set", 4), ("process_efficiency", "set", 1),
    ];

    // Offered, but not ticked at first.
    private static readonly (string Setting, string Rule, int Value) Sleep = ("sleep_timeout", "at_most", 600);

    private readonly JsonObject _file;
    private readonly JsonObject _settings;

    private TravelModeConfig(JsonObject file, JsonObject settings) => (_file, _settings) = (file, settings);

    /// <summary>The format of a file, or null when there is none yet.</summary>
    public static int? FormatOf(string? json) => json is null ? null : Root(json)["version"]?.GetValue<int>() ?? 0;

    /// <param name="json">Null when Travel Mode has not saved any settings yet, so it uses the usual ones.</param>
    /// <returns>Null when the format is too old or too new to change safely.</returns>
    /// <exception cref="JsonException">The file is damaged.</exception>
    public static TravelModeConfig? Parse(string? json)
    {
        JsonObject file = json is null ? new JsonObject { ["version"] = Version, ["level"] = TopLevel } : Root(json);
        int version = file["version"]?.GetValue<int>() ?? 0;
        if (version is < OldestVersion or > Version)
        {
            return null;
        }

        try
        {
            JsonObject? mode = (file["profiles"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(p => (string?)p["id"] == ModeId);
            if (mode is null)
            {
                mode = new JsonObject { ["id"] = ModeId, ["name"] = "Power Saving", ["settings"] = UsualSettings(), ["external_power"] = true, ["efficient_apps"] = new JsonArray() };
                file["profiles"] = new JsonArray(mode);
            }

            if (mode["settings"] is not JsonObject)
            {
                mode["settings"] = new JsonObject();
            }

            if (version < Version)
            {
                Upgrade(file, mode, version);
            }

            return new TravelModeConfig(file, (JsonObject)mode["settings"]!);
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            throw new JsonException("Travel Mode's settings hold something unexpected", ex);
        }
    }

    public IReadOnlyList<PowerOption> Options => [.. Ticks.Select(t => new PowerOption(t.Kind, t.Name, t.Hint, Detail(t), IsTicked(_settings, t)))];

    /// <returns>False when it was that way already.</returns>
    public bool Set(PowerOptionKind kind, bool on)
    {
        Tick tick = Ticks.First(t => t.Kind == kind);
        if (IsTicked(_settings, tick) == on)
        {
            return false;   // Keeps amounts chosen elsewhere.
        }

        foreach (string setting in tick.Settings)
        {
            _settings.Remove(setting);
        }

        if (on)
        {
            Add(_settings, Usual.Append(Sleep).Where(u => tick.Settings.Contains(u.Setting)));
        }

        return true;
    }

    public string ToJson() => _file.ToJsonString(new JsonSerializerOptions { WriteIndented = true });

    private static JsonObject Root(string json) => JsonNode.Parse(json) as JsonObject ?? throw new JsonException("Not a settings file");

    private static bool IsTicked(JsonObject settings, Tick tick) => tick.Settings.Any(s => settings[s] is JsonNode rule
        && (s is not ("wifi_radio" or "bluetooth_radio") || (rule as JsonObject)?["set"]?.GetValue<int>() == 0));

    private static JsonObject UsualSettings()
    {
        JsonObject settings = [];
        Add(settings, Usual);
        return settings;
    }

    private static void Add(JsonObject settings, IEnumerable<(string Setting, string Rule, int Value)> rules)
    {
        foreach ((string setting, string rule, int value) in rules)
        {
            settings[setting] = new JsonObject { [rule] = value };
        }
    }

    /// <summary>
    /// The same steps as Travel Mode takes each time it loads an older file. Left at the old number, it would take them
    /// again and tick boxes that the user had just unticked.
    /// </summary>
    private static void Upgrade(JsonObject file, JsonObject mode, int version)
    {
        int level = file["level"]?.GetValue<int>() ?? TopLevel;
        if (version < 4)
        {
            if (level != TopLevel)
            {
                mode["settings"] = file["edited_levels"]?[TopLevel.ToString(System.Globalization.CultureInfo.InvariantCulture)] is JsonObject edited ? edited.DeepClone() : UsualSettings();
                file["level"] = level = TopLevel;
            }

            file["edited_levels"] = new JsonObject();
            JsonObject kept = (JsonObject)mode["settings"]!;
            foreach (string unknown in kept.Select(s => s.Key).Except(Ticks.SelectMany(t => t.Settings)).ToArray())
            {
                kept.Remove(unknown);
            }

            mode["efficient_apps"] = new JsonArray();
            foreach (JsonObject rule in (file["rules"] as JsonArray)?.OfType<JsonObject>() ?? [])
            {
                rule["enabled"] = false;
            }

            file["boost_apps"] = new JsonArray();
            file["left_click"] = "settings";
        }

        if (level == TopLevel)
        {
            JsonObject settings = (JsonObject)mode["settings"]!;
            bool slower = IsTicked(settings, Ticks.First(t => t.Kind == PowerOptionKind.SlowProcessor));
            Add(settings, Usual.Where(u => u.Setting is "refresh_rate" or "process_efficiency" || (slower && u.Setting is "scheduling_policy" or "short_scheduling_policy")));
        }

        file["version"] = Version;
    }

    private string Detail(Tick tick)
    {
        if (_settings[tick.Settings[0]] is not JsonObject rule || rule.FirstOrDefault().Value is not JsonValue number || !number.TryGetValue(out int value))
        {
            return "";
        }

        return tick.Kind switch
        {
            PowerOptionKind.DimScreen => rule.ContainsKey("reduce_by") ? $"by {value}%" : $"to {value}%",
            PowerOptionKind.RefreshRate => $"{value} Hz",
            PowerOptionKind.ScreenOff or PowerOptionKind.Sleep => value == 0 ? "never" : value % 60 == 0 ? $"{value / 60} min" : $"{value} s",
            _ => "",
        };
    }
}
