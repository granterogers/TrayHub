using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using TrayHub.App.ViewModels;

namespace TrayHub.App.Views;

public sealed partial class HomePage : UserControl
{
    public HomePage(FlyoutViewModel model)
    {
        Model = model;
        InitializeComponent();
    }

    public FlyoutViewModel Model { get; }

    private void OnBluetooth(object sender, RoutedEventArgs e) => Model.GoTo(FlyoutPage.Bluetooth);

    private void OnWifi(object sender, RoutedEventArgs e) => Model.GoTo(FlyoutPage.Wifi);

    private void OnOutput(object sender, RoutedEventArgs e) => Model.GoTo(FlyoutPage.Output);

    private void OnInput(object sender, RoutedEventArgs e) => Model.GoTo(FlyoutPage.Input);

    private async void OnBluetoothToggle(object sender, RoutedEventArgs e) => await Model.Bluetooth.ToggleRadioAsync();

    private async void OnWifiToggle(object sender, RoutedEventArgs e) => await Model.Wifi.ToggleRadioAsync();

    private void OnSignIn(object sender, RoutedEventArgs e) => Model.Wifi.SignIn();

    private void OnOutputWheel(object sender, PointerRoutedEventArgs e) => Scroll(Model.Output, e);

    private void OnInputWheel(object sender, PointerRoutedEventArgs e) => Scroll(Model.Input, e);

    private void OnBrightnessWheel(object sender, PointerRoutedEventArgs e)
    {
        e.Handled = true;
        Model.Brightness.Scroll(e.GetCurrentPoint(this).Properties.MouseWheelDelta);
    }

    private void Scroll(SoundViewModel sound, PointerRoutedEventArgs e)
    {
        e.Handled = true;
        sound.Scroll(e.GetCurrentPoint(this).Properties.MouseWheelDelta);
    }

    private void OnOutputMute(object sender, RoutedEventArgs e) => Model.Output.ToggleMute();

    private void OnInputMute(object sender, RoutedEventArgs e) => Model.Input.ToggleMute();
}
