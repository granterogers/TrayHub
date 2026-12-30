using TrayHub.Core;

namespace TrayHub.Shell;

/// <summary>Power saving. All changes run one after another on a thread of their own, as some take many seconds.</summary>
public sealed class PowerSavingService : IPowerSavingService
{
    private const string Area = "Power saving";
    private const int MostRetries = 6;
    private static readonly TimeSpan RetryEvery = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan LookEvery = TimeSpan.FromMinutes(1);   // For programs that have started or fallen silent.
    private static readonly TimeSpan AfterSwitchingApps = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan AfterWaking = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan TimeToConfirm = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ExitLimit = TimeSpan.FromSeconds(60);   // Radios are slow.
    private static readonly TimeSpan SignOutLimit = TimeSpan.FromSeconds(4);   // Windows gives a program about five.

    private readonly SerialWorker _worker = new(Area);
    private readonly PowerEngine _engine;   // Changed only on the worker.
    private readonly Func<bool> _startsAgain;
    private readonly Timer _look;
    private readonly Timer _front;
    private readonly Timer _woke;
    private readonly Timer _confirm;
    private ForegroundWatch? _watch;
    private IReadOnlyList<PowerOption> _options;
    private string _leftovers = "";
    private int _state;
    private int _switching;
    private int _retries = MostRetries;
    private uint _rate;   // To confirm, or zero.
    private bool _damaged;
    private int _ended;

    /// <param name="usingSound">The programs that play or record sound right now.</param>
    /// <param name="path">Where the user's own settings are kept meanwhile.</param>
    /// <param name="startsAgain">Whether TrayHub starts by itself at the next sign-in, and so carries on.</param>
    public PowerSavingService(Func<IReadOnlyCollection<int>> usingSound, string? path = null, Func<bool>? startsAgain = null)
    {
        _engine = new PowerEngine(path ?? DefaultPath, new PowerBackend(usingSound));
        _startsAgain = startsAgain ?? (() => StartWithWindows.IsEnabled);
        _damaged = _engine.WasDamaged;
        _options = PowerChoices.Options(_engine.Ticked);
        _state = (int)(_engine.IsOn ? PowerSaving.On : PowerSaving.Off);
        _look = new Timer(_ => _worker.Post(Look));
        _front = new Timer(_ => _worker.Post(_engine.RestApps));
        _woke = new Timer(_ => _worker.Post(CatchUp));
        _confirm = new Timer(_ => _worker.Post(() => AnswerRate(looksRight: false, asked: false)));
    }

    /// <summary>
    /// A packaged copy keeps it outside its package. Windows ends that copy without a word when removing it, too soon to put anything
    /// back, and deletes its other files. With this one left, installing it again brings the user's settings back.
    /// </summary>
    public static string DefaultPath => AppPackage.IsPackaged ? Path.Combine(Log.AppFolder, "Power", "power.json") : Path.Combine(Log.AppFolder, "power.json");

    public PowerSaving State => (PowerSaving)Volatile.Read(ref _state);

    public IReadOnlyList<PowerOption> Options => Volatile.Read(ref _options);

    public string Leftovers => Volatile.Read(ref _leftovers);

    public uint? RateToConfirm => Volatile.Read(ref _rate) is uint rate and not 0 ? rate : null;

    public event Action? Changed;

    public event Action<OperationResult>? Told;

    public void Start() => _worker.Post(() =>
    {
        if (_engine.UnconfirmedRate is not null)
        {
            // TrayHub stopped before the user could say that the screen looks right.
            Note(_engine.RevertRate());
        }

        CatchUp();
    });

    public void Recheck() => Wait(_woke, AfterWaking);   // Changes of screens come in bursts.

    public bool IsSaving() => State is PowerSaving.On or PowerSaving.TurningOn;

    public async Task<OperationResult> SetAsync(bool on)
    {
        if (Interlocked.Exchange(ref _switching, 1) != 0)
        {
            return OperationResult.Success();   // A second click. The first is still being dealt with.
        }

        if (on && _damaged)
        {
            _damaged = false;
            Volatile.Write(ref _switching, 0);
            return OperationResult.Failure("The record of your own settings was damaged. Check your power settings in Windows first, then try again.", SettingsPage.None);
        }

        Publish(on ? PowerSaving.TurningOn : PowerSaving.TurningOff);
        try
        {
            return await _worker.Run(() =>
            {
                _retries = MostRetries;
                IReadOnlyList<PowerLine> report = _engine.Switch(on);
                Note(report);
                AskAboutRate();
                return PowerSavingText.Outcome(on, report);
            });
        }
        catch (Exception ex)
        {
            Log.Error(Area, $"Could not turn it {(on ? "on" : "off")}", ex);
            return OperationResult.Failure(on ? "Couldn't keep a record of your own settings, so nothing was changed." : "Couldn't finish putting your settings back.", SettingsPage.None);
        }
        finally
        {
            Volatile.Write(ref _switching, 0);
            _worker.Post(Settled);
            await _worker.Run(() => true);
        }
    }

    public async Task<OperationResult> SetOptionAsync(PowerOptionKind kind, bool on)
    {
        try
        {
            return await _worker.Run(() =>
            {
                IReadOnlyList<PowerLine> report = _engine.Tick(kind, on);
                Volatile.Write(ref _options, PowerChoices.Options(_engine.Ticked));
                Log.Info(Area, $"{kind} is now {(on ? "ticked" : "unticked")}");
                Note(report);
                AskAboutRate();
                Settled();
                Changed?.Invoke();
                return _engine.IsOn ? PowerSavingText.Outcome(true, [.. report.Where(l => PowerChoices.KindOf(l.Key.Setting) == kind)]) : OperationResult.Success();
            });
        }
        catch (Exception ex)
        {
            Log.Error(Area, "Could not save a choice", ex);
            return OperationResult.Failure("Couldn't save that setting.", SettingsPage.None);
        }
    }

