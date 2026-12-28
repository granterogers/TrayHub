using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TrayHub.App.ViewModels;
using TrayHub.Core;

namespace TrayHub.App.Views;

public sealed partial class BluetoothPage : UserControl
{
    public BluetoothPage(FlyoutViewModel model)
    {
        Model = model;
        InitializeComponent();
    }

    public FlyoutViewModel Model { get; }

    private async void OnAction(object sender, RoutedEventArgs e) => await Model.Bluetooth.ActAsync((BluetoothRow)((FrameworkElement)sender).DataContext);

    private void OnSettings(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Bluetooth);
}
