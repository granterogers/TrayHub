namespace TrayHub.Core;

public enum RadioStatus { Missing, Off, On, Blocked }

public enum DeviceKind { Other, Headphones, Speaker, Mouse, Keyboard, Controller, Phone, Computer }

/// <param name="CanConnect">Connect and disconnect are offered. Otherwise the app links to Windows settings.</param>
public sealed record BluetoothItem(string Key, string Name, DeviceKind Kind, bool Connected, int? Battery, bool CanConnect);

public sealed record BluetoothState(RadioStatus Radio, IReadOnlyList<BluetoothItem> Devices)
{
    public static readonly BluetoothState Empty = new(RadioStatus.Missing, []);
}

/// <param name="Owner">The physical device this belongs to. A Bluetooth headset's matches its <see cref="BluetoothItem.Key"/>.</param>
/// <param name="CallQuality">The low-quality half of a Bluetooth headset, meant for calls.</param>
public sealed record SoundDevice(string Id, string Name, bool IsDefault, string? Owner = null, bool CallQuality = false);

/// <summary>One direction of sound: every active device, and the volume of the default one.</summary>
public sealed record SoundChannel(IReadOnlyList<SoundDevice> Devices, float Volume, bool Muted)
{
    public static readonly SoundChannel Empty = new([], 0, false);

    public SoundDevice? Default => Devices.FirstOrDefault(d => d.IsDefault);
}

public sealed record SoundState(SoundChannel Output, SoundChannel Input)
{
    public static readonly SoundState Empty = new(SoundChannel.Empty, SoundChannel.Empty);

    public SoundChannel this[SoundDirection direction] => direction == SoundDirection.Output ? Output : Input;
}

public enum SoundDirection { Output, Input }

public enum WifiSecurity { Open, EnhancedOpen, Wpa2Personal, Wpa3Personal, Enterprise, Unsupported }

/// <param name="Profile">The saved profile's name, or null when the network is not saved.</param>
/// <param name="Quality">Signal from 0 to 100, or null when the network is saved but not in view.</param>
public sealed record WifiNetwork(string Ssid, string? Profile, WifiSecurity Security, int? Quality, bool Connected);

public enum WifiListStatus { NotScanned, Scanning, Ready, LocationDenied, Failed }

/// <param name="SignalBars">0 to 5, as Windows shows for the current network, or null when not connected.</param>
/// <param name="NoInternet">Connected, but there is no way to the internet, by Wi-Fi or otherwise.</param>
public sealed record WifiState(RadioStatus Radio, string? CurrentName, bool NeedsSignIn, WifiListStatus ListStatus, IReadOnlyList<WifiNetwork> Networks,
    int? SignalBars = null, bool NoInternet = false)
{
    /// <summary>What stops the connection from being of use, or null. Signing in comes first, as it is something to do.</summary>
    public string? Problem => CurrentName is null ? null : NeedsSignIn ? "sign-in needed" : NoInternet ? "no internet" : null;


    public static readonly WifiState Empty = new(RadioStatus.Missing, null, false, WifiListStatus.NotScanned, []);
}
