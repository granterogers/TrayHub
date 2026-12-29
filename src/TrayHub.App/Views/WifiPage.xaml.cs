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
        // The password box is on the same line as this button.
        Grid panel = (Grid)((FrameworkElement)sender).Parent;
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

    private void OnRename(object sender, RoutedEventArgs e)
    {
        Grid actions = (Grid)((FrameworkElement)sender).Parent;
        TextBox box = ((StackPanel)actions.Parent).Children.OfType<Grid>().SelectMany(g => g.Children).OfType<TextBox>().First();
        Model.Wifi.Rename(Row(sender));
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            box.Focus(FocusState.Programmatic);
            box.SelectAll();
        });
    }

    private void OnRenamed(object sender, RoutedEventArgs e) => Model.Wifi.FinishRename(Row(sender));

    private void OnNameKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            Model.Wifi.FinishRename(Row(sender));
        }
    }

    private void OnAutoSwitchUse(object sender, RoutedEventArgs e)
    {
        WifiRow row = Row(sender);
        row.AutoSwitchUses = ((CheckBox)sender).IsChecked == true;
        Model.SetAutoSwitchUse(row.Ssid, row.AutoSwitchUses);
    }

    private void OnForget(object sender, RoutedEventArgs e) => Row(sender).IsConfirmingForget = true;

    private void OnKeep(object sender, RoutedEventArgs e) => Row(sender).IsConfirmingForget = false;

    private async void OnConfirmForget(object sender, RoutedEventArgs e) => await Model.Wifi.ForgetAsync(Row(sender));

    private void OnSignIn(object sender, RoutedEventArgs e) => Model.Wifi.SignIn();

    private void OnLocation(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Location);
}
