using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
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

    private void OnShowHidden(object sender, RoutedEventArgs e) => Sound.IsChoosing = true;

    private void OnDone(object sender, RoutedEventArgs e) => Sound.IsChoosing = false;

    /// <summary>Opens the whole list, as hidden devices can only be brought back from there, but starts at this one.</summary>
    private void OnRename(object sender, RoutedEventArgs e)
    {
        object row = ((FrameworkElement)sender).DataContext;
        Sound.IsChoosing = true;
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (List.ContainerFromItem(row) is DependencyObject container && FindNameBox(container) is TextBox box)
            {
                box.Focus(FocusState.Programmatic);
                box.SelectAll();
            }
        });
    }

    private static TextBox? FindNameBox(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if ((child as TextBox ?? FindNameBox(child)) is TextBox box)
            {
                return box;
            }
        }

        return null;
    }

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
}
