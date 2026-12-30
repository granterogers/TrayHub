using TrayHub.Core;

namespace TrayHub.App.ViewModels;

/// <summary>
/// Segoe Fluent Icons code points.
/// Source: https://learn.microsoft.com/en-us/windows/apps/design/style/segoe-fluent-icons-font
/// (the Wi-Fi strengths, headset, mouse, phone, PC and microphone-off were also checked by eye).
/// </summary>
public static class Glyphs
{
    public const string Bluetooth = "\uE702";
    public const string Wifi = "\uE701";
    public const string Volume = "\uE767";
    public const string Mute = "\uE74F";
    public const string Microphone = "\uE720";
    public const string MicrophoneOff = "\uEC54";
    public const string Link = "\uE71B";
    public const string Settings = "\uE713";
    // Microsoft names these Brightness and QuietHours: a sun and a moon.
    public const string Sun = "\uE706";
    public const string Moon = "\uE708";
    public const string Pause = "\uE769";
    public const string Play = "\uE768";
    public const string ChevronUp = "\uE70E";
    public const string ChevronDown = "\uE70D";

    public static string For(HoverLine line) => line.Device is DeviceKind device ? For(device) : For(line.Kind);

    // Microsoft names these Battery10, Recent, Globe and Download.
    public static string For(HoverKind kind) => kind switch
    {
        HoverKind.Battery => "\uE83F",
        HoverKind.TimeLeft => "\uE823",
        HoverKind.Headphones => For(DeviceKind.Headphones),
        HoverKind.OtherBatteries => For(DeviceKind.Mouse),
        HoverKind.Wifi => Wifi,
        HoverKind.Internet => "\uE774",
        HoverKind.Download => "\uE896",
        HoverKind.Volume => Volume,
        HoverKind.Output => For(DeviceKind.Speaker),
        _ => Microphone,
    };

    public static string For(DeviceKind kind) => kind switch
    {
        DeviceKind.Headphones => "\uE7F6",
        DeviceKind.Speaker => "\uE7F5",
        DeviceKind.Mouse => "\uE962",
        DeviceKind.Keyboard => "\uE765",
        DeviceKind.Controller => "\uE7FC",
        DeviceKind.Phone => "\uE8EA",
        DeviceKind.Computer => "\uE977",
        _ => Bluetooth,
    };

    /// <summary>For the 0 to 5 bars that Windows reports for the current network.</summary>
    public static string ForBars(int bars) => ForSignal(bars * 20);

    public static string ForSignal(int? quality) => quality switch
    {
        null or >= 75 => Wifi,
        >= 50 => "\uE874",
        >= 25 => "\uE873",
        _ => "\uE872",
    };
}
