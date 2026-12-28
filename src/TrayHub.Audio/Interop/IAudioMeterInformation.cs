using System.Runtime.InteropServices;

namespace TrayHub.Audio;

/// <summary>Source: endpointvolume.h, Windows SDK 10.0.26100.0</summary>
[ComImport]
[Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioMeterInformation
{
    float GetPeakValue();
}
