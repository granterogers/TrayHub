using System.Runtime.InteropServices;

namespace TrayHub.Audio;

// Each lists its methods in vtable order, up to the last one used. Those not used have no parameters here and must not be called.
// Source: audiopolicy.h and audiosessiontypes.h, Windows SDK 10.0.26100.0

internal enum AudioSessionState { Inactive = 0, Active = 1, Expired = 2 }

[ComImport]
[Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionManager2
{
    void GetAudioSessionControl();

    void GetSimpleAudioVolume();

    IAudioSessionEnumerator GetSessionEnumerator();
}

[ComImport]
[Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionEnumerator
{
    int GetCount();

    [return: MarshalAs(UnmanagedType.IUnknown)]
    object GetSession(int index);
}

[ComImport]
[Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionControl2
{
    AudioSessionState GetState();

    void GetDisplayName();

    void SetDisplayName();

    void GetIconPath();

    void SetIconPath();

    void GetGroupingParam();

    void SetGroupingParam();

    void RegisterAudioSessionNotification();

    void UnregisterAudioSessionNotification();

    void GetSessionIdentifier();

    void GetSessionInstanceIdentifier();

    /// <returns>A success code other than S_OK means the session spans several processes, which is fine here.</returns>
    [PreserveSig]
    int GetProcessId(out uint process);
}
