using System.Diagnostics;
using TrayHub.Spikes;
using Windows.Devices.Bluetooth;
using Windows.Win32.Media.Audio;

/// <summary>Sends connect and disconnect requests, then watches what really happens.</summary>
internal sealed class HeadsetConnection(AudioEndpoints audio, BluetoothDevice device, Headset headset)
{
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(5);
    private readonly string[] _filters = [.. headset.Traces.Where(t => t.HasKsControl).Select(t => t.FilterId!).Distinct(StringComparer.OrdinalIgnoreCase)];
    private long? _linkUpSince;

    public HeadsetSnapshot Read()
    {
        List<Endpoint> outputs = Mine(EDataFlow.eRender);
        List<Endpoint> inputs = Mine(EDataFlow.eCapture);
        bool link = device.ConnectionStatus == BluetoothConnectionStatus.Connected;
        _linkUpSince = link ? _linkUpSince ?? Stopwatch.GetTimestamp() : null;
        TimeSpan held = _linkUpSince is long since ? Stopwatch.GetElapsedTime(since) : TimeSpan.Zero;
        return new HeadsetSnapshot(link, outputs.Any(e => e.IsActive), inputs.Any(e => e.IsActive), inputs.Count > 0, held);
    }

    public Task<bool> ConnectAsync() => AttemptAsync("connect", BluetoothAudioFilter.OneShotReconnect, ConnectionRule.IsReallyConnected);

    public Task<bool> DisconnectAsync() => AttemptAsync("disconnect", BluetoothAudioFilter.OneShotDisconnect, ConnectionRule.IsReallyDisconnected);

    private async Task<bool> AttemptAsync(string name, uint property, Func<HeadsetSnapshot, bool> reached)
    {
        long started = Stopwatch.GetTimestamp();
        string replies = Send(property);
        bool retried = false;
        HeadsetSnapshot now;
        while (true)
        {
            now = Read();
            TimeSpan elapsed = Stopwatch.GetElapsedTime(started);
            bool done = reached(now);
            if (done || elapsed >= GiveUpAfter)
            {
                Console.WriteLine($"  {(done ? "ok  " : "FAIL")}  {name,-10} {elapsed.TotalSeconds,5:F1} s{(retried ? ", retried" : "")}  " +
                                  $"link={Yes(now.LinkUp)} output={Yes(now.OutputActive)} microphone={Yes(now.InputActive)}  replies: {replies}");
                return done;
            }

            if (!retried && elapsed >= RetryAfter)
            {
                retried = true;
                replies += " | " + Send(property);
            }

            await Task.Delay(500);
        }
    }

    // Each reply only says whether Windows accepted the request, never whether it worked.
    private string Send(uint property) => string.Join(" ", _filters.Select(f => SpikeHost.Hex(BluetoothAudioFilter.Send(audio, f, property))));

    private List<Endpoint> Mine(EDataFlow flow) =>
        [.. audio.List(flow, AudioEndpoints.AllStates).Where(e => e.ContainerId == headset.ContainerId)];

    private static string Yes(bool value) => value ? "yes" : "no";
}
