using System.Diagnostics;
using System.Runtime.InteropServices;
using TrayHub.Core;
using static TrayHub.Shell.OtherApps;
using static TrayHub.Shell.OtherWindows;

namespace TrayHub.Shell;

/// <summary>Watches the user's own apps. It leaves out Windows' own programs, other people's, and any it may not look at.</summary>
/// <param name="usingSound">The processes that play or record sound right now.</param>
public sealed class AppLoadService(Func<IReadOnlyCollection<int>> usingSound) : IAppLoadService
{
    private const string Area = "Apps";
    private const int Most = 5;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(4);
    private static readonly string WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";

    private static readonly uint OurSession = (uint)Process.GetCurrentProcess().SessionId;

    private readonly SerialWorker _worker = new(Area);
    private readonly AppLoad _load = new();   // Used only on the worker.
    private readonly Dictionary<int, Known> _known = [];
    private readonly Dictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<BusyApp> _busiest = [];
    private int _looking;

    public IReadOnlyList<BusyApp> Busiest => Volatile.Read(ref _busiest);

    public event Action? Changed;

    public void Look()
    {
        if (Interlocked.Exchange(ref _looking, 1) == 0)
        {
            _worker.Post(() =>
            {
                Volatile.Write(ref _looking, 0);
                _load.Add(Stopwatch.GetElapsedTime(0), RunningCheaply());
                Volatile.Write(ref _busiest, [.. _load.Busiest().Where(a => a.Cores >= AppLoad.WorthShowing).Take(Most).Select(a => new BusyApp(a.Path, NameOf(a.Path), a.Cores))]);
                Changed?.Invoke();
            });
        }
    }

    // Closing waits for the app, so it stays off the worker, which has to keep looking.
    public Task<CloseOutcome> CloseAsync(string path, bool force) => Task.Run(() =>
    {
        CloseOutcome outcome = Close(path, force);
        Log.Info(Area, $"Asked an app to close{(force ? " by force" : "")}: {outcome}");
        return outcome;
    });

    public Task<(IReadOnlyList<ClosedApp> Closed, IReadOnlyList<(string Key, CloseOutcome Outcome)> Left)> CloseAllAsync(IReadOnlyList<string> keys) => Task.Run(() =>
    {
        IReadOnlyCollection<int> sound = SoundUsers();
        var apps = AppLoad.Group(Running())
            .GroupBy(g => g[0].Path, StringComparer.OrdinalIgnoreCase)
            .Where(g => keys.Contains(AppLoad.KeyOf(g.Key)))
            .Select(g => (Path: g.Key, Id: StoreId(g.First()[0].Pid), Sound: g.SelectMany(p => p).Any(p => sound.Contains(p.Pid))))
            .ToArray();
        // All at once, as each may take its time.
        var results = apps.AsParallel().WithDegreeOfParallelism(Math.Max(1, apps.Length)).Select(a => (App: a, Outcome: a.Sound ? CloseOutcome.UsingSound : Close(a.Path, force: false))).ToArray();
        Log.Info(Area, $"Closing apps to save power: {string.Join(", ", results.GroupBy(r => r.Outcome).Select(g => $"{g.Count()} {g.Key}"))}");
        return ((IReadOnlyList<ClosedApp>)[.. results.Where(r => r.Outcome == CloseOutcome.Closed).Select(r => new ClosedApp(r.App.Path, r.App.Id))],
            (IReadOnlyList<(string, CloseOutcome)>)[.. results.Where(r => r.Outcome is CloseOutcome.StillRunning or CloseOutcome.UsingSound).Select(r => (AppLoad.KeyOf(r.App.Path), r.Outcome))]);
    });

    public Task ReopenAsync(IReadOnlyList<ClosedApp> apps) => Task.Run(() =>
    {
        HashSet<string> running = [.. Running().Select(p => AppLoad.KeyOf(p.Path))];
        foreach (ClosedApp app in apps.Where(a => !running.Contains(AppLoad.KeyOf(a.Path))))
        {
            // Anything above 32 means it worked.
            nint result = app.StoreId is string id
                ? ShellExecuteW(0, "open", $@"shell:AppsFolder\{id}", null, null, SW_SHOWMINNOACTIVE)
                : ShellExecuteW(0, "open", app.Path, null, Path.GetDirectoryName(app.Path), SW_SHOWMINNOACTIVE);
            Log.Info(Area, result > 32 ? "Opened an app again" : $"Could not open an app again ({result})");
        }
    });

    public void Dispose()
    {
        _worker.Post(() =>
        {
            foreach (int pid in _known.Keys.ToArray())
            {
                Forget(pid);
            }
        });
        _worker.Dispose();
    }

