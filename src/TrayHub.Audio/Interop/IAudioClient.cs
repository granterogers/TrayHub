using System.Runtime.InteropServices;

namespace TrayHub.Audio;

/// <summary>
/// Source: Audioclient.h, Windows SDK 10.0.26100.0. Methods that are not used are kept, without parameters, to hold their places.
/// </summary>
[ComImport]
[Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioClient
{
    // Source: AudioSessionTypes.h
    public const int AUDCLNT_SHAREMODE_SHARED = 0;
    public const uint AUDCLNT_STREAMFLAGS_NOPERSIST = 0x00080000;

    void Initialize(int shareMode, uint streamFlags, long bufferDuration, long periodicity, nint format, nint audioSessionGuid);
    void GetBufferSize();
    void GetStreamLatency();
    void GetCurrentPadding();
    void IsFormatSupported();
    nint GetMixFormat();
    void GetDevicePeriod();
    void Start();
    void Stop();
}
