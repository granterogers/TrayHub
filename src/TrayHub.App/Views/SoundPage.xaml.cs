using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using TrayHub.App.ViewModels;
using TrayHub.Core;

namespace TrayHub.App.Views;

public sealed partial class SoundPage : UserControl
{
    public SoundPage(FlyoutViewModel model, SoundViewModel sound)
    {
        Model = model;
        Sound = sound;
        InitializeComponent();
    }

    public FlyoutViewModel Model { get; }

    public SoundViewModel Sound { get; }

    private async void OnDevice(object sender, RoutedEventArgs e) => await Sound.ChooseAsync((SoundDeviceRow)((FrameworkElement)sender).DataContext);

    private void OnChoose(object sender, RoutedEventArgs e) => Sound.IsChoosing = !Sound.IsChoosing;

    private void OnNameKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            e.Handled = true;
            Sound.IsChoosing = false;
        }
    }

    private void OnShown(object sender, RoutedEventArgs e)
    {
        CheckBox box = (CheckBox)sender;
        Model.SetHidden(((SoundDeviceRow)box.DataContext).Id, box.IsChecked != true);
        Sound.Update();
    }

    private void OnSettings(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Sound);
}
