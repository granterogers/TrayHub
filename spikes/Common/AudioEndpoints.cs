using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;
using Windows.Win32.System.Com;
using Windows.Win32.System.Com.StructuredStorage;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Shell.PropertiesSystem;

namespace TrayHub.Spikes;

public sealed record Endpoint(string Id, EDataFlow Flow, DEVICE_STATE State, string Name, Guid? ContainerId)
{
    public bool IsActive => State == DEVICE_STATE.DEVICE_STATE_ACTIVE;
}

/// <summary>Lists sound endpoints and reads the default ones through the documented Core Audio API.</summary>
public sealed unsafe class AudioEndpoints : IDisposable
{
    // Source: mmdeviceapi.h (SDK 10.0.26100.0), DEVICE_STATEMASK_ALL
    public const DEVICE_STATE AllStates = (DEVICE_STATE)0x0000000F;

    public IMMDeviceEnumerator Enumerator { get; } = (IMMDeviceEnumerator)new MMDeviceEnumerator();

    public List<Endpoint> List(EDataFlow flow, DEVICE_STATE states)
    {
        List<Endpoint> result = [];
        Enumerator.EnumAudioEndpoints(flow, states, out IMMDeviceCollection devices);
        try
        {
            devices.GetCount(out uint count);
            for (uint i = 0; i < count; i++)
            {
                devices.Item(i, out IMMDevice device);
                try
                {
                    result.Add(Describe(device, flow));
                }
                finally
                {
                    SpikeHost.Release(device);
                }
            }
        }
        finally
        {
            SpikeHost.Release(devices);
        }

        return result;
    }

    /// <summary>The default endpoint's ID, or null when that role has no device.</summary>
    public string? DefaultId(EDataFlow flow, ERole role)
    {
        IMMDevice? device = null;
        try
        {
            Enumerator.GetDefaultAudioEndpoint(flow, role, out device);
            return IdOf(device);
        }
        catch (COMException ex) when (ex.HResult == unchecked((int)0x80070490))
        {
            // HRESULT_FROM_WIN32(ERROR_NOT_FOUND). Source: IMMDeviceEnumerator::GetDefaultAudioEndpoint, Microsoft Learn
            return null;
        }
        finally
        {
            SpikeHost.Release(device);
        }
    }

    public void Dispose() => SpikeHost.Release(Enumerator);

    /// <summary>Copies a callee-allocated string and frees the original.</summary>
    public static string TakeString(PWSTR value)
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

    private static string IdOf(IMMDevice device)
    {
        PWSTR id = default;
        device.GetId(&id);
        return TakeString(id);
    }

    private static Endpoint Describe(IMMDevice device, EDataFlow flow)
    {
        DEVICE_STATE state = default;
        device.GetState(&state);

        string name = "(no name)";
        Guid? container = null;
        device.OpenPropertyStore(STGM.STGM_READ, out IPropertyStore store);
        try
        {
            store.GetValue(PInvoke.PKEY_Device_FriendlyName, out PROPVARIANT value);
            if (value.vt == VARENUM.VT_LPWSTR)
            {
                name = value.pwszVal.ToString();
            }

            PInvoke.PropVariantClear(ref value);

            store.GetValue(PInvoke.PKEY_Device_ContainerId, out value);
            if (value.vt == VARENUM.VT_CLSID)
            {
                container = *value.puuid;
            }

            PInvoke.PropVariantClear(ref value);
        }
        finally
        {
            SpikeHost.Release(store);
        }

        return new Endpoint(IdOf(device), flow, state, name, container);
    }
}
