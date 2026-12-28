using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using TrayHub.App.ViewModels;
using TrayHub.Core;
using Windows.System;

namespace TrayHub.App.Views;

public sealed partial class WifiPage : UserControl
{
    public WifiPage(FlyoutViewModel model)
    {
        Model = model;
        InitializeComponent();
    }

    public FlyoutViewModel Model { get; }

    private static WifiRow Row(object sender) => (WifiRow)((FrameworkElement)sender).DataContext;

    private void OnRow(object sender, RoutedEventArgs e) => Model.Wifi.Expand(Row(sender));

    private async void OnAct(object sender, RoutedEventArgs e)
    {
        // The password box sits just above this button, in the same expanded panel.
        StackPanel panel = (StackPanel)((FrameworkElement)((FrameworkElement)sender).Parent).Parent;
        await ActAsync(Row(sender), panel.Children.OfType<PasswordBox>().First());
    }

    private async void OnPasswordKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            await ActAsync(Row(sender), (PasswordBox)sender);
        }
    }

    // Passwords go straight from the box to Windows. They are never held in a view model or logged.
    private async Task ActAsync(WifiRow row, PasswordBox box)
    {
        if (row.IsBusy)
        {
            return;
        }

        if (await Model.Wifi.ActAsync(row, box.Password))
        {
            box.Password = "";
        }
    }

    private void OnForget(object sender, RoutedEventArgs e) => Row(sender).IsConfirmingForget = true;

    private void OnKeep(object sender, RoutedEventArgs e) => Row(sender).IsConfirmingForget = false;

    private async void OnConfirmForget(object sender, RoutedEventArgs e) => await Model.Wifi.ForgetAsync(Row(sender));

    private void OnHiddenOpen(object sender, RoutedEventArgs e)
    {
        Model.Wifi.Collapse();
        Model.Wifi.IsHiddenFormOpen = true;
        HiddenName.Focus(FocusState.Programmatic);
    }

    private void OnHiddenCancel(object sender, RoutedEventArgs e)
    {
        HiddenPassword.Password = "";
        Model.Wifi.IsHiddenFormOpen = false;
    }

    private void OnHiddenSecurity(object sender, SelectionChangedEventArgs e)
    {
        // This also fires while the page loads, before the password box exists.
        if (HiddenPassword is not null)
        {
            HiddenPassword.Visibility = HiddenSecurity.SelectedIndex == 2 ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private async void OnHiddenConnect(object sender, RoutedEventArgs e)
    {
        WifiSecurity security = HiddenSecurity.SelectedIndex switch { 0 => WifiSecurity.Wpa2Personal, 1 => WifiSecurity.Wpa3Personal, _ => WifiSecurity.Open };
        if (await Model.Wifi.ConnectHiddenAsync(HiddenName.Text, security, HiddenPassword.Password))
        {
            HiddenName.Text = HiddenPassword.Password = "";
        }
    }

    private void OnRescan(object sender, RoutedEventArgs e) => Model.Wifi.Rescan();

    private void OnSignIn(object sender, RoutedEventArgs e) => Model.Wifi.SignIn();

    private void OnLocation(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Location);

    private void OnSettings(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Wifi);
}
