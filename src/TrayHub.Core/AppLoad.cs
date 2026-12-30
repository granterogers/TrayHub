using System.Text.RegularExpressions;

namespace TrayHub.Core;

/// <summary>A running program of the user's.</summary>
/// <param name="Created">Start time. Windows reuses process numbers, so this tells them apart.</param>
/// <param name="Busy">Processor time used so far.</param>
/// <param name="Graphics">Time it has kept the graphics chips busy so far.</param>
/// <param name="GraphicsMemory">Bytes it holds in the own memory of a separate graphics chip.</param>
public readonly record struct AppProcess(int Pid, int Parent, long Created, string Path, TimeSpan Busy, TimeSpan Graphics = default, long GraphicsMemory = 0);

/// <summary>What an app uses, on average over the last few minutes.</summary>
/// <param name="Cores">Processor cores kept busy.</param>
/// <param name="Graphics">Share of a graphics chip's time. All its parts count, so it can pass 1.</param>
/// <param name="GraphicsMemory">Bytes held in a separate graphics chip at the moment. That can keep the chip awake, even with nothing to do.</param>
public sealed record AppUse(double Cores, double Graphics = 0, long GraphicsMemory = 0)
{
    private const long Gigabyte = 1L << 30;

    /// <summary>Less than this is common, and says little.</summary>
    private const long MuchMemory = Gigabyte / 4;

    // Windows has no figure for the power an app uses. A busy graphics chip counts like a busy processor core, which is on the low side.
    // Four gigabytes held count like a fifth of a core, so that such an app is listed, but below those that are really busy.
    private double Held => GraphicsMemory >= MuchMemory ? 0.05 * GraphicsMemory / Gigabyte : 0;

    public double Score => Cores + Graphics + Held;

    /// <summary>In words, as a share of the whole processor looks tiny even for an app that drains the battery.</summary>
    public string Describe() => Score < AppLoad.WorthShowing ? "Quiet"
        : Held > Cores + Graphics ? "Holds graphics memory"
        : (Cores + Graphics >= 0.5 ? "Very busy" : Cores + Graphics >= 0.1 ? "Busy" : "Light")
            + (Graphics >= 2 * Cores ? ", mostly graphics" : Graphics >= Cores / 2 ? ", some graphics" : "");

    public string Explain() => $"{Cores * 100:0}% of one processor core"
        + (Graphics >= 0.005 ? $" and {Graphics * 100:0}% of a graphics chip" : "") + ", on average over the last few minutes."
        + (Held > 0 ? $" It holds {(double)GraphicsMemory / Gigabyte:0.0} GB in the separate graphics chip, which can keep that chip awake. Closing it frees that; pausing does not." : "");
}

/// <summary>Works out which processes belong to one app, and which app keeps the processor and graphics busiest.</summary>
public sealed partial class AppLoad
{
    // Long enough that a short burst does not count for much.
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Spacing = TimeSpan.FromSeconds(50);
    private static readonly TimeSpan Shortest = TimeSpan.FromSeconds(1);

    private sealed record Look(TimeSpan At, Dictionary<int, AppProcess> Processes);

    private readonly List<Look> _looks = [];

    /// <summary>Remembers what every app has used by now.</summary>
    public void Add(TimeSpan now, IEnumerable<AppProcess> processes)
    {
        if (_looks.Count > 0 && now - _looks[^1].At > Window)
        {
            _looks.Clear();   // The PC slept, so an average over that time would be far too low.
        }

        // While the list is on screen this is called every two seconds. Keep about one a minute, and the latest.
        if (_looks.Count > 1 && _looks[^1].At - _looks[^2].At < Spacing)
        {
            _looks.RemoveAt(_looks.Count - 1);
        }

        _looks.Add(new Look(now, processes.DistinctBy(p => p.Pid).ToDictionary(p => p.Pid)));
        while (_looks.Count > 2 && now - _looks[1].At >= Window)
        {
            _looks.RemoveAt(0);
        }
    }

