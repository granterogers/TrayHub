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

    private async void OnOption(object sender, RoutedEventArgs e)
    {
        CheckBox box = (CheckBox)sender;
        await Model.Power.SetOptionAsync((PowerOptionRow)box.DataContext, box.IsChecked == true);
    }

    private void OnTravelMode(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.TravelMode);
}
