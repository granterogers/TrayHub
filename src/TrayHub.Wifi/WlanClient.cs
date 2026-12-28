using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;
using TrayHub.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.NetworkManagement.WiFi;

namespace TrayHub.Wifi;

internal enum WlanEventKind { ScanComplete, ScanFailed, ConnectionComplete, Disconnected, ListChanged, InterfaceChanged }

internal sealed record WlanEvent(WlanEventKind Kind, string? Profile = null, uint Reason = 0);

/// <summary>Thin wrapper over wlanapi.dll. Methods return raw Win32 codes; WifiService turns them into words.</summary>
internal sealed unsafe class WlanClient : IDisposable
{
    private readonly SafeHandle _handle;
    private readonly WLAN_NOTIFICATION_CALLBACK _callback;   // Held so it is not collected while Windows can still call it.
    private readonly Action<WlanEvent> _onEvent;

    private WlanClient(SafeHandle handle, Action<WlanEvent> onEvent)
    {
        _handle = handle;
        _onEvent = onEvent;
        _callback = OnNotification;
    }

    public Guid Interface { get; private set; }

    /// <summary>Opens the Wi-Fi service, or returns null when it is stopped.</summary>
    public static WlanClient? TryOpen(Action<WlanEvent> onEvent, out uint error)
    {
        // Version 2 is Windows Vista and later. Source: https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanopenhandle
        error = PInvoke.WlanOpenHandle(2, out _, out WlanCloseHandleSafeHandle handle);
        if (error != 0)
        {
            handle.Dispose();
            return null;
        }

        WlanClient client = new(handle, onEvent);
        error = PInvoke.WlanRegisterNotification(handle, WLAN_NOTIFICATION_SOURCES.WLAN_NOTIFICATION_SOURCE_ACM, false, client._callback, null);
        if (error != 0)
        {
            client.Dispose();
            return null;
        }

        return client;
    }

    /// <summary>Chooses the connected adapter, or else the first one. Returns false when there is none.</summary>
    public bool FindInterface()
    {
        WLAN_INTERFACE_INFO_LIST* list = null;
        if (PInvoke.WlanEnumInterfaces(_handle, out list) != 0)
        {
            return false;
        }

        try
        {
            Guid? chosen = null;
            foreach (ref readonly WLAN_INTERFACE_INFO i in list->InterfaceInfo.AsSpan((int)list->dwNumberOfItems))
            {
                if (chosen is null || i.isState == WLAN_INTERFACE_STATE.wlan_interface_state_connected)
                {
                    chosen = i.InterfaceGuid;
                }
            }

            Interface = chosen ?? Guid.Empty;
            return chosen is not null;
        }
        finally
        {
            PInvoke.WlanFreeMemory(list);
        }
    }

    public uint Scan() => PInvoke.WlanScan(_handle, Interface, null, null);

    public uint Networks(out List<WifiNetwork> networks)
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
                DOT11_SSID ssid = n.dot11Ssid;
                string name = Encoding.UTF8.GetString((byte*)&ssid.ucSSID, (int)ssid.uSSIDLength);
                string profile = n.strProfileName.ToString();
                networks.Add(new WifiNetwork(name, profile.Length > 0 ? profile : null, Security(n), (int)n.wlanSignalQuality,
                    (n.dwFlags & PInvoke.WLAN_AVAILABLE_NETWORK_CONNECTED) != 0));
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

    /// <summary>Whether Windows joins this saved network by itself. Any password in the profile stays encrypted and is not read.</summary>
    public bool ConnectsAutomatically(string profile)
    {
        PWSTR xml = default;
        try
        {
            // Source: https://learn.microsoft.com/en-us/windows/win32/nativewifi/wlan-profileschema-connectionmode-wlanprofile-element
            return PInvoke.WlanGetProfile(_handle, Interface, profile, out xml, null, null) == 0
                && XElement.Parse(xml.ToString()).Elements().FirstOrDefault(e => e.Name.LocalName == "connectionMode")?.Value == "auto";
        }
        finally
        {
            PInvoke.WlanFreeMemory(xml.Value);
        }
    }

