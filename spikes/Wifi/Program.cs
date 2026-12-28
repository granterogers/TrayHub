using System.Text;
using System.Xml.Linq;
using TrayHub.Spikes;
using Windows.Networking.Connectivity;
using Windows.Win32.NetworkManagement.WiFi;

SpikeHost.Banner("Wi-Fi spike");
const uint AccessDenied = 5;      // Source: winerror.h, ERROR_ACCESS_DENIED
const uint AlreadyExists = 183;   // Source: winerror.h, ERROR_ALREADY_EXISTS
using WlanClient wlan = new();
bool showNames = !SpikeHost.Has(args, "--quiet");

switch (args.FirstOrDefault())
{
    case "profiles":
        return Profiles();
    case "scan":
        return Scan();
    case "location":
        return Location();
    case "test":
        return Test();
    default:
        Console.WriteLine("""
            profiles [--quiet]                  List saved networks (changes nothing)
            scan [--quiet]                      Scan and list nearby networks (changes nothing)
            location                            Report which calls Windows allows with the current location setting
            test --ssid <name> [--hidden] --go  New network, saved network, disconnect and forget, then return to your network
            """);
        return 2;
}

int Profiles()
{
    uint error = wlan.Profiles(out List<string> names);
    Console.WriteLine($"WlanGetProfileList: {WlanClient.Describe(error)}, {names.Count} saved networks");
    HashSet<string> namespaces = [];
    foreach (string name in names)
    {
        if (showNames)
        {
            Console.WriteLine($"  {name}");
        }

        if (wlan.ProfileXml(name, out string xml) == 0)
        {
            namespaces.Add(XDocument.Parse(xml).Root!.Name.NamespaceName);
        }
    }

    Console.WriteLine($"Profile namespace used by Windows: {string.Join(", ", namespaces)}");
    return error == 0 ? 0 : 1;
}

int Scan()
{
    wlan.ClearEvents();
    uint error = wlan.Scan();
    Console.WriteLine($"WlanScan: {WlanClient.Describe(error)}");
    if (error == AccessDenied)
    {
        Console.WriteLine("DENIED CASE DETECTED: Windows is blocking scans because location access is off.");
        return 1;
    }

    // Drivers must finish within 4 seconds. Source: https://learn.microsoft.com/en-us/windows/win32/api/wlanapi/nf-wlanapi-wlanscan
    WlanEvent? done = wlan.WaitFor(TimeSpan.FromSeconds(6), e => e.Code is WLAN_NOTIFICATION_ACM.wlan_notification_acm_scan_complete
                                                                       or WLAN_NOTIFICATION_ACM.wlan_notification_acm_scan_fail);
    Console.WriteLine($"Scan result: {done?.Code.ToString() ?? "no notification within 6 s"}");
    error = wlan.Networks(out List<Network> networks);
    Console.WriteLine($"WlanGetAvailableNetworkList: {WlanClient.Describe(error)}, {networks.Count} entries");
    foreach (Network n in networks.OrderByDescending(n => n.Quality))
    {
        string name = !showNames ? "(name withheld)" : n.Ssid.Length == 0 ? "(hidden)" : n.Ssid;
        Console.WriteLine($"  {n.Quality,3}%  {n.Auth,-32} {(n.ProfileName.Length > 0 ? "saved" : "     ")}  {(n.Connected ? "connected" : "         ")}  {name}");
    }

    return error == 0 ? 0 : 1;
}

int Location()
{
    // WlanSetProfile and WlanConnect are covered by "test", because they change something.
    Console.WriteLine($"WlanScan                                  {WlanClient.Describe(wlan.Scan())}");
    Console.WriteLine($"WlanGetAvailableNetworkList               {WlanClient.Describe(wlan.Networks(out _))}");
    Console.WriteLine($"WlanQueryInterface (current connection)   {WlanClient.Describe(wlan.QueryCurrentConnection())}");
    Console.WriteLine($"WlanGetProfileList                        {WlanClient.Describe(wlan.Profiles(out _))}");
    Console.WriteLine($"GetConnectedSsid (WinRT)                  {(CurrentProfile() is null ? "no name returned" : "OK, name returned")}");
    return 0;
}

