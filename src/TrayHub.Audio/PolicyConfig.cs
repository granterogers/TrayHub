using System.Runtime.InteropServices;
using Windows.Win32.Media.Audio;

namespace TrayHub.Audio;

// UNDOCUMENTED. Everything that depends on IPolicyConfig stays in this file, so it is easy to
// replace if a Windows update breaks it.
//
// Source: IID, CLSID and method order agree in two independent open-source projects (checked 2026-12-28):
//   https://github.com/File-New-Project/EarTrumpet
//   https://github.com/frgnca/AudioDeviceCmdlets/blob/master/SOURCE/IPolicyConfig.cs
// SetDefaultEndpoint is the 11th method after IUnknown. No code was copied.
[ComImport]
[Guid("F8679F50-850A-41CF-9C72-430F290290C8")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPolicyConfig
{
    // Ten methods we never call. They only hold their places in the vtable.
    void Slot01();
    void Slot02();
    void Slot03();
    void Slot04();
    void Slot05();
    void Slot06();
    void Slot07();
    void Slot08();
    void Slot09();
    void Slot10();

    [PreserveSig]
    int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string deviceId, ERole role);
}

[ComImport]
[Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
internal class PolicyConfigClient;

internal static class DefaultDeviceSwitcher
{
    /// <summary>Asks Windows to change the default. Returns the HRESULT; the caller must read the default back.</summary>
    public static int SetDefault(string endpointId, ERole role)
    {
        object client = new PolicyConfigClient();
        try
        {
            return ((IPolicyConfig)client).SetDefaultEndpoint(endpointId, role);
        }
        finally
        {
            Marshal.ReleaseComObject(client);
        }
    }
}
