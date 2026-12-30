namespace TrayHub.Core;

/// <summary>What the panel over the tray icon can list, in this order. Saved by number, so never renumber them.</summary>
public enum HoverKind
{
    Battery = 0, TimeLeft = 1, Headphones = 2, OtherBatteries = 3, Wifi = 4,
    Internet = 5, Download = 6, Volume = 7, Output = 8, Input = 9,
}

/// <param name="Level">0 to 100 to colour the line's symbol, or null for a plain one.</param>
/// <param name="Device">For lines about a Bluetooth device.</param>
public sealed record HoverLine(HoverKind Kind, string Label, string Value, int? Level = null, DeviceKind? Device = null);

/// <param name="TimeLeft">Null while Windows is still working it out.</param>
/// <param name="Internet">Null until the first reply is in.</param>
/// <param name="Mbps">Null until there are two counts to compare.</param>
public sealed record HoverReadings(BatteryState? Battery, TimeSpan? TimeLeft, SoundState Sound, BluetoothState Bluetooth, WifiState Wifi,
    TrayReading? Internet, double? Mbps);

/// <summary>Writes the lines for the panel over the tray icon.</summary>
public static class HoverSummary
{
    private const string Waiting = "Checking…";

    /// <remarks>Wi-Fi without internet is always listed, to explain the mark on the icon.</remarks>
    /// <param name="nameFor">The user's name for a device or network, given its ID and original name.</param>
    public static IReadOnlyList<HoverLine> Build(HoverReadings now, Func<HoverKind, bool> isChosen, Func<string, string, string> nameFor) =>
        [.. Enum.GetValues<HoverKind>().Where(k => isChosen(k) || k == HoverKind.Wifi && now.Wifi.Problem is not null).SelectMany(k => Lines(k, now, nameFor))];

    /// <summary>None when it does not apply, such as headphones when none are connected.</summary>
    private static IEnumerable<HoverLine> Lines(HoverKind kind, HoverReadings now, Func<string, string, string> nameFor)
    {
        switch (kind)
        {
            case HoverKind.Battery when now.Battery is BatteryState b:
                yield return new(kind, "Battery", $"{b.Percent}%{(b.PluggedIn ? ", plugged in" : "")}", b.Percent);
                break;
            case HoverKind.TimeLeft when now.Battery is { PluggedIn: false }:
                yield return new(kind, "Time left", now.TimeLeft is TimeSpan left ? Duration(left) : "Working it out…");
                break;
            case HoverKind.Headphones:
                foreach (BluetoothItem d in now.Bluetooth.Devices.Where(LowBatteryRule.IsConnected))
                {
                    yield return new(kind, nameFor(d.Key, d.Name), d.Battery is int level ? $"{level}%" : "Battery not reported", d.Battery, d.Kind);
                }

                break;
            case HoverKind.OtherBatteries:
                foreach (BluetoothItem d in now.Bluetooth.Devices.Where(d => d.Connected && d.Kind != DeviceKind.Headphones && d.Battery is not null))
                {
                    yield return new(kind, nameFor(d.Key, d.Name), $"{d.Battery}%", d.Battery, d.Kind);
                }

                break;
            case HoverKind.Wifi when now.Wifi.Radio != RadioStatus.Missing:
                yield return now.Wifi is { Radio: RadioStatus.On, CurrentName: string ssid }
                    ? new(kind, "Wi-Fi", nameFor(AppSettings.WifiKey(ssid), ssid) + (now.Wifi.Problem is string problem ? $", {problem}"
                        : now.Wifi.SignalBars is int bars ? $", {bars} of 5 bars" : ""), now.Wifi.Problem is null ? now.Wifi.SignalBars * 20 : 0)
                    : new(kind, "Wi-Fi", now.Wifi.Radio == RadioStatus.On ? "Not connected" : "Off");
                break;
            case HoverKind.Internet:
                yield return new(kind, "Internet", now.Internet switch
                {
                    null => Waiting,
                    { Off: true } => "No reply",
                    { Level: > 50 } => $"Good, {now.Internet.Milliseconds} ms",
                    { Level: > 20 } => $"Fair, {now.Internet.Milliseconds} ms",
                    _ => $"Slow, {now.Internet.Milliseconds} ms",
                }, now.Internet?.Level);
                break;
            case HoverKind.Download:
                yield return new(kind, "Downloading", now.Mbps is double mbps ? TrayReading.Mbps(mbps) : Waiting);
                break;
            case HoverKind.Volume when now.Sound.Output.Default is not null:
                yield return new(kind, "Volume", now.Sound.Output.Muted ? "Muted" : $"{Math.Round(now.Sound.Output.Volume * 100)}%");
                break;
            case HoverKind.Output when now.Sound.Output.Default is SoundDevice output:
                yield return new(kind, "Sound output", nameFor(output.Id, output.Name));
                break;
            case HoverKind.Input when now.Sound.Input.Default is SoundDevice input:
                yield return new(kind, "Sound input", nameFor(input.Id, input.Name) + (now.Sound.Input.Muted ? ", muted" : ""));
                break;
        }
    }

    private static string Duration(TimeSpan time)
    {
        int minutes = (int)time.TotalMinutes;
        return minutes < 60 ? $"About {minutes} min" : $"About {minutes / 60} h{(minutes % 60 > 0 ? $" {minutes % 60} min" : "")}";
    }
}
