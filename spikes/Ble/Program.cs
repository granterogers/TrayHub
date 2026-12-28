using TrayHub.Spikes;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;

SpikeHost.Banner("Bluetooth LE spike");
// Source: https://learn.microsoft.com/en-us/windows/uwp/devices-sensors/device-information-properties
DeviceInformationCollection devices = await DeviceInformation.FindAllAsync(
    BluetoothLEDevice.GetDeviceSelectorFromPairingState(true), ["System.Devices.Aep.IsConnected"], DeviceInformationKind.AssociationEndpoint);

switch (args.FirstOrDefault())
{
    case "list":
        foreach (DeviceInformation d in devices)
        {
            using BluetoothLEDevice? device = await BluetoothLEDevice.FromIdAsync(d.Id);
            Console.WriteLine($"  {Tag(d)}  {d.Name,-24} {(IsConnected(d) ? "connected" : "not connected"),-14} " +
                              $"{device?.Appearance.Category} / {device?.Appearance.SubCategory}");
        }

        return 0;
    case "probe":
        return await ProbeAsync();
    default:
        Console.WriteLine("""
            list                Show paired LE devices with a short tag (changes nothing)
            probe <tag> --go    Try MaintainConnection on a device that is NOT connected now
            """);
        return 2;
}

async Task<int> ProbeAsync()
{
    DeviceInformation[] matches = [.. devices.Where(d => args.Length > 1 && Tag(d).Equals(args[1], StringComparison.OrdinalIgnoreCase))];
    if (matches.Length != 1)
    {
        Console.WriteLine("Give one tag from the list command.");
        return 2;
    }

    // A connected device may be the mouse in use, so this test never touches one.
    if (IsConnected(matches[0]))
    {
        Console.WriteLine("That device is connected, so I'm leaving it alone.");
        return 2;
    }

    if (!SpikeHost.Confirmed(args, "try to connect that LE device for up to 15 seconds, then let go of it."))
    {
        return 2;
    }

    using BluetoothLEDevice? device = await BluetoothLEDevice.FromIdAsync(matches[0].Id);
    if (device is null)
    {
        Console.WriteLine("Windows could not open the device.");
        return 1;
    }

    using (GattSession session = await GattSession.FromDeviceIdAsync(device.BluetoothDeviceId))
    {
        Console.WriteLine($"CanMaintainConnection: {session.CanMaintainConnection}, session: {session.SessionStatus}, device: {device.ConnectionStatus}");
        if (!session.CanMaintainConnection)
        {
            return 1;
        }

        session.MaintainConnection = true;
        bool connected = await WaitAsync(device, BluetoothConnectionStatus.Connected);
        Console.WriteLine($"After asking to connect: session {session.SessionStatus}, device {device.ConnectionStatus}{(connected ? "" : " (gave up after 15 s)")}");
        session.MaintainConnection = false;
    }

    bool dropped = await WaitAsync(device, BluetoothConnectionStatus.Disconnected);
    Console.WriteLine($"After letting go: device {device.ConnectionStatus}{(dropped ? "" : " (Windows is keeping it connected)")}");
    return 0;
}

static async Task<bool> WaitAsync(BluetoothLEDevice device, BluetoothConnectionStatus wanted)
{
    for (int i = 0; i < 30 && device.ConnectionStatus != wanted; i++)
    {
        await Task.Delay(500);
    }

    return device.ConnectionStatus == wanted;
}

static bool IsConnected(DeviceInformation d) => d.Properties.GetValueOrDefault("System.Devices.Aep.IsConnected") is true;

// The last five characters of the address are enough to tell identically named devices apart.
static string Tag(DeviceInformation d) => d.Id[^5..].Replace(":", "");
