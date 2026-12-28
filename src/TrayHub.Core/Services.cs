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

    Task<OperationResult> SetDefaultAsync(SoundDirection direction, string deviceId, bool alsoForCalls);
}

public interface IBluetoothService : IStateService<BluetoothState>
{
    Task<OperationResult> SetRadioAsync(bool on);

    Task<OperationResult> ConnectAsync(string key);

    Task<OperationResult> DisconnectAsync(string key);

    /// <summary>Reads battery levels again. Called when the flyout opens, so nothing polls while idle.</summary>
    void RefreshBatteries();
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
    /// While on, scans once a minute and moves to a clearly stronger network, but only between ones Windows
    /// has saved to connect automatically. This is the only background polling in the app.
    /// </summary>
    void SetAutoSwitch(bool on);
}
