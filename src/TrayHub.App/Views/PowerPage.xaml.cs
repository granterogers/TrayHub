using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TrayHub.App.ViewModels;
using TrayHub.Core;

namespace TrayHub.App.Views;

public sealed partial class PowerPage : UserControl
{
    public PowerPage(FlyoutViewModel model)
    {
        Model = model;
        InitializeComponent();
    }

    public FlyoutViewModel Model { get; }

    private async void OnYes(object sender, RoutedEventArgs e) => await Model.Power.SetAsync(true);

    private void OnNo(object sender, RoutedEventArgs e) => Model.GoTo(FlyoutPage.Home);

    private async void OnOption(object sender, RoutedEventArgs e)
    {
        CheckBox box = (CheckBox)sender;
        await Model.Power.SetOptionAsync((PowerOptionRow)box.DataContext, box.IsChecked == true);
    }

    private void OnApps(object sender, RoutedEventArgs e) => Model.Apps.Toggle();

    private void OnAppTick(object sender, RoutedEventArgs e)
    {
        CheckBox box = (CheckBox)sender;
        Model.Apps.SetTicked((AppRow)box.DataContext, box.IsChecked == true);
    }

    private async void OnAppClose(object sender, RoutedEventArgs e) => await Model.Apps.CloseAsync((AppRow)((Button)sender).DataContext);

    private async void OnAppPause(object sender, RoutedEventArgs e) => await Model.Apps.PauseOrWakeAsync((AppRow)((Button)sender).DataContext);

    private void OnPauses(object sender, RoutedEventArgs e) => Model.Apps.SetPauses(true);

    private void OnCloses(object sender, RoutedEventArgs e) => Model.Apps.SetPauses(false);

    private async void OnRateRight(object sender, RoutedEventArgs e) => await Model.Power.ConfirmRateAsync(true);

    private async void OnRateWrong(object sender, RoutedEventArgs e) => await Model.Power.ConfirmRateAsync(false);
}
