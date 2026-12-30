using Microsoft.UI.Dispatching;
using TrayHub.App.ViewModels;
using TrayHub.Core;
using TrayHub.Shell;

namespace TrayHub.App;

/// <summary>
/// Keeps the tray icon showing what the user chose, and warns when headphones run low. Only the chosen reading is taken.
/// Nothing runs for the battery or the volume, whose changes Windows announces.
/// </summary>
public sealed class TrayStatus
{
    private static readonly TimeSpan WifiEvery = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan InternetEvery = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan WithoutInternetEvery = TimeSpan.FromSeconds(5);   // To notice soon when it is back.
    private static readonly TimeSpan DownloadEvery = TimeSpan.FromSeconds(3);

    // Every new connection has no internet for a moment, until Windows has checked it.
    private static readonly TimeSpan ProblemAfter = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan HeadphonesEvery = TimeSpan.FromMinutes(1);

    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly DispatcherQueueTimer _timer;
    private readonly DispatcherQueueTimer _headphoneTimer;
    private readonly DispatcherQueueTimer _problemTimer;
    private readonly LowBatteryRule _lowBattery = new();
    private readonly TrayIcon _tray;
    private readonly FlyoutViewModel _model;
    private readonly ISoundService _sound;
    private readonly IWifiService _wifi;
    private readonly IBluetoothService _bluetooth;
    private ReplyTimer _reply = new();
    private DownloadMeter _download = new();
    private bool _measuring;

    public TrayStatus(TrayIcon tray, FlyoutViewModel model, ISoundService sound, IWifiService wifi, IBluetoothService bluetooth)
    {
        (_tray, _model, _sound, _wifi, _bluetooth) = (tray, model, sound, wifi, bluetooth);
        _timer = _dispatcher.CreateTimer();
        _timer.Tick += (_, _) => Measure();
        _headphoneTimer = _dispatcher.CreateTimer();
        _headphoneTimer.Interval = HeadphonesEvery;
        _headphoneTimer.Tick += (_, _) => CheckHeadphones();
        _headphoneTimer.Start();
        _problemTimer = _dispatcher.CreateTimer();
        _problemTimer.Interval = ProblemAfter;
        _problemTimer.IsRepeating = false;
        _problemTimer.Tick += (_, _) => ShowProblem(_wifi.State.Problem);
        bluetooth.Changed += () => ShowIf(TrayIconKind.Headphones);
        sound.Changed += () => ShowIf(TrayIconKind.Volume, TrayIconKind.Headphones);
        wifi.Changed += () =>
        {
            ShowIf(TrayIconKind.Wifi);
            _dispatcher.TryEnqueue(CheckInternet);
        };
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(FlyoutViewModel.TrayIcon))
            {
                Start();
            }
        };
    }

    private TrayIconKind Kind => _model.TrayIcon;

    /// <summary>Shows the chosen reading from now on.</summary>
    public void Start()
    {
        _timer.Stop();
        TimeSpan? every = Kind switch
        {
            TrayIconKind.Wifi => WifiEvery,
            TrayIconKind.Internet => InternetEvery,
            TrayIconKind.Download => DownloadEvery,
            _ => null,
        };
        (_reply, _download) = (new(), new());   // Old measurements say nothing about now.
        ShowKnown();
        if (every is TimeSpan interval)
        {
            _timer.Interval = interval;
            _timer.Start();
            Measure();
        }
    }

    public void Stop()
    {
        _timer.Stop();
        _headphoneTimer.Stop();
        _problemTimer.Stop();
    }

    private void CheckInternet()
    {
        string? problem = _wifi.State.Problem;
        if (problem is null || _tray.WifiProblem is not null)
        {
            _problemTimer.Stop();
            ShowProblem(problem);
        }
        else if (!_problemTimer.IsRunning)
        {
            _problemTimer.Start();
        }
    }

    private void ShowProblem(string? problem)
    {
        _tray.WifiProblem = problem;
        ShowKnown();
    }

    // Raised on the services' own threads.
    private void ShowIf(params TrayIconKind[] kinds)
    {
        if (kinds.Contains(Kind))
        {
            _dispatcher.TryEnqueue(ShowKnown);
        }
    }

    private void ShowKnown()
    {
        switch (Kind)
        {
            case TrayIconKind.Wifi:
                WifiState wifi = _wifi.State;
                string? name = wifi.Radio == RadioStatus.On && wifi.CurrentName is string ssid ? _model.NameFor(AppSettings.WifiKey(ssid), ssid) : null;
                _tray.Show(TrayReading.Wifi(name, wifi.SignalBars, _tray.WifiProblem));
                break;
            case TrayIconKind.Volume:
                SoundChannel output = _sound.State.Output;
                _tray.Show(TrayReading.Volume((int)Math.Round(output.Volume * 100), output.Muted));
                break;
            case TrayIconKind.Headphones:
                BluetoothItem? worn = LowBatteryRule.Pick(_bluetooth.State.Devices, _sound.State.Output.Default?.Owner);
                _tray.Show(TrayReading.Headphones(worn is null ? null : _model.NameFor(worn.Key, worn.Name), worn?.Battery));
                break;
            case TrayIconKind.Internet or TrayIconKind.Download:
                break;   // Nothing is known until it is measured.
            default:
                // A PC without a battery has only a plain picture, which cannot carry the mark.
                _tray.Show(_tray.Battery is null && _tray.WifiProblem is string problem ? TrayReading.Wifi(_wifi.State.CurrentName, null, problem) : null);
                break;
        }
    }

    // Windows does not announce these levels, so look once a minute, but only while headphones are connected.
    private async void CheckHeadphones()
    {
        try
        {
            if (_bluetooth.State.Devices.Any(LowBatteryRule.IsConnected))
            {
                await _bluetooth.RefreshBatteriesAsync();
            }

            foreach (BluetoothItem low in _lowBattery.Next(_bluetooth.State.Devices))
            {
                Log.Info("App", $"Headphones are down to {low.Battery}%, so warning about them");
                _tray.Notify("Headphone battery low", $"{_model.NameFor(low.Key, low.Name)}: {low.Battery}% left.");
            }
        }
        catch (Exception ex)
        {
            Log.Error("App", "Could not check the headphone battery", ex);
        }
    }

    private async void Measure()
    {
        if (Kind == TrayIconKind.Wifi)
        {
            _wifi.Refresh();
            return;
        }

        if (_measuring)
        {
            return;   // Still waiting for a slow reply.
        }

        _measuring = true;
        try
        {
            TrayIconKind kind = Kind;
            (ReplyTimer reply, DownloadMeter download) = (_reply, _download);
            TrayReading reading = kind == TrayIconKind.Internet
                ? TrayReading.Internet(await Task.Run(reply.MeasureAsync))
                : TrayReading.Download(await Task.Run(download.MeasureMbps));
            if (Kind == kind)
            {
                _tray.Show(reading);
                if (kind == TrayIconKind.Internet)
                {
                    TimeSpan every = reading.Off ? WithoutInternetEvery : InternetEvery;
                    if (_timer.Interval != every)
                    {
                        _timer.Interval = every;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("App", "Could not measure the connection for the tray icon", ex);
        }
        finally
        {
            _measuring = false;
        }
    }
}
