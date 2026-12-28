using TrayHub.Spikes;
using Windows.Win32;
using Windows.Win32.Media.Audio;
using Windows.Win32.Media.KernelStreaming;
using Windows.Win32.System.Com;

/// <summary>How far we got from a sound endpoint towards the driver filter behind it.</summary>
internal sealed record FilterTrace(Endpoint Endpoint, string? FilterId, bool HasKsControl, string Outcome);

internal static unsafe class BluetoothAudioFilter
{
    // Source: ksmedia.h (SDK 10.0.26100.0) lines 1569-1577: KSPROPSETID_BtAudio and KSPROPERTY_BTAUDIO
    private static readonly Guid BtAudioSet = new("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D");
    public const uint OneShotReconnect = 0;
    public const uint OneShotDisconnect = 1;

    // Source: ks.h (SDK 10.0.26100.0), KSPROPERTY_TYPE_GET
    private const uint KsPropertyTypeGet = 0x00000001;

    /// <summary>Follows endpoint -> connector -> connected part -> filter. Sends nothing to the device.</summary>
    public static FilterTrace Trace(AudioEndpoints audio, Endpoint endpoint)
    {
        string step = "open endpoint";
        string? filterId = null;
        List<object> held = [];
        try
        {
            audio.Enumerator.GetDevice(endpoint.Id, out IMMDevice device);
            held.Add(device);

            step = "endpoint topology";
            IDeviceTopology topology = Activate<IDeviceTopology>(device);
            held.Add(topology);

            step = "connector 0";
            topology.GetConnector(0, out IConnector connector);
            held.Add(connector);

            step = "connected connector";
            connector.GetConnectedTo(out IConnector remote);
            held.Add(remote);

            step = "filter topology";
            ((IPart)remote).GetTopologyObject(out IDeviceTopology filterTopology);
            held.Add(filterTopology);

            step = "filter ID";
            filterTopology.GetDeviceId(out var id);
            filterId = AudioEndpoints.TakeString(id);

            step = "IKsControl";
            held.Add(OpenControl(audio, filterId));
            return new FilterTrace(endpoint, filterId, true, "reachable");
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidCastException or ArgumentException or FileNotFoundException)
        {
            return new FilterTrace(endpoint, filterId, false, $"stopped at {step}: {SpikeHost.Hex(ex.HResult)}");
        }
        finally
        {
            held.Reverse();
            held.ForEach(SpikeHost.Release);
        }
    }

    /// <summary>
    /// Sends the one-shot request. Success only means Windows made an attempt.
    /// Source: https://learn.microsoft.com/en-us/windows-hardware/drivers/audio/ksproperty-oneshot-reconnect
    /// </summary>
    public static int Send(AudioEndpoints audio, string filterId, uint property)
    {
        IKsControl? control = null;
        try
        {
            control = OpenControl(audio, filterId);
            KSIDENTIFIER request = default;
            request.Anonymous.Anonymous.Set = BtAudioSet;
            request.Anonymous.Anonymous.Id = property;
            request.Anonymous.Anonymous.Flags = KsPropertyTypeGet;
            control.KsProperty(&request, (uint)sizeof(KSIDENTIFIER), null, 0, out _);
            return 0;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidCastException or ArgumentException or FileNotFoundException)
        {
            return ex.HResult;
        }
        finally
        {
            SpikeHost.Release(control);
        }
    }

    private static IKsControl OpenControl(AudioEndpoints audio, string filterId)
    {
        audio.Enumerator.GetDevice(filterId, out IMMDevice filter);
        try
        {
            return Activate<IKsControl>(filter);
        }
        finally
        {
            SpikeHost.Release(filter);
        }
    }

    private static T Activate<T>(IMMDevice device) where T : class
    {
        Guid iid = typeof(T).GUID;
        device.Activate(&iid, CLSCTX.CLSCTX_ALL, null, out object result);
        return (T)result;
    }
}
