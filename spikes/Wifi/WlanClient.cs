using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.NetworkManagement.WiFi;

internal sealed record Network(string Ssid, byte[] SsidBytes, string ProfileName, uint Quality, bool Secured,
                               DOT11_AUTH_ALGORITHM Auth, bool Connected);

internal sealed record WlanEvent(WLAN_NOTIFICATION_ACM Code, string? Profile, uint Reason);

/// <summary>Thin wrapper over wlanapi.dll. Methods return raw Win32 codes so the spike can report them exactly.</summary>
internal sealed unsafe class WlanClient : IDisposable
{
    private readonly SafeHandle _handle;
    private readonly WLAN_NOTIFICATION_CALLBACK _callback;   // Held so it is not collected while Windows can still call it.
    private readonly BlockingCollection<WlanEvent> _events = [];

    public WlanClient()
    {
        // Source: https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanopenhandle (version 2 = Vista and later)
        Check(PInvoke.WlanOpenHandle(2, out _, out WlanCloseHandleSafeHandle handle), "WlanOpenHandle");
        _handle = handle;
        _callback = OnNotification;
        Check(PInvoke.WlanRegisterNotification(_handle, WLAN_NOTIFICATION_SOURCES.WLAN_NOTIFICATION_SOURCE_ACM, false, _callback, null),
              "WlanRegisterNotification");
        Interface = FindInterface();
    }

    public Guid Interface { get; }

    public uint Scan() => PInvoke.WlanScan(_handle, Interface, null, null);

    public uint Networks(out List<Network> networks)
    {
        networks = [];
        WLAN_AVAILABLE_NETWORK_LIST* list = null;
        uint error = PInvoke.WlanGetAvailableNetworkList(_handle, Interface, 0, out list);
        if (error != 0)
        {
            return error;
        }

        try
        {
            foreach (ref readonly WLAN_AVAILABLE_NETWORK n in list->Network.AsSpan((int)list->dwNumberOfItems))
            {
                byte[] ssid = SsidBytes(n.dot11Ssid);
                networks.Add(new Network(Encoding.UTF8.GetString(ssid), ssid, n.strProfileName.ToString(), n.wlanSignalQuality,
                    n.bSecurityEnabled, n.dot11DefaultAuthAlgorithm, (n.dwFlags & PInvoke.WLAN_AVAILABLE_NETWORK_CONNECTED) != 0));
            }
        }
        finally
        {
            PInvoke.WlanFreeMemory(list);
        }

        return 0;
    }

    public uint Profiles(out List<string> names)
    {
        names = [];
        WLAN_PROFILE_INFO_LIST* list = null;
        uint error = PInvoke.WlanGetProfileList(_handle, Interface, out list);
        if (error != 0)
        {
            return error;
        }

        try
        {
            foreach (ref readonly WLAN_PROFILE_INFO p in list->ProfileInfo.AsSpan((int)list->dwNumberOfItems))
            {
                names.Add(p.strProfileName.ToString());
            }
        }
        finally
        {
            PInvoke.WlanFreeMemory(list);
        }

        return 0;
    }

    /// <summary>Reads a saved profile. Never asks for the plain-text key.</summary>
    public uint ProfileXml(string name, out string xml)
    {
        uint error = PInvoke.WlanGetProfile(_handle, Interface, name, out PWSTR raw);
        xml = error == 0 ? raw.ToString() : "";
        if (error == 0)
        {
            PInvoke.WlanFreeMemory(raw.Value);
        }

        return error;
    }

    /// <summary>The call behind "which network am I on"; one of those that needs location consent.</summary>
    public uint QueryCurrentConnection()
    {
        void* data = null;
        uint error = PInvoke.WlanQueryInterface(_handle, Interface, WLAN_INTF_OPCODE.wlan_intf_opcode_current_connection, out _, out data);
        if (error == 0)
        {
            PInvoke.WlanFreeMemory(data);
        }

        return error;
    }

    /// <summary>Saves a profile without ever overwriting: Windows returns ERROR_ALREADY_EXISTS instead.</summary>
    public uint CreateProfile(string xml, bool perUser, out uint reason) =>
        PInvoke.WlanSetProfile(_handle, Interface, perUser ? PInvoke.WLAN_PROFILE_USER : 0, xml, null, false, out reason);

