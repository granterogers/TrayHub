using TrayHub.Spikes;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Win32.Media.Audio;

SpikeHost.Banner("Bluetooth audio spike");
using AudioEndpoints audio = new();

switch (args.FirstOrDefault())
{
    case "list":
        foreach (Headset h in await FindAsync())
        {
            Print(h);
        }

        return 0;
    case "connect" or "disconnect" or "cycle":
        return await ChangeAsync(args[0]);
    default:
        Console.WriteLine("""
            list                                Show paired audio devices and trace each endpoint to its driver (changes nothing)
            connect <name> --go                 Connect once and watch the real state
            disconnect <name> --go              Disconnect once and watch the real state
            cycle <name> [--count 10] --go      Connect and disconnect repeatedly
            """);
        return 2;
}

async Task<int> ChangeAsync(string command)
{
    string wanted = args.Length > 1 ? args[1] : "";
    Headset[] matches = [.. (await FindAsync()).Where(h => wanted.Length > 0 && h.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase))];
    if (matches.Length != 1 || !matches[0].Traces.Any(t => t.HasKsControl))
    {
        Console.WriteLine("Name exactly one paired audio device from the list command. Nothing was sent.");
        return 2;
    }

    if (!int.TryParse(SpikeHost.Option(args, "--count") ?? "10", out int count) || count is < 1 or > 50)
    {
        Console.WriteLine("--count must be from 1 to 50.");
        return 2;
    }

    if (!SpikeHost.Confirmed(args, $"{command} {matches[0].Name}. Sound may move to or from it while the test runs."))
    {
        return 2;
    }

    // Try the rule on an "everything off" snapshot first, so an unfinished rule stops here.
    try
    {
        if (ConnectionRule.IsReallyConnected(default))
        {
            Console.WriteLine("The connected-state rule says yes when everything is off. Nothing was sent.");
            return 2;
        }
    }
    catch (NotImplementedException ex)
    {
        Console.WriteLine($"{ex.Message} Nothing was sent.");
        return 2;
    }

    using BluetoothDevice? device = await BluetoothDevice.FromIdAsync(matches[0].Id);
    if (device is null)
    {
        Console.WriteLine("Windows could not open the device. Nothing was sent.");
        return 1;
    }

    HeadsetConnection connection = new(audio, device, matches[0]);
    if (command != "cycle")
    {
        return await (command == "connect" ? connection.ConnectAsync() : connection.DisconnectAsync()) ? 0 : 1;
    }

    if (connection.Read().LinkUp)
    {
        Console.WriteLine("Disconnect it first, so that every cycle starts from the same state. Nothing was sent.");
        return 2;
    }

    int passed = 0;
    for (int i = 1; i <= count; i++)
    {
        Console.WriteLine($"Cycle {i} of {count}");
        bool on = await connection.ConnectAsync();
        await Task.Delay(TimeSpan.FromSeconds(2));
        bool off = await connection.DisconnectAsync();
        await Task.Delay(TimeSpan.FromSeconds(2));
        passed += on && off ? 1 : 0;
    }

    Console.WriteLine();
    Console.WriteLine($"{(passed == count ? "PASS" : "FAIL")}: {passed} of {count} cycles");
    return passed == count ? 0 : 1;
}

async Task<List<Headset>> FindAsync()
{
    // Source: https://learn.microsoft.com/en-us/windows/uwp/devices-sensors/device-information-properties
    string[] properties = ["System.Devices.Aep.IsConnected", "System.Devices.Aep.ContainerId"];
    DeviceInformationCollection devices = await DeviceInformation.FindAllAsync(
        BluetoothDevice.GetDeviceSelectorFromPairingState(true), properties, DeviceInformationKind.AssociationEndpoint);
    List<Endpoint> endpoints = [.. audio.List(EDataFlow.eRender, AudioEndpoints.AllStates), .. audio.List(EDataFlow.eCapture, AudioEndpoints.AllStates)];

    List<Headset> found = [];
    foreach (DeviceInformation d in devices)
    {
        Guid? container = d.Properties.GetValueOrDefault("System.Devices.Aep.ContainerId") as Guid?;
        bool connected = d.Properties.GetValueOrDefault("System.Devices.Aep.IsConnected") is true;
        List<FilterTrace> traces = [.. endpoints.Where(e => container is not null && e.ContainerId == container)
                                                .Select(e => BluetoothAudioFilter.Trace(audio, e))];
        found.Add(new Headset(d.Id, d.Name, connected, container, traces));
    }

    return found;
}

static void Print(Headset h)
{
    Console.WriteLine($"{h.Name}   [{(h.Connected ? "connected" : "not connected")}]");
    if (h.Traces.Count == 0)
    {
        Console.WriteLine("  No sound endpoints share this device's container ID.");
    }

    foreach (FilterTrace t in h.Traces)
    {
        string state = t.Endpoint.State.ToString().Replace("DEVICE_STATE_", "").ToLowerInvariant();
        Console.WriteLine($"  {(t.Endpoint.Flow == EDataFlow.eRender ? "output" : "input "),-7}{t.Endpoint.Name}  [{state}]");
        Console.WriteLine($"         {t.Outcome}");
        if (t.FilterId is not null)
        {
            // The middle of the ID holds the Bluetooth address, so only its recognisable start is shown.
            Console.WriteLine($"         filter {t.FilterId[..Math.Min(72, t.FilterId.Length)]}...");
        }
    }

    Console.WriteLine();
}

internal sealed record Headset(string Id, string Name, bool Connected, Guid? ContainerId, List<FilterTrace> Traces);
