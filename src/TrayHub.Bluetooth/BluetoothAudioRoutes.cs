using System.Runtime.InteropServices;
using TrayHub.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;
using Windows.Win32.Media.KernelStreaming;
using Windows.Win32.System.Com;
using Windows.Win32.System.Com.StructuredStorage;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Shell.PropertiesSystem;

namespace TrayHub.Bluetooth;

internal sealed record AudioRoute(string EndpointId, Guid ContainerId, bool IsOutput, bool IsActive);

/// <summary>Finds the driver filter behind each Bluetooth sound endpoint and asks it to connect or disconnect.</summary>
internal sealed unsafe class BluetoothAudioRoutes : IDisposable
{
    // Source: ksmedia.h (SDK 10.0.26100.0), KSPROPSETID_BtAudio and KSPROPERTY_BTAUDIO
    private static readonly Guid BtAudioSet = new("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D");
    private const uint OneShotReconnect = 0;
    private const uint OneShotDisconnect = 1;

    // Source: ks.h (SDK 10.0.26100.0), KSPROPERTY_TYPE_GET
    private const uint KsPropertyTypeGet = 0x00000001;

    // Source: mmdeviceapi.h (SDK 10.0.26100.0), DEVICE_STATEMASK_ALL. Disconnected headsets are
    // "unplugged", or "not present" where the PC offloads Bluetooth sound to its own audio chip.
    private const DEVICE_STATE AllStates = (DEVICE_STATE)0x0000000F;

    // Windows shares one enumerator object per process. Creating it by class ID, not through a generated class, lets the sound and Bluetooth projects both use it.

    private readonly IMMDeviceEnumerator _enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(typeof(MMDeviceEnumerator).GUID)!)!;

    /// <summary>Every sound endpoint in any state, with the physical device it belongs to.</summary>
    public List<AudioRoute> List()
    {
        List<AudioRoute> routes = [];
        foreach (EDataFlow flow in (ReadOnlySpan<EDataFlow>)[EDataFlow.eRender, EDataFlow.eCapture])
        {
            _enumerator.EnumAudioEndpoints(flow, AllStates, out IMMDeviceCollection collection);
            try
            {
                collection.GetCount(out uint count);
                for (uint i = 0; i < count; i++)
                {
                    collection.Item(i, out IMMDevice device);
                    try
                    {
                        if (ContainerOf(device) is Guid container)
                        {
                            DEVICE_STATE state = default;
                            device.GetState(&state);
                            PWSTR id = default;
                            device.GetId(&id);
                            routes.Add(new AudioRoute(TakeString(id), container, flow == EDataFlow.eRender, state == DEVICE_STATE.DEVICE_STATE_ACTIVE));
                        }
                    }
                    catch (COMException)
                    {
                        // The endpoint vanished while being read.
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
        }

        return routes;
    }

    /// <summary>
    /// Sends the request to every filter behind the device and returns how many accepted it.
    /// Accepting only means Windows made an attempt.
    /// Source: https://learn.microsoft.com/en-us/windows-hardware/drivers/audio/ksproperty-oneshot-reconnect
    /// </summary>
    public int Send(Guid container, bool connect)
    {
        HashSet<string> filters = new(StringComparer.OrdinalIgnoreCase);
        foreach (AudioRoute route in List().Where(r => r.ContainerId == container))
        {
            try
            {
                filters.Add(FilterBehind(route.EndpointId));
            }
            catch (Exception ex) when (IsDeviceError(ex))
            {
                Log.Error("Bluetooth", "No driver filter behind an endpoint", ex.HResult);
            }
        }

        int accepted = 0;
        foreach (string filter in filters)
        {
            try
            {
                Request(filter, connect ? OneShotReconnect : OneShotDisconnect);
                accepted++;
            }
            catch (Exception ex) when (IsDeviceError(ex))
            {
                Log.Error("Bluetooth", connect ? "Connect request refused" : "Disconnect request refused", ex.HResult);
            }
        }

        return accepted;
    }

    public void Dispose() => Marshal.ReleaseComObject(_enumerator);

    private static bool IsDeviceError(Exception ex) => ex is COMException or InvalidCastException or ArgumentException or FileNotFoundException;

    private static string TakeString(PWSTR value)
    {
        try
        {
            return value.ToString();
        }
        finally
        {
            Marshal.FreeCoTaskMem((nint)value.Value);
        }
    }

    private static Guid? ContainerOf(IMMDevice device)
    {
        device.OpenPropertyStore(STGM.STGM_READ, out IPropertyStore store);
        try
        {
            store.GetValue(PInvoke.PKEY_Device_ContainerId, out PROPVARIANT value);
            Guid? container = value.vt == VARENUM.VT_CLSID ? *value.puuid : null;
            PInvoke.PropVariantClear(ref value);
            return container;
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }

    // Endpoint -> its topology -> connector 0 -> the connector it is wired to -> that part's topology -> filter ID.
    private string FilterBehind(string endpointId)
    {
        Stack<object> held = new();
        try
        {
            _enumerator.GetDevice(endpointId, out IMMDevice device);
            held.Push(device);
            IDeviceTopology topology = Activate<IDeviceTopology>(device);
            held.Push(topology);
            topology.GetConnector(0, out IConnector connector);
            held.Push(connector);
            connector.GetConnectedTo(out IConnector remote);
            held.Push(remote);
            ((IPart)remote).GetTopologyObject(out IDeviceTopology filterTopology);
            held.Push(filterTopology);
            filterTopology.GetDeviceId(out PWSTR id);
            return TakeString(id);
        }
        finally
        {
            while (held.TryPop(out object? com))
            {
                Marshal.ReleaseComObject(com);
            }
        }
    }

    private void Request(string filterId, uint property)
    {
        _enumerator.GetDevice(filterId, out IMMDevice filter);
        try
        {
            IKsControl control = Activate<IKsControl>(filter);
            try
            {
                KSIDENTIFIER request = default;
                request.Anonymous.Anonymous.Set = BtAudioSet;
                request.Anonymous.Anonymous.Id = property;
                request.Anonymous.Anonymous.Flags = KsPropertyTypeGet;
                control.KsProperty(&request, (uint)sizeof(KSIDENTIFIER), null, 0, out _);
            }
            finally
            {
                Marshal.ReleaseComObject(control);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(filter);
        }
    }

    private static T Activate<T>(IMMDevice device) where T : class
    {
        Guid iid = typeof(T).GUID;
        device.Activate(&iid, CLSCTX.CLSCTX_ALL, null, out object result);
        return (T)result;
    }
}
