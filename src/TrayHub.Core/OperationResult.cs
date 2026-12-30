namespace TrayHub.Core;

/// <summary>The settings page that best helps with a failure, in Windows.</summary>
public enum SettingsPage { None, Bluetooth, Network, Wifi, Sound, Location, AvailableNetworks, Startup }

/// <summary>The outcome of an action, in words that can be shown to the user as they are.</summary>
public sealed record OperationResult(bool Succeeded, string Message = "", SettingsPage Settings = SettingsPage.None, long Code = 0)
{
    public static OperationResult Success(string message = "") => new(true, message);

    public static OperationResult Failure(string message, SettingsPage settings, long code = 0) => new(false, message, settings, code);
}
