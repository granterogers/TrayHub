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
    // The servers Windows itself uses to decide whether there is internet access, so no other company is contacted.
    // The first has only IPv4 addresses and the second only IPv6 ones. After a connection restarts, one kind can work
    // a minute or more before the other, and browsers use whichever does.
    // Source: ActiveWebProbeHost and ActiveWebProbeHostV6 under HKLM\SYSTEM\CurrentControlSet\Services\NlaSvc\Parameters\Internet (build 26300).
    private const string Host = "www.msftconnecttest.com";
    private const string HostV6 = "ipv6.msftconnecttest.com";
    private const int Port = 80;
    private const int Keep = 3;
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan HeadStart = TimeSpan.FromMilliseconds(600);   // Normally enough for the first, so the second is not contacted.

    private readonly Queue<double> _recent = new();

    /// <summary>The middle of the last few times, so that one slow or lost reply does not change the icon. Null for no reply, until the next one arrives.</summary>
    public async Task<int?> MeasureAsync() => Add(await TimeOnceAsync());

    public int? Add(double? milliseconds)
    {
        if (milliseconds is not null && _recent.Count > 0 && double.IsInfinity(Middle()))
        {
            _recent.Clear();   // It is back, so the lost ones no longer count.
        }

        _recent.Enqueue(milliseconds ?? double.PositiveInfinity);
        if (_recent.Count > Keep)
        {
            _recent.Dequeue();
        }

        return Middle() is var middle && double.IsInfinity(middle) ? null : (int)Math.Round(middle);
    }

    /// <summary>The first of two to give a time. The second is asked only when the first has failed or is slow.</summary>
    public static async Task<double?> FirstReplyAsync(Func<Task<double?>> first, Func<Task<double?>> second, TimeSpan headStart)
    {
        Task<double?> one = first();
        if (await Task.WhenAny(one, Task.Delay(headStart)) == one && await one is double quick)
        {
            return quick;
        }

        Task<double?> two = second();
        Task<double?> sooner = await Task.WhenAny(one, two);
        return await sooner ?? await (sooner == one ? two : one);
    }

    private double Middle() => _recent.Order().ElementAt((_recent.Count - 1) / 2);

    private static async Task<double?> TimeOnceAsync()
    {
        CancellationTokenSource stop = new();
        try
        {
            return await FirstReplyAsync(() => TimeOnceAsync(Host, stop.Token), () => TimeOnceAsync(HostV6, stop.Token), HeadStart);
        }
        finally
        {
            stop.Cancel();   // Not disposed, as the slower one may still be using it.
        }
    }

    private static async Task<double?> TimeOnceAsync(string host, CancellationToken stop)
    {
        try
        {
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
            limit.CancelAfter(Limit);
            IPAddress address = (await Dns.GetHostAddressesAsync(host, limit.Token))[0];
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
