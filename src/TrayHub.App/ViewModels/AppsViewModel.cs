using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TrayHub.Core;

namespace TrayHub.App.ViewModels;

public sealed partial class AppRow(string key, string name) : ObservableObject
{
    public string Key { get; } = key;

    public string Name { get; } = name;

    /// <summary>Null for an app that is only listed because it is ticked.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAct))]
    public partial string? Path { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Detail), nameof(Hint))]
    public partial double Cores { get; set; }

    [ObservableProperty]
    public partial bool IsTicked { get; set; }

    [ObservableProperty]
    public partial bool CanTick { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAct))]
    public partial bool IsWorking { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Detail), nameof(Hint), nameof(PauseLabel), nameof(PauseGlyph))]
    public partial bool IsPaused { get; set; }

    /// <summary>It stayed when asked to close, so the next press forces it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Detail), nameof(CloseLabel))]
    public partial bool IsStubborn { get; set; }

    public bool CanAct => Path is not null && !IsWorking;

    public string Detail => IsStubborn ? "Still open" : IsPaused ? "Paused" : Path is null ? "" : AppLoad.Describe(Cores) is { Length: > 0 } busy ? busy : "Quiet";

    public string Hint => IsPaused ? $"{Name} is paused. Bring up its window, or press play, and it carries on."
        : Path is null ? Name : $"{Name}: {Cores * 100:0}% of one processor core, on average over the last few minutes";

    public string CloseLabel => IsStubborn ? $"Force {Name} to close" : $"Close {Name}";

    public string PauseLabel => IsPaused ? $"Let {Name} carry on" : $"Pause {Name}, so that it stops using the processor and loses nothing";

    public string PauseGlyph => IsPaused ? Glyphs.Play : Glyphs.Pause;

    /// <summary>Puts the box back to what is saved, as a click has already changed how it looks.</summary>
    public void Redraw() => OnPropertyChanged(nameof(IsTicked));
}

/// <summary>The apps that use the most power, as far as the processor shows, and which of them to pause or close while saving.</summary>
public sealed partial class AppsViewModel(FlyoutViewModel flyout, IAppLoadService service, IPowerSavingService power) : ObservableObject
{
    private const int Most = 5;
    private bool _matching;
    private bool _saving;   // The ticked apps have been dealt with since power saving came on.
    private IReadOnlyList<string> _pausedToSave = Array.Empty<string>();

    public ObservableCollection<AppRow> Rows { get; } = [];

    /// <summary>The list is open, in place of the power saving choices.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Arrow))]
    public partial bool IsOpen { get; private set; }

    public string Arrow => IsOpen ? Glyphs.ChevronUp : Glyphs.ChevronDown;

    /// <summary>The busiest one, shown while the list is closed.</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    [ObservableProperty]
    public partial string Note { get; private set; } = "";

    /// <summary>There is something to choose between only with Travel Mode.</summary>
    [ObservableProperty]
    public partial bool CanChoose { get; private set; }

    public bool Pauses => flyout.Settings.PauseToSave;

    public bool Closes => !Pauses;

    /// <summary>Counts from the next time power saving comes on.</summary>
    public void SetPauses(bool pause)
    {
        flyout.SetPauseToSave(pause);
        OnPropertyChanged(nameof(Pauses));
        OnPropertyChanged(nameof(Closes));
        Update();
    }

    public void Toggle()
    {
        Rows.Clear();
        IsOpen = !IsOpen;
        Update();
    }

    public void Collapse()
    {
        IsOpen = false;
        Rows.Clear();
    }

    /// <summary>Rows keep their place while the list is open, so that none moves away from under the pointer.</summary>
    public void Update()
    {
        IReadOnlyList<BusyApp> busiest = service.Busiest;
        Summary = !IsOpen && busiest.Count > 0 ? busiest[0].Name : "";
        if (!IsOpen)
        {
            return;
        }

        bool installed = power.State != PowerSaving.NotInstalled;
        CanChoose = installed;
        IReadOnlyList<AppToClose> ticked = flyout.Settings.CloseToSave ?? [];
        IReadOnlyList<BusyApp> paused = service.Paused;
        foreach (BusyApp app in paused.Where(p => Rows.All(r => r.Key != AppLoad.KeyOf(p.Path))))
        {
            Rows.Add(new AppRow(AppLoad.KeyOf(app.Path), app.Name));
        }

        foreach (BusyApp app in busiest)
        {
            string key = AppLoad.KeyOf(app.Path);
            if (Rows.FirstOrDefault(r => r.Key == key) is null && Rows.Count(r => r.Path is not null) < Most)
            {
                Rows.Add(new AppRow(key, app.Name));
            }
        }

        foreach (AppToClose app in ticked.Where(t => Rows.All(r => r.Key != t.Key)))
        {
            Rows.Add(new AppRow(app.Key, app.Name));
        }

        foreach (AppRow row in Rows)
        {
            BusyApp? app = busiest.FirstOrDefault(a => AppLoad.KeyOf(a.Path) == row.Key);
            BusyApp? asleep = paused.FirstOrDefault(a => AppLoad.KeyOf(a.Path) == row.Key);
            row.IsPaused = asleep is not null;
            row.Path = asleep?.Path ?? app?.Path ?? row.Path;
            row.Cores = app?.Cores ?? 0;
            row.IsTicked = ticked.Any(t => t.Key == row.Key);
            row.CanTick = installed && (row.IsTicked || (row.Path is string path && (Pauses || AppLoad.CanReopen(path))));
        }

        Note = Rows.Count == 0 ? "No app is keeping the processor busy."
            : installed ? Pauses ? "Ticked apps pause while power saving is on, then carry on. Bring one up to wake it sooner."
            : "Ticked apps close while power saving is on, then open again."
            : "The apps that keep the processor busiest.";
    }

