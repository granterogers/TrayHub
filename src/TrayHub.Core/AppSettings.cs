using System.Text.Json;

namespace TrayHub.Core;

/// <param name="Hidden">Devices left out of the lists. Hidden ones are stored, not shown ones, so new devices appear by themselves.</param>
public sealed record AppSettings(bool AlsoUseForCalls = true, IReadOnlyList<string>? Hidden = null)
{
    public static string DefaultPath => Path.Combine(Log.AppFolder, "settings.json");

    public bool Hides(string id) => Hidden?.Contains(id, StringComparer.OrdinalIgnoreCase) ?? false;

    public AppSettings WithHidden(string id, bool hidden)
    {
        IEnumerable<string> others = (Hidden ?? []).Where(h => !h.Equals(id, StringComparison.OrdinalIgnoreCase));
        return this with { Hidden = [.. hidden ? others.Append(id) : others] };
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
