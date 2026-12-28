using System.ComponentModel;
using System.Diagnostics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using TrayHub.App.ViewModels;
using TrayHub.App.Views;
using TrayHub.Core;
using TrayHub.Shell;
using Windows.Graphics;
using DispatcherQueuePriority = Microsoft.UI.Dispatching.DispatcherQueuePriority;
using VirtualKey = Windows.System.VirtualKey;

namespace TrayHub.App;

/// <summary>The one window. It is created hidden at startup, then shown and hidden beside the taskbar.</summary>
public sealed partial class FlyoutWindow : Window
{
    private static readonly TimeSpan ReopenGuard = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan FadeIn = TimeSpan.FromMilliseconds(140);
    private static readonly TimeSpan FadeOut = TimeSpan.FromMilliseconds(100);
    private readonly TrayIcon _tray;
    private readonly nint _handle;
    private readonly Windows.UI.ViewManagement.UISettings _uiSettings = new();
    private readonly Dictionary<FlyoutPage, UserControl> _pages = [];
    private PixelRect _anchor;
    private bool _isOpen;
    private long _closedByIconClick;
    private EventHandler<object>? _fade;
    private double _opacity = 1;
    private bool _isClosing;

    public FlyoutWindow(FlyoutViewModel model, TrayIcon tray)
    {
        Model = model;
        _tray = tray;
        InitializeComponent();
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(this);

        OverlappedPresenter presenter = OverlappedPresenter.CreateForContextMenu();
        presenter.IsResizable = false;
        presenter.IsAlwaysOnTop = true;
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        Screens.RoundCorners(_handle);

        Activated += OnActivated;
        model.PropertyChanged += OnModelChanged;
        model.CloseRequested += Hide;
        model.Announced += Announce;
        ApplyTheme();
        Home.Content = new HomePage(model);
    }

    public FlyoutViewModel Model { get; }

