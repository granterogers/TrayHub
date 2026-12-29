namespace TrayHub.Core;

public sealed record BatteryState(int Percent, bool PluggedIn)
{
    /// <summary>At or below this, on battery, the whole icon turns red.</summary>
    public const int LowPercent = 10;

    public bool IsLow => Percent <= LowPercent && !PluggedIn;

    public string Description => $"Battery {Percent}%{(PluggedIn ? ", plugged in" : "")}";
}
