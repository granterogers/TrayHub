using System.Diagnostics;
using TrayHub.Core;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;

namespace TrayHub.Bluetooth;

/// <summary>Paired devices, battery, radio and connections. Device watchers are the source of truth for state.</summary>
public sealed class BluetoothService : IBluetoothService
{
    private const string Area = "Bluetooth";

    // Source: https://learn.microsoft.com/en-us/windows/uwp/devices-sensors/device-information-properties
    private const string ConnectedProperty = "System.Devices.Aep.IsConnected";
    private const string ContainerProperty = "System.Devices.Aep.ContainerId";

    // Undocumented. Checked on build 26300: a single byte, 0 to 100, kept after the device disconnects.
    private const string BatteryProperty = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";

    private readonly SerialWorker _worker = new("Bluetooth");
    private readonly Dictionary<string, Entry> _entries = [];
    private readonly Dictionary<Guid, int> _batteries = [];
    private readonly Dictionary<string, LeConnection> _leConnections = [];
    private readonly List<DeviceWatcher> _watchers = [];
    private HashSet<Guid> _audioContainers = [];
    private BluetoothAudioRoutes? _routes;
    private Radio? _radio;

    public BluetoothState State { get; private set; } = BluetoothState.Empty;

    public event Action? Changed;

    public void Start() => _worker.Post(() =>
    {
        _routes = new BluetoothAudioRoutes();
        FindRadio();
        Watch(BluetoothDevice.GetDeviceSelectorFromPairingState(true), isLe: false);
        Watch(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true), isLe: true);
    });

    public async Task<OperationResult> SetRadioAsync(bool on)
    {
        OperationResult failed = OperationResult.Failure($"Couldn't turn Bluetooth {(on ? "on" : "off")}.", SettingsPage.Bluetooth);
        try
        {
            if (_radio is not Radio radio || await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed)
            {
                return failed;
            }

            RadioAccessStatus status = await radio.SetStateAsync(on ? RadioState.On : RadioState.Off);
            return status == RadioAccessStatus.Allowed ? OperationResult.Success($"Bluetooth is {(on ? "on" : "off")}") : failed;
        }
        catch (Exception ex)
        {
            Log.Error(Area, "Changing the radio failed", ex);
            return failed with { Code = ex.HResult };
        }
    }

    public Task RefreshBatteriesAsync() => _worker.Run(() =>
    {
        foreach (Guid container in _entries.Values.Where(e => e.Connected).Select(e => e.Container).OfType<Guid>().Distinct().ToList())
        {
            ReadBattery(container);
        }

        Publish();
        return true;
    });

    public Task<OperationResult> ConnectAsync(string key) => ChangeAsync(key, connect: true);

    public Task<OperationResult> DisconnectAsync(string key) => ChangeAsync(key, connect: false);

    public void Dispose()
    {
        _worker.Post(() =>
        {
            foreach (DeviceWatcher watcher in _watchers.Where(w => w.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted))
            {
                watcher.Stop();
            }

            foreach (LeConnection connection in _leConnections.Values)
            {
                connection.Dispose();
            }

            _routes?.Dispose();
            _routes = null;
        });
        _worker.Dispose();
    }

    private async Task<OperationResult> ChangeAsync(string key, bool connect)
    {
        BluetoothItem? item = State.Devices.FirstOrDefault(d => d.Key == key);
        if (item is not { CanConnect: true })
        {
            return OperationResult.Failure("This device can only be managed in Windows settings.", SettingsPage.Bluetooth);
        }

        string verb = connect ? "connect to" : "disconnect";
        try
        {
            bool isAudio = await _worker.Run(() => IsAudio(key));
            if (!await _worker.Run(() => Send(key, isAudio, connect)))
            {
                return OperationResult.Failure($"Windows couldn't {verb} {item.Name}.", SettingsPage.Bluetooth);
            }

            ConnectionAttempt attempt = new(connect);
            long started = Stopwatch.GetTimestamp();
            long? linkUpSince = null;
            while (true)
            {
                (bool link, bool output, bool input) = await _worker.Run(() => Observe(key, isAudio));
                linkUpSince = link ? linkUpSince ?? Stopwatch.GetTimestamp() : null;
                TimeSpan held = linkUpSince is long since ? Stopwatch.GetElapsedTime(since) : TimeSpan.Zero;
                switch (attempt.Next(Stopwatch.GetElapsedTime(started), new LinkSnapshot(link, output, input, held)))
                {
                    case AttemptStep.Succeeded:
                        Log.Info(Area, $"{(connect ? "Connected" : "Disconnected")} in {Stopwatch.GetElapsedTime(started).TotalSeconds:F1} s");
                        return OperationResult.Success($"{item.Name} {(connect ? "connected" : "disconnected")}");
                    case AttemptStep.Failed:
                        Log.Error(Area, $"{(connect ? "Connect" : "Disconnect")} not confirmed; link={link} output={output} input={input}", 0);
                        if (connect)
                        {
                            await _worker.Run(() => ReleaseLe(key));
                        }

                        return OperationResult.Failure(
                            connect ? $"Couldn't connect to {item.Name}. Make sure it's switched on and nearby."
                                    : $"Windows is keeping {item.Name} connected.",
                            SettingsPage.Bluetooth);
                    case AttemptStep.SendAgain:
                        await _worker.Run(() => Send(key, isAudio, connect));
                        break;
                }

                await Task.Delay(500);
            }
        }
        catch (Exception ex)
        {
            Log.Error(Area, "Connection change failed", ex);
            return OperationResult.Failure($"Couldn't {verb} {item.Name}.", SettingsPage.Bluetooth, ex.HResult);
        }
    }

    // ---- Everything below runs on the worker thread. ----

    private bool Send(string key, bool isAudio, bool connect)
    {
        if (isAudio)
        {
            return _routes!.Send(Guid.Parse(key), connect) > 0;
        }

        if (!connect)
        {
            ReleaseLe(key);
            return true;
        }

        if (_leConnections.ContainsKey(key))
        {
            return true;
        }

        Entry? entry = _entries.Values.FirstOrDefault(e => e.IsLe && e.Key == key);
        LeConnection? connection = entry is null ? null : LeConnection.TryOpen(entry.Id);
        if (connection is null)
        {
            return false;
        }

        _leConnections[key] = connection;
        return true;
    }

    private bool ReleaseLe(string key)
    {
        if (_leConnections.Remove(key, out LeConnection? connection))
        {
            connection.Dispose();
        }

        return true;
    }

    private (bool Link, bool Output, bool Input) Observe(string key, bool isAudio)
    {
        bool link = _entries.Values.Any(e => e.Key == key && e.Connected);
        if (!isAudio)
        {
            return (link, link, false);
        }

        Guid container = Guid.Parse(key);
        List<AudioRoute> active = [.. _routes!.List().Where(r => r.ContainerId == container && r.IsActive)];
        return (link, active.Any(r => r.IsOutput), active.Any(r => !r.IsOutput));
    }

    private bool IsAudio(string key) => Guid.TryParse(key, out Guid container) && _audioContainers.Contains(container);

    private void Watch(string selector, bool isLe)
    {
        DeviceWatcher watcher = DeviceInformation.CreateWatcher(selector, [ConnectedProperty, ContainerProperty], DeviceInformationKind.AssociationEndpoint);
        watcher.Added += (_, info) => _worker.Post(() =>
        {
            Guid? container = info.Properties.GetValueOrDefault(ContainerProperty) as Guid?;
            bool connected = info.Properties.GetValueOrDefault(ConnectedProperty) is true;
            _entries[info.Id] = new Entry(info.Id, info.Name, isLe, container, connected, DeviceKinds.Read(info.Id, isLe));
            _audioContainers = [.. _routes!.List().Select(r => r.ContainerId)];
            if (connected && container is Guid c)
            {
                ReadBattery(c);
            }

            Publish();
        });
        watcher.Updated += (_, update) => _worker.Post(() =>
        {
            if (_entries.TryGetValue(update.Id, out Entry? entry) && update.Properties.TryGetValue(ConnectedProperty, out object? value) && value is bool connected)
            {
                _entries[update.Id] = entry with { Connected = connected };
                if (connected && entry.Container is Guid c)
                {
                    ReadBattery(c);
                }

                Publish();
            }
        });
        watcher.Removed += (_, update) => _worker.Post(() =>
        {
            if (_entries.Remove(update.Id, out Entry? entry))
            {
                ReleaseLe(entry.Key);
                Publish();
            }
        });

        // Without an EnumerationCompleted handler, live Updated events are not guaranteed.
        // Source: https://learn.microsoft.com/en-us/windows/uwp/devices-sensors/enumerate-devices
        watcher.EnumerationCompleted += (_, _) => _worker.Post(Publish);
        _watchers.Add(watcher);
        watcher.Start();
    }

    private void FindRadio()
    {
        try
        {
            _radio = Radio.GetRadiosAsync().AsTask().GetAwaiter().GetResult().FirstOrDefault(r => r.Kind == RadioKind.Bluetooth);
            if (_radio is not null)
            {
                _radio.StateChanged += (_, _) => _worker.Post(Publish);
            }
        }
        catch (Exception ex)
        {
            Log.Error(Area, "Could not read the radio", ex);
        }
    }

    private void ReadBattery(Guid container)
    {
        try
        {
            // Headsets report the level on their hands-free node, others on the main one, so look at every node.
            DeviceInformationCollection nodes = DeviceInformation.FindAllAsync(
                $"System.Devices.ContainerId:=\"{{{container}}}\"", [BatteryProperty], DeviceInformationKind.Device).AsTask().GetAwaiter().GetResult();
            byte? level = nodes.Select(n => n.Properties.GetValueOrDefault(BatteryProperty)).OfType<byte>().Where(b => b <= 100).Select(b => (byte?)b).FirstOrDefault();
            if (level is byte found)
            {
                _batteries[container] = found;
            }
            else
            {
                _batteries.Remove(container);
            }
        }
        catch (Exception ex)
        {
            Log.Error(Area, "Could not read a battery level", ex);
        }
    }

    private void Publish()
    {
        RadioStatus radio = _radio?.State switch
        {
            null => RadioStatus.Missing,
            RadioState.On => RadioStatus.On,
            RadioState.Disabled => RadioStatus.Blocked,
            _ => RadioStatus.Off,
        };

        List<BluetoothItem> items = [.. _entries.Values.GroupBy(e => e.Key).Select(group =>
        {
            Entry main = group.OrderByDescending(e => e.Connected).ThenBy(e => e.IsLe).First();
            bool connected = main.Connected;
            bool isAudio = main.Container is Guid c && _audioContainers.Contains(c);
            DeviceKind kind = group.Select(e => e.Kind).FirstOrDefault(k => k != DeviceKind.Other);
            if (kind == DeviceKind.Other && isAudio)
            {
                kind = DeviceKind.Headphones;
            }

            // Phones and PCs also have sound endpoints, but the brief keeps them read-only.
            bool canConnect = isAudio ? kind is DeviceKind.Headphones or DeviceKind.Speaker : kind == DeviceKind.Other && main.IsLe;
            int? battery = connected && main.Container is Guid b && _batteries.TryGetValue(b, out int level) ? level : null;
            return new BluetoothItem(main.Key, main.Name, kind, connected, battery, canConnect);
        }).OrderByDescending(i => i.Connected).ThenByDescending(i => i.CanConnect).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)];

        State = new BluetoothState(radio, items);
        Changed?.Invoke();
    }

    private sealed record Entry(string Id, string Name, bool IsLe, Guid? Container, bool Connected, DeviceKind Kind)
    {
        /// <summary>One key per physical device, however many entries Windows lists for it.</summary>
        public string Key => Container?.ToString() ?? Id;
    }

    /// <summary>Asks Windows to hold a connection to an LE device for as long as this object lives.</summary>
    private sealed class LeConnection(BluetoothLEDevice device, GattSession session) : IDisposable
    {
        public static LeConnection? TryOpen(string id)
        {
            BluetoothLEDevice? device = BluetoothLEDevice.FromIdAsync(id).AsTask().GetAwaiter().GetResult();
            if (device is null)
            {
                return null;
            }

            GattSession session = GattSession.FromDeviceIdAsync(device.BluetoothDeviceId).AsTask().GetAwaiter().GetResult();
            LeConnection connection = new(device, session);
            if (!session.CanMaintainConnection)
            {
                connection.Dispose();
                return null;
            }

            session.MaintainConnection = true;
            return connection;
        }

        public void Dispose()
        {
            session.Dispose();
            device.Dispose();
        }
    }
}
