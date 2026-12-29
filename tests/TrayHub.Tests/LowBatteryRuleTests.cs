using TrayHub.Core;
using Xunit;

namespace TrayHub.Tests;

public class LowBatteryRuleTests
{
    private readonly LowBatteryRule _rule = new();

    private static BluetoothItem Item(string key, int? battery, DeviceKind kind = DeviceKind.Headphones, bool connected = true) =>
        new(key, key, kind, connected, battery, true);

    private int Warnings(params BluetoothItem[] devices) => _rule.Next(devices).Count;

    [Fact]
    public void Warns_once_on_dropping_below_20()
    {
        Assert.Equal([0, 0, 1, 0, 0, 0], new[] { 21, 20, 19, 18, 21, 15 }.Select(b => Warnings(Item("a", b))));
    }

    [Fact]
    public void Warns_again_after_a_charge()
    {
        Assert.Equal([0, 1, 0, 1], new[] { 30, 19, 25, 19 }.Select(b => Warnings(Item("a", b))));
    }

    [Fact]
    public void An_old_level_seen_on_connecting_is_not_trusted()
    {
        Assert.Equal(0, Warnings(Item("a", 5)));    // Left over from last time.
        Assert.Equal(0, Warnings(Item("a", 90)));   // The real level.
        Assert.Equal(0, Warnings());
        Assert.Equal(0, Warnings(Item("a", 5)));
        Assert.Equal(1, Warnings(Item("a", 5)));    // It really is that low.
    }

    [Fact]
    public void Only_connected_headphones_count()
    {
        BluetoothItem[] others = [Item("mouse", 5, DeviceKind.Mouse), Item("off", 5, connected: false), Item("silent", null)];
        Assert.Equal(0, Warnings(others));
        Assert.Equal(0, Warnings(others));
    }

    [Fact]
    public void The_icon_follows_the_headphones_in_use_then_the_lowest()
    {
        BluetoothItem[] devices = [Item("mouse", 1, DeviceKind.Mouse), Item("silent", null), Item("a", 80), Item("b", 40), Item("off", 2, connected: false)];
        Assert.Equal("a", LowBatteryRule.Pick(devices, "A")?.Key);
        Assert.Equal("b", LowBatteryRule.Pick(devices, "speakers")?.Key);
        Assert.Null(LowBatteryRule.Pick([], null));
    }
}
