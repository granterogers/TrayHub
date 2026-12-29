using Microsoft.UI.Dispatching;
using TrayHub.App.ViewModels;
using TrayHub.Core;
using TrayHub.Shell;

namespace TrayHub.App;

/// <summary>
/// Keeps the tray icon showing what the user chose. Only the chosen reading is taken, and nothing runs for the
/// battery or the volume, whose changes Windows announces.
/// </summary>
public sealed class TrayStatus
{
    private static readonly TimeSpan WifiEvery = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan InternetEvery = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan DownloadEvery = TimeSpan.FromSeconds(3);

    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly DispatcherQueueTimer _timer;
    private readonly TrayIcon _tray;
    private readonly FlyoutViewModel _model;
    private readonly ISoundService _sound;
    private readonly IWifiService _wifi;
    private ReplyTimer _reply = new();
    private DownloadMeter _download = new();
    private bool _measuring;

    public TrayStatus(TrayIcon tray, FlyoutViewModel model, ISoundService sound, IWifiService wifi)
    {
        (_tray, _model, _sound, _wifi) = (tray, model, sound, wifi);
        _timer = _dispatcher.CreateTimer();
        _timer.Tick += (_, _) => Measure();
        sound.Changed += () => ShowIf(TrayIconKind.Volume);
        wifi.Changed += () => ShowIf(TrayIconKind.Wifi);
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

    public void Stop() => _timer.Stop();

    // Raised on the services' own threads.
    private void ShowIf(TrayIconKind kind)
    {
        if (Kind == kind)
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
                _tray.Show(TrayReading.Wifi(name, wifi.SignalBars));
                break;
            case TrayIconKind.Volume:
                SoundChannel output = _sound.State.Output;
                _tray.Show(TrayReading.Volume((int)Math.Round(output.Volume * 100), output.Muted));
                break;
            case TrayIconKind.Internet or TrayIconKind.Download:
                break;   // Nothing is known until it is measured.
            default:
                _tray.Show(null);
                break;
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
