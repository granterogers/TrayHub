using Windows.Win32.Foundation;

namespace TrayHub.Audio;

internal static class EndpointKeys
{
    // Source: functiondiscoverykeys_devpkey.h (SDK 10.0.26100.0), PKEY_Device_ContainerId
    public static readonly PROPERTYKEY ContainerId = new() { fmtid = new("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), pid = 2 };

    // Source: mmdeviceapi.h (SDK 10.0.26100.0), PKEY_AudioEndpoint_FormFactor
    public static readonly PROPERTYKEY FormFactor = new() { fmtid = new("1da5d803-d492-4edd-8c23-e0c0ffee7f0e"), pid = 0 };

    // Source: mmdeviceapi.h (SDK 10.0.26100.0), EndpointFormFactor. Bluetooth headsets use this for the
    // hands-free half and Headphones (3) for the full-quality one.
    public const uint Headset = 5;
}
