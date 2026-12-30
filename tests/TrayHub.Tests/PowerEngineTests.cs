using TrayHub.Core;
using Xunit;
using static TrayHub.Core.PowerSettingId;

namespace TrayHub.Tests;

/// <summary>A pretend laptop. Source: crates/core/src/mock.rs in github.com/granterogers/EnergySaverSwitch</summary>
internal sealed class FakeLaptop : IPowerBackend
{
    public sealed class Crash : Exception;

    public Dictionary<PowerKey, uint> Values { get; } = [];

    public Dictionary<PowerSettingId, PowerFault> FailRead { get; } = [];

    public Dictionary<PowerSettingId, PowerFault> FailWrite { get; } = [];

    /// <summary>Writes that report success and do nothing, as with a silent policy.</summary>
    public HashSet<PowerSettingId> Ignore { get; } = [];

    /// <summary>Not there at the moment.</summary>
    public HashSet<PowerSettingId> Away { get; } = [];

    public HashSet<string> InFront { get; } = [];

    public int? CrashAfter { get; set; }

    public int Writes { get; private set; }

    public int Commits { get; private set; }

    public bool IsEnergySaverOn { get; set; }

    /// <summary>What Windows puts back once its Energy Saver ends.</summary>
    public uint? BeforeDimming { get; set; }

    /// <summary>Brightness that Windows puts back shortly after a change, and how often.</summary>
    public (uint Level, int Times)? Bounce { get; set; }

    /// <summary>A switched radio reports its old state this many more times.</summary>
    public int RadioLag { get; set; }

    private readonly Dictionary<PowerKey, (uint Old, int Left)> _late = [];

    public FakeLaptop()
    {
        foreach ((PowerSettingId id, uint battery, uint pluggedIn) in new[]
        {
            (PowerMode, 1u, 2u), (ScreenTimeout, 300u, 900u), (EnergySaverThreshold, 30u, 0u), (ProcessorPreference, 50u, 33u), (ProcessorPreferenceFast, 50u, 33u),
            (ProcessorBoost, 3u, 2u), (LongTaskCores, 5u, 5u), (ShortTaskCores, 5u, 5u), (LinkPower, 2u, 1u), (WifiPowerSaving, 2u, 0u), (SleepTimeout, 0u, 1800u),
        })
        {
            Values[Key(id, PowerScope.Battery)] = battery;
            Values[Key(id, PowerScope.PluggedIn)] = pluggedIn;
        }

        foreach ((PowerSettingId id, uint value) in new[] { (Brightness, 80u), (RefreshRate, 120u), (WifiRadio, 1u), (BluetoothRadio, 1u) })
        {
            Values[Key(id)] = value;
        }
    }

    public static PowerKey Key(PowerSettingId id, PowerScope scope = PowerScope.Device) => new(id, scope, "it");

    public uint this[PowerSettingId id, PowerScope scope = PowerScope.Device]
    {
        get => Values[Key(id, scope)];
        set => Values[Key(id, scope)] = value;
    }

    public IReadOnlyList<string>? Targets(PowerSettingId id) => Away.Contains(id) ? null
        : [.. Values.Keys.Where(k => k.Setting == id && !InFront.Contains(k.Target)).Select(k => k.Target).Distinct()];

    public PowerAnswer Read(PowerKey key)
    {
        if (FailRead.TryGetValue(key.Setting, out PowerFault fault))
        {
            return PowerAnswer.Not(fault);
        }

        if (_late.TryGetValue(key, out (uint Old, int Left) late) && late.Left > 0)
        {
            _late[key] = (late.Old, late.Left - 1);
            return new PowerAnswer(late.Old);
        }

        return Values.TryGetValue(key, out uint value) && !Away.Contains(key.Setting) ? new PowerAnswer(value) : PowerAnswer.Not(PowerFault.Gone);
    }