    /// <summary>Lays out and draws once, unseen, so the first real opening is as quick as the rest.</summary>
    public void WarmUp()
    {
        Screens.SetCloaked(_handle, true);
        _anchor = _tray.Bounds ?? Screens.DefaultAnchor();
        Model.UpdateAll();
        Fit();
        AppWindow.Show(activateWindow: false);
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (!_isOpen)
            {
                AppWindow.Hide();
            }

            Screens.SetCloaked(_handle, false);
        });
    }

    public void Toggle()
    {
        // The click that closed the flyout by taking its focus must not open it again.
        bool sameClick = Stopwatch.GetElapsedTime(_closedByIconClick) < ReopenGuard && _closedByIconClick != 0;
        _closedByIconClick = 0;
        if (_isOpen)
        {
            Hide();
        }
        else if (!sameClick)
        {
            Open(FlyoutPage.Home);
        }
    }

    public void Open(FlyoutPage page)
    {
        long started = Stopwatch.GetTimestamp();
        _closedByIconClick = 0;
        if (_isClosing)
        {
            // Reopened while still fading away, so finish closing first.
            FinishClosing();
        }

        _anchor = _tray.Bounds ?? Screens.DefaultAnchor();
        Model.Opened(page);
        Root.UpdateLayout();
        Fit();
        if (!_isOpen)
        {
            _isOpen = true;
            EventHandler<object>? firstFrame = null;
            firstFrame = (_, _) =>
            {
                CompositionTarget.Rendering -= firstFrame;
                Log.Info("App", $"Flyout shown in {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms");
            };
            CompositionTarget.Rendering += firstFrame;
            SetOpacity(_uiSettings.AnimationsEnabled ? 0 : 1);
            AppWindow.Show();
            Fade(1, FadeIn, null);
        }

        Activate();
        Screens.BringToFront(_handle);
        FocusFirst();
    }

    /// <summary>Follows the mode used by the taskbar. Accent, contrast and transparency update by themselves.</summary>
    public void ApplyTheme()
    {
        bool contrast = new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast;
        Root.RequestedTheme = contrast ? ElementTheme.Default : SystemTheme.IsLight ? ElementTheme.Light : ElementTheme.Dark;
        if (_isOpen)
        {
            Fit();
        }
    }

    private void Hide()
    {
        if (_isOpen)
        {
            _isOpen = false;
            _isClosing = true;
            Fade(0, FadeOut, FinishClosing);
        }
    }

    private void FinishClosing()
    {
        StopFade();
        _isClosing = false;
        AppWindow.Hide();
        SetOpacity(1);
        Model.Closed();
    }

    /// <summary>Fades from the current opacity, or jumps there when animations are turned off in Windows.</summary>
    private void Fade(double target, TimeSpan duration, Action? done)
    {
        StopFade();
        double from = _opacity;
        long started = Stopwatch.GetTimestamp();
        if (!_uiSettings.AnimationsEnabled)
        {
            SetOpacity(target);
            done?.Invoke();
            return;
        }

        _fade = (_, _) =>
        {
            double t = Math.Min(Stopwatch.GetElapsedTime(started) / duration, 1);
            SetOpacity(from + (target - from) * (1 - (1 - t) * (1 - t)));   // Quick at first, then gentle.
            if (t >= 1)
            {
                StopFade();
                done?.Invoke();
            }
        };
        CompositionTarget.Rendering += _fade;
    }

    private void StopFade()
    {
        if (_fade is not null)
        {
            CompositionTarget.Rendering -= _fade;
            _fade = null;
        }
    }

    private void SetOpacity(double opacity) => Screens.SetOpacity(_handle, _opacity = opacity);

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated && _isOpen)
        {
            if (_tray.IsPointerOver)
            {
                _closedByIconClick = Stopwatch.GetTimestamp();
            }

            Hide();
        }
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FlyoutViewModel.Page))
        {
            ShowPage(Model.Page, animate: _isOpen);
        }
    }

    /// <summary>Shows a panel above the home controls, or nothing there for the home page itself.</summary>
    private void ShowPage(FlyoutPage page, bool animate)
    {
        if (page == FlyoutPage.Home)
        {
            Body.Content = null;
            return;
        }

        if (!_pages.TryGetValue(page, out UserControl? view))
        {
            _pages[page] = view = page switch
            {
                FlyoutPage.Bluetooth => new BluetoothPage(Model),
                FlyoutPage.Wifi => new WifiPage(Model),
                FlyoutPage.Output => new SoundPage(Model, Model.Output),
                FlyoutPage.Input => new SoundPage(Model, Model.Input),
                _ => new MenuPage(Model),
            };
        }

        // Rise out of the home controls, unless animations are turned off in Windows.
        Body.ContentTransitions = animate && _uiSettings.AnimationsEnabled
            ? [new ContentThemeTransition { HorizontalOffset = 0, VerticalOffset = 40 }]
            : [];
        Body.Content = view;
    }

    private void OnPartSizeChanged(object sender, SizeChangedEventArgs e) => Fit();

    private void Fit()
    {
        ScreenInfo screen = Screens.At(_anchor);
        double width = Model.Page == FlyoutPage.Menu ? FlyoutPlacement.MenuWidthDips : FlyoutPlacement.WidthDips;

        // The window has a thin border. Without allowing for it the content is always slightly too tall.
        double border = (AppWindow.Size.Height - AppWindow.ClientSize.Height) / screen.Scale;
        double height = Math.Max(Top.ActualHeight + Body.ActualHeight + (Model.IsMenu ? 0 : Base.ActualHeight) + border, 80);
        PixelRect place = FlyoutPlacement.Place(screen.Monitor, screen.Work, screen.Scale, width, height);
        if (AppWindow.Position.X != place.X || AppWindow.Position.Y != place.Y || AppWindow.Size.Width != place.Width || AppWindow.Size.Height != place.Height)
        {
            AppWindow.MoveAndResize(new RectInt32(place.X, place.Y, place.Width, place.Height));
        }
    }

    private void FocusFirst() => DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
    {
        DependencyObject first = Model.IsMenu ? Body : Home;
        (FocusManager.FindFirstFocusableElement(first) as Control)?.Focus(FocusState.Programmatic);
    });

    private void Announce(string text)
    {
        // Narrator accepts this from any control that is on show.
        if (FocusManager.FindFirstFocusableElement(Home) is UIElement speaker)
        {
            FrameworkElementAutomationPeer.CreatePeerForElement(speaker)?.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent, text, "TrayHub.Status");
        }
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            Hide();
        }
    }

    private void OnBackAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (Model.IsPanelOpen)
        {
            args.Handled = true;
            Model.GoTo(FlyoutPage.Home);
        }
    }

    private void OnWifiSettings(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Wifi);

    private void OnWifiScan(object sender, RoutedEventArgs e) => Model.Wifi.Rescan();

    // The switches also report changes that came from Windows, which need no action.
    private async void OnBluetoothSwitch(object sender, RoutedEventArgs e)
    {
        if (((ToggleSwitch)sender).IsOn != Model.Bluetooth.IsOn)
        {
            await Model.Bluetooth.ToggleRadioAsync();
        }
    }

    private async void OnWifiSwitch(object sender, RoutedEventArgs e)
    {
        if (((ToggleSwitch)sender).IsOn != Model.Wifi.IsOn)
        {
            await Model.Wifi.ToggleRadioAsync();
        }
    }

    private void OnMessageClosed(InfoBar sender, object args) => Model.ClearMessage();

    private void OnMessageSettings(object sender, RoutedEventArgs e) => Model.OpenMessageSettings();
}
