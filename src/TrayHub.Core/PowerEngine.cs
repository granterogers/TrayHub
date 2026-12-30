namespace TrayHub.Core;

public enum PowerFault
{
    None,

    /// <summary>This PC has no such control.</summary>
    Unsupported,

    /// <summary>A policy, or missing rights, prevents it.</summary>
    Denied,

    /// <summary>The screen, radio, power plan or program is not there at the moment.</summary>
    Gone,
    Failed,
}

/// <summary>What Windows said to reading or changing a value.</summary>
public readonly record struct PowerAnswer(uint Value, PowerFault Fault = PowerFault.None, string Detail = "")
{
    public bool Ok => Fault == PowerFault.None;

    public static PowerAnswer Not(PowerFault fault, string detail = "") => new(0, fault, detail);
}

/// <summary>Everything the engine needs from Windows.</summary>
public interface IPowerBackend
{
    /// <summary>The power plan, screens, radios or programs that have this setting now. Null when that can't be told.</summary>
    IReadOnlyList<string>? Targets(PowerSettingId setting);

    PowerAnswer Read(PowerKey key);

    PowerAnswer Write(PowerKey key, uint value);

    /// <summary>Makes changes to a power plan count.</summary>
    PowerAnswer Commit();

    /// <summary>Windows dims the screen while its Energy Saver is on. That is not the user's doing.</summary>
    bool IsEnergySaverOn { get; }

    /// <summary>Lets a quarter of a second pass.</summary>
    void Pause();
}

public enum PowerOutcome { Applied, AlreadySet, Restored, KeptYourChange, Skipped, Failed, Unresolved }

public sealed record PowerLine(PowerKey Key, PowerOutcome Outcome, uint Value, string Detail = "");

/// <summary>Changes settings to save power, and puts the user's own back.</summary>
/// <remarks>
/// It reads the originals, saves them, changes the settings, checks them, and saves the result. So whenever TrayHub or the PC stops,
/// the saved file and the current values tell the next run what still has to be put back.
/// Source: crates/core/src/engine.rs in github.com/granterogers/EnergySaverSwitch, by the same author
/// </remarks>
public sealed class PowerEngine
{
    private const int SettlePauses = 16;
    private const int SaverPauses = 12;
    private static readonly Func<PowerSettingId, bool> All = _ => true;
    private static readonly Func<PowerSettingId, bool> None = _ => false;

    private readonly string _path;
    private readonly IPowerBackend _windows;
    private PowerJournal _journal;

    public PowerEngine(string path, IPowerBackend windows)
    {
        (_path, _windows) = (path, windows);
        PowerJournal? saved = PowerJournal.Load(path);
        if (saved is null)
        {
            WasDamaged = true;
            foreach (string file in new[] { path, path + ".bak" }.Where(File.Exists))
            {
                File.Move(file, file + ".damaged", overwrite: true);
            }
        }

        _journal = saved ?? new PowerJournal();
    }

    /// <summary>The record of the user's own settings could not be read. It was put aside.</summary>
    public bool WasDamaged { get; }

    public bool IsOn => _journal.IsOn;

    public IReadOnlyList<PowerEntry> Entries => _journal.Entries;

    /// <summary>Off, but not everything is back yet.</summary>
    public bool HasLeftovers => !IsOn && _journal.Entries.Count > 0;

    public IReadOnlyList<PowerOptionKind> Ticked => _journal.Ticked ?? PowerChoices.Usual;

    public bool SlowsApps => IsOn && Ticked.Contains(PowerOptionKind.SlowApps);

    /// <summary>A new refresh rate that the user has not said looks right.</summary>
    public uint? UnconfirmedRate => _journal.Entries.FirstOrDefault(e => e.Setting == PowerSettingId.RefreshRate && e.Status == PowerEntryStatus.Applied)?.Applied is uint rate
        && rate != _journal.ConfirmedRate ? rate : null;

    /// <param name="settle">Watch for a few seconds whether Windows puts the old brightness back.</param>
    public IReadOnlyList<PowerLine> Switch(bool on, bool settle = true) => Match(j => j.IsOn = on, All, settle);