    public PowerAnswer Write(PowerKey key, uint value)
    {
        if (CrashAfter == Writes)
        {
            throw new Crash();
        }

        if (FailWrite.TryGetValue(key.Setting, out PowerFault fault))
        {
            return PowerAnswer.Not(fault);
        }

        Writes++;
        if (key.Setting.IsRadio() && RadioLag > 0)
        {
            _late[key] = (Values[key], RadioLag);
        }

        if (!Ignore.Contains(key.Setting))
        {
            Values[key] = value;
            if (key.Setting == PowerMode)
            {
                // Windows does this too.
                this[ProcessorPreference, key.Scope] = this[ProcessorPreferenceFast, key.Scope] = 45;
            }
        }

        return new PowerAnswer(value);
    }

    public PowerAnswer Commit()
    {
        Commits++;
        return default;
    }

    public void Pause()
    {
        if (Bounce is (uint level, int times))
        {
            this[Brightness] = level;
            Bounce = times > 1 ? (level, times - 1) : null;
        }

        if (BeforeDimming is uint before)
        {
            (IsEnergySaverOn, BeforeDimming) = (false, null);
            this[Brightness] = before;
        }
    }
}

/// <summary>Source: crates/core/tests/engine.rs in github.com/granterogers/EnergySaverSwitch, and more</summary>
public sealed class PowerEngineTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "TrayHubTests", Guid.NewGuid().ToString("N"));
    private readonly FakeLaptop _pc = new();
    private readonly Dictionary<PowerKey, uint> _before;
    private PowerEngine _engine;

    public PowerEngineTests()
    {
        _engine = Reopen();
        _before = new(_pc.Values);
    }

    private string File1 => Path.Combine(_folder, "power.json");

    private PowerEngine Reopen() => _engine = new PowerEngine(File1, _pc);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static PowerOutcome OutcomeOf(IReadOnlyList<PowerLine> report, PowerSettingId id) => report.First(l => l.Key.Setting == id).Outcome;

    [Fact]
    public void Switching_on_changes_every_ticked_setting_and_off_restores_each_exactly()
    {
        IReadOnlyList<PowerLine> on = _engine.Switch(true);
        Assert.DoesNotContain(on, l => l.Outcome is PowerOutcome.Failed or PowerOutcome.Skipped);
        Assert.Equal((0u, 30u, 0u, 0u, 48u), (_pc[PowerMode, PowerScope.PluggedIn], _pc[Brightness], _pc[WifiRadio], _pc[BluetoothRadio], _pc[RefreshRate]));
        Assert.Equal((60u, 100u, 4u, 3u), (_pc[ScreenTimeout, PowerScope.Battery], _pc[ProcessorPreference, PowerScope.PluggedIn], _pc[LongTaskCores, PowerScope.Battery], _pc[WifiPowerSaving, PowerScope.Battery]));
        Assert.Equal(1800u, _pc[SleepTimeout, PowerScope.PluggedIn]);   // Not ticked.
        _engine.Switch(false);
        Assert.Equal(_before, _pc.Values);
        Assert.Empty(_engine.Entries);
        Assert.False(_engine.HasLeftovers);
    }

    [Fact]
    public void A_crash_before_any_change_can_be_recovered_from()
    {
        _pc[ProcessorPreferenceFast, PowerScope.PluggedIn] = _before[FakeLaptop.Key(ProcessorPreferenceFast, PowerScope.PluggedIn)] = 100;   // The user's own, and what saving wants as well.
        _engine.Switch(true);
        int writes = _pc.Writes;
        _engine.Switch(false);
        int all = _pc.Writes;
        Assert.True(writes > 15 && all > writes);
        Parallel.For(0, all, crash =>
        {
            FakeLaptop pc = new() { CrashAfter = crash };
            pc[ProcessorPreferenceFast, PowerScope.PluggedIn] = 100;
            string path = Path.Combine(_folder, $"crash{crash}.json");
            PowerEngine first = new(path, pc);
            Assert.Throws<FakeLaptop.Crash>(() =>
            {
                first.Switch(true);
                first.Switch(false);
            });
            pc.CrashAfter = null;
            PowerEngine next = new(path, pc);
            next.Refresh();
            next.Switch(false);
            Assert.Equal(_before, pc.Values);
            Assert.Empty(next.Entries);
        });
    }

    [Fact]
    public void A_crash_is_followed_by_carrying_on()
    {
        _pc.CrashAfter = 5;
        Assert.Throws<FakeLaptop.Crash>(() => _engine.Switch(true));
        _pc.CrashAfter = null;
        Reopen();
        Assert.True(_engine.IsOn);
        _engine.Refresh();
        Assert.Equal((30u, 0u), (_pc[Brightness], _pc[WifiRadio]));
    }

    [Fact]
    public void A_change_of_power_mode_does_not_lose_the_processor_preference()
    {
        _pc[ProcessorPreference, PowerScope.Battery] = 100;   // The user's own, and what saving wants as well.
        _engine.Switch(true);
        Assert.All(new[] { PowerScope.Battery, PowerScope.PluggedIn }, s => Assert.Equal((100u, 100u), (_pc[ProcessorPreference, s], _pc[ProcessorPreferenceFast, s])));
        _engine.Switch(false);
        Assert.Equal((100u, 33u, 50u), (_pc[ProcessorPreference, PowerScope.Battery], _pc[ProcessorPreference, PowerScope.PluggedIn], _pc[ProcessorPreferenceFast, PowerScope.Battery]));
    }

    [Fact]
    public void Nothing_changes_when_the_record_cannot_be_saved()
    {
        Directory.CreateDirectory(File1 + ".tmp");   // In the way of the file.
        Assert.ThrowsAny<Exception>(() => _engine.Switch(true));
        Assert.Equal(_before, _pc.Values);
        Assert.False(_engine.IsOn);
        Assert.Empty(_engine.Entries);
    }

    [Fact]
    public void A_damaged_record_falls_back_to_its_copy()
    {
        _engine.Switch(true);
        File.WriteAllText(File1, "{ \"IsOn\": tr");
        Reopen();
        Assert.False(_engine.WasDamaged);
        _engine.Refresh();
        _engine.Switch(false);
        Assert.Equal(_before, _pc.Values);
    }

    [Fact]
    public void Two_damaged_files_are_put_aside_and_reported()
    {
        _engine.Switch(true);
        File.WriteAllText(File1, "nonsense");
        File.WriteAllText(File1 + ".bak", "nonsense");
        Assert.True(Reopen().WasDamaged);
        Assert.True(File.Exists(File1 + ".damaged"));
        Assert.False(Reopen().WasDamaged);
    }

    [Fact]
    public void A_limit_never_raises_anything_but_does_shorten_never()
    {
        _pc[Brightness] = 20;
        _pc[ScreenTimeout, PowerScope.PluggedIn] = 0;
        _pc[ScreenTimeout, PowerScope.Battery] = 30;
        _engine.Switch(true);
        Assert.Equal((20u, 60u, 30u), (_pc[Brightness], _pc[ScreenTimeout, PowerScope.PluggedIn], _pc[ScreenTimeout, PowerScope.Battery]));
        Assert.DoesNotContain(_engine.Entries, e => e.Setting == Brightness);
        _engine.Switch(false);
        Assert.Equal((20u, 0u, 30u), (_pc[Brightness], _pc[ScreenTimeout, PowerScope.PluggedIn], _pc[ScreenTimeout, PowerScope.Battery]));
    }

    [Fact]
    public void A_change_by_the_user_is_kept_through_restarts_and_afterwards()
    {
        _engine.Switch(true);
        _pc[Brightness] = 95;
        for (int i = 0; i < 3; i++)
        {
            Reopen().Refresh();
            Assert.Equal(95u, _pc[Brightness]);
        }

        Assert.Equal(PowerOutcome.KeptYourChange, OutcomeOf(_engine.Switch(false), Brightness));
        Assert.Equal(95u, _pc[Brightness]);
    }

    [Fact]
    public void Wifi_turned_back_on_by_hand_stays_on()
    {
        _engine.Switch(true);
        _pc[WifiRadio] = 1;
        _engine.Refresh();   // As after sleep.
        _engine.Refresh();
        Assert.Equal((1u, 0u), (_pc[WifiRadio], _pc[BluetoothRadio]));
        _engine.Tick(PowerOptionKind.DimScreen, false);
        Assert.Equal(1u, _pc[WifiRadio]);   // Another box changes nothing about it.
        _engine.Switch(false);
        Assert.Equal((1u, 1u), (_pc[WifiRadio], _pc[BluetoothRadio]));
    }

    [Fact]
    public void Radios_that_follow_late_still_come_back()
    {
        for (int lag = 1; lag < 6; lag++)
        {
            FakeLaptop pc = new() { RadioLag = lag };
            PowerEngine engine = new(Path.Combine(_folder, $"lag{lag}.json"), pc);
            engine.Switch(true);
            Assert.Equal((0u, 0u), (pc[WifiRadio], pc[BluetoothRadio]));
            engine.Switch(false);
            for (int i = 0; i < 5; i++)
            {
                engine.Refresh();
            }

            Assert.Equal((1u, 1u), (pc[WifiRadio], pc[BluetoothRadio]));
            Assert.Empty(engine.Entries);
        }
    }

    [Fact]
    public void Unticking_puts_one_back_and_ticking_changes_it_again()
    {
        _engine.Switch(true);
        _engine.Tick(PowerOptionKind.WifiOff, false);
        Assert.Equal((1u, 0u, 30u), (_pc[WifiRadio], _pc[BluetoothRadio], _pc[Brightness]));
        _engine.Tick(PowerOptionKind.Sleep, true);
        Assert.Equal((600u, 600u), (_pc[SleepTimeout, PowerScope.Battery], _pc[SleepTimeout, PowerScope.PluggedIn]));
        Reopen();
        Assert.DoesNotContain(PowerOptionKind.WifiOff, _engine.Ticked);
        _engine.Tick(PowerOptionKind.WifiOff, true);
        Assert.Equal(0u, _pc[WifiRadio]);
        _engine.Switch(false);
        Assert.Equal(_before, _pc.Values);
    }

    [Fact]
    public void Ticking_while_off_changes_nothing_yet()
    {
        foreach (PowerOptionKind kind in Enum.GetValues<PowerOptionKind>())
        {
            _engine.Tick(kind, false);
            Assert.DoesNotContain(kind, Reopen().Ticked);
        }

        Assert.Equal(0, _pc.Writes);
        _engine.Switch(true);
        Assert.Equal(0, _pc.Writes);
    }

    [Theory]
    [InlineData(PowerFault.Denied)]
    [InlineData(PowerFault.Unsupported)]
    [InlineData(PowerFault.Failed)]
    public void One_refusal_does_not_stop_the_rest(PowerFault fault)
    {
        _pc.FailWrite[Brightness] = fault;
        IReadOnlyList<PowerLine> report = _engine.Switch(true);
        Assert.Equal(PowerOutcome.Failed, OutcomeOf(report, Brightness));
        Assert.Equal((80u, 0u, 0u), (_pc[Brightness], _pc[PowerMode, PowerScope.Battery], _pc[WifiRadio]));
        _pc.FailWrite.Clear();
        _engine.Switch(false);
        Assert.Equal(_before, _pc.Values);
    }

    [Fact]
    public void A_change_that_is_silently_ignored_counts_as_failed()
    {
        _pc.Ignore.Add(PowerMode);
        Assert.Equal(PowerOutcome.Failed, OutcomeOf(_engine.Switch(true), PowerMode));
    }

    [Fact]
    public void What_cannot_be_read_is_never_changed()
    {
        _pc.FailRead[Brightness] = PowerFault.Failed;
        Assert.Equal(PowerOutcome.Skipped, OutcomeOf(_engine.Switch(true), Brightness));
        Assert.Equal(80u, _pc[Brightness]);
    }

    [Fact]
    public void A_refresh_rate_the_screen_lacks_is_no_problem()
    {
        _pc.FailWrite[RefreshRate] = PowerFault.Unsupported;
        Assert.Equal(PowerOutcome.Skipped, OutcomeOf(_engine.Switch(true), RefreshRate));
        Assert.DoesNotContain(_engine.Entries, e => e.Setting == RefreshRate);
        Assert.Null(_engine.UnconfirmedRate);
    }

    [Fact]
    public void What_cannot_be_put_back_is_kept_and_tried_again()
    {
        _engine.Switch(true);
        _pc.FailWrite[Brightness] = PowerFault.Failed;
        Assert.Equal(PowerOutcome.Unresolved, OutcomeOf(_engine.Switch(false), Brightness));
        Assert.True(_engine.HasLeftovers);
        Assert.Equal(80u, Assert.Single(_engine.Entries).Original);
        Assert.Equal(1u, _pc[WifiRadio]);
        _pc.FailWrite.Clear();
        Reopen().Refresh();
        Assert.Equal(_before, _pc.Values);
        Assert.False(_engine.HasLeftovers);
    }

    [Fact]
    public void Something_away_when_saving_ends_goes_back_when_it_returns()
    {
        _engine.Switch(true);
        _pc.Away.Add(Brightness);
        _engine.Refresh();
        Assert.Contains(_engine.Entries, e => e.Setting == Brightness && e.Original == 80);
        _engine.Switch(false);
        Assert.True(_engine.HasLeftovers);
        _pc.Away.Clear();
        _engine.Refresh();
        Assert.Equal(_before, _pc.Values);
    }

    [Fact]
    public void Switching_on_again_with_something_not_back_keeps_the_first_original()
    {
        _engine.Switch(true);
        _pc.FailWrite[Brightness] = PowerFault.Failed;
        _engine.Switch(false);
        _pc.FailWrite.Clear();
        _engine.Switch(true);
        _engine.Switch(false);
        Assert.Equal(_before, _pc.Values);
    }

    [Fact]
    public void Dimming_by_energy_saver_is_not_mistaken_for_the_user()
    {
        _engine.Switch(true);
        (_pc.IsEnergySaverOn, _pc[Brightness]) = (true, 21);
        _engine.Switch(false);
        Assert.Equal(80u, _pc[Brightness]);
    }

    [Fact]
    public void Energy_saver_ends_before_the_brightness_goes_back()
    {
        _engine.Switch(true);
        (_pc.IsEnergySaverOn, _pc[Brightness], _pc.BeforeDimming) = (true, 21, 30);
        _engine.Switch(false);
        Assert.Equal((false, 80u), (_pc.IsEnergySaverOn, _pc[Brightness]));
        Assert.Empty(_engine.Entries);
    }

    [Fact]
    public void Rounding_of_the_brightness_is_accepted()
    {
        _engine.Switch(true);
        _pc[Brightness] = 28;
        _engine.Switch(false);
        Assert.Equal(80u, _pc[Brightness]);
    }

    [Fact]
    public void Brightness_that_windows_puts_back_is_corrected()
    {
        _pc.Bounce = (80, 1);
        _engine.Switch(true);
        Assert.Equal(30u, _pc[Brightness]);
        _pc.Bounce = (30, 2);
        _engine.Switch(false);
        Assert.Equal(80u, _pc[Brightness]);
        Assert.Empty(_engine.Entries);
    }

    [Fact]
    public void Brightness_that_never_stays_keeps_its_original_for_later()
    {
        _engine.Switch(true);
        _pc.Bounce = (30, 1000);
        Assert.Equal(PowerOutcome.Unresolved, OutcomeOf(_engine.Switch(false), Brightness));
        Assert.Equal(80u, Assert.Single(_engine.Entries).Original);
        _pc.Bounce = null;
        _engine.Refresh();
        Assert.Equal(80u, _pc[Brightness]);
        Assert.Empty(_engine.Entries);
    }

    [Fact]
    public void Brightness_keys_pressed_meanwhile_win()
    {
        _engine.Switch(true);
        _pc.Bounce = (70, 1);
        _engine.Switch(false);
        Assert.Equal(70u, _pc[Brightness]);
    }

    [Fact]
    public void Apps_slow_down_in_the_background_and_recover_in_front()
    {
        PowerKey a = new(AppEfficiency, PowerScope.Device, "1:1:a.exe"), b = new(AppEfficiency, PowerScope.Device, "2:2:b.exe"), own = new(AppEfficiency, PowerScope.Device, "3:3:own.exe");
        (_pc.Values[a], _pc.Values[b], _pc.Values[own]) = (0, 0, 2);
        _engine.Switch(true);
        Assert.Equal((1u, 1u, 2u), (_pc.Values[a], _pc.Values[b], _pc.Values[own]));   // A program's own choice stays.
        _pc.InFront.Add(b.Target);
        _engine.RestApps();
        Assert.Equal((1u, 0u), (_pc.Values[a], _pc.Values[b]));
        _pc.InFront.Clear();
        int commits = _pc.Commits;
        _engine.RestApps();
        Assert.Equal((1u, commits), (_pc.Values[b], _pc.Commits));
        int writes = _pc.Writes;
        _engine.RestApps();
        _pc.Away.Add(AppEfficiency);   // It can't tell what is in use, so it leaves everything.
        _engine.RestApps();
        Assert.Equal(writes, _pc.Writes);
        _pc.Away.Clear();
        _pc.Values.Remove(a);   // It closed.
        Reopen().Switch(false);
        Assert.Equal((0u, 2u), (_pc.Values[b], _pc.Values[own]));
        Assert.Empty(_engine.Entries);
    }

    [Fact]
    public void A_refresh_rate_nobody_confirms_goes_back_alone_and_is_asked_about_again()
    {
        _engine.Switch(true);
        Assert.Equal(48u, _engine.UnconfirmedRate);
        _engine.RevertRate();
        _engine.Refresh();
        Assert.Equal((120u, 30u), (_pc[RefreshRate], _pc[Brightness]));
        Assert.Null(_engine.UnconfirmedRate);
        _engine.Switch(false);
        Assert.Equal(_before, _pc.Values);
        _engine.Switch(true);
        Assert.Equal(48u, _engine.UnconfirmedRate);
        _engine.ConfirmRate(48);
        _engine.Switch(false);
        Reopen().Switch(true);
        Assert.Null(_engine.UnconfirmedRate);
    }
}

