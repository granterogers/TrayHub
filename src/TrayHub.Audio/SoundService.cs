using System.Runtime.InteropServices;
using TrayHub.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;
using Windows.Win32.Media.Audio.Endpoints;
using Windows.Win32.System.Com;
using Windows.Win32.System.Com.StructuredStorage;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Shell.PropertiesSystem;

namespace TrayHub.Audio;

/// <summary>Sound devices, defaults and volume through Core Audio. All COM use happens on one worker thread.</summary>
public sealed class SoundService : ISoundService, IMMNotificationClient
{
    private const string Area = "Sound";
    private static readonly TimeSpan ReadBackTime = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan AskAgainTime = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan MeterTime = TimeSpan.FromMilliseconds(33);
    private static readonly TimeSpan WatchTime = TimeSpan.FromSeconds(3);

    private static readonly ERole[] Roles = [ERole.eConsole, ERole.eMultimedia, ERole.eCommunications];

    // For each role, the microphones that have been its default, newest first. Used only on the worker.
    private readonly Dictionary<ERole, List<string>> _pastMicrophones = Roles.ToDictionary(r => r, _ => new List<string>());
    private readonly SerialWorker _worker = new("Sound");
    private readonly VolumeControl _output;
    private readonly VolumeControl _input;
    private IMMDeviceEnumerator? _enumerator;
    private int _refreshQueued;
    private readonly Meter _outputMeter;
    private readonly Meter _inputMeter;
    private readonly Timer _meterTimer;
    private Func<SoundDevice, bool>? _mayListen;
    private SoundLevels _levels;
    private int _measureQueued;

    public SoundService()
    {
        _output = new VolumeControl(this);
        _input = new VolumeControl(this);
        _outputMeter = new Meter(this);
        _inputMeter = new Meter(this);
        _meterTimer = new Timer(_ => QueueMeasure());
    }

    public SoundState State { get; private set; } = SoundState.Empty;

    public event Action? Changed;

