// Exercises the app's real services against this PC. See TESTING.md.
using TrayHub.Audio;
using TrayHub.Bluetooth;
using TrayHub.Core;
using TrayHub.Shell;
using TrayHub.Wifi;

Log.Folder = Path.Combine(AppContext.BaseDirectory, "logs");
bool passed = true;
Console.WriteLine($"Windows build {Environment.OSVersion.Version.Build}, {DateTime.Now:yyyy-MM-dd HH:mm}");
switch (args.FirstOrDefault())
{
    case "sound":
        await SoundAsync();
        break;
    case "levels":
        await LevelsAsync();
        break;
    case "headset" when args.Length > 1:
        await HeadsetAsync(args[1], args.Length > 2 ? int.Parse(args[2]) : 10);
        break;
    case "arrival" when args.Length > 1:
        await ArrivalAsync(args[1]);
        break;
    case "battery":
        await BatteryAsync();
        break;
    case "strongest":
        await StrongestAsync(args.Contains("--go"));
        break;
    case "power":
        await PowerAsync(args.Contains("--go"));
        break;
    case "apps":
        await AppsAsync();
        break;
    case "wifi" when args.Contains("--go"):
        await WifiAsync();
        break;
    default:
        Console.WriteLine("""
            sound [--mute]           Nudge the volume, then restore it. --mute also CUTS SOUND for a moment
            levels                   Show the live sound levels for 4 seconds. Listens to the microphone, keeps nothing
            headset <name> [count]   Connect and disconnect a headset repeatedly
            arrival <name>           MOVES THE SOUND: connects a headset, then checks the output moves and the microphones do not
            battery                  Show the battery of each connected Bluetooth device. Changes nothing
            strongest                Compare the networks auto-switching may use. Changes nothing
            strongest --go           DROPS WI-FI briefly: moves to the strongest other one, then comes back
            power                    Show whether power saving is on. Changes nothing
            power --go               MAY TURN OFF WI-FI AND BLUETOOTH: switches Travel Mode on and off five times
            apps                     Show the busiest apps over 15 seconds, and what looking costs. Changes nothing
            wifi --go                DROPS WI-FI for up to a minute. Checks failure clean-up and reconnecting
            """);
        return 2;
}

Console.WriteLine(passed ? "PASS" : "FAIL");
return passed ? 0 : 1;

async Task AppsAsync()
{
    using SoundService sound = new();   // Runs in the same program there too, and shares objects with the check for sound.
    sound.Start();
    using AppLoadService apps = new(SoundUsers.ProcessIds);
    TaskCompletionSource looked = new();
    apps.Changed += () => looked.TrySetResult();
    apps.Look();
    await looked.Task;
    List<double> costs = [];
    for (int i = 0; i < 20; i++)
    {
        await Task.Delay(750);
        TimeSpan before = Environment.CpuUsage.TotalTime;
        looked = new();
        apps.Look();
        await looked.Task;
        costs.Add((Environment.CpuUsage.TotalTime - before).TotalMilliseconds);
    }

    Console.WriteLine($"  processor time of each look, in ms: {string.Join(" ", costs.Select(c => c.ToString("0")))}");
    foreach (BusyApp app in apps.Busiest)
    {
        Console.WriteLine($"  {app.Name}: {app.Cores:0%} of a core, {AppLoad.Describe(app.Cores)}, {(AppLoad.CanReopen(app.Path) ? "can be reopened" : "cannot be reopened")}");
    }

    Console.WriteLine($"  using sound: {SoundUsers.ProcessIds().Count} programs");
    Check("no app twice", apps.Busiest.DistinctBy(a => a.Path).Count() == apps.Busiest.Count);
}

void Check(string name, bool ok, string detail = "")
{
    passed &= ok;
    Console.WriteLine($"  {(ok ? "ok  " : "FAIL")}  {name}{(detail.Length > 0 ? $": {detail}" : "")}");
}

static async Task<bool> UntilAsync(Func<bool> condition, double seconds)
{
    for (int i = 0; i < seconds * 20; i++)
    {
        if (condition())
        {
            return true;
        }

        await Task.Delay(50);
    }

    return condition();
}

async Task PowerAsync(bool go)
{
    using PowerSavingService power = new();
    power.Refresh();
    await Task.Delay(500);
    Console.WriteLine($"  {PowerSavingText.Describe(power.State)}");
    foreach (PowerOption option in power.Options ?? [])
    {
        Console.WriteLine($"  [{(option.IsTicked ? "x" : " ")}] {option.Name} {option.Detail}");
    }

    if (!go)
    {
        return;
    }

    if (power.State == PowerSaving.NotInstalled)
    {
        OperationResult missing = await power.SetAsync(true);
        Check("switching without Travel Mode says so", missing is { Succeeded: false, Settings: SettingsPage.TravelMode }, missing.Message);
        return;
    }

    Check("starts off", power.State == PowerSaving.Off);
    foreach (PowerOption option in power.Options ?? [])
    {
        OperationResult flipped = await power.SetOptionAsync(option.Kind, !option.IsTicked);
        bool changed = power.Options?.First(o => o.Kind == option.Kind).IsTicked == !option.IsTicked;
        await power.SetOptionAsync(option.Kind, option.IsTicked);
        Check($"\"{option.Name}\" changes and goes back", flipped.Succeeded && changed && power.Options?.First(o => o.Kind == option.Kind).IsTicked == option.IsTicked, flipped.Message);
    }

    for (int round = 1; round <= 5; round++)
    {
        foreach (bool on in new[] { true, false })
        {
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            OperationResult result = await power.SetAsync(on);
            Check($"round {round}, {(on ? "on" : "off")}", result.Succeeded && power.IsSaving() == on,
                $"{power.State} in {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalSeconds:0.0} s {result.Message}");
        }
    }
}

