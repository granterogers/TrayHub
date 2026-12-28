using System.Xml.Linq;
using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class WlanProfileXmlTests
{
    private static readonly XNamespace Ns = "http://www.microsoft.com/networking/WLAN/profile/v1";

    private static string Value(XElement root, string name) => root.Descendants(Ns + name).Single().Value;

    [Fact]
    public void Names_and_passwords_with_markup_survive()
    {
        const string ssid = "Tom & Jerry's <5G> \"café\"";
        const string password = "<&>\"' ]]> pass";
        XElement root = XElement.Parse(WlanProfileXml.Build(ssid, WifiSecurity.Wpa2Personal, password, false));
        Assert.Equal(ssid, root.Element(Ns + "name")!.Value);
        Assert.Equal(password, Value(root, "keyMaterial"));
        Assert.Equal(Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(ssid)), Value(root, "hex"));
    }

    [Theory]
    [InlineData(WifiSecurity.Open, "open", "none")]
    [InlineData(WifiSecurity.EnhancedOpen, "OWE", "AES")]
    [InlineData(WifiSecurity.Wpa2Personal, "WPA2PSK", "AES")]
    [InlineData(WifiSecurity.Wpa3Personal, "WPA3SAE", "AES")]
    public void Each_security_type_maps_to_the_schema(WifiSecurity security, string authentication, string encryption)
    {
        bool hasKey = security is WifiSecurity.Wpa2Personal or WifiSecurity.Wpa3Personal;
        XElement root = XElement.Parse(WlanProfileXml.Build("Net", security, hasKey ? "password1" : null, false));
        Assert.Equal(authentication, Value(root, "authentication"));
        Assert.Equal(encryption, Value(root, "encryption"));
        Assert.Equal(hasKey, root.Descendants(Ns + "sharedKey").Any());
    }

    [Fact]
    public void Elements_are_in_the_order_the_schema_enforces()
    {
        XElement root = XElement.Parse(WlanProfileXml.Build("Net", WifiSecurity.Wpa2Personal, "password1", true));
        Assert.Equal(["name", "SSIDConfig", "connectionType", "connectionMode", "MSM"], root.Elements().Select(e => e.Name.LocalName));
        Assert.Equal(["SSID", "nonBroadcast"], root.Element(Ns + "SSIDConfig")!.Elements().Select(e => e.Name.LocalName));
        Assert.Equal("true", Value(root, "nonBroadcast"));
    }

    [Fact]
    public void A_64_digit_hex_key_is_sent_as_a_raw_key() =>
        Assert.Equal("networkKey", Value(XElement.Parse(WlanProfileXml.Build("Net", WifiSecurity.Wpa2Personal, new string('a', 64), false)), "keyType"));

    [Theory]
    [InlineData("", WifiSecurity.Open, null, false)]
    [InlineData("Net", WifiSecurity.Open, null, true)]
    [InlineData("Net", WifiSecurity.Wpa2Personal, null, false)]
    [InlineData("Net", WifiSecurity.Wpa2Personal, "1234567", false)]
    [InlineData("Net", WifiSecurity.Wpa2Personal, "12345678", true)]
    [InlineData("Net", WifiSecurity.Wpa3Personal, "pässword1", false)]
    [InlineData("This network name is far too long!", WifiSecurity.Open, null, false)]
    public void Entries_are_checked_before_Windows_sees_them(string ssid, WifiSecurity security, string? password, bool valid) =>
        Assert.Equal(valid, WlanProfileXml.Validate(ssid, security, password) is null);
}
