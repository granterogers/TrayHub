using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace TrayHub.Core;

/// <summary>
/// Times how long the internet takes to answer. It only opens a connection and closes it again, so it uses next to no data.
/// </summary>
public sealed class ReplyTimer
{
    // The server Windows itself uses to decide whether there is internet access, so no other company is contacted.
    // Source: ActiveWebProbeHost under HKLM\SYSTEM\CurrentControlSet\Services\NlaSvc\Parameters\Internet (build 26300).
    private const string Host = "www.msftconnecttest.com";
    private const int Port = 80;
    private const int Keep = 3;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(3);

    private readonly Queue<double> _recent = new();

    /// <summary>The middle of the last few times, so that one slow or lost reply does not change the icon. Null for no reply.</summary>
    public async Task<int?> MeasureAsync() => Add(await TimeOnceAsync());

    public int? Add(double? milliseconds)
    {
        _recent.Enqueue(milliseconds ?? double.PositiveInfinity);
        if (_recent.Count > Keep)
        {
            _recent.Dequeue();
        }

        double middle = _recent.Order().ElementAt((_recent.Count - 1) / 2);
        return double.IsInfinity(middle) ? null : (int)Math.Round(middle);
    }

    private static async Task<double?> TimeOnceAsync()
    {
        try
        {
            using CancellationTokenSource limit = new(Limit);
            IPAddress address = (await Dns.GetHostAddressesAsync(Host, limit.Token))[0];
            using Socket socket = new(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            long started = Stopwatch.GetTimestamp();
            await socket.ConnectAsync(address, Port, limit.Token);
            return Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException)
        {
            return null;
        }
    }
}

/// <summary>Works out how fast this PC is downloading from Windows' own counters. It sends nothing.</summary>
public sealed class DownloadMeter
{
    private Dictionary<string, long> _last = [];
    private long _lastTime;

    public double MeasureMbps()
    {
        Dictionary<string, long> now = [];
        foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                && n.GetIPProperties().GatewayAddresses.Count > 0)
            {
                now[n.Id] = n.GetIPStatistics().BytesReceived;
            }
        }

        double mbps = Fastest(_last, now, _lastTime == 0 ? TimeSpan.Zero : Stopwatch.GetElapsedTime(_lastTime));
        (_last, _lastTime) = (now, Stopwatch.GetTimestamp());
        return mbps;
    }

    /// <summary>A VPN's traffic also passes through the real adapter, so adding adapters together would count it twice.</summary>
    public static double Fastest(IReadOnlyDictionary<string, long> before, IReadOnlyDictionary<string, long> now, TimeSpan passed) =>
        passed <= TimeSpan.Zero ? 0
            : now.Where(n => before.ContainsKey(n.Key)).Select(n => Math.Max(0, n.Value - before[n.Key]) * 8 / passed.TotalSeconds / 1_000_000).DefaultIfEmpty(0).Max();
}
