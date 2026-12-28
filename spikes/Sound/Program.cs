using System.Runtime.InteropServices;
using TrayHub.Spikes;
using Windows.Win32;
using Windows.Win32.Media.Audio;

SpikeHost.Banner("Sound spike");
using AudioEndpoints audio = new();
EDataFlow[] flows = [EDataFlow.eRender, EDataFlow.eCapture];
ERole[] roles = [ERole.eConsole, ERole.eMultimedia, ERole.eCommunications];

switch (args.FirstOrDefault())
{
    case "list":
        List();
        return 0;
    case "switch":
        return Switch();
    default:
        Console.WriteLine("""
            list                                          Show active devices and defaults (changes nothing)
            switch --output <name> --input <name> --go    Switch all three roles, read back, then restore
            """);
        return 2;
}

void List()
{
    foreach (EDataFlow flow in flows)
    {
        Console.WriteLine(flow == EDataFlow.eRender ? "OUTPUT" : "INPUT");
        foreach (Endpoint e in audio.List(flow, DEVICE_STATE.DEVICE_STATE_ACTIVE))
        {
            string held = string.Join(", ", roles.Where(r => audio.DefaultId(flow, r) == e.Id).Select(r => r.ToString()[1..]));
            Console.WriteLine($"  {e.Name}{(held.Length > 0 ? $"   <- default for {held}" : "")}");
        }

        Console.WriteLine();
    }
}

int Switch()
{
    if (!SpikeHost.Confirmed(args, "change your default output and input for about 15 seconds, play quiet tones, then restore both."))
    {
        return 2;
    }

    Dictionary<EDataFlow, Endpoint> targets = [];
    foreach (EDataFlow flow in flows)
    {
        string option = flow == EDataFlow.eRender ? "--output" : "--input";
        string? wanted = SpikeHost.Option(args, option);
        Endpoint[] matches = wanted is null ? [] :
            [.. audio.List(flow, DEVICE_STATE.DEVICE_STATE_ACTIVE).Where(e => e.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase))];
        if (matches.Length != 1)
        {
            Console.WriteLine($"{option} must match exactly one active device; it matched {matches.Length}. Nothing was changed.");
            return 2;
        }

        targets[flow] = matches[0];
    }

    var original = (from f in flows from r in roles select (Flow: f, Role: r, Id: audio.DefaultId(f, r))).ToList();
    if (targets.Any(t => original.Where(o => o.Flow == t.Key).All(o => o.Id == t.Value.Id)))
    {
        Console.WriteLine("A target is already the default for every role, so the test would prove nothing. Choose another.");
        return 2;
    }

    bool passed = true;
    using CancellationTokenSource cancel = new();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.Cancel(); };
    try
    {
        Console.WriteLine("Tone on the ORIGINAL output...");
        PlayTone();
        foreach ((EDataFlow flow, ERole role, _) in original)
        {
            passed &= Set(flow, role, targets[flow].Id, targets[flow].Name);
        }

        Console.WriteLine("Tone on the NEW output...");
        PlayTone();

        // Something else, such as a sound enhancer, may put its own device back shortly afterwards.
        cancel.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(8));
        foreach ((EDataFlow flow, ERole role, _) in original)
        {
            bool held = audio.DefaultId(flow, role) == targets[flow].Id;
            passed &= held;
            Console.WriteLine($"  after 8 s  {flow,-9} {role,-16} {(held ? "still set" : "CHANGED BACK by something else")}");
        }
    }
    finally
    {
        Console.WriteLine("Restoring your original devices...");
        foreach ((EDataFlow flow, ERole role, string? id) in original.Where(o => o.Id is not null))
        {
            passed &= Set(flow, role, id!, "original");
        }
    }

    Console.WriteLine();
    Console.WriteLine(passed ? "PASS (read-back). Please confirm the second tone came from a different device." : "FAIL");
    return passed ? 0 : 1;
}

bool Set(EDataFlow flow, ERole role, string id, string label)
{
    int hr = DefaultDeviceSwitcher.SetDefault(id, role);
    bool ok = false;
    for (int i = 0; hr >= 0 && !ok && i < 20; i++)
    {
        ok = audio.DefaultId(flow, role) == id;
        if (!ok)
        {
            Thread.Sleep(50);
        }
    }

    Console.WriteLine($"  {(ok ? "ok  " : "FAIL")}  {flow,-9} {role,-16} -> {label}  ({SpikeHost.Hex(hr)})");
    return ok;
}

static unsafe void PlayTone()
{
    // One second of a quiet 440 Hz sine, 48 kHz 16-bit mono, as an in-memory WAV file.
    const int rate = 48000;
    using MemoryStream stream = new();
    using BinaryWriter w = new(stream);
    w.Write("RIFF"u8); w.Write(36 + rate * 2); w.Write("WAVEfmt "u8); w.Write(16);
    w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
    w.Write("data"u8); w.Write(rate * 2);
    for (int i = 0; i < rate; i++)
    {
        double fade = Math.Min(1, Math.Min(i, rate - i) / 2400.0);
        w.Write((short)(Math.Sin(2 * Math.PI * 440 * i / rate) * 3000 * fade));
    }

    fixed (byte* wav = stream.ToArray())
    {
        // Without SND_ASYNC, PlaySound returns only when the tone has finished.
        if (!PInvoke.PlaySound((char*)wav, default, SND_FLAGS.SND_MEMORY | SND_FLAGS.SND_NODEFAULT))
        {
            Console.WriteLine($"  The tone could not be played (error {Marshal.GetLastPInvokeError()}).");
        }
    }
}
