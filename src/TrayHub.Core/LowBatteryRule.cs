namespace TrayHub.Core;

/// <summary>
/// Decides when to warn that headphones are running low. Each pair is warned about once, until it has been charged,
/// so that a level hovering around the limit does not nag.
/// </summary>
public sealed class LowBatteryRule
{
    public const int WarnBelow = 20;
    public const int Recharged = 25;

    private readonly HashSet<string> _warned = [];
    private HashSet<string> _hereLastTime = [];

    /// <summary>Call after each fresh reading of the batteries. Returns the headphones to warn about now.</summary>
    public IReadOnlyList<BluetoothItem> Next(IEnumerable<BluetoothItem> devices)
    {
        BluetoothItem[] here = [.. devices.Where(IsReporting)];
        _warned.ExceptWith(here.Where(d => d.Battery >= Recharged).Select(d => d.Key));

        // Windows remembers the level from before a disconnection, so the first reading after connecting may be old.
        BluetoothItem[] low = [.. here.Where(d => d.Battery < WarnBelow && _hereLastTime.Contains(d.Key) && !_warned.Contains(d.Key))];
        _warned.UnionWith(low.Select(d => d.Key));
        _hereLastTime = [.. here.Select(d => d.Key)];
        return low;
    }

    /// <summary>The headphones the tray icon shows: the ones playing the sound, or else the ones with the least charge.</summary>
    public static BluetoothItem? Pick(IEnumerable<BluetoothItem> devices, string? playing) => devices.Where(IsConnected)
        .OrderByDescending(d => string.Equals(d.Key, playing, StringComparison.OrdinalIgnoreCase)).ThenBy(d => d.Battery ?? int.MaxValue).FirstOrDefault();

    public static bool IsConnected(BluetoothItem d) => d.Kind == DeviceKind.Headphones && d.Connected;

    private static bool IsReporting(BluetoothItem d) => IsConnected(d) && d.Battery is not null;
}
