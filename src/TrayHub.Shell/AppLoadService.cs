using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using TrayHub.Core;
using static TrayHub.Shell.OtherApps;
using static TrayHub.Shell.OtherWindows;

namespace TrayHub.Shell;

/// <summary>Watches the user's own apps. It leaves out Windows' own programs, other people's, and any it may not look at.</summary>
public sealed class AppLoadService : IAppLoadService
{
    private const string Area = "Apps";
    private const int Most = 5;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(4);
    private static readonly string WindowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";

    private static readonly uint OurSession = (uint)Process.GetCurrentProcess().SessionId;

    private readonly SerialWorker _worker = new(Area);
    private readonly AppLoad _load = new();   // Used only on the worker.
    private readonly GraphicsUse _graphics = new();   // This too.
    private readonly Dictionary<int, Known> _known = [];
    private readonly ConcurrentDictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<BusyApp> _busiest = [];
    private readonly AppPauser _pauser = new();
    private int _looking;

    private readonly Func<IReadOnlyCollection<int>> _usingSound;

    /// <param name="usingSound">The processes that play or record sound right now.</param>
    public AppLoadService(Func<IReadOnlyCollection<int>> usingSound)
    {
        _usingSound = usingSound;
        _pauser.Woken += () => Changed?.Invoke();
    }

    public IReadOnlyList<BusyApp> Busiest => Volatile.Read(ref _busiest);

    public IReadOnlyList<BusyApp> Paused => (BusyApp[])[.. _pauser.Paths.Select(p => new BusyApp(p, NameOf(p), new AppUse(0)))];

    public event Action? Changed;

    public void Look()
    {
        if (Interlocked.Exchange(ref _looking, 1) == 0)
        {
            _worker.Post(() =>
            {
                Volatile.Write(ref _looking, 0);
                List<AppProcess> running = RunningCheaply();
                _load.Add(Stopwatch.GetElapsedTime(0), running);
                if (_pauser.Paths.Length > 0)
                {
                    _pauser.Check(AppLoad.Group(running).SelectMany(g => g.Select(p => (g[0].Path, p.Pid))).ToLookup(p => p.Path, p => p.Pid, StringComparer.OrdinalIgnoreCase));
                }

                Volatile.Write(ref _busiest, [.. _load.Busiest().Where(a => a.Use.Score >= AppLoad.WorthShowing).Take(Most).Select(a => new BusyApp(a.Path, NameOf(a.Path), a.Use))]);
                Changed?.Invoke();
            });
        }
    }

    // Closing waits for the app, so it stays off the worker, which has to keep looking.
    public Task<AppOutcome> CloseAsync(string path, bool force) => Task.Run(() =>
    {
        AppOutcome outcome = Close(path, force);
        Log.Info(Area, $"Asked an app to close{(force ? " by force" : "")}: {outcome}");
        return outcome;
    });

    public Task<(IReadOnlyList<ClosedApp> Closed, IReadOnlyList<(string Key, AppOutcome Outcome)> Left)> CloseAllAsync(IReadOnlyList<string> keys) => Task.Run(() =>
    {
        IReadOnlyCollection<int> sound = _usingSound();   // If this fails nothing closes, as one of them may be in a call.
        var apps = AppLoad.Group(Running())
            .GroupBy(g => g[0].Path, StringComparer.OrdinalIgnoreCase)
            .Where(g => keys.Contains(AppLoad.KeyOf(g.Key)))
            .Select(g => (Path: g.Key, Id: StoreId(g.First()[0].Pid), Reason: ReasonToLeave(g.SelectMany(p => p), sound)))
            .ToArray();
        // All at once, as each may take its time.
        var results = apps.AsParallel().WithDegreeOfParallelism(Math.Max(1, apps.Length)).Select(a => (App: a, Outcome: a.Reason ?? (AppLoad.CanReopen(a.Path) ? Close(a.Path, force: false) : AppOutcome.NotPossible))).ToArray();
        Log.Info(Area, $"Closing apps to save power: {string.Join(", ", results.GroupBy(r => r.Outcome).Select(g => $"{g.Count()} {g.Key}"))}");
        return ((IReadOnlyList<ClosedApp>)[.. results.Where(r => r.Outcome == AppOutcome.Done).Select(r => new ClosedApp(r.App.Path, r.App.Id))],
            (IReadOnlyList<(string, AppOutcome)>)[.. results.Where(r => r.Outcome is not (AppOutcome.Done or AppOutcome.NotRunning)).Select(r => (AppLoad.KeyOf(r.App.Path), r.Outcome))]);
    });

