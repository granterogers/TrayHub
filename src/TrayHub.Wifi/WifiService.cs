using TrayHub.Core;
using Windows.Devices.Radios;
using Windows.Networking.Connectivity;

namespace TrayHub.Wifi;

/// <summary>Wi-Fi networks, connections and radio. Windows calls run on one worker thread.</summary>
public sealed class WifiService : IWifiService
{
    private const string Area = "Wi-Fi";
    private static readonly TimeSpan ScanLimit = TimeSpan.FromSeconds(6);   // Drivers must finish within 4 seconds.
    private static readonly TimeSpan ConnectLimit = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ListStaysLive = TimeSpan.FromMinutes(2);

    private readonly SerialWorker _worker = new("Wi-Fi");
    private readonly Lock _waitLock = new();
    private readonly List<Waiter> _waiters = [];
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    private WlanClient? _wlan;
    private Radio? _radio;
    private bool _hasAdapter;
    private long _lastScan = long.MinValue / 2;
    private WifiListStatus _listStatus;
    private List<WifiNetwork> _networks = [];

    public WifiState State { get; private set; } = WifiState.Empty;

    public event Action? Changed;

    public void Start() => _worker.Post(() =>
    {
        Open();
        try
        {
            _radio = Radio.GetRadiosAsync().AsTask().GetAwaiter().GetResult().FirstOrDefault(r => r.Kind == RadioKind.WiFi);
            if (_radio is not null)
            {
                _radio.StateChanged += (_, _) => _worker.Post(Publish);
            }
        }
        catch (Exception ex)
        {
            Log.Error(Area, "Could not read the radio", ex);
        }

        NetworkInformation.NetworkStatusChanged += OnNetworkStatusChanged;
        Publish();
    });

    public async Task<OperationResult> SetRadioAsync(bool on)
    {
        OperationResult failed = OperationResult.Failure($"Couldn't turn Wi-Fi {(on ? "on" : "off")}.", SettingsPage.Wifi);
        try
        {
            if (_radio is not Radio radio || await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed)
            {
                return failed;
            }

            RadioAccessStatus status = await radio.SetStateAsync(on ? RadioState.On : RadioState.Off);
            return status == RadioAccessStatus.Allowed ? OperationResult.Success($"Wi-Fi is {(on ? "on" : "off")}") : failed;
        }
        catch (Exception ex)
        {
            Log.Error(Area, "Changing the radio failed", ex);
            return failed with { Code = ex.HResult };
        }
    }

    public async Task ScanAsync()
    {
        try
        {
            using Waiter waiter = WaitFor(e => e.Kind is WlanEventKind.ScanComplete or WlanEventKind.ScanFailed);
            bool started = await _worker.Run(() =>
            {
                _lastScan = Environment.TickCount64;
                uint error = Open() ? _wlan!.Scan() : WifiErrors.ServiceNotActive;
                if (error == 0)
                {
                    _listStatus = WifiListStatus.Scanning;
                    ReadNetworks();   // Show what Windows already knows while the scan runs.
                }
                else
                {
                    ListFailed(error);
                }

                Publish();
                return error == 0;
            });
            if (started)
            {
                await waiter.ResultWithin(ScanLimit);
                await _worker.Run(() =>
                {
                    _listStatus = WifiListStatus.Ready;
                    ReadNetworks();
                    Publish();
                    return true;
                });
            }
        }
        catch (Exception ex)
        {
            Log.Error(Area, "Scanning failed", ex);
        }
    }

    public Task<OperationResult> ConnectSavedAsync(string profile) => GuardAsync("connect", async () => await ConnectAsync(profile, false));