    /// <summary>While saving, the change counts at once. Settings of other boxes that the user has changed since stay as they are.</summary>
    public IReadOnlyList<PowerLine> Tick(PowerOptionKind kind, bool ticked) =>
        Match(j => j.Ticked = [.. Ticked.Where(k => k != kind), .. ticked ? new[] { kind } : []], s => PowerChoices.KindOf(s) == kind, settle: true);

    /// <summary>After starting, sleep or a change of screens. Finishes what an earlier run left, and respects what the user has changed.</summary>
    public IReadOnlyList<PowerLine> Refresh() => IsOn || HasLeftovers ? Match(_ => { }, None, settle: true) : [];

    public void ConfirmRate(uint rate)
    {
        _journal.ConfirmedRate = rate;
        _journal.Save(_path);
    }

    /// <summary>Puts the refresh rate back, and leaves it alone until power saving is next switched on.</summary>
    public IReadOnlyList<PowerLine> RevertRate()
    {
        List<PowerLine> report = [];
        foreach (PowerKey key in _journal.Entries.Where(e => e.Setting == PowerSettingId.RefreshRate).Select(e => e.Key).ToArray())
        {
            Restore(key, ours: false, report);
            if (Find(key) is null && _windows.Read(key) is { Ok: true, Value: uint now })
            {
                _journal.Entries.Add(new PowerEntry { Setting = key.Setting, Scope = key.Scope, Target = key.Target, Original = now, Intended = now, Status = PowerEntryStatus.Released });
            }
        }

        _journal.Save(_path);
        return report;
    }

    /// <summary>Slows programs that went to the background and frees those that came forward. It runs often, so it leaves all else alone.</summary>
    public void RestApps()
    {
        if (!SlowsApps || _windows.Targets(PowerSettingId.AppEfficiency) is not IReadOnlyList<string> resting)
        {
            return;
        }

        List<PowerLine> report = [];
        PowerKey[] wanted = [.. resting.Select(t => new PowerKey(PowerSettingId.AppEfficiency, PowerScope.Device, t))];
        PowerKey[] free = [.. _journal.Entries.Select(e => e.Key).Where(k => k.Setting == PowerSettingId.AppEfficiency).Except(wanted)];
        PowerKey[] slow = [.. wanted.Where(k => Plan(k, new PowerRule(k.Setting, 1), insist: false, report) is not null)];
        if (free.Length == 0 && slow.Length == 0)
        {
            return;
        }

        // Not flushed to the disk each time: Windows forgets this setting when the program ends, so little can go wrong.
        _journal.Save(_path, flush: false);
        foreach (PowerKey key in free)
        {
            Restore(key, ours: false, report);
        }

        foreach (PowerKey key in slow)
        {
            Write(key, 1, report);
        }

        _journal.Save(_path, flush: false);
    }

