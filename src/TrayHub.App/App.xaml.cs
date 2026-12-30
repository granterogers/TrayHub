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
    private TrayStatus? _status;
    private HoverWindow? _hover;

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
        SoundService sound = new();
        WifiService wifi = new();
        BluetoothService bluetooth = new();
        _model = new FlyoutViewModel(sound, bluetooth, wifi, new BrightnessService(), new PowerSavingService(SoundUsers.ProcessIds), new AppLoadService(SoundUsers.ProcessIds));
        _tray = new TrayIcon("TrayHub", light => Path.Combine(AppContext.BaseDirectory, "Assets", light ? "tray-light.ico" : "tray-dark.ico"));
        _window = new FlyoutWindow(_model, _tray);
        _hover = new HoverWindow(_model, _tray, sound, wifi, bluetooth);
        _tray.HoverStarted += () =>
        {
            if (!_window.IsOpen)
            {
                _hover.Open();
            }
        };
        _tray.HoverEnded += _hover.Hide;
        _tray.Clicked += _hover.Hide;
        _tray.MenuRequested += _hover.Hide;
        _tray.Clicked += _window.Toggle;
        _tray.OpenRequested += () => _window.Open(FlyoutPage.Home);
        _tray.MenuRequested += () => _window.Open(FlyoutPage.Menu);
        _tray.ExitRequested += Quit;
        _tray.PowerSourceChanged += _model.NotePower;
        _tray.SystemSettingsChanged += () =>
        {
            _tray.RefreshIcon();
            _window.ApplyTheme();
        };
        _tray.SessionEnding += _model.SessionEnding;
        _tray.WokeOrScreensChanged += _model.WokeOrScreensChanged;
        _model.ExitRequested += Quit;
        _status = new TrayStatus(_tray, _model, sound, wifi, bluetooth);
        _model.Start();
        _status.Start();
        _window.WarmUp();
    }

    private void Quit()
    {
        _status?.Stop();
        _hover?.Close();
        _window?.Close();
        _tray?.Dispose();
        _model?.Dispose();
        Log.Info("App", "Exited");
        Exit();
    }
}
