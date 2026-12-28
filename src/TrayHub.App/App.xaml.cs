using Microsoft.UI.Xaml;
using TrayHub.App.ViewModels;
using TrayHub.Audio;
using TrayHub.Bluetooth;
using TrayHub.Core;
using TrayHub.Shell;
using TrayHub.Wifi;

namespace TrayHub.App;

public partial class App : Application
{
    private TrayIcon? _tray;
    private FlyoutWindow? _window;
    private FlyoutViewModel? _model;

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            Log.Error("App", "Unhandled interface error", e.Exception);
            e.Handled = true;
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Log.Info("App", $"Started on Windows build {Environment.OSVersion.Version.Build}");
        _model = new FlyoutViewModel(new SoundService(), new BluetoothService(), new WifiService(), new BrightnessService());
        _tray = new TrayIcon("TrayHub", light => Path.Combine(AppContext.BaseDirectory, "Assets", light ? "tray-light.ico" : "tray-dark.ico"));
        _window = new FlyoutWindow(_model, _tray);
        _tray.Clicked += _window.Toggle;
        _tray.OpenRequested += () => _window.Open(FlyoutPage.Home);
        _tray.MenuRequested += () => _window.Open(FlyoutPage.Menu);
        _tray.ExitRequested += Quit;
        _tray.SystemSettingsChanged += () =>
        {
            _tray.RefreshIcon();
            _window.ApplyTheme();
        };
        _model.ExitRequested += Quit;
        _model.Start();
        _window.WarmUp();
    }

    private void Quit()
    {
        _window?.Close();
        _tray?.Dispose();
        _model?.Dispose();
        Log.Info("App", "Exited");
        Exit();
    }
}
