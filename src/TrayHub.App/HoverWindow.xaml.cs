using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TrayHub.App.ViewModels;
using TrayHub.Core;
using TrayHub.Shell;
using Windows.Graphics;

namespace TrayHub.App;

/// <summary>
/// The panel over the tray icon that lists the readings the user chose, in place of Windows' hover text, which holds
/// only 127 characters. It never takes the focus or a click. Nothing is measured while it is hidden.
/// </summary>
public sealed partial class HoverWindow : Window
{
    private const double WidestLabel = 150;
    private const double WidestValue = 230;
    private const int MeasureEvery = 3;   // Ticks. Each measurement of the internet opens a connection.
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan FadeIn = TimeSpan.FromMilliseconds(120);
    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(1);

    private readonly FlyoutViewModel _model;
    private readonly TrayIcon _tray;
    private readonly ISoundService _sound;
    private readonly IWifiService _wifi;
    private readonly IBluetoothService _bluetooth;
    private readonly nint _handle;
    private readonly DispatcherQueueTimer _timer;
    private readonly Tween _fade = new();
    private readonly Windows.UI.ViewManagement.UISettings _uiSettings = new();
    private HoverLine[] _shown = [];
    private bool _shownLight;
    private ReplyTimer _reply = new();
    private DownloadMeter _download = new();
    private TrayReading? _internet;
    private double? _mbps;
    private long _measured;
    private bool _measuring;
    private int _ticks;
    private bool _isOpen;

    public HoverWindow(FlyoutViewModel model, TrayIcon tray, ISoundService sound, IWifiService wifi, IBluetoothService bluetooth)
    {
        (_model, _tray, _sound, _wifi, _bluetooth) = (model, tray, sound, wifi, bluetooth);
        InitializeComponent();
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        OverlappedPresenter presenter = OverlappedPresenter.CreateForContextMenu();
        presenter.IsResizable = false;
        presenter.IsAlwaysOnTop = true;
        presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        Screens.LetEverythingThrough(_handle);
        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = Tick;
        _timer.Tick += (_, _) => Refresh();
    }

    public void Open()
    {
        if (_isOpen)
        {
            return;
        }

        long started = Stopwatch.GetTimestamp();
        if (_measured == 0 || Stopwatch.GetElapsedTime(_measured) > StaleAfter)
        {
            (_reply, _internet) = (new(), null);
        }

        (_download, _mbps, _ticks) = (new(), null, 0);
        _ = _bluetooth.RefreshBatteriesAsync();
        ApplyTheme();
        Refresh();
        if (_shown.Length == 0)
        {
            return;   // Every line is turned off.
        }

        _isOpen = true;
        bool animate = _uiSettings.AnimationsEnabled;
        Screens.SetOpacity(_handle, animate ? 0 : 1);
        AppWindow.Show(activateWindow: false);
        Fit();   // The first measurement can only be exact once the window has been on a screen.
        if (animate)
        {
            _fade.Start(FadeIn, t => Screens.SetOpacity(_handle, Tween.EaseOut(t)), null);
        }

        _timer.Start();
        Log.Info("App", $"Hover summary shown in {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms");
    }

    public void Hide()
    {
        if (_isOpen)
        {
            _isOpen = false;
            _timer.Stop();
            _fade.Stop();
            AppWindow.Hide();
        }
    }

    private void ApplyTheme()
    {
        bool contrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        Root.RequestedTheme = contrast ? ElementTheme.Default : SystemTheme.IsLight ? ElementTheme.Light : ElementTheme.Dark;
        Glass.Set(_model.Opacity / 100, SystemTheme.IsLight, contrast);
    }

    private void Refresh()
    {
        if (_ticks++ % MeasureEvery == 0)
        {
            _wifi.Refresh();
            MeasureInternet();
        }

        if (_model.ShowsOnHover(HoverKind.Download))
        {
            MeasureDownload();
        }

        Update();
    }

    private void Update()
    {
        bool light = SystemTheme.IsLight;
        HoverReadings now = new(_tray.Battery, TrayIcon.BatteryTimeLeft, _sound.State, _bluetooth.State, _wifi.State, _internet, _mbps);
        HoverLine[] lines = [.. HoverSummary.Build(now, _model.ShowsOnHover, _model.NameFor)];
        if (lines.SequenceEqual(_shown) && light == _shownLight)
        {
            return;
        }

        (_shown, _shownLight) = (lines, light);
        Lines.Children.Clear();
        Lines.RowDefinitions.Clear();
        foreach (HoverLine line in lines)
        {
            int row = Lines.RowDefinitions.Count;
            Lines.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            FontIcon symbol = new() { Glyph = Glyphs.For(line), Style = Style("GlyphStyle"), FontSize = 14, Width = 16 };
            if (line.Level is int level)
            {
                Rgb c = IconCanvas.Level(level, light);
                symbol.Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, (byte)(c.R * 255), (byte)(c.G * 255), (byte)(c.B * 255)));
            }

            Add(symbol, row, 0);
            Add(new TextBlock { Text = line.Label, Style = Style("HoverLabelStyle"), MaxWidth = WidestLabel }, row, 1);
            Add(new TextBlock { Text = line.Value, Style = Style("HoverValueStyle"), MaxWidth = WidestValue }, row, 2);
        }

        Fit();

        static Style Style(string key) => (Style)Application.Current.Resources[key];
    }

    private void Add(FrameworkElement part, int row, int column)
    {
        Grid.SetRow(part, row);
        Grid.SetColumn(part, column);
        Lines.Children.Add(part);
    }

    private void Fit()
    {
        PixelRect icon = _tray.Bounds ?? Screens.DefaultAnchor();
        ScreenInfo screen = Screens.At(icon);
        Lines.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        PixelRect place = FlyoutPlacement.Beside(icon, screen.Work, screen.Scale, Lines.DesiredSize.Width, Lines.DesiredSize.Height);
        AppWindow.MoveAndResize(new RectInt32(place.X, place.Y, place.Width, place.Height));
    }

    private async void MeasureInternet()
    {
        if (_measuring || !_model.ShowsOnHover(HoverKind.Internet))
        {
            return;   // Still waiting for a slow reply, or not wanted.
        }

        _measuring = true;
        try
        {
            _internet = TrayReading.Internet(await Task.Run(_reply.MeasureAsync));
            _measured = Stopwatch.GetTimestamp();
            if (_isOpen)
            {
                Update();
            }
        }
        catch (Exception ex)
        {
            Log.Error("App", "Could not measure the internet for the hover summary", ex);
        }
        finally
        {
            _measuring = false;
        }
    }

    private async void MeasureDownload()
    {
        try
        {
            DownloadMeter meter = _download;
            bool first = _ticks == 1;   // Only starts the count.
            double mbps = await Task.Run(meter.MeasureMbps);
            if (!first && meter == _download)
            {
                _mbps = mbps;
            }
        }
        catch (Exception ex)
        {
            Log.Error("App", "Could not measure the download speed for the hover summary", ex);
        }
    }
}
