using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TrayHub.Core;

namespace TrayHub.App.ViewModels;

public sealed partial class PowerOptionRow(PowerOption option) : ObservableObject
{
    public PowerOptionKind Kind { get; } = option.Kind;

    public string Name { get; } = option.Name;

    public string Hint { get; } = option.Hint;

    [ObservableProperty]
    public partial string Detail { get; set; } = "";

    [ObservableProperty]
    public partial bool IsTicked { get; set; }

    /// <summary>Puts the box back to what is saved, as a click has already changed how it looks.</summary>
    public void Redraw() => OnPropertyChanged(nameof(IsTicked));
}

public sealed partial class PowerSavingViewModel(FlyoutViewModel flyout, IPowerSavingService service) : ObservableObject
{
    public ObservableCollection<PowerOptionRow> Options { get; } = [];

    /// <summary>Lit only once every setting has been changed.</summary>
    [ObservableProperty]
    public partial bool IsOn { get; private set; }

    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SymbolOpacity))]
    public partial bool IsInstalled { get; private set; }

    [ObservableProperty]
    public partial string Description { get; private set; } = "";

    /// <summary>What the list is, or why it is empty.</summary>
    [ObservableProperty]
    public partial string Note { get; private set; } = "";

    [ObservableProperty]
    public partial bool HasOptions { get; private set; }

    public double SymbolOpacity => IsInstalled ? 1 : 0.35;

    public void Update()
    {
        PowerSaving state = service.State;
        IsOn = state == PowerSaving.On;
        IsBusy = state is PowerSaving.TurningOn or PowerSaving.TurningOff;
        IsInstalled = state != PowerSaving.NotInstalled;
        Description = PowerSavingText.Describe(state);
        PowerOption[] options = IsInstalled ? [.. service.Options ?? []] : [];
        HasOptions = options.Length > 0;
        Note = !IsInstalled ? "This needs Travel Mode, a separate free program."
            : options.Length == 0 ? "Travel Mode's settings can't be read. Updating it may help."
            : "Changes these while it is on, then puts your own settings back.";
        ListSync.Apply(Options, options, (row, o) => row.Kind == o.Kind, o => new PowerOptionRow(o), (row, o) => (row.Detail, row.IsTicked) = (o.Detail, o.IsTicked));
    }

    public async Task SetAsync(bool on)
    {
        flyout.Report(await service.SetAsync(on));
        Update();
        OnPropertyChanged(nameof(IsOn));   // The switch has already moved, so move it back if nothing changed.
    }

    public async Task SetOptionAsync(PowerOptionRow row, bool on)
    {
        flyout.Report(await service.SetOptionAsync(row.Kind, on));
        Update();
        row.Redraw();
    }
}
