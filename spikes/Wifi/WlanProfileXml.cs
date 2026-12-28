using System.Text;
using System.Xml.Linq;

internal enum WifiSecurity { Open, Wpa2Personal, Wpa3Personal }

internal static class WlanProfileXml
{
    // Source: https://learn.microsoft.com/en-us/windows/win32/nativewifi/wlan-profileschema-elements (order is enforced).
    // Learn's pages disagree on http or https here. http is what Windows writes in its own saved
    // profiles; the "profiles" command checks this on the machine.
    public static readonly XNamespace Ns = "http://www.microsoft.com/networking/WLAN/profile/v1";

    /// <summary>Builds a profile. XElement does the escaping, so names and passwords can hold any character.</summary>
    public static string Build(string profileName, byte[] ssid, WifiSecurity security, string? password, bool hidden)
    {
        // Source: https://learn.microsoft.com/en-us/windows/win32/nativewifi/wlan-profileschema-authencryption-security-element
        (string authentication, string encryption) = security switch
        {
            WifiSecurity.Open => ("open", "none"),
            WifiSecurity.Wpa2Personal => ("WPA2PSK", "AES"),
            WifiSecurity.Wpa3Personal => ("WPA3SAE", "AES"),
            _ => throw new ArgumentOutOfRangeException(nameof(security)),
        };

        XElement securityElement = new(Ns + "security",
            new XElement(Ns + "authEncryption",
                new XElement(Ns + "authentication", authentication),
                new XElement(Ns + "encryption", encryption),
                new XElement(Ns + "useOneX", false)));
        if (security != WifiSecurity.Open)
        {
            ArgumentException.ThrowIfNullOrEmpty(password);
            securityElement.Add(new XElement(Ns + "sharedKey",
                new XElement(Ns + "keyType", "passPhrase"),
                new XElement(Ns + "protected", false),
                new XElement(Ns + "keyMaterial", password)));
        }

        return new XElement(Ns + "WLANProfile",
            new XElement(Ns + "name", profileName),
            new XElement(Ns + "SSIDConfig",
                new XElement(Ns + "SSID",
                    new XElement(Ns + "hex", Convert.ToHexString(ssid)),
                    new XElement(Ns + "name", Encoding.UTF8.GetString(ssid))),
                new XElement(Ns + "nonBroadcast", hidden)),
            new XElement(Ns + "connectionType", "ESS"),
            new XElement(Ns + "connectionMode", "manual"),
            new XElement(Ns + "MSM", securityElement)).ToString(SaveOptions.DisableFormatting);
    }
}
