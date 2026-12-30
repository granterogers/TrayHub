using System.Diagnostics;
using TrayHub.Core;
using static TrayHub.Shell.OtherApps;
using static TrayHub.Shell.OtherWindows;
using static TrayHub.Shell.Pausing;

namespace TrayHub.Shell;

/// <summary>
/// Pauses programs and wakes them again. Windows wakes them by itself when TrayHub ends, however that happens,
/// so none can stay frozen for good.
/// </summary>
/// <remarks>
/// The taskbar, Alt+Tab and tray icons only send a message to the app, which a frozen one never reads. So it may run for
/// a moment each time the user switches windows, and now and then besides. If that brings its window up, it stays awake.
/// </remarks>
internal sealed class AppPauser : IDisposable
{
    private const string Area = "Apps";
    private static readonly TimeSpan MinimiseLimit = TimeSpan.FromSeconds(1);

    // Windows waits 300 ms or more for a program that handles all input, and otherwise answers in well under a millisecond.
    // Source: LowLevelHooksTimeout in https://learn.microsoft.com/en-us/windows/win32/winmsg/lowlevelmouseproc
    private static readonly TimeSpan HeldUp = TimeSpan.FromMilliseconds(150);

    private static readonly TimeSpan Glimpse = TimeSpan.FromMilliseconds(60);
    private static readonly TimeSpan BetweenGlimpses = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan BetweenEagerGlimpses = TimeSpan.FromMilliseconds(300);
    private const int EagerGlimpses = 6;   // The request can come a while after the click that made it.

    private readonly record struct Frozen(nint State, nint Process);

    /// <param name="Windows">All of its windows, each minimised.</param>
    /// <param name="Minimised">Those that were not before.</param>
    private sealed record Held(Dictionary<int, Frozen> Parts, nint[] Windows, nint[] Minimised);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Held> _held = new(StringComparer.OrdinalIgnoreCase);
    private string[] _paths = [];
    private ForegroundWatch? _watch;
    private readonly Timer _glimpses;
    private int _eager;

    public AppPauser() => _glimpses = new Timer(_ => LetThemLook());

    /// <summary>Raised on a background thread when an app was woken by bringing up its window.</summary>
    public event Action? Woken;

    /// <summary>A copy, so that the panel never waits while an app is being paused.</summary>
    public string[] Paths => Volatile.Read(ref _paths);

    /// <param name="parts">Finds the app's processes, the main one first.</param>
    /// <param name="windows">Finds the windows of those that the user can see.</param>
    public AppOutcome Pause(string path, Func<AppProcess[]> parts, Func<AppProcess[], List<nint>> windows)
    {
        lock (_lock)
        {
            if (_held.ContainsKey(path))
            {
                return AppOutcome.Done;
            }

            AppProcess[] found = parts();
            if (found.Length == 0)
            {
                return AppOutcome.NotRunning;
            }

            // Otherwise Windows brings an app that was in front back there once the flyout closes, which would wake it at once.
            nint[] all = [.. windows(found)];
            nint[] minimised = [.. all.Where(w => !IsIconic(w))];
            foreach (nint window in minimised)
            {
                ShowWindowAsync(window, SW_SHOWMINNOACTIVE);
            }

            long start = Stopwatch.GetTimestamp();
            while (minimised.Any(w => !IsIconic(w)) && Stopwatch.GetElapsedTime(start) < MinimiseLimit)
            {
                Thread.Sleep(20);
            }

            Held held = new([], all, minimised);
            AppOutcome outcome = AppOutcome.Done;
            for (int round = 0; round < 5 && outcome == AppOutcome.Done; round++)   // It may start another part meanwhile.
            {
                AppProcess[] more = [.. (round == 0 ? found : parts()).Where(p => !held.Parts.ContainsKey(p.Pid))];
                if (more.Length == 0)
                {
                    break;
                }

                foreach (AppProcess part in more)
                {
                    if (!Freeze(part, held.Parts))
                    {
                        outcome = AppOutcome.NotPossible;
                        break;
                    }
                }
            }

            if (outcome == AppOutcome.Done && InputIsHeldUp())
            {
                outcome = AppOutcome.HandlesInput;
            }

            if (outcome != AppOutcome.Done)
            {
                Release(held);
                return outcome;
            }

            _held[path] = held;
            Volatile.Write(ref _paths, [.. _held.Keys]);
            _watch ??= new ForegroundWatch(OnForeground);
            _glimpses.Change(BetweenGlimpses, Timeout.InfiniteTimeSpan);
            return AppOutcome.Done;
        }
    }

    /// <returns>Whether it was paused.</returns>
    public bool Wake(string path)
    {
        lock (_lock)
        {
            if (!_held.Remove(path, out Held? held))
            {
                return false;
            }

            Volatile.Write(ref _paths, [.. _held.Keys]);
            Release(held);
            if (_held.Count == 0)
            {
                _watch?.Dispose();
                _watch = null;
                _glimpses.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }

            return true;
        }
    }