async Task LevelsAsync()
{
    using SoundService sound = new();
    sound.Start();
    Check("a default output", await UntilAsync(() => sound.State.Output.Default is not null, 5));
    sound.StartMetering(m => !m.CallQuality);
    (float output, float input) = (0, 0);
    for (int i = 0; i < 80; i++)
    {
        await Task.Delay(50);
        (output, input) = (Math.Max(output, sound.Levels.Output), Math.Max(input, sound.Levels.Input));
    }

    Console.WriteLine($"        loudest output {output:F4}, bar {LevelMeter.Scale(output):P0}; loudest input {input:F4}, bar {LevelMeter.Scale(input):P0}");
    Check("the microphone reports a level", input > 0 || sound.State.Input.Muted || sound.State.Input.Default is null or { CallQuality: true });
    sound.StopMetering();
    Check("the levels go back to zero", await UntilAsync(() => sound.Levels == default, 2));
    await Task.Delay(2500);   // Long enough to see that Windows' microphone icon goes away.
}

async Task SoundAsync()
{
    // Two services: a change made through one must arrive live in the other, as a change made in Windows would.
    using SoundService a = new();
    using SoundService b = new();
    a.Start();
    b.Start();
    Check("both services see a default device", await UntilAsync(() => a.State.Output.Default is not null && b.State.Output.Default is not null, 5));
    foreach (SoundDevice o in a.State.Output.Devices)
    {
        Console.WriteLine($"        {o.Name}: owner {o.Owner ?? "unknown"}{(o.CallQuality ? ", call quality" : "")}");
    }

    foreach (SoundDirection d in Enum.GetValues<SoundDirection>())
    {
        (float volume, bool muted) = (a.State[d].Volume, a.State[d].Muted);
        float target = volume > 0.5f ? volume - 0.05f : volume + 0.05f;
        try
        {
            a.SetVolume(d, target);
            Check($"{d}: volume change arrives live", await UntilAsync(() => Math.Abs(b.State[d].Volume - target) < 0.02f, 2));
            if (args.Contains("--mute"))
            {
                a.SetMuted(d, !muted);
                Check($"{d}: mute change arrives live", await UntilAsync(() => b.State[d].Muted == !muted, 2));
            }
        }
        finally
        {
            a.SetVolume(d, volume);
            a.SetMuted(d, muted);
            Check($"{d}: restored", await UntilAsync(() => Math.Abs(b.State[d].Volume - volume) < 0.02f && b.State[d].Muted == muted, 2));
        }
    }
}

async Task HeadsetAsync(string name, int count)
{
    using BluetoothService bluetooth = new();
    bluetooth.Start();
    await UntilAsync(() => Find() is not null, 8);
    BluetoothItem? item = Find();
    Check("found one matching device that can connect", item is { CanConnect: true });
    if (item is not { CanConnect: true })
    {
        return;
    }

    for (int i = 1; i <= count && passed; i++)
    {
        OperationResult on = await bluetooth.ConnectAsync(item.Key);
        await Task.Delay(2000);
        await bluetooth.RefreshBatteriesAsync();
        Check($"{i}: connect", on.Succeeded, $"{on.Message}, battery {Find()?.Battery?.ToString() ?? "unknown"}");
        if (on.Succeeded)
        {
            OperationResult off = await bluetooth.DisconnectAsync(item.Key);
            Check($"{i}: disconnect", off.Succeeded, off.Message);
            await Task.Delay(2000);
        }
    }

    BluetoothItem? Find()
    {
        BluetoothItem[] matches = [.. bluetooth.State.Devices.Where(d => d.Name.Contains(name, StringComparison.OrdinalIgnoreCase))];
        return matches.Length == 1 ? matches[0] : null;
    }
}

