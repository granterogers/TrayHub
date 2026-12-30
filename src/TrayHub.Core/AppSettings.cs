using System.Text.Json;

namespace TrayHub.Core;

/// <param name="Hidden">Devices left out of the lists. Hidden ones are stored, not shown ones, so new devices appear by themselves.</param>
/// <param name="AutoOutput">Bluetooth devices that take over the sound output when they connect.</param>
/// <param name="Opacity">How solid the flyout's background is, as a percentage.</param>
/// <param name="LiveLevels">Show how loud the sound and microphone are while the flyout is open.</param>
/// <param name="TrayIcon">What the tray icon shows.</param>
/// <param name="NoAutoSwitch">Wi-Fi networks, by SSID, that auto-switching neither joins nor leaves.</param>
/// <param name="HoverOff">Lines left out of the panel over the tray icon, or null for <see cref="HoverOffAtFirst"/>.</param>
/// <param name="CloseToSave">Apps to pause or close while power is being saved.</param>
/// <param name="ClosedToSave">Those closed at the moment, to be opened again. Null while power is not being saved.</param>
/// <param name="PauseToSave">Pause those apps, rather than close them.</param>
/// <param name="Names">The user's own names, by device ID, or by <see cref="WifiKey"/> for Wi-Fi networks.</param>
public sealed record AppSettings(IReadOnlyList<string>? Hidden = null, IReadOnlyDictionary<string, string>? Names = null, bool StrongestWifi = false,
    IReadOnlyList<string>? AutoOutput = null, int Opacity = AppSettings.DefaultOpacity, bool LiveLevels = true,
    TrayIconKind TrayIcon = TrayIconKind.Battery, IReadOnlyList<string>? NoAutoSwitch = null,
    IReadOnlyList<HoverKind>? HoverOff = null, IReadOnlyList<AppToClose>? CloseToSave = null, IReadOnlyList<ClosedApp>? ClosedToSave = null,
    bool PauseToSave = true)
{
    public const int DefaultOpacity = 80;

    // Any clearer and the text is hard to read over a busy window.
    public const int LowestOpacity = 30;

    public static string DefaultPath => Path.Combine(Log.AppFolder, "settings.json");

    public bool Hides(string id) => Hidden?.Contains(id, StringComparer.OrdinalIgnoreCase) ?? false;

    public AppSettings WithHidden(string id, bool hidden) => this with { Hidden = Change(Hidden, id, hidden) };

    public bool TakesOutput(string id) => AutoOutput?.Contains(id, StringComparer.OrdinalIgnoreCase) ?? false;

    public AppSettings WithAutoOutput(string id, bool on) => this with { AutoOutput = Change(AutoOutput, id, on) };

    // Network names can differ only in their capitals, unlike device IDs.
    public bool AutoSwitchUses(string ssid) => NoAutoSwitch?.Contains(ssid, StringComparer.Ordinal) != true;

    public AppSettings WithAutoSwitchUse(string ssid, bool use)
    {
        IEnumerable<string> others = (NoAutoSwitch ?? []).Where(x => x != ssid);
        return this with { NoAutoSwitch = [.. use ? others : others.Append(ssid)] };
    }

    public AppSettings WithCloseToSave(AppToClose app, bool close)
    {
        IEnumerable<AppToClose> others = (CloseToSave ?? []).Where(a => a.Key != app.Key);
        return this with { CloseToSave = [.. close ? others.Append(app) : others] };
    }

    // The least useful line for most people, in a list that is long already.
    private static readonly HoverKind[] HoverOffAtFirst = [HoverKind.Download];

    public bool ShowsOnHover(HoverKind kind) => !(HoverOff ?? HoverOffAtFirst).Contains(kind);

    public AppSettings WithHover(HoverKind kind, bool show)
    {
        IEnumerable<HoverKind> others = (HoverOff ?? HoverOffAtFirst).Where(k => k != kind);
        return this with { HoverOff = [.. show ? others : others.Append(kind)] };
    }

    /// <summary>Keeps network names apart from device IDs.</summary>
    public static string WifiKey(string ssid) => "wifi:" + ssid;

    public string NameFor(string id, string original) => Names?.GetValueOrDefault(id) ?? original;

    /// <summary>A blank name, or the original one, removes the custom name.</summary>
    public AppSettings WithName(string id, string original, string name)
    {
        Dictionary<string, string> names = new(Names ?? new Dictionary<string, string>());
        name = name.Trim();
        if (name.Length == 0 || name == original)
        {
            names.Remove(id);
        }
        else
        {
            names[id] = name;
        }

        return this with { Names = names };
    }

    public static AppSettings Load(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new() : new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Error("Settings", "Could not read settings, so defaults are in use", ex);
            return new();
        }
    }

    private static string[] Change(IReadOnlyList<string>? list, string id, bool include)
    {
        IEnumerable<string> others = (list ?? []).Where(x => !x.Equals(id, StringComparison.OrdinalIgnoreCase));
        return [.. include ? others.Append(id) : others];
    }

    public void Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Settings", "Could not save settings", ex);
        }
    }
}
