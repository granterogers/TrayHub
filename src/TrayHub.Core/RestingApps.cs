namespace TrayHub.Core;

public readonly record struct RunningProgram(int Pid, int Parent, string Name);

/// <summary>Works out which programs nobody is waiting for.</summary>
/// <remarks>Source: resting() in crates/core/src/apps.rs in github.com/granterogers/EnergySaverSwitch</remarks>
public static class RestingApps
{
    // Never slowed. Everything in the Windows folder is left out as well.
    // Source: PROTECTED_PROCESSES in crates/core/src/catalog.rs in github.com/granterogers/EnergySaverSwitch
    private static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase)
    {
        "system", "registry", "smss.exe", "csrss.exe", "wininit.exe", "winlogon.exe", "services.exe", "lsass.exe", "svchost.exe", "dwm.exe", "explorer.exe",
        "fontdrvhost.exe", "sihost.exe", "audiodg.exe", "smartscreen.exe", "trustedinstaller.exe", "tiworker.exe", "usoclient.exe", "narrator.exe", "magnify.exe",
        "osk.exe", "ctfmon.exe",
    };

    private static bool IsProtected(string name) => name.Length == 0 || Protected.Contains(name) || AppLoad.IsProtected(name) || name.StartsWith("dell", StringComparison.OrdinalIgnoreCase);

    /// <param name="busy">Those in front or using sound. Everything that belongs to the same app is spared with them.</param>
    public static IReadOnlyList<RunningProgram> Find(IReadOnlyList<RunningProgram> all, IReadOnlyCollection<int> busy)
    {
        Dictionary<int, RunningProgram> byPid = all.DistinctBy(p => p.Pid).ToDictionary(p => p.Pid);
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        foreach (int pid in busy)
        {
            // The program that started it too, as far up as the desktop.
            int at = pid;
            for (int i = 0; i < 8 && byPid.TryGetValue(at, out RunningProgram program) && !IsProtected(program.Name); i++)
            {
                names.Add(program.Name);
                at = program.Parent == at ? -1 : program.Parent;
            }
        }

        HashSet<int> spared = [.. all.Where(p => names.Contains(p.Name)).Select(p => p.Pid)];
        while (all.Where(p => spared.Contains(p.Parent)).Count(p => spared.Add(p.Pid)) > 0)
        {
            // Children of children.
        }

        return [.. all.Where(p => p.Pid != 0 && !spared.Contains(p.Pid) && !IsProtected(p.Name))];
    }
}