    /// <param name="insist">The settings the user has just asked for, which are changed even if they changed them by hand before.</param>
    private List<PowerLine> Match(Action<PowerJournal> change, Func<PowerSettingId, bool> insist, bool settle)
    {
        List<PowerLine> report = [];
        foreach (PowerEntry held in _journal.Preferences.Where(p => _windows.Read(p.Key) is { Ok: true, Value: uint now } && now != p.Original))
        {
            _windows.Write(held.Key, held.Original);   // The last run stopped just after a change of power mode.
        }

        _journal.Preferences = [];
        PowerJournal before = _journal.Copy();
        change(_journal);
        List<(PowerKey Key, uint Value)> writes = [];
        HashSet<PowerKey> wanted = [];
        HashSet<PowerSettingId> unknown = [];
        foreach (PowerRule rule in IsOn ? PowerChoices.Rules(Ticked) : [])
        {
            IReadOnlyList<string>? targets = _windows.Targets(rule.Setting);
            if (targets is null || (targets.Count == 0 && rule.Setting != PowerSettingId.AppEfficiency))
            {
                unknown.Add(rule.Setting);   // A screen or radio can be away for a moment. Its original stays on record.
                report.Add(new PowerLine(new PowerKey(rule.Setting, PowerScope.Device, ""), PowerOutcome.Skipped, 0, nameof(PowerFault.Unsupported)));
                continue;
            }

            foreach (string target in targets)
            {
                foreach (PowerScope scope in rule.Setting.HasTwoValues() ? new[] { PowerScope.Battery, PowerScope.PluggedIn } : [PowerScope.Device])
                {
                    PowerKey key = new(rule.Setting, scope, target);
                    if (wanted.Add(key) && Plan(key, rule, insist(rule.Setting), report) is uint value)
                    {
                        writes.Add((key, value));
                    }
                }
            }
        }

        // Undo first what is no longer wanted, then do the rest.
        PowerKey[] drop = [.. _journal.Entries.Select(e => e.Key).Where(k => !wanted.Contains(k) && !unknown.Contains(k.Setting)).OrderBy(k => k.Setting)];
        if (drop.Concat(writes.Select(w => w.Key)).Any(k => k.Setting == PowerSettingId.PowerMode))
        {
            _journal.Preferences = Preferences();
        }

        try
        {
            _journal.Save(_path);
        }
        catch
        {
            _journal = before;   // Nothing has been touched yet, and nothing may be without a record.
            throw;
        }

        // Decide whose brightness this is while Energy Saver's dimming can still be recognised.
        PowerKey[] ours = [.. _journal.Entries.Where(e => e.Setting == PowerSettingId.Brightness && e.Status != PowerEntryStatus.Released
            && _windows.Read(e.Key) is { Ok: true, Value: uint now } && IsOurs(e, now)).Select(e => e.Key)];
        (PowerKey Key, uint Level)[] screens = [.. drop.Concat(writes.Select(w => w.Key)).Where(k => k.Setting == PowerSettingId.Brightness)
            .Select(k => (k, _windows.Read(k))).Where(s => s.Item2.Ok).Select(s => (s.k, s.Item2.Value))];
        bool plan = false;
        bool leavingSaver = false;
        foreach (PowerKey key in drop)
        {
            if (key.Setting == PowerSettingId.Brightness && leavingSaver && _windows.IsEnergySaverOn)
            {
                // It has to undo its own dimming first, or it would replace the brightness put back here.
                _windows.Commit();
                for (int i = 0; i < SaverPauses && _windows.IsEnergySaverOn; i++)
                {
                    _windows.Pause();
                }
            }

            leavingSaver |= key.Setting == PowerSettingId.EnergySaverThreshold;
            plan |= Restore(key, ours.Contains(key), report);
        }

        foreach ((PowerKey key, uint value) in writes)
        {
            plan |= Write(key, value, report);
        }

        // Measured on build 26300: a change of power mode puts these back to Windows' own values, also those of the user.
        foreach (PowerEntry held in _journal.Preferences)
        {
            PowerKey key = held.Key;
            uint right = report.FindLast(l => l.Key == key && l.Outcome is PowerOutcome.Applied or PowerOutcome.Restored)?.Value ?? held.Original;
            if (_windows.Read(key) is { Ok: true, Value: uint now } && now != right)
            {
                _windows.Write(key, right);
                plan = true;
            }
        }

        _journal.Preferences = [];

        if (plan && _windows.Commit() is { Ok: false } refused)
        {
            report.Add(new PowerLine(new PowerKey(PowerSettingId.PowerMode, PowerScope.Device, "plan"), PowerOutcome.Failed, 0, refused.Detail));
        }

        foreach ((PowerKey key, uint level) in settle ? screens : [])
        {
            Settle(key, level, report);
        }

        _journal.Save(_path);
        return report;
    }

    private List<PowerEntry> Preferences()
    {
        List<PowerEntry> found = [];
        foreach (PowerSettingId id in new[] { PowerSettingId.ProcessorPreference, PowerSettingId.ProcessorPreferenceFast })
        {
            foreach (PowerKey key in (_windows.Targets(id) ?? []).SelectMany(t => new[] { PowerScope.Battery, PowerScope.PluggedIn }.Select(s => new PowerKey(id, s, t))))
            {
                if (_windows.Read(key) is { Ok: true, Value: uint now })
                {
                    found.Add(new PowerEntry { Setting = key.Setting, Scope = key.Scope, Target = key.Target, Original = now });
                }
            }
        }

        return found;
    }

