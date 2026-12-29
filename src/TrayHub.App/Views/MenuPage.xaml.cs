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
        Loaded += (_, _) => DrawPictures();   // Each time the menu opens, as the screen's scale may have changed.
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(FlyoutViewModel.IsLight))
            {
                DrawPictures();
            }
        };
    }

    public FlyoutViewModel Model { get; }

    /// <summary>The version GitHub gave this build, such as 1.2.0.</summary>
    public string Version { get; } = typeof(MenuPage).Assembly.GetName().Version?.ToString(3) ?? "";

    private void DrawPictures()
    {
        if (XamlRoot is null)
        {
            return;   // Not on show, so Loaded will do it.
        }

        const double Dips = 20;   // As in the page.
        foreach (TrayChoice choice in Model.TrayChoices)
        {
            choice.DrawPicture((int)Math.Round(Dips * XamlRoot.RasterizationScale), Model.IsLight);
        }
    }

    private void OnBluetooth(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Bluetooth);

    private void OnNetwork(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Network);

    private void OnSound(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Sound);

    private void OnStart(object sender, RoutedEventArgs e) => Model.StartsWithWindows = !Model.StartsWithWindows;

    private void OnTray(object sender, RoutedEventArgs e) => Model.IsPickingTray = !Model.IsPickingTray;

    private void OnPower(object sender, RoutedEventArgs e) => Model.IsPickingPower = !Model.IsPickingPower;

    private async void OnPowerOption(object sender, RoutedEventArgs e)
    {
        CheckBox box = (CheckBox)sender;
        await Model.Power.SetOptionAsync((PowerOptionRow)box.DataContext, box.IsChecked == true);
    }

    private void OnTrayChoice(object sender, RoutedEventArgs e) => Model.TrayIcon = ((TrayChoice)((FrameworkElement)sender).DataContext).Kind;

    private void OnHover(object sender, RoutedEventArgs e) => Model.IsPickingHover = !Model.IsPickingHover;

    private void OnHoverChoice(object sender, RoutedEventArgs e) => Model.ToggleHover((HoverChoice)((FrameworkElement)sender).DataContext);

    private void OnLevels(object sender, RoutedEventArgs e) => Model.LiveLevels = !Model.LiveLevels;

    private void OnExit(object sender, RoutedEventArgs e) => Model.RequestExit();
}