    public Task<OperationResult> ConnectNewAsync(string ssid, WifiSecurity security, string? password, bool hidden) => GuardAsync("connect", async () =>
    {
        if (WlanProfileXml.Validate(ssid, security, password) is string problem)
        {
            return OperationResult.Failure(problem, SettingsPage.None);
        }

        string? previous = State.CurrentName;
        string xml = WlanProfileXml.Build(ssid, security, password, hidden);
        uint error = await _worker.Run(() => _wlan!.CreateProfile(xml));
        if (error == WifiErrors.AlreadyExists)
        {
            return OperationResult.Failure($"{ssid} is already saved. Forget it first to use a different password.", SettingsPage.Wifi, error);
        }

        if (error != 0)
        {
            Log.Error(Area, "WlanSetProfile failed", error);
            return WifiErrors.FromError(error, "save this network");
        }

        // From here the profile is ours, so a failure may remove it. Nothing else ever does without being asked.
        OperationResult result = await ConnectAsync(ssid, hidden);
        if (!result.Succeeded)
        {
            await _worker.Run(() =>
            {
                uint removed = _wlan!.DeleteProfile(ssid);
                if (removed != 0)
                {
                    Log.Error(Area, "Could not remove the profile this attempt created", removed);
                }

                // Go back to the network that was in use, if it is a saved one.
                if (previous is not null && _wlan.Profiles(out List<string> saved) == 0 && saved.Contains(previous))
                {
                    _wlan.Connect(previous, false);
                }

                return true;
            });
        }

        return result;
    });

    public Task<OperationResult> DisconnectAsync() => GuardAsync("disconnect", async () =>
    {
        using Waiter waiter = WaitFor(e => e.Kind == WlanEventKind.Disconnected);
        uint error = await _worker.Run(() => _wlan!.Disconnect());
        if (error != 0)
        {
            return WifiErrors.FromError(error, "disconnect");
        }

        return await waiter.ResultWithin(TimeSpan.FromSeconds(10)) is null
            ? OperationResult.Failure("Windows didn't confirm that Wi-Fi disconnected.", SettingsPage.Wifi)
            : OperationResult.Success("Wi-Fi disconnected");
    });

    public Task<OperationResult> ForgetAsync(string profile) => GuardAsync("forget this network", async () =>
    {
        uint error = await _worker.Run(() => _wlan!.DeleteProfile(profile));
        if (error != 0)
        {
            Log.Error(Area, "WlanDeleteProfile failed", error);
            return WifiErrors.FromError(error, "forget this network");
        }

        return OperationResult.Success($"{profile} forgotten");
    });

    public void Dispose()
    {
        NetworkInformation.NetworkStatusChanged -= OnNetworkStatusChanged;
        _worker.Post(() =>
        {
            _wlan?.Dispose();
            _wlan = null;
        });
        _worker.Dispose();
    }

    private async Task<OperationResult> ConnectAsync(string profile, bool hidden)
    {
        using Waiter waiter = WaitFor(e => e.Kind == WlanEventKind.ConnectionComplete && e.Profile == profile);
        uint error = await _worker.Run(() => _wlan!.Connect(profile, hidden));
        if (error != 0)
        {
            Log.Error(Area, "WlanConnect failed", error);
            return WifiErrors.FromError(error, $"connect to {profile}");
        }

        WlanEvent? result = await waiter.ResultWithin(ConnectLimit);
        if (result is null)
        {
            Log.Error(Area, "No connection result in time", 0);
            return OperationResult.Failure($"{profile} took too long to respond.", SettingsPage.Wifi);
        }

        if (result.Reason != 0)
        {
            Log.Error(Area, "The connection failed", result.Reason);
        }

        return WifiErrors.FromReason(result.Reason, profile);
    }

    /// <summary>Allows one change at a time, and turns anything unexpected into a readable failure.</summary>
    private async Task<OperationResult> GuardAsync(string action, Func<Task<OperationResult>> work)
    {
        if (!await _oneAtATime.WaitAsync(0))
        {
            return OperationResult.Failure("Wi-Fi is still busy with the last change.", SettingsPage.None);
        }

        try
        {
            return await _worker.Run(Open) ? await work() : WifiErrors.FromError(WifiErrors.ServiceNotActive, action);
        }
        catch (Exception ex)
        {
            Log.Error(Area, $"Could not {action}", ex);
            return OperationResult.Failure($"Couldn't {action}.", SettingsPage.Wifi, ex.HResult);
        }
        finally
        {
            _oneAtATime.Release();
            _worker.Post(() =>
            {
                ReadNetworksIfLive();
                Publish();
            });
        }
    }

    private Waiter WaitFor(Func<WlanEvent, bool> match)
    {
        Waiter waiter = new(this, match);
        lock (_waitLock)
        {
            _waiters.Add(waiter);
        }

        return waiter;
    }

    private void OnNetworkStatusChanged(object sender) => _worker.Post(Publish);

