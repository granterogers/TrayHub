using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrayHub.Core;

public enum PowerScope { Device, Battery, PluggedIn }

/// <summary>One value in Windows: a setting, for one source of power, on one power plan, screen, radio or program.</summary>
public readonly record struct PowerKey(PowerSettingId Setting, PowerScope Scope, string Target);

public enum PowerEntryStatus
{
    /// <summary>Written down, but the change is not confirmed.</summary>
    Pending,
    Applied,

    /// <summary>The user changed it meanwhile, so it is theirs now.</summary>
    Released,

    /// <summary>Putting it back failed, and is to be tried again.</summary>
    Unresolved,
}

/// <summary>What a setting was before power saving changed it.</summary>
public sealed class PowerEntry
{
    public PowerSettingId Setting { get; init; }

    public PowerScope Scope { get; init; }

    public string Target { get; init; } = "";

    public uint Original { get; set; }

    public uint Intended { get; set; }

    public uint? Applied { get; set; }

    public PowerEntryStatus Status { get; set; }

    [JsonIgnore]
    public PowerKey Key => new(Setting, Scope, Target);
}

/// <summary>What has to survive a crash or a power cut.</summary>
public sealed class PowerJournal
{
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public bool IsOn { get; set; }

    /// <summary>The ticked boxes, or null for the usual ones.</summary>
    public List<PowerOptionKind>? Ticked { get; set; }

    /// <summary>The refresh rate the user has said looks right, so that they are asked only once.</summary>
    public uint ConfirmedRate { get; set; }

    public List<PowerEntry> Entries { get; set; } = [];

    /// <summary>Processor preferences from just before a change of power mode, which resets them. Empty once that has been put right.</summary>
    public List<PowerEntry> Preferences { get; set; } = [];

    public PowerJournal Copy() => JsonSerializer.Deserialize<PowerJournal>(JsonSerializer.Serialize(this, Format), Format)!;

    /// <summary>
    /// Writes a new file, keeps the last one as a copy, then swaps the new one in. So a power cut leaves the old or the new one, never half of one.
    /// </summary>
    /// <exception cref="IOException">Nothing was saved.</exception>
    /// <exception cref="UnauthorizedAccessException">Nothing was saved.</exception>
    public void Save(string path, bool flush = true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string next = path + ".tmp";
        using (FileStream file = File.Create(next))
        {
            JsonSerializer.Serialize(file, this, Format);
            file.Flush(flush);
        }

        if (TryRead(path) is not null)   // A damaged file must not replace the good copy.
        {
            File.Copy(path, path + ".bak", overwrite: true);
        }

        File.Move(next, path, overwrite: true);
    }

    /// <summary>Null when there is a file, but neither it nor its copy can be read.</summary>
    public static PowerJournal? Load(string path) =>
        !File.Exists(path) && !File.Exists(path + ".bak") ? new PowerJournal() : TryRead(path) ?? TryRead(path + ".bak");

    private static PowerJournal? TryRead(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<PowerJournal>(File.ReadAllText(path), Format) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Error("Power saving", "Could not read a record of the settings", ex);
            return null;
        }
    }
}
