using CommunityToolkit.Mvvm.ComponentModel;
using TrayHub.Core;

namespace TrayHub.App.ViewModels;

public sealed partial class PowerSavingViewModel(FlyoutViewModel flyout, IPowerSavingService service) : ObservableObject
{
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

    public double SymbolOpacity => IsInstalled ? 1 : 0.35;

    public void Update()
    {
        PowerSaving state = service.State;
        IsOn = state == PowerSaving.On;
        IsBusy = state is PowerSaving.TurningOn or PowerSaving.TurningOff;
        IsInstalled = state != PowerSaving.NotInstalled;
        Description = PowerSavingText.Describe(state);
    }

    public async Task ToggleAsync() => flyout.Report(await service.SetAsync(service.State is not (PowerSaving.On or PowerSaving.TurningOn)));
}