    /// <summary>
    /// Saves a new profile. Overwrite is always false, so Windows itself returns ERROR_ALREADY_EXISTS
    /// instead of ever replacing a saved network.
    /// </summary>
    public uint CreateProfile(string xml)
    {
        uint error = PInvoke.WlanSetProfile(_handle, Interface, 0, xml, null, false, out _);
        return error == WifiErrors.AccessDenied
            ? PInvoke.WlanSetProfile(_handle, Interface, PInvoke.WLAN_PROFILE_USER, xml, null, false, out _)
            : error;
    }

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

    // Closing the handle also cancels the notification registration.
    // Source: https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanclosehandle
    public void Dispose()
    {
        _handle.Dispose();
        GC.KeepAlive(_callback);
    }

    private static WifiSecurity Security(in WLAN_AVAILABLE_NETWORK n) => n.dot11DefaultAuthAlgorithm switch
    {
        DOT11_AUTH_ALGORITHM.DOT11_AUTH_ALGO_80211_OPEN => n.bSecurityEnabled ? WifiSecurity.Unsupported : WifiSecurity.Open,
        DOT11_AUTH_ALGORITHM.DOT11_AUTH_ALGO_OWE => WifiSecurity.EnhancedOpen,
        DOT11_AUTH_ALGORITHM.DOT11_AUTH_ALGO_RSNA_PSK => WifiSecurity.Wpa2Personal,
        DOT11_AUTH_ALGORITHM.DOT11_AUTH_ALGO_WPA3_SAE => WifiSecurity.Wpa3Personal,
        DOT11_AUTH_ALGORITHM.DOT11_AUTH_ALGO_WPA or DOT11_AUTH_ALGORITHM.DOT11_AUTH_ALGO_RSNA
            or DOT11_AUTH_ALGORITHM.DOT11_AUTH_ALGO_WPA3 or DOT11_AUTH_ALGORITHM.DOT11_AUTH_ALGO_WPA3_ENT => WifiSecurity.Enterprise,
        _ => WifiSecurity.Unsupported,
    };

    private void OnNotification(L2_NOTIFICATION_DATA* data, void* context)
    {
        WlanEventKind? kind = (WLAN_NOTIFICATION_ACM)data->NotificationCode switch
        {
            WLAN_NOTIFICATION_ACM.wlan_notification_acm_scan_complete => WlanEventKind.ScanComplete,
            WLAN_NOTIFICATION_ACM.wlan_notification_acm_scan_fail => WlanEventKind.ScanFailed,
            WLAN_NOTIFICATION_ACM.wlan_notification_acm_connection_complete => WlanEventKind.ConnectionComplete,
            WLAN_NOTIFICATION_ACM.wlan_notification_acm_disconnected => WlanEventKind.Disconnected,
            WLAN_NOTIFICATION_ACM.wlan_notification_acm_scan_list_refresh
                or WLAN_NOTIFICATION_ACM.wlan_notification_acm_profile_change => WlanEventKind.ListChanged,
            WLAN_NOTIFICATION_ACM.wlan_notification_acm_interface_arrival
                or WLAN_NOTIFICATION_ACM.wlan_notification_acm_interface_removal => WlanEventKind.InterfaceChanged,
            _ => null,
        };
        if (kind is null)
        {
            return;
        }

        if (kind == WlanEventKind.ConnectionComplete && data->pData != null)
        {
            // Failures arrive here too, with a non-zero reason.
            WLAN_CONNECTION_NOTIFICATION_DATA* c = (WLAN_CONNECTION_NOTIFICATION_DATA*)data->pData;
            _onEvent(new WlanEvent(kind.Value, c->strProfileName.ToString(), c->wlanReasonCode));
        }
        else
        {
            _onEvent(new WlanEvent(kind.Value));
        }
    }
}