    // One at a time, so that the check for held up input blames the right one.
    public Task<AppOutcome> PauseAsync(string path) => Task.Run(() =>
    {
        AppOutcome outcome = _pauser.Pause(path, () => PartsOf(path), WindowsOf);
        Log.Info(Area, $"Pausing an app: {outcome}");
        Changed?.Invoke();
        return outcome;
    });

    public Task<(IReadOnlyList<string> Paused, IReadOnlyList<(string Key, AppOutcome Outcome)> Left)> PauseAllAsync(IReadOnlyList<string> keys) => Task.Run(() =>
    {
        IReadOnlyCollection<int> sound = _usingSound();   // If this fails nothing pauses, as one of them may be in a call.
        string[] already = _pauser.Paths;   // By the user, who also decides when they carry on.
        List<string> paused = [];
        List<(string, AppOutcome)> left = [];
        foreach (var app in AppLoad.Group(Running()).GroupBy(g => g[0].Path, StringComparer.OrdinalIgnoreCase)
            .Where(g => keys.Contains(AppLoad.KeyOf(g.Key)) && !already.Contains(g.Key, StringComparer.OrdinalIgnoreCase)))
        {
            AppOutcome outcome = ReasonToLeave(app.SelectMany(p => p), sound) ?? _pauser.Pause(app.Key, () => PartsOf(app.Key), WindowsOf);
            if (outcome == AppOutcome.Done)
            {
                paused.Add(app.Key);
            }
            else if (outcome != AppOutcome.NotRunning)
            {
                left.Add((AppLoad.KeyOf(app.Key), outcome));
            }
        }

        Log.Info(Area, $"Pausing apps to save power: {paused.Count} paused{string.Concat(left.GroupBy(l => l.Item2).Select(g => $", {g.Count()} {g.Key}"))}");
        Changed?.Invoke();
        return ((IReadOnlyList<string>)paused, (IReadOnlyList<(string, AppOutcome)>)left);
    });

    public Task WakeAsync(IReadOnlyList<string> paths) => Task.Run(() =>
    {
        int woken = paths.Count(_pauser.Wake);
        Log.Info(Area, $"Woke {woken} paused app{(woken == 1 ? "" : "s")}");
        Changed?.Invoke();
    });

    public void WakeAll() => _pauser.Dispose();

    private static AppOutcome? ReasonToLeave(IEnumerable<AppProcess> parts, IReadOnlyCollection<int> sound)
    {
        AppProcess[] all = [.. parts];
        return all.Any(p => sound.Contains(p.Pid)) ? AppOutcome.UsingSound
            : GetWindowThreadProcessId(Pausing.GetForegroundWindow(), out uint front) != 0 && all.Any(p => p.Pid == front) ? AppOutcome.InUse
            : null;
    }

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
        _pauser.Dispose();
        _worker.Post(() =>
        {
            foreach (int pid in _known.Keys.ToArray())
            {
                Forget(pid);
            }
        });
        _worker.Dispose();
    }

    private AppOutcome Close(string path, bool force)
    {
        _pauser.Wake(path);   // A paused app cannot answer.
        AppProcess[] parts = PartsOf(path);
        if (parts.Length == 0)
        {
            return AppOutcome.NotRunning;
        }

        if (force)
        {
            foreach (AppProcess part in parts)   // The main program first, or it might start its parts again.
            {
                Terminate(part);
            }

            return WaitUntilGone(path, Patience, null) ? AppOutcome.Done : AppOutcome.StillRunning;
        }

        foreach (nint window in WindowsOf(parts))
        {
            PostMessageW(window, WM_CLOSE, 0, 0);
        }

        // Many apps only hide beside the clock. With no window left there is no question about unsaved work either.
        if (WaitUntilGone(path, Patience, parts))
        {
            return AppOutcome.Done;
        }

        parts = PartsOf(path);
        if (parts.Length > 0 && WindowsOf(parts).Count > 0)
        {
            return AppOutcome.StillRunning;
        }

        AskToQuit(parts);
        return WaitUntilGone(path, Patience, null) ? AppOutcome.Done : AppOutcome.StillRunning;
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

        _graphics.Refresh();
        List<AppProcess> found = [];
        foreach ((int pid, Known known) in _known)
        {
            if (known.Handle != 0 && Describe(known.Handle, pid, known.Parent, known.Path) is AppProcess process)
            {
                (TimeSpan busy, long memory) = _graphics.Read(known.Handle);
                found.Add(process with { Graphics = busy, GraphicsMemory = memory });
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
    private static nint Open(int pid)
    {
        if (!ProcessIdToSessionId((uint)pid, out uint session) || session != OurSession)
        {
            return 0;
        }

        // The first is needed for graphics use. A few programs allow only the second.
        nint handle = OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
        return handle != 0 ? handle : OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
    }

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