    private static CloseOutcome Close(string path, bool force)
    {
        AppProcess[] parts = PartsOf(path);
        if (parts.Length == 0)
        {
            return CloseOutcome.NotRunning;
        }

        if (force)
        {
            foreach (AppProcess part in parts)   // The main program first, or it might start its parts again.
            {
                Terminate(part);
            }

            return WaitUntilGone(path, Patience, null) ? CloseOutcome.Closed : CloseOutcome.StillRunning;
        }

        foreach (nint window in WindowsOf(parts))
        {
            PostMessageW(window, WM_CLOSE, 0, 0);
        }

        // Many apps only hide beside the clock. With no window left there is no question about unsaved work either.
        if (WaitUntilGone(path, Patience, parts))
        {
            return CloseOutcome.Closed;
        }

        parts = PartsOf(path);
        if (parts.Length > 0 && WindowsOf(parts).Count > 0)
        {
            return CloseOutcome.StillRunning;
        }

        AskToQuit(parts);
        return WaitUntilGone(path, Patience, null) ? CloseOutcome.Closed : CloseOutcome.StillRunning;
    }

    /// <param name="orHidden">Stops waiting once these have had no window for a second.</param>
    private static bool WaitUntilGone(string path, TimeSpan limit, AppProcess[]? orHidden)
    {
        long start = Stopwatch.GetTimestamp();
        int hidden = 0;
        while (Stopwatch.GetElapsedTime(start) < limit && hidden < 4)
        {
            Thread.Sleep(250);
            if (PartsOf(path).Length == 0)
            {
                return true;
            }

            hidden = orHidden is not null && WindowsOf(orHidden).Count == 0 ? hidden + 1 : 0;
        }

        return false;
    }

    /// <summary>Asks as Windows does when it signs out or an installer needs a program gone. The app may refuse.</summary>
    private static unsafe void AskToQuit(AppProcess[] parts)
    {
        if (parts.Length == 0)
        {
            return;
        }

        char* key = stackalloc char[CCH_RM_SESSION_KEY + 1];
        if (RmStartSession(out uint session, 0, key) != 0)
        {
            return;
        }

        try
        {
            RM_UNIQUE_PROCESS[] processes = [.. parts.Select(p => new RM_UNIQUE_PROCESS { dwProcessId = (uint)p.Pid, StartTimeLow = (uint)p.Created, StartTimeHigh = (uint)(p.Created >> 32) })];
            fixed (RM_UNIQUE_PROCESS* first = processes)
            {
                if (RmRegisterResources(session, 0, 0, (uint)processes.Length, first, 0, 0) == 0)
                {
                    uint error = RmShutdown(session, 0, 0);   // No flags, so it never forces.
                    if (error != 0)
                    {
                        Log.Info(Area, $"An app did not quit when asked ({error})");
                    }
                }
            }
        }
        finally
        {
            _ = RmEndSession(session);
        }
    }

    private static void Terminate(AppProcess process)
    {
        nint handle = OpenProcess(PROCESS_TERMINATE | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)process.Pid);
        if (handle == 0)
        {
            return;
        }

