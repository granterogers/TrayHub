namespace TrayHub.Core;

/// <summary>What the tray icon shows. Saved by number, so add new ones at the end.</summary>
public enum TrayIconKind { Battery, Wifi, Internet, Download, Volume, Headphones }

/// <summary>One thing for the tray icon to show, apart from the battery, which <see cref="BatteryState"/> describes.</summary>
/// <param name="Level">0 to 100.</param>
/// <param name="Off">Not connected, muted or not known.</param>
/// <param name="Description">For the hover text.</param>
public sealed record TrayReading(TrayIconKind Kind, int Level, bool Off, string Description)
{
    /// <summary>How long the internet took to reply.</summary>
    public int? Milliseconds { get; private init; }

    // A reply this quick is as good as it gets, and one this slow makes pages drag. Between them, each
    // doubling loses the same amount, because 20 to 40 ms is felt as much as 200 to 400 ms.
    private const double QuickReply = 20;
    private const double SlowReply = 500;

    // From background trickle to a fast line, on the same kind of scale.
    private const double LeastMbps = 0.1;
    private const double MostMbps = 100;

    public static TrayReading Wifi(string? network, int? bars, string? problem = null) => network is null
        ? new(TrayIconKind.Wifi, 0, true, "Wi-Fi not connected")
        : new(TrayIconKind.Wifi, Math.Clamp(bars ?? 5, 0, 5) * 20, false, $"Wi-Fi: {network}{(problem is not null ? $", {problem}" : bars is int b ? $", {b} of 5 bars" : "")}");

    /// <param name="milliseconds">How long the internet took to reply, or null when it did not.</param>
    public static TrayReading Internet(int? milliseconds) => milliseconds is int ms
        ? new(TrayIconKind.Internet, ReplyScore(ms), false, $"Internet replies in {ms} ms") { Milliseconds = ms }
        : new(TrayIconKind.Internet, 0, true, "No reply from the internet");

    public static TrayReading Download(double mbps) =>
        new(TrayIconKind.Download, OnScale(mbps, LeastMbps, MostMbps), false, $"Downloading at {Mbps(mbps)}");

    public static string Mbps(double mbps) => $"{(mbps < 10 ? $"{mbps:0.0}" : $"{mbps:0}")} Mbps";

    public static TrayReading Volume(int percent, bool muted) =>
        new(TrayIconKind.Volume, percent, muted, muted ? "Sound muted" : $"Volume {percent}%");

    /// <param name="name">Null when no headphones are connected.</param>
    /// <param name="battery">Null when they don't report it.</param>
    public static TrayReading Headphones(string? name, int? battery) => name is null
        ? new(TrayIconKind.Headphones, 0, true, "No headphones connected")
        : battery is int level ? new(TrayIconKind.Headphones, level, false, $"{name}: {level}%")
        : new(TrayIconKind.Headphones, 0, true, $"{name}: battery not reported");

    /// <summary>100 for a quick reply, down to 0 for a slow one.</summary>
    public static int ReplyScore(double milliseconds) => 100 - OnScale(milliseconds, QuickReply, SlowReply);

    private static int OnScale(double value, double least, double most) =>
        value <= least ? 0 : (int)Math.Round(Math.Min(1, Math.Log(value / least) / Math.Log(most / least)) * 100);
}