    public Task ConfirmRateAsync(bool looksRight) => _worker.Run(() =>
    {
        AnswerRate(looksRight, asked: true);
        return true;
    });

    public void SessionEnding(bool onlyThisApp)
    {
        if (IsSaving() && (onlyThisApp || !_startsAgain()))
        {
            // Quickly, as Windows does not wait long. What is left stays on record for the next start.
            PutBack(settle: false, SignOutLimit);
        }
    }

    /// <summary>Nothing may stay changed once TrayHub is gone, so this waits until the user's own settings are back.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _ended, 1) == 0)
        {
            foreach (Timer timer in new[] { _look, _front, _woke, _confirm })
            {
                timer.Dispose();
            }

            PutBack(settle: true, ExitLimit);
            _watch?.Dispose();
            _worker.Dispose();
        }
    }

    private void PutBack(bool settle, TimeSpan limit)
    {
        Task<bool> done = _worker.Run(() =>
        {
            if (_engine.IsOn || _engine.HasLeftovers)
            {
                Note(_engine.Switch(false, settle));
                Settled();
            }

            return true;
        });
        try
        {
            if (!done.Wait(limit))
            {
                Log.Info(Area, "There was no time to put everything back, so the next start does the rest");
            }
        }
        catch (AggregateException ex)
        {
            Log.Error(Area, "Could not put the settings back, so the next start tries again", ex);
        }
    }

    // The methods below run on the worker.
    private void CatchUp()
    {
        _retries = MostRetries;
        Note(_engine.Refresh());
        Settled();
    }

    private void Look()
    {
        if (_engine.HasLeftovers)
        {
            _retries--;
            Note(_engine.Refresh());
        }
        else
        {
            _engine.RestApps();
        }

        Settled();
    }

    private void AskAboutRate()
    {
        if (_engine.IsOn && _engine.UnconfirmedRate is uint rate)
        {
            Volatile.Write(ref _rate, rate);
            Wait(_confirm, TimeToConfirm);
            Changed?.Invoke();
        }
    }

    private void AnswerRate(bool looksRight, bool asked)
    {
        if (RateToConfirm is not uint rate)
        {
            return;
        }

        if (looksRight)
        {
            _engine.ConfirmRate(rate);
            Volatile.Write(ref _rate, 0);
        }
        else
        {
            Note(_engine.RevertRate());
            Volatile.Write(ref _rate, 0);
            if (!asked)
            {
                Told?.Invoke(OperationResult.Failure($"The screen went back to its usual refresh rate, as nobody said that {rate} Hz looks right.", SettingsPage.None));
            }
        }

        Log.Info(Area, looksRight ? $"{rate} Hz looks right" : $"{rate} Hz was undone");
        Changed?.Invoke();
    }

    /// <summary>After every change: tells the window, and waits for whatever comes next.</summary>
    private void Settled()
    {
        if (!_engine.IsOn)
        {
            Volatile.Write(ref _rate, 0);
        }

        bool trying = _engine.HasLeftovers && _retries > 0;
        string left = _engine.HasLeftovers && !trying ? PowerSavingText.Names(_engine.Entries.Select(e => e.Setting)) : "";
        bool news = Interlocked.Exchange(ref _leftovers, left) != left;
        if (Volatile.Read(ref _switching) == 0)
        {
            Publish(_engine.IsOn ? PowerSaving.On : trying ? PowerSaving.TurningOff : PowerSaving.Off);
        }

        if (news)
        {
            Changed?.Invoke();
        }

        if (_engine.SlowsApps && _watch is null)
        {
            _watch = new ForegroundWatch(_ => Wait(_front, AfterSwitchingApps));
        }
        else if (!_engine.SlowsApps && _watch is not null)
        {
            _watch.Dispose();
            _watch = null;
        }

        Wait(_look, trying ? RetryEvery : _engine.SlowsApps ? LookEvery : Timeout.InfiniteTimeSpan);
    }

    private void Wait(Timer timer, TimeSpan time)
    {
        if (Volatile.Read(ref _ended) == 0)
        {
            try
            {
                timer.Change(time, Timeout.InfiniteTimeSpan);
            }
            catch (ObjectDisposedException)
            {
                // Closing just now.
            }
        }
    }

    private void Publish(PowerSaving now)
    {
        if (Interlocked.Exchange(ref _state, (int)now) != (int)now)
        {
            Changed?.Invoke();
        }
    }

    // Programs by number only: the log is easily shared.
    private static void Note(IReadOnlyList<PowerLine> report)
    {
        if (report.Count > 0)
        {
            Log.Info(Area, string.Join(", ", report.GroupBy(l => l.Outcome).Select(g => $"{g.Key}: {string.Join(" ", g.Select(l => l.Key.Setting).Distinct())}")));
        }

        foreach (PowerLine line in report.Where(l => l.Outcome is PowerOutcome.Failed or PowerOutcome.Unresolved))
        {
            Log.Info(Area, $"{line.Key.Setting} ({line.Key.Scope}) {line.Outcome}: {line.Detail}");
        }
    }
}
