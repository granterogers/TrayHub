using System.Text;
using System.Xml.Linq;

namespace TrayHub.Core;

public static class WlanProfileXml
{
    // Source: https://learn.microsoft.com/en-us/windows/win32/nativewifi/wlan-profileschema-elements (order is enforced).
    // Some Learn pages show https here. Windows' own saved profiles use http (checked on build 26300).
    private static readonly XNamespace Ns = "http://www.microsoft.com/networking/WLAN/profile/v1";

    /// <summary>Builds a profile. XElement does the escaping, so names and passwords can hold any character.</summary>
    public static string Build(string ssid, WifiSecurity security, string? password, bool hidden)
    {
        // Source: https://learn.microsoft.com/en-us/windows/win32/nativewifi/wlan-profileschema-authencryption-security-element
        (string authentication, string encryption, bool needsPassword) = security switch
        {
            WifiSecurity.Open => ("open", "none", false),
            WifiSecurity.EnhancedOpen => ("OWE", "AES", false),
            WifiSecurity.Wpa2Personal => ("WPA2PSK", "AES", true),
            WifiSecurity.Wpa3Personal => ("WPA3SAE", "AES", true),
            _ => throw new ArgumentOutOfRangeException(nameof(security)),
        };

        XElement securityElement = new(Ns + "security",
            new XElement(Ns + "authEncryption",
                new XElement(Ns + "authentication", authentication),
                new XElement(Ns + "encryption", encryption),
                new XElement(Ns + "useOneX", false)));
        if (needsPassword)
        {
            ArgumentException.ThrowIfNullOrEmpty(password);
            securityElement.Add(new XElement(Ns + "sharedKey",
                new XElement(Ns + "keyType", IsRawKey(password, security) ? "networkKey" : "passPhrase"),
                new XElement(Ns + "protected", false),
                new XElement(Ns + "keyMaterial", password)));
        }

        return new XElement(Ns + "WLANProfile",
            new XElement(Ns + "name", ssid),
            new XElement(Ns + "SSIDConfig",
                new XElement(Ns + "SSID",
                    new XElement(Ns + "hex", Convert.ToHexString(Encoding.UTF8.GetBytes(ssid))),
                    new XElement(Ns + "name", ssid)),
                new XElement(Ns + "nonBroadcast", hidden)),
            new XElement(Ns + "connectionType", "ESS"),
            new XElement(Ns + "connectionMode", "auto"),
            new XElement(Ns + "MSM", securityElement)).ToString(SaveOptions.DisableFormatting);
    }

    /// <summary>Returns what is wrong with the entry, or null when it can be tried.</summary>
    public static string? Validate(string ssid, WifiSecurity security, string? password)
    {
        if (string.IsNullOrWhiteSpace(ssid))
        {
            return "Enter the network name.";
        }

        if (Encoding.UTF8.GetByteCount(ssid) > 32 || ssid.Any(char.IsControl))
        {
            return "That network name isn't valid.";
        }

        if (security is WifiSecurity.Open or WifiSecurity.EnhancedOpen)
        {
            return null;
        }

        // Source: https://learn.microsoft.com/en-us/windows/win32/nativewifi/wlan-profileschema-sharedkey-security-element
        bool passPhrase = password is { Length: >= 8 and <= 63 } && password.All(c => c is >= ' ' and <= '~');
        return passPhrase || IsRawKey(password, security) ? null : "The password must be 8 to 63 letters, numbers or symbols.";
    }

    private static bool IsRawKey(string? password, WifiSecurity security) =>
        security == WifiSecurity.Wpa2Personal && password is { Length: 64 } && password.All(char.IsAsciiHexDigit);
}
