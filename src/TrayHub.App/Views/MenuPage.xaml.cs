using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TrayHub.App.ViewModels;
using TrayHub.Core;

namespace TrayHub.App.Views;

public sealed partial class MenuPage : UserControl
{
    public MenuPage(FlyoutViewModel model)
    {
        Model = model;
        InitializeComponent();
    }

    public FlyoutViewModel Model { get; }

    private void OnBluetooth(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Bluetooth);

    private void OnNetwork(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Network);

    private void OnSound(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Sound);

    private void OnStart(object sender, RoutedEventArgs e) => Model.StartsWithWindows = !Model.StartsWithWindows;

    private void OnTray(object sender, RoutedEventArgs e) => Model.IsPickingTray = !Model.IsPickingTray;

    private void OnTrayChoice(object sender, RoutedEventArgs e) => Model.TrayIcon = ((TrayChoice)((FrameworkElement)sender).DataContext).Kind;

    private void OnLevels(object sender, RoutedEventArgs e) => Model.LiveLevels = !Model.LiveLevels;

    private void OnExit(object sender, RoutedEventArgs e) => Model.RequestExit();
}