        try
        {
            if (GetProcessTimes(handle, out long created, out _, out _, out _) && created == process.Created)
            {
                TerminateProcess(handle, 1);
            }
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static AppProcess[] PartsOf(string path) =>
        [.. AppLoad.Group(Running()).Where(g => g[0].Path.Equals(path, StringComparison.OrdinalIgnoreCase)).SelectMany(g => g)];

    // Only what the user can see. Hidden windows do not expect to be closed.
    private static unsafe List<nint> WindowsOf(AppProcess[] parts)
    {
        List<nint> all = [];
        GCHandle list = GCHandle.Alloc(all);
        try
        {
            EnumWindows(&Each, GCHandle.ToIntPtr(list));
        }
        finally
        {
            list.Free();
        }

        return [.. all.Where(w => IsWindowVisible(w) && GetWindow(w, GW_OWNER) == 0
            && GetWindowThreadProcessId(w, out uint pid) != 0 && parts.Any(p => p.Pid == pid)
            && !(DwmGetWindowAttribute(w, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0))];

        [UnmanagedCallersOnly]
        static int Each(nint window, nint parameter)
        {
            ((List<nint>)GCHandle.FromIntPtr(parameter).Target!).Add(window);
            return 1;
        }
    }

    private IReadOnlyCollection<int> SoundUsers()
    {
        try
        {
            return usingSound();
        }
        catch (COMException ex)
        {
            Log.Error(Area, "Could not tell which apps use sound", ex);
            return [];
        }
    }

    private string NameOf(string path)
    {
        if (!_names.TryGetValue(path, out string? name))
        {
            try
            {
                name = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim();
            }
            catch (FileNotFoundException)
            {
                // Updated or removed meanwhile.
            }

            _names[path] = name = string.IsNullOrEmpty(name) ? Path.GetFileNameWithoutExtension(path) : name;
        }

        return name;
    }

    private static unsafe string? StoreId(int pid)
    {
        nint handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
        if (handle == 0)
        {
            return null;
        }

        try
        {
            char* id = stackalloc char[512];
            uint length = 512;
            return GetApplicationUserModelId(handle, ref length, id) == 0 && length > 1 ? new string(id, 0, (int)length - 1) : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    /// <summary>A program looked at before. Holding it open keeps Windows from giving its number to another.</summary>
    /// <param name="Handle">Zero when the program is not one to watch.</param>
    private readonly record struct Known(int Parent, nint Handle, string Path);

    // The numbers of all running programs cost next to nothing. Their details are dear, so those are asked for once.
    // Used only on the worker.
    private List<AppProcess> RunningCheaply()
    {
        HashSet<int> present = Numbers();
        if (present.Any(pid => !_known.ContainsKey(pid)))
        {
            foreach ((int pid, int parent) in Everything().Where(p => !_known.ContainsKey(p.Pid)))
            {
                nint handle = Open(pid);
                string? path = handle == 0 ? null : PathOf(handle);
                if (path is null && handle != 0)
                {
                    CloseHandle(handle);
                }

                _known[pid] = new Known(parent, path is null ? 0 : handle, path ?? "");
                present.Add(pid);   // It may have started since.
            }
        }

        foreach (int gone in _known.Keys.Where(k => !present.Contains(k)).ToArray())
        {
            Forget(gone);
        }

        List<AppProcess> found = [];
        foreach ((int pid, Known known) in _known)
        {
            if (known.Handle != 0 && Describe(known.Handle, pid, known.Parent, known.Path) is AppProcess process)
            {
                found.Add(process);
            }
        }

        return found;
    }

    private static unsafe HashSet<int> Numbers()
    {
        uint[] all = new uint[4096];
        fixed (uint* first = all)
        {
            return K32EnumProcesses(first, (uint)all.Length * sizeof(uint), out uint bytes)
                ? [.. all.Take((int)(bytes / sizeof(uint))).Where(pid => pid != 0).Select(pid => (int)pid)] : [];
        }
    }

    private void Forget(int pid)
    {
        if (_known.Remove(pid, out Known known) && known.Handle != 0)
        {
            CloseHandle(known.Handle);
        }
    }

    private static List<AppProcess> Running()
    {
        List<AppProcess> found = [];
        foreach ((int pid, int parent) in Everything())
        {
            nint handle = Open(pid);
            if (handle != 0)
            {
                if (PathOf(handle) is string path && Describe(handle, pid, parent, path) is AppProcess process)
                {
                    found.Add(process);
                }

                CloseHandle(handle);
            }
        }

        return found;
    }

    private static unsafe List<(int Pid, int Parent)> Everything()
    {
        List<(int, int)> found = [];
        nint snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if (snapshot == -1)
        {
            return found;
        }

        PROCESSENTRY32W entry = new() { dwSize = (uint)sizeof(PROCESSENTRY32W) };
        for (bool more = Process32FirstW(snapshot, &entry); more; more = Process32NextW(snapshot, &entry))
        {
            if (entry.th32ProcessID != 0)
            {
                found.Add(((int)entry.th32ProcessID, (int)entry.th32ParentProcessID));
            }
        }

        CloseHandle(snapshot);
        return found;
    }

    /// <summary>Zero for programs of other people or of Windows' own services, and those that may not be looked at.</summary>
    private static nint Open(int pid) => ProcessIdToSessionId((uint)pid, out uint session) && session == OurSession
        ? OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid) : 0;

    /// <summary>Null for a program that is never offered.</summary>
    private static unsafe string? PathOf(nint handle)
    {
        char* name = stackalloc char[1024];
        uint size = 1024;
        if (!QueryFullProcessImageNameW(handle, 0, name, ref size))
        {
            return null;
        }

        string path = new(name, 0, (int)size);
        return path.StartsWith(WindowsFolder, StringComparison.OrdinalIgnoreCase) || AppLoad.IsProtected(path) ? null : path;
    }

    // Both times count in units of 100 ns.
    private static AppProcess? Describe(nint handle, int pid, int parent, string path) =>
        GetProcessTimes(handle, out long created, out long ended, out long kernel, out long user) && ended == 0
            ? new AppProcess(pid, parent, created, path, TimeSpan.FromTicks(kernel + user)) : null;
}