    /// <summary>
    /// Seen on a real laptop: Windows accepts a new brightness, reports it, and a second later goes back to the old one. So watch for
    /// that and insist. Any other value is somebody pressing the brightness keys.
    /// </summary>
    private void Settle(PowerKey key, uint before, List<PowerLine> report)
    {
        int index = report.FindIndex(l => l.Key == key && l.Outcome is PowerOutcome.Applied or PowerOutcome.Restored);
        if (index < 0 || report[index].Value == before)
        {
            return;
        }

        PowerLine line = report[index];
        for (int i = 0; i < SettlePauses; i++)
        {
            _windows.Pause();
            if (IsBack())
            {
                _windows.Write(key, line.Value);
            }
        }

        _windows.Pause();   // The last correction needs checking too.
        if (!IsBack())
        {
            return;
        }

        bool restoring = line.Outcome == PowerOutcome.Restored;
        report[index] = line with { Outcome = restoring ? PowerOutcome.Unresolved : PowerOutcome.Failed, Detail = $"Windows went back to {before}" };
        if (restoring)
        {
            _journal.Entries.Add(new PowerEntry
            {
                Setting = key.Setting, Scope = key.Scope, Target = key.Target, Original = line.Value, Intended = before, Applied = before, Status = PowerEntryStatus.Unresolved,
            });
        }

        bool IsBack() => _windows.Read(key) is { Ok: true, Value: uint now } && now == before;
    }

    /// <summary>Works out the new value and notes the original. Null when there is nothing to change.</summary>
    private uint? Plan(PowerKey key, PowerRule rule, bool insist, List<PowerLine> report)
    {
        if (_windows.Read(key) is not { Ok: true, Value: uint now })
        {
            report.Add(new PowerLine(key, PowerOutcome.Skipped, 0, "It can't be read"));
            return null;
        }

        uint target;
        if (Find(key) is PowerEntry entry)
        {
            bool ours = IsOurs(entry, now);

            // Other values equal to the original may be Windows' doing, but only a person turns a radio back on.
            bool radioIsBack = key.Setting.IsRadio() && entry.Status == PowerEntryStatus.Applied && !ours;
            if ((!ours && now != entry.Original) || entry.Status == PowerEntryStatus.Released || radioIsBack)
            {
                // What the user set last is what they get back.
                (entry.Original, entry.Applied) = (now, null);
                if (!insist)
                {
                    (entry.Intended, entry.Status) = (now, PowerEntryStatus.Released);
                    report.Add(new PowerLine(key, PowerOutcome.KeptYourChange, now));
                    return null;
                }
            }

            target = rule.Resolve(entry.Original);
            if (entry.Status == PowerEntryStatus.Applied && IsSame(key.Setting, now, target))
            {
                report.Add(new PowerLine(key, PowerOutcome.AlreadySet, now));
                return null;
            }

            (entry.Intended, entry.Status) = (target, PowerEntryStatus.Pending);
            return target;
        }

        target = rule.Resolve(now);
        if (IsSame(key.Setting, now, target) || (key.Setting == PowerSettingId.AppEfficiency && now != 0))   // A program's own choice stays.
        {
            report.Add(new PowerLine(key, PowerOutcome.AlreadySet, now));
            return null;
        }

        _journal.Entries.Add(new PowerEntry { Setting = key.Setting, Scope = key.Scope, Target = key.Target, Original = now, Intended = target });
        return target;
    }