    /// <summary>Lets go of apps that have ended, and wakes any that has a new process, as the user has started it again.</summary>
    /// <param name="running">Each running app with the numbers of its processes.</param>
    public void Check(ILookup<string, int> running)
    {
        lock (_lock)
        {
            foreach ((string path, Held held) in _held.ToArray())
            {
                int[] now = [.. running[path]];
                if (now.Length == 0 || now.Any(pid => !held.Parts.ContainsKey(pid)))
                {
                    Wake(path);
                }
            }
        }
    }

    public void Dispose()
    {
        foreach (string path in Paths)
        {
            Wake(path);
        }
    }

    // Off the thread of the watch, which Wake may end.
    private void OnForeground(int pid) => _ = Task.Run(() =>
    {
        lock (_lock)
        {
            if (_held.Count == 0)
            {
                return;
            }

            if (_held.FirstOrDefault(h => h.Value.Parts.ContainsKey(pid)).Key is not string path)
            {
                _eager = EagerGlimpses;
                _glimpses.Change(BetweenEagerGlimpses, Timeout.InfiniteTimeSpan);
                return;
            }

            Wake(path);
        }

        ReportWoken();
    });

    private void ReportWoken()
    {
        Log.Info(Area, "Woke an app, as its window was brought up");
        Woken?.Invoke();
    }

    private void LetThemLook()
    {
        bool woken = false;
        lock (_lock)
        {
            if (_held.Count == 0)
            {
                return;
            }

            ChangeAll(ProcessStateChangeResume);
            Thread.Sleep(Glimpse);
            ChangeAll(ProcessStateChangeSuspend);
            foreach (string path in _held.Where(h => h.Value.Windows.Any(w => IsWindowVisible(w) && !IsIconic(w))).Select(h => h.Key).ToArray())
            {
                woken |= Wake(path);
            }

            if (_held.Count > 0)
            {
                _glimpses.Change(_eager > 0 ? BetweenEagerGlimpses : BetweenGlimpses, Timeout.InfiniteTimeSpan);
                _eager = Math.Max(0, _eager - 1);
            }
        }

        if (woken)
        {
            ReportWoken();
        }
    }

    private void ChangeAll(int change)
    {
        foreach (Frozen part in _held.Values.SelectMany(h => h.Parts.Values))
        {
            _ = NtChangeProcessState(part.State, part.Process, change, 0, 0, 0);   // Fails only for one that has ended.
        }
    }

    private static bool Freeze(AppProcess part, Dictionary<int, Frozen> parts)
    {
        nint process = OpenProcess(PROCESS_SUSPEND_RESUME | PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)part.Pid);
        if (process == 0)
        {
            return !IsRunning(part);
        }

        bool keep = false;
        try
        {
            if (!GetProcessTimes(process, out long created, out long ended, out _, out _) || created != part.Created || ended != 0)
            {
                return true;   // It ended meanwhile, so there is nothing to pause.
            }

            if (NtCreateProcessStateChange(out nint state, PROCESS_STATE_CHANGE_STATE, 0, process, 0) != 0)
            {
                return false;
            }

            if (NtChangeProcessState(state, process, ProcessStateChangeSuspend, 0, 0, 0) != 0)
            {
                CloseHandle(state);
                return false;
            }

            parts[part.Pid] = new Frozen(state, process);
            return keep = true;
        }
        catch (EntryPointNotFoundException)
        {
            return false;   // Older than Windows 11.
        }
        finally
        {
            if (!keep)
            {
                CloseHandle(process);
            }
        }
    }

    private static bool IsRunning(AppProcess part)
    {
        nint process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)part.Pid);
        if (process == 0)
        {
            return false;
        }

        bool running = GetProcessTimes(process, out long created, out long ended, out _, out _) && created == part.Created && ended == 0;
        CloseHandle(process);
        return running;
    }

    private static void Release(Held held)
    {
        foreach (Frozen part in held.Parts.Values)
        {
            CloseHandle(part.State);
            CloseHandle(part.Process);
        }

        foreach (nint window in held.Minimised.Where(IsIconic))
        {
            ShowWindowAsync(window, SW_SHOWNOACTIVATE);
        }
    }

    // Windows passes every key press and mouse movement through the programs that asked for them, and waits for each.
    // A movement by one pixel and back, and the release of a key that no keyboard has, show whether one of those is frozen.
    private static unsafe bool InputIsHeldUp()
    {
        INPUT* inputs = stackalloc INPUT[3];
        inputs[0] = new INPUT { type = INPUT_MOUSE, data = new InputData { mi = new MOUSEINPUT { dx = 1, dwFlags = MOUSEEVENTF_MOVE } } };
        inputs[1] = new INPUT { type = INPUT_MOUSE, data = new InputData { mi = new MOUSEINPUT { dx = -1, dwFlags = MOUSEEVENTF_MOVE } } };
        inputs[2] = new INPUT { type = INPUT_KEYBOARD, data = new InputData { ki = new KEYBDINPUT { wVk = UnassignedKey, dwFlags = KEYEVENTF_KEYUP } } };
        long start = Stopwatch.GetTimestamp();
        _ = SendInput(3, inputs, sizeof(INPUT));
        return Stopwatch.GetElapsedTime(start) > HeldUp;
    }
}
