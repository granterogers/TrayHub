using System.Runtime.InteropServices;

namespace Windows.Win32;

internal static partial class PInvoke
{
    /// <summary>Reads a saved profile as XML. Free the result with WlanFreeMemory.</summary>
    // Source: wlanapi.h, Windows SDK 10.0.26100.0
    // https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlangetprofile
    [DllImport("wlanapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    internal static extern unsafe uint WlanGetProfile(SafeHandle hClientHandle, in Guid pInterfaceGuid, string strProfileName,
        void* pReserved, out char* pstrProfileXml, uint* pdwFlags, uint* pdwGrantedAccess);
}