int Test()
{
    string? ssid = SpikeHost.Option(args, "--ssid");
    if (ssid is null)
    {
        Console.WriteLine("Name the test network with --ssid. It must be one you are happy to have forgotten.");
        return 2;
    }

    if (!SpikeHost.Confirmed(args, "drop your Wi-Fi for up to two minutes, forget the test network, then reconnect your current network."))
    {
        return 2;
    }

    string? original = CurrentProfile();
    uint error = wlan.Profiles(out List<string> saved);
    if (error != 0 || original is null || !saved.Contains(original))
    {
        Console.WriteLine("Your current network is not a saved one that I can return to. Nothing was changed.");
        return 2;
    }

    if (saved.Contains(ssid))
    {
        Console.WriteLine("That network is already saved, and this test never touches existing profiles. Nothing was changed.");
        return 2;
    }

    bool hidden = SpikeHost.Has(args, "--hidden");
    byte[] ssidBytes = Encoding.UTF8.GetBytes(ssid);
    if (ssidBytes.Length > 32)
    {
        Console.WriteLine("A network name can be at most 32 bytes. Nothing was changed.");
        return 2;
    }

    WifiSecurity? security = ChooseSecurity(ssidBytes);
    if (security is null)
    {
        return 2;
    }

    string? password = security == WifiSecurity.Open ? null : ReadPassword();
    if (security != WifiSecurity.Open && password is not { Length: >= 8 and <= 63 })
    {
        Console.WriteLine("The password must be 8 to 63 characters. Nothing was changed.");
        return 2;
    }

    // Ctrl+C asks the test to stop after the current step, so the clean-up below still runs.
    bool stop = false;
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop = true; };

    bool created = false;
    bool passed = true;
    try
    {
        string xml = WlanProfileXml.Build(ssid, ssidBytes, security.Value, password, hidden);
        bool perUser = false;
        error = wlan.CreateProfile(xml, perUser, out uint reason);
        if (error == AccessDenied)
        {
            Console.WriteLine("  An all-users profile was refused, so trying one for this user only.");
            perUser = true;
            error = wlan.CreateProfile(xml, perUser, out reason);
        }

        created = error == 0;
        Step($"save new profile ({(perUser ? "this user" : "all users")})", created,
             error == AlreadyExists ? "already exists, left alone" : $"{WlanClient.Describe(error)}{(reason != 0 ? $", reason {WlanClient.Reason(reason)}" : "")}");

        if (created && !stop)
        {
            Step("connect to new network", Connect(ssid, hidden, out string detail), detail);
        }

        if (passed && !stop)
        {
            Step("disconnect", Disconnect(out string detail), detail);
        }

        if (passed && !stop)
        {
            Step("connect to it again as a saved network", Connect(ssid, hidden, out string detail), detail);
        }
    }
    finally
    {
        if (created)
        {
            error = wlan.DeleteProfile(ssid);
            wlan.Profiles(out List<string> after);
            Step("forget test network", error == 0 && !after.Contains(ssid), WlanClient.Describe(error));
        }

        bool back = false;
        string detail = "";
        for (int attempt = 0; attempt < 3 && !back; attempt++)
        {
            back = Connect(original, false, out detail);
        }

        Step("return to your original network", back, detail);
        if (!back)
        {
            Console.WriteLine("  Please reconnect from Quick Settings. Your saved network has not been changed.");
        }
    }

    Console.WriteLine();
    Console.WriteLine(stop ? "STOPPED EARLY" : passed ? "PASS" : "FAIL");
    return passed && !stop ? 0 : 1;

    void Step(string name, bool ok, string detail)
    {
        passed &= ok;
        Console.WriteLine($"  {(ok ? "ok  " : "FAIL")}  {name}: {detail}");
    }
}