async Task ArrivalAsync(string name)
{
    using BluetoothService bluetooth = new();
    using SoundService sound = new();
    bluetooth.Start();
    sound.Start();
    await UntilAsync(() => bluetooth.State.Devices.Any(Matches) && sound.State.Output.Devices.Count > 0, 8);
    BluetoothItem[] items = [.. bluetooth.State.Devices.Where(Matches)];
    Check("found one matching device, not connected yet", items is [{ CanConnect: true, Connected: false }]);
    if (!passed)
    {
        return;
    }

    AutoOutputRule rule = new();
    TaskCompletionSource<SoundDevice> arrived = new();
    sound.Changed += Follow;
    Follow();
    string? microphone = sound.State.Input.Default?.Id;
    OperationResult on = await bluetooth.ConnectAsync(items[0].Key);
    Check("connect", on.Succeeded, on.Message);
    Check("its output appeared", await UntilAsync(() => arrived.Task.IsCompleted, 10));
    if (!arrived.Task.IsCompleted)
    {
        return;
    }

    SoundDevice headset = await arrived.Task;
    OperationResult? result = await new HeadsetArrival(sound, headset, _ => false, Task.Delay).RunAsync();
    Check("the output moved", result is { Succeeded: true } && sound.State.Output.Default?.Id == headset.Id, result?.Message ?? "the headset left");
    Check("the microphone did not", sound.State.Input.Default?.Id == microphone);
    Console.WriteLine("  The microphone for calls is checked too: see the log for what was put back.");

    bool Matches(BluetoothItem d) => d.Name.Contains(name, StringComparison.OrdinalIgnoreCase);

    void Follow()
    {
        if (rule.Next(TimeSpan.FromMilliseconds(Environment.TickCount64), sound.State.Output, _ => true) is SoundDevice d)
        {
            arrived.TrySetResult(d);
        }
    }
}

async Task BatteryAsync()
{
    using BluetoothService bluetooth = new();
    bluetooth.Start();
    await Task.Delay(4000);
    TimeSpan cpu = Environment.CpuUsage.TotalTime;
    await bluetooth.RefreshBatteriesAsync();
    Console.WriteLine($"  one check used {(Environment.CpuUsage.TotalTime - cpu).TotalMilliseconds:F0} ms of processor time");
    foreach (BluetoothItem d in bluetooth.State.Devices.Where(d => d.Connected))
    {
        Console.WriteLine($"  {d.Kind,-11}{(d.Battery is int b ? $"{b}%" : "not reported"),-14}{d.Name}");
    }

    Check("battery levels read", bluetooth.State.Devices.All(d => d.Battery is null or (>= 0 and <= 100)));
}

async Task StrongestAsync(bool go)
{
    using WifiService wifi = new();
    wifi.Start();
    WifiSwitchView? view = await wifi.CompareAsync(_ => true);
    Check("on a saved network", view is not null);
    if (view is null)
    {
        return;
    }

    Console.WriteLine($"  now    {view.Current.Quality,3}  {view.Current.Ssid}");
    foreach (WifiSwitchOption o in view.Others.OrderByDescending(o => o.Quality))
    {
        Console.WriteLine($"  other  {o.Quality,3}  {o.Ssid}{(o.Secured ? "" : " (open, not used)")}");
    }

    if (go && view.Others.Where(o => o.Secured).MaxBy(o => o.Quality) is WifiSwitchOption target)
    {
        OperationResult there = await wifi.SwitchAsync(view.Current, target);
        Check($"move to {target.Ssid}", there.Succeeded, there.Message);
        if (there.Succeeded)
        {
            OperationResult back = await wifi.SwitchAsync(target, view.Current);
            Check($"back to {view.Current.Ssid}", back.Succeeded, back.Message);
        }
    }
}

async Task WifiAsync()
{
    using WifiService wifi = new();
    wifi.Start();
    await UntilAsync(() => wifi.State.CurrentName is not null, 5);
    await wifi.ScanAsync();
    WifiNetwork? home = wifi.State.Networks.FirstOrDefault(n => n.Connected);
    Check("scan finds the current network, and it is saved", home?.Profile is not null, $"{wifi.State.Networks.Count} networks");
    if (home?.Profile is not string profile)
    {
        return;
    }

    try
    {
        OperationResult refused = await wifi.ConnectNewAsync(profile, WifiSecurity.Wpa2Personal, "wrong-password", false);
        Check("a saved network is never overwritten", !refused.Succeeded && refused.Code == WifiErrors.AlreadyExists, refused.Message);
        Check("still connected after that", wifi.State.CurrentName is not null);

        // A made-up hidden network: Windows accepts the profile, cannot connect, and the app must clean up.
        string fake = $"TrayHub-{Guid.NewGuid():N}"[..20];
        OperationResult failed = await wifi.ConnectNewAsync(fake, WifiSecurity.Wpa2Personal, "not-a-real-one", true);
        Check("an impossible network fails", !failed.Succeeded, $"{failed.Message} (0x{failed.Code:X})");
        Check("back on the original network", await UntilAsync(() => wifi.State.CurrentName == home.Ssid, 30));
        OperationResult again = await wifi.ForgetAsync(fake);
        Check("the failed attempt left no profile behind", !again.Succeeded && again.Code == WifiErrors.NotFound, $"code {again.Code}");

        OperationResult off = await wifi.DisconnectAsync();
        Check("disconnect", off.Succeeded, off.Message);
    }
    finally
    {
        OperationResult on = OperationResult.Failure("not tried", SettingsPage.None);
        for (int i = 0; i < 3 && !on.Succeeded; i++)
        {
            on = await wifi.ConnectSavedAsync(profile);
        }

        Check("reconnect to the saved network", on.Succeeded, on.Message);
    }
}