    public void SetTicked(AppRow row, bool on)
    {
        flyout.SetCloseToSave(new AppToClose(row.Key, row.Name), on);
        Update();
        row.Redraw();
    }

    public async Task PauseOrWakeAsync(AppRow row)
    {
        if (row.Path is not string path || row.IsWorking)
        {
            return;
        }

        row.IsWorking = true;
        flyout.ClearMessage();
        if (row.IsPaused)
        {
            await service.WakeAsync(new[] { path });
            flyout.Report(OperationResult.Success($"{row.Name} carries on"));
        }
        else
        {
            AppOutcome outcome = await service.PauseAsync(path);
            flyout.Report(outcome switch
            {
                AppOutcome.Done => OperationResult.Success($"{row.Name} is paused"),
                AppOutcome.NotRunning => OperationResult.Failure($"{row.Name} is not running.", SettingsPage.None),
                AppOutcome.HandlesInput => OperationResult.Failure($"{row.Name} handles all your typing or mouse moves, so pausing it would slow the whole PC.", SettingsPage.None),
                _ => OperationResult.Failure($"Windows does not let {row.Name} be paused.", SettingsPage.None),
            });
        }

        row.IsWorking = false;
        Update();
    }

    public async Task CloseAsync(AppRow row)
    {
        if (row.Path is not string path || row.IsWorking)
        {
            return;
        }

        row.IsWorking = true;
        flyout.ClearMessage();
        AppOutcome outcome = await service.CloseAsync(path, row.IsStubborn);
        row.IsWorking = false;
        if (outcome == AppOutcome.StillRunning)
        {
            flyout.Report(OperationResult.Failure(row.IsStubborn ? $"{row.Name} could not be closed."
                : $"{row.Name} is still open. Press the X again to force it, which loses anything unsaved in it.", SettingsPage.None));
            row.IsStubborn = true;
            return;
        }

        row.Path = null;
        row.IsPaused = false;
        row.IsStubborn = false;
        if (!row.IsTicked)
        {
            Rows.Remove(row);
        }

        flyout.Report(OperationResult.Success($"{row.Name} is closed"));
        service.Look();
    }

    /// <summary>
    /// Pauses or closes the ticked apps once power saving is on, and undoes that once it is off, whichever program switched it.
    /// What was closed is saved, so it also comes back after TrayHub or the PC restarts. Paused apps wake when TrayHub ends,
    /// so they are paused again when it starts.
    /// </summary>
    public async Task MatchSavingAsync()
    {
        if (_matching)
        {
            return;   // The loop below looks again before it ends.
        }

        _matching = true;
        try
        {
            while (true)
            {
                if (power.State == PowerSaving.On && (flyout.Settings.ClosedToSave is null || (Pauses && !_saving)))
                {
                    _saving = true;
                    if (flyout.Settings.ClosedToSave is null)
                    {
                        flyout.SetClosedToSave([]);   // Dealt with, even if nothing is ticked. A box ticked from now on counts next time.
                    }

                    string[] keys = [.. (flyout.Settings.CloseToSave ?? []).Select(t => t.Key)];
                    if (keys.Length > 0 && Pauses)
                    {
                        (_pausedToSave, IReadOnlyList<(string Key, AppOutcome Outcome)> left) = await service.PauseAllAsync(keys);
                        ReportLeft(left);
                    }
                    else if (keys.Length > 0)
                    {
                        (IReadOnlyList<ClosedApp> closed, IReadOnlyList<(string Key, AppOutcome Outcome)> left) = await service.CloseAllAsync(keys);
                        flyout.SetClosedToSave(closed);
                        ReportLeft(left);
                    }
                }
                else if (power.State is PowerSaving.Off or PowerSaving.NotInstalled && flyout.Settings.ClosedToSave is IReadOnlyList<ClosedApp> apps)
                {
                    _saving = false;
                    flyout.SetClosedToSave(null);
                    if (_pausedToSave.Count > 0)
                    {
                        IReadOnlyList<string> paused = _pausedToSave;
                        _pausedToSave = Array.Empty<string>();
                        await service.WakeAsync(paused);
                    }

                    if (apps.Count > 0)
                    {
                        await service.ReopenAsync(apps);
                    }
                }
                else
                {
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("Apps", "Could not match the apps to power saving", ex);
            flyout.ReportOrKeep(OperationResult.Failure("The apps you ticked could not be paused, closed or opened again.", SettingsPage.None));
        }
        finally
        {
            _matching = false;
        }
    }

    private void ReportLeft(IReadOnlyList<(string Key, AppOutcome Outcome)> left)
    {
        if (left.Count > 0)
        {
            string name = flyout.Settings.CloseToSave?.FirstOrDefault(t => t.Key == left[0].Key)?.Name ?? "An app";
            string who = left.Count > 1 ? $"{name} and {left.Count - 1} more" : name;
            string why = left.Any(l => l.Outcome != left[0].Outcome) ? "Left alone" : left[0].Outcome switch
            {
                AppOutcome.UsingSound => "Left alone because of sound or a call",
                AppOutcome.InUse => "Left alone because you were using it",
                AppOutcome.HandlesInput => "Not paused, as it handles all your typing or mouse moves",
                AppOutcome.NotPossible => Pauses ? "Windows does not let this be paused" : "Not closed, as it could not be opened again",
                _ => "Still open, perhaps to ask about unsaved work",
            };
            flyout.ReportOrKeep(OperationResult.Failure($"{why}: {who}.", SettingsPage.None));
        }
    }
}