WifiSecurity? ChooseSecurity(byte[] ssid)
{
    if (SpikeHost.Option(args, "--security") is string stated)
    {
        if (Enum.TryParse(stated, true, out WifiSecurity parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        Console.WriteLine("--security must be Open, Wpa2Personal or Wpa3Personal.");
        return null;
    }

    wlan.ClearEvents();
    wlan.Scan();
    wlan.WaitFor(TimeSpan.FromSeconds(6), e => e.Code == WLAN_NOTIFICATION_ACM.wlan_notification_acm_scan_complete);
    wlan.Networks(out List<Network> networks);
    Network? match = networks.FirstOrDefault(n => n.SsidBytes.AsSpan().SequenceEqual(ssid));
    WifiSecurity? security = match?.Auth switch
    {
        DOT11_AUTH_ALGORITHM.DOT11_AUTH_ALGO_80211_OPEN when !match.Secured => WifiSecurity.Open,
        DOT11_AUTH_ALGORITHM.DOT11_AUTH_ALGO_RSNA_PSK => WifiSecurity.Wpa2Personal,
        DOT11_AUTH_ALGORITHM.DOT11_AUTH_ALGO_WPA3_SAE => WifiSecurity.Wpa3Personal,
        _ => null,
    };
    if (security is null)
    {
        Console.WriteLine(match is null
            ? "I can't see that network. If it is hidden or location is off, add --security Wpa2Personal (or Open, Wpa3Personal)."
            : $"This test doesn't support {match.Auth}. Nothing was changed.");
    }

    return security;
}

bool Connect(string profile, bool hidden, out string detail)
{
    wlan.ClearEvents();
    long started = Environment.TickCount64;
    uint error = wlan.Connect(profile, hidden);
    if (error != 0)
    {
        detail = $"WlanConnect: {WlanClient.Describe(error)}";
        return false;
    }

    // connection_complete also arrives for failures, with a non-zero reason code.
    WlanEvent? result = wlan.WaitFor(TimeSpan.FromSeconds(30), e =>
        e.Code == WLAN_NOTIFICATION_ACM.wlan_notification_acm_connection_complete && e.Profile == profile);
    detail = result is null ? "no result within 30 s"
        : result.Reason != 0 ? $"reason {WlanClient.Reason(result.Reason)}"
        : $"connected in {(Environment.TickCount64 - started) / 1000.0:F1} s";
    return result?.Reason == 0;
}

bool Disconnect(out string detail)
{
    wlan.ClearEvents();
    uint error = wlan.Disconnect();
    WlanEvent? result = error != 0 ? null : wlan.WaitFor(TimeSpan.FromSeconds(10), e => e.Code == WLAN_NOTIFICATION_ACM.wlan_notification_acm_disconnected);
    detail = error != 0 ? WlanClient.Describe(error) : result is null ? "no confirmation within 10 s" : "confirmed by Windows";
    return result is not null;
}

static string? CurrentProfile()
{
    // Source: https://learn.microsoft.com/en-us/windows/win32/nativewifi/wi-fi-access-location-changes
    ConnectionProfile? wifi = NetworkInformation.GetConnectionProfiles()
        .FirstOrDefault(p => p.IsWlanConnectionProfile && p.GetNetworkConnectivityLevel() != NetworkConnectivityLevel.None);
    return wifi?.WlanConnectionProfileDetails.GetConnectedSsid() is { Length: > 0 } ? wifi.ProfileName : null;
}

static string ReadPassword()
{
    Console.Write("Test network password (not shown or saved in any log): ");
    StringBuilder typed = new();
    while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } key)
    {
        if (key.Key == ConsoleKey.Backspace)
        {
            typed.Length = Math.Max(0, typed.Length - 1);
        }
        else if (!char.IsControl(key.KeyChar))
        {
            typed.Append(key.KeyChar);
        }
    }

    Console.WriteLine();
    return typed.ToString();
}