    // Called on a Windows thread, so it only completes a waiter and queues work.
    private void OnWlanEvent(WlanEvent e)
    {
        lock (_waitLock)
        {
            _waiters.ForEach(w => w.Offer(e));
        }

        _worker.Post(() =>
        {
            if (e.Kind == WlanEventKind.InterfaceChanged)
            {
                _hasAdapter = _wlan?.FindInterface() ?? false;
            }

            if (e.Kind != WlanEventKind.ScanComplete)
            {
                ReadNetworksIfLive();
            }

            Publish();
        });
    }

    // ---- Everything below runs on the worker thread. ----

    private bool Open()
    {
        if (_wlan is null)
        {
            _wlan = WlanClient.TryOpen(OnWlanEvent, out uint error);
            if (_wlan is null)
            {
                Log.Error(Area, "Could not open the Wi-Fi service", error);
                return false;
            }
        }

        _hasAdapter = _wlan.FindInterface();
        return _hasAdapter;
    }

    /// <summary>Windows refreshes its list now and then. Follow along only shortly after the user has looked.</summary>
    private void ReadNetworksIfLive()
    {
        if (_listStatus != WifiListStatus.NotScanned && Environment.TickCount64 - _lastScan < ListStaysLive.TotalMilliseconds)
        {
            ReadNetworks();
        }
    }

    private void ReadNetworks()
    {
        if (_wlan is null)
        {
            return;
        }

        uint error = _wlan.Networks(out List<WifiNetwork> found);
        if (error != 0)
        {
            ListFailed(error);
            return;
        }

        // Access points sharing a name are one network to the user.
        _networks = [.. found.Where(n => n.Ssid.Length > 0).GroupBy(n => n.Ssid)
            .Select(g => g.OrderByDescending(n => n.Connected).ThenByDescending(n => n.Profile is not null).ThenByDescending(n => n.Quality).First()
                with { Quality = g.Max(n => n.Quality) })
            .OrderByDescending(n => n.Connected).ThenByDescending(n => n.Quality)];
    }

    private void ListFailed(uint error)
    {
        Log.Error(Area, "Could not list networks", error);
        _listStatus = error == WifiErrors.AccessDenied ? WifiListStatus.LocationDenied : WifiListStatus.Failed;

        // Saved networks can still be offered without knowing which are in range.
        _networks = _wlan is not null && _wlan.Profiles(out List<string> saved) == 0
            ? [.. saved.Select(p => new WifiNetwork(p, p, WifiSecurity.Unsupported, null, p == State.CurrentName))]
            : [];
    }

    private void Publish()
    {
        RadioStatus radio = !_hasAdapter && _radio is null ? RadioStatus.Missing : _radio?.State switch
        {
            RadioState.On or null => RadioStatus.On,
            RadioState.Disabled => RadioStatus.Blocked,
            _ => RadioStatus.Off,
        };

        string? name = null;
        bool signIn = false;
        try
        {
            // This does not trigger the location prompt, unlike asking wlanapi for the current connection.
            // Source: https://learn.microsoft.com/en-us/windows/win32/nativewifi/wi-fi-access-location-changes
            foreach (ConnectionProfile p in NetworkInformation.GetConnectionProfiles().Where(p => p.IsWlanConnectionProfile))
            {
                NetworkConnectivityLevel level = p.GetNetworkConnectivityLevel();
                if (level != NetworkConnectivityLevel.None)
                {
                    name = p.WlanConnectionProfileDetails.GetConnectedSsid() is { Length: > 0 } ssid ? ssid : p.ProfileName;
                    signIn = level == NetworkConnectivityLevel.ConstrainedInternetAccess;
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(Area, "Could not read the current network", ex);
        }

        State = new WifiState(radio, name, signIn, _listStatus, radio == RadioStatus.On ? _networks : []);
        Changed?.Invoke();
    }

    /// <summary>Waits for one matching event. Create it before making the call, so a fast reply is never missed.</summary>
    private sealed class Waiter(WifiService owner, Func<WlanEvent, bool> match) : IDisposable
    {
        private readonly TaskCompletionSource<WlanEvent> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Offer(WlanEvent e)
        {
            if (match(e))
            {
                _result.TrySetResult(e);
            }
        }

        public async Task<WlanEvent?> ResultWithin(TimeSpan limit) =>
            await Task.WhenAny(_result.Task, Task.Delay(limit)) == _result.Task ? await _result.Task : null;

        public void Dispose()
        {
            lock (owner._waitLock)
            {
                owner._waiters.Remove(this);
            }
        }
    }
}