    public void Start() => _worker.Post(() =>
    {
        // Windows shares one enumerator object per process. Creating it by class ID, not through a generated class, lets the sound and Bluetooth projects both use it.
        _enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(typeof(MMDeviceEnumerator).GUID)!)!;
        _enumerator.RegisterEndpointNotificationCallback(this);
        Refresh();
    });

    public void SetVolume(SoundDirection direction, float volume) => Control(direction).RequestVolume(Math.Clamp(volume, 0f, 1f));

    public void SetMuted(SoundDirection direction, bool muted) => _worker.Post(() =>
    {
        Control(direction).SetMuted(muted);
        Refresh();
    });

    public SoundLevels Levels => _levels;

    public void StartMetering(Func<SoundDevice, bool> mayListen)
    {
        _worker.Post(() =>
        {
            _mayListen = mayListen;
            BindMeters();
        });
        _meterTimer.Change(MeterTime, MeterTime);
    }

    public void StopMetering()
    {
        _meterTimer.Change(Timeout.Infinite, Timeout.Infinite);
        _worker.Post(() =>
        {
            _mayListen = null;
            BindMeters();
        });
    }

    private void BindMeters()
    {
        _outputMeter.Bind(_mayListen is null ? null : State.Output.Default?.Id, listen: false);
        SoundDevice? microphone = _mayListen is null ? null : State.Input.Default;
        _inputMeter.Bind(microphone?.Id, listen: microphone is not null && _mayListen!(microphone));
        if (_mayListen is null)
        {
            _levels = default;
        }
    }

    private void QueueMeasure()
    {
        if (Interlocked.Exchange(ref _measureQueued, 1) == 0)
        {
            _worker.Post(() =>
            {
                Volatile.Write(ref _measureQueued, 0);
                if (_mayListen is not null)
                {
                    _levels = new SoundLevels(_output.Muted ? 0 : _outputMeter.Read(), _input.Muted ? 0 : _inputMeter.Read());
                }
            });
        }
    }

    public async Task<OperationResult> SetDefaultAsync(SoundDirection direction, string deviceId)
    {
        // Windows keeps a separate default for calls. Moving it too means a call plays where everything else does.
        // Output and input stay independent: this only ever changes the direction asked for.
        string name = State[direction].Devices.FirstOrDefault(d => d.Id == deviceId)?.Name ?? "that device";
        OperationResult failed = OperationResult.Failure($"Couldn't switch to {name}.", SettingsPage.Sound);
        try
        {
            long started = Environment.TickCount64;
            int error = await _worker.Run(Request);
            if (error < 0)
            {
                Log.Error(Area, "SetDefaultEndpoint was refused", error);
                return failed with { Code = error };
            }

            // Success codes are not proof, so read every role back. Windows can ignore a request for a device that has
            // only just connected, so ask again each time it has not taken.
            bool taken;
            while (!(taken = await HoldsAsync(true, AskAgainTime)) && Environment.TickCount64 - started < ReadBackTime.TotalMilliseconds)
            {
                await _worker.Run(Request);
            }

            Log.Info(Area, $"{(taken ? "The new default took" : "Gave up on the new default after")} {Environment.TickCount64 - started} ms");
            if (!taken)
            {
                Log.Error(Area, "The new default did not read back", 0);
                return failed with { Message = $"Windows didn't switch to {name}. Another app may be choosing the sound device." };
            }

            // Sound enhancers can put their own device back a moment later. Say so instead of claiming success.
            if (await HoldsAsync(false, WatchTime))
            {
                Log.Info(Area, "Another program changed the default device back");
                return failed with { Message = $"Another app switched away from {name}. Check any sound enhancer you use." };
            }

            return OperationResult.Success($"Now using {name}");
        }
        catch (Exception ex)
        {
            Log.Error(Area, "Switching the default device failed", ex);
            return failed with { Code = ex.HResult };
        }

        int Request() => Roles.Select(r => DefaultDeviceSwitcher.SetDefault(deviceId, r)).FirstOrDefault(hr => hr < 0);

        // Waits until "every role uses this device" equals the wanted answer, or time runs out.
        async Task<bool> HoldsAsync(bool wanted, TimeSpan limit)
        {
            for (long end = Environment.TickCount64 + (long)limit.TotalMilliseconds; ; await Task.Delay(50))
            {
                bool all = await _worker.Run(() => Roles.All(r => DefaultId(Flow(direction), r) == deviceId));
                if (all == wanted)
                {
                    return true;
                }

                if (Environment.TickCount64 >= end)
                {
                    return false;
                }
            }
        }
    }

    public async Task LeaveMicrophoneAsync(string owner)
    {
        try
        {
            await _worker.Run(() =>
            {
                SoundDevice[] microphones = [.. Read(SoundDirection.Input).Devices];
                foreach (ERole role in Roles)
                {
                    string? now = DefaultId(EDataFlow.eCapture, role);
                    string? before = _pastMicrophones[role].FirstOrDefault(id => microphones.Any(m => m.Id == id && m.Owner != owner));
                    if (before is null || !microphones.Any(m => m.Id == now && m.Owner == owner))
                    {
                        continue;
                    }

                    int error = DefaultDeviceSwitcher.SetDefault(before, role);
                    if (error < 0 || DefaultId(EDataFlow.eCapture, role) != before)
                    {
                        Log.Error(Area, "The microphone used before could not be put back", error);
                    }
                    else
                    {
                        Log.Info(Area, $"Put back the microphone used before ({role})");
                    }
                }

                return true;
            });
        }
        catch (COMException ex)
        {
            Log.Error(Area, "Putting back the microphone failed", ex);
        }
    }

    public void Dispose()
    {
        _meterTimer.Dispose();
        _worker.Post(() =>
        {
            _outputMeter.Bind(null, listen: false);
            _inputMeter.Bind(null, listen: false);
            _output.Bind(null);
            _input.Bind(null);
            if (_enumerator is not null)
            {
                _enumerator.UnregisterEndpointNotificationCallback(this);
                Marshal.ReleaseComObject(_enumerator);
                _enumerator = null;
            }
        });
        _worker.Dispose();
    }

    // Windows calls these on its own threads and forbids blocking here, so each one only queues a refresh.
    void IMMNotificationClient.OnDeviceStateChanged(PCWSTR pwstrDeviceId, DEVICE_STATE dwNewState) => QueueRefresh();

    void IMMNotificationClient.OnDeviceAdded(PCWSTR pwstrDeviceId) => QueueRefresh();

    void IMMNotificationClient.OnDeviceRemoved(PCWSTR pwstrDeviceId) => QueueRefresh();

    void IMMNotificationClient.OnDefaultDeviceChanged(EDataFlow flow, ERole role, PCWSTR pwstrDefaultDeviceId) => QueueRefresh();

    void IMMNotificationClient.OnPropertyValueChanged(PCWSTR pwstrDeviceId, PROPERTYKEY key)
    {
        if (key.fmtid == PInvoke.PKEY_Device_FriendlyName.fmtid && key.pid == PInvoke.PKEY_Device_FriendlyName.pid)
        {
            QueueRefresh();
        }
    }

    private static EDataFlow Flow(SoundDirection direction) => direction == SoundDirection.Output ? EDataFlow.eRender : EDataFlow.eCapture;

    private VolumeControl Control(SoundDirection direction) => direction == SoundDirection.Output ? _output : _input;

    private void QueueRefresh()
    {
        if (Interlocked.Exchange(ref _refreshQueued, 1) == 0)
        {
            _worker.Post(Refresh);
        }
    }

    private void Refresh()
    {
        Volatile.Write(ref _refreshQueued, 0);
        if (_enumerator is null)
        {
            return;
        }

        SoundState next = new(Read(SoundDirection.Output), Read(SoundDirection.Input));
        State = next;
        foreach (ERole role in Roles)
        {
            if (DefaultId(EDataFlow.eCapture, role) is string id)
            {
                _pastMicrophones[role].Remove(id);
                _pastMicrophones[role].Insert(0, id);
            }
        }

        BindMeters();
        Changed?.Invoke();
    }

    private SoundChannel Read(SoundDirection direction)
    {
        EDataFlow flow = Flow(direction);
        VolumeControl control = Control(direction);
        string? defaultId = DefaultId(flow, ERole.eConsole);
        try
        {
            control.Bind(defaultId);
        }
        catch (COMException ex)
        {
            // The device can vanish between being listed and being opened. Another notification follows.
            Log.Error(Area, "Could not open the volume control", ex);
        }

        List<SoundDevice> devices = [];
        _enumerator!.EnumAudioEndpoints(flow, DEVICE_STATE.DEVICE_STATE_ACTIVE, out IMMDeviceCollection collection);
        try
        {
            collection.GetCount(out uint count);
            for (uint i = 0; i < count; i++)
            {
                collection.Item(i, out IMMDevice device);
                try
                {
                    string id = IdOf(device);
                    devices.Add(Describe(device, id, id == defaultId));
                }
                catch (COMException ex)
                {
                    Log.Error(Area, "Skipped a device that could not be read", ex);
                }
                finally
                {
                    Marshal.ReleaseComObject(device);
                }
            }
        }
        finally
        {
            Marshal.ReleaseComObject(collection);
        }

        devices.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return new SoundChannel(devices, control.Volume, control.Muted);
    }

    private string? DefaultId(EDataFlow flow, ERole role)
    {
        IMMDevice? device = null;
        try
        {
            _enumerator!.GetDefaultAudioEndpoint(flow, role, out device);
            return IdOf(device);
        }
        catch (COMException ex) when (ex.HResult == unchecked((int)0x80070490))
        {
            // HRESULT_FROM_WIN32(ERROR_NOT_FOUND): this role has no device.
            // Source: https://learn.microsoft.com/en-us/windows/win32/api/mmdeviceapi/nf-mmdeviceapi-immdeviceenumerator-getdefaultaudioendpoint
            return null;
        }
        finally
        {
            if (device is not null)
            {
                Marshal.ReleaseComObject(device);
            }
        }
    }

    private static unsafe string IdOf(IMMDevice device)
    {
        PWSTR id = default;
        device.GetId(&id);
        try
        {
            return id.ToString();
        }
        finally
        {
            Marshal.FreeCoTaskMem((nint)id.Value);
        }
    }

    private static unsafe SoundDevice Describe(IMMDevice device, string id, bool isDefault)
    {
        device.OpenPropertyStore(STGM.STGM_READ, out IPropertyStore store);
        try
        {
            store.GetValue(PInvoke.PKEY_Device_FriendlyName, out PROPVARIANT value);
            string name = value.vt == VARENUM.VT_LPWSTR ? value.pwszVal.ToString() : "Unknown device";
            PInvoke.PropVariantClear(ref value);

            store.GetValue(EndpointKeys.ContainerId, out value);
            string? owner = value.vt == VARENUM.VT_CLSID ? value.puuid->ToString() : null;
            PInvoke.PropVariantClear(ref value);

            store.GetValue(EndpointKeys.FormFactor, out value);
            bool callQuality = value.vt == VARENUM.VT_UI4 && value.uintVal == EndpointKeys.Headset;
            PInvoke.PropVariantClear(ref value);
            return new SoundDevice(id, name, isDefault, owner, callQuality);
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }

    /// <summary>Volume and mute of one endpoint. Everything except RequestVolume and OnNotify runs on the worker.</summary>
    private sealed unsafe class VolumeControl(SoundService owner) : IAudioEndpointVolumeCallback
    {
        // Marks our own changes, so their notifications can be ignored.
        private readonly Guid _ownChange = Guid.NewGuid();
        private IAudioEndpointVolume? _endpoint;
        private string? _id;
        private float _requested;
        private int _requestQueued;

        public float Volume { get; private set; }

        public bool Muted { get; private set; }

        public void Bind(string? id)
        {
            if (id != _id)
            {
                if (_endpoint is not null)
                {
                    try
                    {
                        _endpoint.UnregisterControlChangeNotify(this);
                    }
                    catch (COMException)
                    {
                        // The device has already gone.
                    }

                    Marshal.ReleaseComObject(_endpoint);
                    _endpoint = null;
                }

                _id = null;
                Volume = 0;
                Muted = false;
                if (id is not null)
                {
                    owner._enumerator!.GetDevice(id, out IMMDevice device);
                    try
                    {
                        Guid iid = typeof(IAudioEndpointVolume).GUID;
                        device.Activate(&iid, CLSCTX.CLSCTX_ALL, null, out object endpoint);
                        _endpoint = (IAudioEndpointVolume)endpoint;
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(device);
                    }

                    _endpoint.RegisterControlChangeNotify(this);
                    _id = id;
                }
            }

            if (_endpoint is not null)
            {
                _endpoint.GetMasterVolumeLevelScalar(out float volume);
                BOOL muted = default;
                _endpoint.GetMute(&muted);
                Volume = volume;
                Muted = muted;
            }
        }

        /// <summary>Dragging a slider makes many requests; only the newest waiting one is applied.</summary>
        public void RequestVolume(float volume)
        {
            Volatile.Write(ref _requested, volume);
            if (Interlocked.Exchange(ref _requestQueued, 1) == 0)
            {
                owner._worker.Post(() =>
                {
                    Volatile.Write(ref _requestQueued, 0);
                    Guid context = _ownChange;
                    Volume = Volatile.Read(ref _requested);
                    _endpoint?.SetMasterVolumeLevelScalar(Volume, &context);
                    if (Muted && Volume > 0)
                    {
                        SetMuted(false);
                    }

                    owner.PublishVolumes();
                });
            }
        }

        public void SetMuted(bool muted)
        {
            Guid context = _ownChange;
            _endpoint?.SetMute(muted, &context);
            Muted = muted;
        }

        void IAudioEndpointVolumeCallback.OnNotify(AUDIO_VOLUME_NOTIFICATION_DATA* pNotify)
        {
            if (pNotify->guidEventContext == _ownChange)
            {
                return;
            }

            (float volume, bool muted) = (pNotify->fMasterVolume, pNotify->bMuted);
            owner._worker.Post(() =>
            {
                Volume = volume;
                Muted = muted;
                owner.PublishVolumes();
            });
        }
    }

    /// <summary>The live level of one endpoint. Everything here runs on the worker.</summary>
    private sealed unsafe class Meter(SoundService owner)
    {
        private IAudioMeterInformation? _meter;
        private IAudioClient? _listener;
        private string? _id;
        private bool _listens;

        public void Bind(string? id, bool listen)
        {
            if (id == _id && listen == _listens)
            {
                return;
            }

            Release();
            (_id, _listens) = (id, listen);
            if (id is null)
            {
                return;
            }

            try
            {
                owner._enumerator!.GetDevice(id, out IMMDevice device);
                try
                {
                    _meter = Activate<IAudioMeterInformation>(device);
                    if (listen)
                    {
                        _listener = Activate<IAudioClient>(device);
                        nint format = _listener.GetMixFormat();
                        try
                        {
                            // Nothing ever takes the sound out of this buffer. Windows just needs a listener to measure for.
                            _listener.Initialize(IAudioClient.AUDCLNT_SHAREMODE_SHARED, IAudioClient.AUDCLNT_STREAMFLAGS_NOPERSIST, 0, 0, format, 0);
                        }
                        finally
                        {
                            Marshal.FreeCoTaskMem(format);
                        }

                        _listener.Start();
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(device);
                }
            }
            catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or InvalidCastException)
            {
                // For example, microphone access is turned off in Windows. The bar then just stays empty.
                Log.Error(Area, "Could not measure a live level", ex);
            }
        }

        public float Read()
        {
            try
            {
                return _meter?.GetPeakValue() ?? 0;
            }
            catch (COMException)
            {
                // The device has gone. A refresh follows and binds the next one.
                Release();
                return 0;
            }
        }

        private void Release()
        {
            if (_listener is not null)
            {
                try
                {
                    _listener.Stop();
                }
                catch (COMException)
                {
                    // It never started, or the device has already gone.
                }

                Marshal.ReleaseComObject(_listener);
                _listener = null;
            }

            if (_meter is not null)
            {
                Marshal.ReleaseComObject(_meter);
                _meter = null;
            }

            _id = null;
        }

        private static T Activate<T>(IMMDevice device)
        {
            Guid iid = typeof(T).GUID;
            device.Activate(&iid, CLSCTX.CLSCTX_ALL, null, out object part);
            return (T)part;
        }
    }

    private void PublishVolumes()
    {
        State = new SoundState(
            State.Output with { Volume = _output.Volume, Muted = _output.Muted },
            State.Input with { Volume = _input.Volume, Muted = _input.Muted });
        Changed?.Invoke();
    }
}