    /// <returns>Whether a value in a power plan was changed.</returns>
    private bool Write(PowerKey key, uint value, List<PowerLine> report)
    {
        if (Find(key) is not PowerEntry entry)
        {
            return false;
        }

        PowerAnswer written = _windows.Write(key, value);
        PowerAnswer now = _windows.Read(key);
        bool app = key.Setting == PowerSettingId.AppEfficiency;
        bool unchanged = now.Ok && now.Value == entry.Original;
        if (app && now.Fault == PowerFault.Gone)
        {
            _journal.Entries.Remove(entry);   // It closed meanwhile.
            return false;
        }

        if (written.Ok && now.Ok && IsSame(key.Setting, now.Value, value))
        {
            (entry.Applied, entry.Status) = (now.Value, PowerEntryStatus.Applied);
            report.Add(new PowerLine(key, PowerOutcome.Applied, now.Value));
            return key.Setting.HasTwoValues();
        }

        // Not a fault: the screen lacks this rate, or the program is off limits.
        if (!written.Ok && unchanged && (app || (key.Setting == PowerSettingId.RefreshRate && written.Fault == PowerFault.Unsupported)))
        {
            _journal.Entries.Remove(entry);
            report.Add(new PowerLine(key, PowerOutcome.Skipped, now.Value, written.Fault.ToString()));
            return false;
        }

        string detail = !written.Ok ? $"{written.Fault} {written.Detail}" : now.Ok ? $"Windows reports {now.Value}" : $"{now.Fault} {now.Detail}";
        report.Add(new PowerLine(key, PowerOutcome.Failed, value, detail.Trim()));
        if (unchanged && !(written.Ok && key.Setting.IsRadio()))
        {
            _journal.Entries.Remove(entry);   // Nothing changed, so there is nothing to put back.
        }
        else if (now.Ok && !unchanged && (written.Ok || entry.Applied == now.Value))
        {
            (entry.Applied, entry.Status) = (now.Value, PowerEntryStatus.Applied);
        }
        else
        {
            // Also a radio, which can follow late. Without this record it would then stay off for good.
            entry.Status = PowerEntryStatus.Pending;
        }

        return written.Ok && key.Setting.HasTwoValues();
    }

    /// <returns>Whether a value in a power plan was changed.</returns>
    private bool Restore(PowerKey key, bool ours, List<PowerLine> report)
    {
        if (Find(key) is not PowerEntry entry)
        {
            return false;
        }

        PowerAnswer now = _windows.Read(key);
        if (!now.Ok)
        {
            if (now.Fault == PowerFault.Gone && key.Setting == PowerSettingId.AppEfficiency)
            {
                _journal.Entries.Remove(entry);   // The setting ended with the program.
                return false;
            }

            return Unresolved($"{now.Fault} {now.Detail}".Trim());
        }

        // A radio may only seem unchanged while it is still switching off.
        if (now.Value == entry.Original && entry.Status != PowerEntryStatus.Released && !key.Setting.IsRadio())
        {
            return Done(PowerOutcome.Restored, now.Value);
        }

        if (entry.Status == PowerEntryStatus.Released || !(ours || now.Value == entry.Original || IsOurs(entry, now.Value)))
        {
            return Done(PowerOutcome.KeptYourChange, now.Value);
        }

        PowerAnswer written = _windows.Write(key, entry.Original);
        if (!written.Ok)
        {
            return Unresolved($"{written.Fault} {written.Detail}".Trim());
        }

        now = _windows.Read(key);

        // While Energy Saver dims the screen, it reads as darker than what was set.
        if (now.Ok && (IsSame(key.Setting, now.Value, entry.Original) || (IsDimmed(key.Setting) && now.Value < entry.Original)))
        {
            Done(PowerOutcome.Restored, entry.Original);
            return key.Setting.HasTwoValues();
        }

        if (now.Ok)
        {
            entry.Applied = now.Value;
        }

        Unresolved(now.Ok ? $"Windows still reports {now.Value}" : now.Fault.ToString());
        return key.Setting.HasTwoValues();

        bool Done(PowerOutcome outcome, uint value)
        {
            report.Add(new PowerLine(key, outcome, value));
            _journal.Entries.Remove(entry);
            return false;
        }

        bool Unresolved(string detail)
        {
            entry.Status = PowerEntryStatus.Unresolved;
            report.Add(new PowerLine(key, PowerOutcome.Unresolved, entry.Original, detail));
            return false;
        }
    }

    private PowerEntry? Find(PowerKey key) => _journal.Entries.Find(e => e.Key == key);

    // Screens have steps, so what was asked for may be rounded.
    private static bool IsSame(PowerSettingId id, uint a, uint b) => a == b || (id == PowerSettingId.Brightness && Math.Max(a, b) - Math.Min(a, b) <= 3);

    private bool IsDimmed(PowerSettingId id) => id == PowerSettingId.Brightness && _windows.IsEnergySaverOn;

    /// <summary>Is this the value that was set here, rather than by the user?</summary>
    private bool IsOurs(PowerEntry entry, uint now) => new[] { entry.Applied, entry.Intended }.OfType<uint>()
        .Any(v => IsSame(entry.Setting, v, now) || (IsDimmed(entry.Setting) && now < v));
}