public class RestingAppsTests
{
    private static readonly RunningProgram[] Running =
    [
        new(0, 0, "[System Process]"), new(10, 1, "explorer.exe"), new(20, 10, "browser.exe"), new(21, 20, "browser.exe"), new(22, 20, "helper.exe"),
        new(30, 10, "launcher.exe"), new(31, 30, "game.exe"), new(40, 10, "notes.exe"), new(50, 10, "TrayHub.exe"), new(60, 60, "loop.exe"),
    ];

    private static string[] Find(params int[] busy) => [.. RestingApps.Find(Running, busy).Select(p => p.Name).Distinct()];

    [Fact]
    public void Everything_of_an_app_in_use_is_spared() => Assert.Equal(["launcher.exe", "game.exe", "notes.exe", "loop.exe"], Find(21));

    [Fact]
    public void So_is_the_program_that_started_it() => Assert.Equal(["browser.exe", "helper.exe", "notes.exe", "loop.exe"], Find(31));

    [Fact]
    public void The_desktop_in_front_spares_nothing_and_windows_own_are_never_slowed() =>
        Assert.Equal(["browser.exe", "helper.exe", "launcher.exe", "game.exe", "notes.exe", "loop.exe"], Find(10));

    [Fact]
    public void A_program_that_is_its_own_parent_does_not_hang() => Assert.DoesNotContain("loop.exe", Find(60));
}
