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
    private readonly TrayIcon _tray;
    private readonly nint _handle;
    private readonly Windows.UI.ViewManagement.UISettings _uiSettings = new();
    private readonly Dictionary<FlyoutPage, UserControl> _pages = [];
    private PixelRect _anchor;
    private bool _isOpen;
    private long _closedByIconClick;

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
        ShowPage(FlyoutPage.Home, animate: false);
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
            AppWindow.Show();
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
            AppWindow.Hide();
            Model.Closed();
        }
    }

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
            if (_isOpen)
            {
                FocusFirst();
            }
        }
    }

    private void ShowPage(FlyoutPage page, bool animate)
    {
        if (!_pages.TryGetValue(page, out UserControl? view))
        {
            _pages[page] = view = page switch
            {
                FlyoutPage.Bluetooth => new BluetoothPage(Model),
                FlyoutPage.Wifi => new WifiPage(Model),
                FlyoutPage.Output => new SoundPage(Model, Model.Output),
                FlyoutPage.Input => new SoundPage(Model, Model.Input),
                FlyoutPage.Menu => new MenuPage(Model),
                _ => new HomePage(Model),
            };
        }

        // Slide like Quick Settings, unless animations are turned off in Windows.
        Body.ContentTransitions = animate && _uiSettings.AnimationsEnabled
            ? [new ContentThemeTransition { HorizontalOffset = page == FlyoutPage.Home ? -40 : 40, VerticalOffset = 0 }]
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
        double height = Math.Max(Top.ActualHeight + Body.ActualHeight + border, 80);
        PixelRect place = FlyoutPlacement.Place(screen.Monitor, screen.Work, screen.Scale, width, height);
        if (AppWindow.Position.X != place.X || AppWindow.Position.Y != place.Y || AppWindow.Size.Width != place.Width || AppWindow.Size.Height != place.Height)
        {
            AppWindow.MoveAndResize(new RectInt32(place.X, place.Y, place.Width, place.Height));
        }
    }

    private void FocusFirst() => DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
    {
        // Prefer the page's own first control to the back button.
        DependencyObject? target = Body.Content is DependencyObject page ? FocusManager.FindFirstFocusableElement(page) : null;
        (target as Control ?? BackButton).Focus(FocusState.Programmatic);
    });

    private void Announce(string text) => FrameworkElementAutomationPeer.CreatePeerForElement(BackButton)?.RaiseNotificationEvent(
        AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent, text, "TrayHub.Status");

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
        if (Model.CanGoBack)
        {
            args.Handled = true;
            Model.GoTo(FlyoutPage.Home);
        }
    }

    private void OnBack(object sender, RoutedEventArgs e) => Model.GoTo(FlyoutPage.Home);

    private void OnMessageClosed(InfoBar sender, object args) => Model.ClearMessage();

    private void OnMessageSettings(object sender, RoutedEventArgs e) => Model.OpenMessageSettings();
}
