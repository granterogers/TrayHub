using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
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

    private void OnChoose(object sender, RoutedEventArgs e) => Model.Bluetooth.IsChoosing = !Model.Bluetooth.IsChoosing;

    private void OnTakesOutput(object sender, RoutedEventArgs e)
    {
        CheckBox box = (CheckBox)sender;
        Model.SetTakesOutput(((BluetoothRow)box.DataContext).Key, box.IsChecked == true);
    }

    private void OnNameKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            e.Handled = true;
            Model.Bluetooth.IsChoosing = false;
        }
    }

    private void OnShown(object sender, RoutedEventArgs e)
    {
        CheckBox box = (CheckBox)sender;
        Model.SetHidden(((BluetoothRow)box.DataContext).Key, box.IsChecked != true);
        Model.Bluetooth.Update();
    }

    private void OnSettings(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Bluetooth);
}