    /// <summary>What each app used on average, by its main program, the busiest first.</summary>
    public IReadOnlyList<(string Path, AppUse Use)> Busiest()
    {
        if (_looks.Count < 2 || _looks[^1].At - _looks[0].At < Shortest)
        {
            return [];
        }

        Dictionary<int, AppProcess> before = _looks[0].Processes;
        double time = (_looks[^1].At - _looks[0].At).TotalSeconds;
        AppProcess Before(AppProcess p) => before.TryGetValue(p.Pid, out AppProcess b) && b.Created == p.Created ? b : default;

        // The graphics figure can fall when a chip goes away or its driver restarts.
        AppUse Use(AppProcess[] parts) => new(parts.Sum(p => (p.Busy - Before(p).Busy).TotalSeconds) / time,
            parts.Sum(p => Math.Max(0, (p.Graphics - Before(p).Graphics).TotalSeconds)) / time, parts.Sum(p => p.GraphicsMemory));
        return [.. Group([.. _looks[^1].Processes.Values])
            .GroupBy(g => g[0].Path, StringComparer.OrdinalIgnoreCase)
            .Select(g => (g.Key, Use([.. g.SelectMany(parts => parts)])))
            .OrderByDescending(a => a.Item2.Score)];
    }

    /// <summary>Each app's main program with all of its processes, the main one first.</summary>
    /// <remarks>Source: groups() in crates/core/src/apps.rs in github.com/granterogers/EnergySaverSwitch</remarks>
    public static IReadOnlyList<IReadOnlyList<AppProcess>> Group(IReadOnlyList<AppProcess> all)
    {
        Dictionary<int, AppProcess> byPid = all.DistinctBy(p => p.Pid).ToDictionary(p => p.Pid);
        AppProcess Main(AppProcess process)
        {
            for (int i = 0; i < 16 && process.Parent != process.Pid && byPid.TryGetValue(process.Parent, out AppProcess parent) && IsPartOf(process, parent); i++)
            {
                process = parent;
            }

            return process;
        }

        return [.. byPid.Values.GroupBy(p => Main(p).Pid).Select(g => (AppProcess[])[byPid[g.Key], .. g.Where(p => p.Pid != g.Key)])];
    }

    // Being started by a program is not enough: launchers start other people's programs.
    private static bool IsPartOf(AppProcess child, AppProcess parent) => parent.Created <= child.Created
        && (Same(Path.GetFileName(child.Path), Path.GetFileName(parent.Path)) || Same(Path.GetFileName(child.Path), "msedgewebview2.exe")
            || child.Path.StartsWith(Path.GetDirectoryName(parent.Path) + "\\", StringComparison.OrdinalIgnoreCase));

    private static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

    /// <summary>The same for every version of an app, as many keep their version in the folder name.</summary>
    public static string KeyOf(string path) => VersionNumber().Replace(path, "#").ToLowerInvariant();

    [GeneratedRegex(@"\d+(\.\d+)+")]
    private static partial Regex VersionNumber();

    /// <summary>One fiftieth of a processor core. Compare it with <see cref="AppUse.Score"/>.</summary>
    public const double WorthShowing = 0.02;

    // Programs that run something else cannot be started again by name alone.
    private static readonly string[] Hosts = ["python", "pythonw", "node", "java", "javaw", "powershell", "pwsh", "cmd", "conhost", "openconsole", "ruby", "perl", "dotnet"];

    public static bool CanReopen(string path) => !Hosts.Contains(Path.GetFileNameWithoutExtension(path), StringComparer.OrdinalIgnoreCase);

    // Never offered. Anything in the Windows folder is left out as well.
    // Source: PROTECTED_PROCESSES in crates/core/src/catalog.rs in github.com/granterogers/EnergySaverSwitch
    private static readonly string[] Protected =
    [
        "explorer.exe", "msmpeng.exe", "mpdefendercoreservice.exe", "nissrv.exe", "mssense.exe", "sensendr.exe", "securityhealthservice.exe",
        "securityhealthsystray.exe", "csfalconservice.exe", "sentinelagent.exe", "ccmexec.exe", "microsoft.management.services.intunewindowsagent.exe",
        "travelmode.exe", "travelmode-settings.exe", "trayhub.exe",
    ];

    public static bool IsProtected(string path) => Protected.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
        || path.Contains(@"\dell\", StringComparison.OrdinalIgnoreCase);
}
