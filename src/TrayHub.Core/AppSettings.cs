using System.Text.Json;

namespace TrayHub.Core;

public sealed record AppSettings(bool AlsoUseForCalls = true)
{
    public static string DefaultPath => Path.Combine(Log.AppFolder, "settings.json");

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
