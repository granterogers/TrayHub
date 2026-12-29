namespace TrayHub.Core;

/// <summary>Services publish immutable states. Changed can fire on any thread.</summary>
public interface IStateService<out TState> : IDisposable
{
    TState State { get; }

    event Action? Changed;

    void Start();
}

public interface ISoundService : IStateService<SoundState>
{
    void SetVolume(SoundDirection direction, float volume);

    void SetMuted(SoundDirection direction, bool muted);

    /// <summary>The latest measurement. It stays at zero unless metering is on.</summary>
    SoundLevels Levels { get; }

    /// <summary>
    /// Measures the live levels until told to stop. A microphone has no level unless something listens to it, so this
    /// opens the current one if <paramref name="mayListen"/> allows it. The sound itself is never read or kept.
    /// </summary>
    void StartMetering(Func<SoundDevice, bool> mayListen);

    void StopMetering();

    Task<OperationResult> SetDefaultAsync(SoundDirection direction, string deviceId);

    /// <summary>Where a microphone of this device has become a default, puts back the one used before it.</summary>
    Task LeaveMicrophoneAsync(string owner);
}

public interface IBluetoothService : IStateService<BluetoothState>
{
    Task<OperationResult> SetRadioAsync(bool on);

    Task<OperationResult> ConnectAsync(string key);

    Task<OperationResult> DisconnectAsync(string key);

    /// <summary>Reads the battery levels of connected devices again, as Windows does not announce changes. Done once State has them.</summary>
    Task RefreshBatteriesAsync();
}

public interface IWifiService : IStateService<WifiState>
{
    Task<OperationResult> SetRadioAsync(bool on);

    /// <summary>Reads the current network and its signal again. This never scans.</summary>
    void Refresh();

    /// <summary>Scans for networks. This may show the Windows location prompt, so call it only from the Wi-Fi menu.</summary>
    Task ScanAsync();

    Task<OperationResult> ConnectSavedAsync(string profile);

    Task<OperationResult> ConnectNewAsync(string ssid, WifiSecurity security, string? password, bool hidden);

    Task<OperationResult> DisconnectAsync();

    Task<OperationResult> ForgetAsync(string profile);

    /// <summary>
    /// While on, scans once a minute and moves to a clearly stronger network, but only between saved ones
    /// that <paramref name="mayUse"/> allows by SSID. It is called on a background thread.
    /// It does nothing for as long as <paramref name="isResting"/> says so, also asked on a background thread.
    /// </summary>
    void SetAutoSwitch(bool on, Func<string, bool> mayUse, Func<bool> isResting);
}