    public uint DeleteProfile(string name) => PInvoke.WlanDeleteProfile(_handle, Interface, name);

    public uint Connect(string profile, bool hidden)
    {
        fixed (char* name = profile)
        {
            WLAN_CONNECTION_PARAMETERS parameters = new()
            {
                wlanConnectionMode = WLAN_CONNECTION_MODE.wlan_connection_mode_profile,
                strProfile = name,
                dot11BssType = DOT11_BSS_TYPE.dot11_BSS_type_infrastructure,
                dwFlags = hidden ? PInvoke.WLAN_CONNECTION_HIDDEN_NETWORK : 0,
            };
            return PInvoke.WlanConnect(_handle, Interface, parameters);
        }
    }

    public uint Disconnect() => PInvoke.WlanDisconnect(_handle, Interface);

    public void ClearEvents()
    {
        while (_events.TryTake(out _))
        {
        }
    }

    /// <summary>Waits for the first matching notification, or returns null at the timeout.</summary>
    public WlanEvent? WaitFor(TimeSpan timeout, Func<WlanEvent, bool> match)
    {
        long end = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
        while (end - Environment.TickCount64 is > 0 and long left)
        {
            if (_events.TryTake(out WlanEvent? e, (int)left) && match(e))
            {
                return e;
            }
        }

        return null;
    }

    public static string Describe(uint error) => error == 0 ? "OK" : $"{error} ({new Win32Exception((int)error).Message})";

    public static string Reason(uint reason)
    {
        char* buffer = stackalloc char[512];
        return PInvoke.WlanReasonCodeToString(reason, 512, new PWSTR(buffer)) == 0 ? $"{reason}: {new string(buffer)}" : $"{reason}";
    }

    // Closing the handle also cancels the notification registration and waits for running callbacks.
    // Source: https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanclosehandle
    public void Dispose()
    {
        _handle.Dispose();
        GC.KeepAlive(_callback);
    }

    private static byte[] SsidBytes(DOT11_SSID ssid) => new ReadOnlySpan<byte>(&ssid.ucSSID, (int)ssid.uSSIDLength).ToArray();

    private static void Check(uint error, string call)
    {
        if (error != 0)
        {
            throw new Win32Exception((int)error, $"{call} failed: {Describe(error)}");
        }
    }

    private Guid FindInterface()
    {
        WLAN_INTERFACE_INFO_LIST* list = null;
        Check(PInvoke.WlanEnumInterfaces(_handle, out list), "WlanEnumInterfaces");
        try
        {
            Guid? first = null;
            foreach (ref readonly WLAN_INTERFACE_INFO i in list->InterfaceInfo.AsSpan((int)list->dwNumberOfItems))
            {
                if (i.isState == WLAN_INTERFACE_STATE.wlan_interface_state_connected)
                {
                    return i.InterfaceGuid;
                }

                first ??= i.InterfaceGuid;
            }

            return first ?? throw new InvalidOperationException("No Wi-Fi adapter was found.");
        }
        finally
        {
            PInvoke.WlanFreeMemory(list);
        }
    }

    private void OnNotification(L2_NOTIFICATION_DATA* data, void* context)
    {
        WLAN_NOTIFICATION_ACM code = (WLAN_NOTIFICATION_ACM)data->NotificationCode;
        bool hasConnection = code is WLAN_NOTIFICATION_ACM.wlan_notification_acm_connection_start
            or WLAN_NOTIFICATION_ACM.wlan_notification_acm_connection_complete
            or WLAN_NOTIFICATION_ACM.wlan_notification_acm_connection_attempt_fail
            or WLAN_NOTIFICATION_ACM.wlan_notification_acm_disconnecting
            or WLAN_NOTIFICATION_ACM.wlan_notification_acm_disconnected;
        if (hasConnection && data->pData != null)
        {
            WLAN_CONNECTION_NOTIFICATION_DATA* c = (WLAN_CONNECTION_NOTIFICATION_DATA*)data->pData;
            _events.Add(new WlanEvent(code, c->strProfileName.ToString(), c->wlanReasonCode));
        }
        else
        {
            _events.Add(new WlanEvent(code, null, 0));
        }
    }
}
