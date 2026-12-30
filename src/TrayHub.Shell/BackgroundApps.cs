using System.Globalization;
using System.Runtime.InteropServices;
using TrayHub.Core;
using static TrayHub.Shell.OtherApps;
using static TrayHub.Shell.Throttling;

namespace TrayHub.Shell;

/// <summary>Finds the user's programs that are neither in front nor using sound, and asks Windows to run them efficiently.</summary>
/// <remarks>Source: crates/win/src/process.rs in github.com/granterogers/EnergySaverSwitch</remarks>
internal static unsafe class BackgroundApps
{
    private static readonly string WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
    private static readonly uint OurSession = ProcessIdToSessionId((uint)Environment.ProcessId, out uint session) ? session : uint.MaxValue;

    /// <summary>Each as "number:start time:name", because Windows gives numbers out again.</summary>
    public static IReadOnlyList<string> Find(IReadOnlyCollection<int> usingSound)
    {
        List<string> found = [];
        char* name = stackalloc char[1024];
        foreach (RunningProgram program in RestingApps.Find(Running(), [.. InFront(), .. usingSound]))
        {
            if (!ProcessIdToSessionId((uint)program.Pid, out uint session) || session != OurSession)
            {
                continue;
            }

            // Refused for anything with more rights than TrayHub has.
            nint handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | Pausing.PROCESS_SET_INFORMATION, false, (uint)program.Pid);
            if (handle == 0)
            {
                continue;
            }

            uint size = 1024;
            if (QueryFullProcessImageNameW(handle, 0, name, ref size) && !new string(name, 0, (int)size).StartsWith(WindowsFolder, StringComparison.OrdinalIgnoreCase)
                && GetProcessTimes(handle, out long created, out _, out _, out _))
            {
                found.Add(string.Create(CultureInfo.InvariantCulture, $"{program.Pid}:{created}:{program.Name}"));
            }

            CloseHandle(handle);
        }

        return found;
    }

    /// <summary>0 when Windows decides, 1 when it runs efficiently, 2 when the program has asked for full speed.</summary>
    public static PowerAnswer Read(string target) => With(target, PROCESS_QUERY_LIMITED_INFORMATION, handle =>
    {
        PROCESS_POWER_THROTTLING_STATE state = new() { Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION };
        return !GetProcessInformation(handle, ProcessPowerThrottling, &state, (uint)sizeof(PROCESS_POWER_THROTTLING_STATE)) ? Refused()
            : new PowerAnswer((state.ControlMask & PROCESS_POWER_THROTTLING_EXECUTION_SPEED) == 0 ? 0u : (state.StateMask & PROCESS_POWER_THROTTLING_EXECUTION_SPEED) != 0 ? 1u : 2u);
    });

    public static PowerAnswer Write(string target, uint value) => With(target, PROCESS_QUERY_LIMITED_INFORMATION | Pausing.PROCESS_SET_INFORMATION, handle =>
    {
        uint speed = value == 1 ? PROCESS_POWER_THROTTLING_EXECUTION_SPEED : 0;
        PROCESS_POWER_THROTTLING_STATE state = new() { Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION, ControlMask = speed, StateMask = speed };
        return SetProcessInformation(handle, ProcessPowerThrottling, &state, (uint)sizeof(PROCESS_POWER_THROTTLING_STATE)) ? new PowerAnswer(value) : Refused();
    });

    private static PowerAnswer Refused()
    {
        int error = Marshal.GetLastPInvokeError();
        return PowerAnswer.Not(error == PowerPlan.ERROR_ACCESS_DENIED ? PowerFault.Denied : PowerFault.Failed, $"error {error}");
    }

    private static PowerAnswer With(string target, uint rights, Func<nint, PowerAnswer> use)
    {
        string[] parts = target.Split(':', 3);
        if (parts.Length != 3 || !uint.TryParse(parts[0], CultureInfo.InvariantCulture, out uint pid) || !long.TryParse(parts[1], CultureInfo.InvariantCulture, out long started))
        {
            return PowerAnswer.Not(PowerFault.Gone);
        }

        nint handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == 0)
        {
            return PowerAnswer.Not(PowerFault.Gone);
        }

        // Something can still hold a program that has ended, so look at that time too.
        bool same = GetProcessTimes(handle, out long created, out long ended, out _, out _) && created == started && ended == 0;
        CloseHandle(handle);
        if (!same)
        {
            return PowerAnswer.Not(PowerFault.Gone);
        }

        handle = OpenProcess(rights, false, pid);
        if (handle == 0)
        {
            return PowerAnswer.Not(PowerFault.Denied);
        }

        try
        {
            return use(handle);
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static List<RunningProgram> Running()
    {
        List<RunningProgram> found = [];
        nint snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if (snapshot == -1)
        {
            return found;
        }

        PROCESSENTRY32W entry = new() { dwSize = (uint)sizeof(PROCESSENTRY32W) };
        for (bool more = Process32FirstW(snapshot, &entry); more; more = Process32NextW(snapshot, &entry))
        {
            found.Add(new RunningProgram((int)entry.th32ProcessID, (int)entry.th32ParentProcessID, new string(entry.szExeFile)));
        }

        CloseHandle(snapshot);
        return found;
    }

    /// <summary>Store apps draw inside a window that belongs to Windows, so the windows within it count too.</summary>
    private static HashSet<int> InFront()
    {
        HashSet<int> found = [];
        nint window = Pausing.GetForegroundWindow();
        if (window != 0)
        {
            GCHandle set = GCHandle.Alloc(found);
            Add(window, found);
            EnumChildWindows(window, &Each, GCHandle.ToIntPtr(set));
            set.Free();
        }

        return found;

        static void Add(nint window, HashSet<int> found)
        {
            if (OtherWindows.GetWindowThreadProcessId(window, out uint pid) != 0)
            {
                found.Add((int)pid);
            }
        }

        [UnmanagedCallersOnly]
        static int Each(nint window, nint parameter)
        {
            Add(window, (HashSet<int>)GCHandle.FromIntPtr(parameter).Target!);
            return 1;
        }
    }
}
