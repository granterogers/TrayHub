using System.ComponentModel;
using System.Diagnostics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using TrayHub.App.ViewModels;
using TrayHub.App.Views;
using TrayHub.Core;
using TrayHub.Shell;
using Windows.Graphics;
using DispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;
using DispatcherQueuePriority = Microsoft.UI.Dispatching.DispatcherQueuePriority;
using VirtualKey = Windows.System.VirtualKey;

namespace TrayHub.App;

/// <summary>The one window. It is created hidden at startup, then shown and hidden beside the taskbar.</summary>
public sealed partial class FlyoutWindow : Window
{
    private static readonly TimeSpan ReopenGuard = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan FadeIn = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan RollUp = TimeSpan.FromMilliseconds(320);
    private static readonly TimeSpan RollDown = TimeSpan.FromMilliseconds(260);
    private static readonly TimeSpan Glide = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan PanelFadeIn = TimeSpan.FromMilliseconds(320);
    private static readonly TimeSpan PanelFadeOut = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan PanelSwap = TimeSpan.FromMilliseconds(110);
    private static readonly TimeSpan IdleTime = TimeSpan.FromSeconds(10);
    private readonly DispatcherQueueTimer _idle;
    private readonly TrayIcon _tray;
    private readonly nint _handle;
    private readonly Windows.UI.ViewManagement.UISettings _uiSettings = new();
    private readonly Dictionary<FlyoutPage, UserControl> _pages = [];
    private PixelRect _anchor;
    private bool _isOpen;
    private long _closedByIconClick;
    private readonly Tween _windowFade = new();
    private readonly Tween _panelFade = new();
    private readonly Tween _resize = new();
    private int _height;
    private int _targetHeight;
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
        presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        Screens.MakeClear(_handle);

        _idle = DispatcherQueue.CreateTimer();
        _idle.Interval = IdleTime;
        _idle.IsRepeating = false;
        _idle.Tick += (_, _) => _ = Task.Run(SpareMemory.GiveBack);

        Activated += OnActivated;
        model.PropertyChanged += OnModelChanged;
        model.CloseRequested += Hide;
        model.Announced += Announce;
        ApplyTheme();
        Home.Content = new HomePage(model);
    }

    public FlyoutViewModel Model { get; }

    public bool IsOpen => _isOpen;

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
            _idle.Start();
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
        _idle.Stop();
        _closedByIconClick = 0;
        if (_isClosing || (_isOpen && Model.IsMenu != (page == FlyoutPage.Menu)))
        {
            // Still rolling away, or changing to or from the menu, which has its own width. Start afresh.
            _isOpen = false;
            FinishClosing();
        }

        _anchor = _tray.Bounds ?? Screens.DefaultAnchor();
        Model.Opened(page);
        Root.UpdateLayout();
        Fit();
        if (!_isOpen)
        {
            _isOpen = true;
            if (_uiSettings.AnimationsEnabled)
            {
                // Start with nothing showing, then roll up to full height.
                SetHeight(0, Screens.At(_anchor).Scale);
                _targetHeight = 0;
                Root.UpdateLayout();
                Fit();
            }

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
        Model.IsLight = SystemTheme.IsLight;
        Root.RequestedTheme = contrast ? ElementTheme.Default : SystemTheme.IsLight ? ElementTheme.Light : ElementTheme.Dark;
        Glass.Set(Model.Opacity / 100, SystemTheme.IsLight, contrast);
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
            if (!_uiSettings.AnimationsEnabled)
            {
                FinishClosing();
                return;
            }

            // Roll back down, fading only near the end so that the movement is seen.
            _windowFade.Stop();
            double scale = Screens.At(_anchor).Scale;
            int height = _height;
            double opacity = _opacity;
            _resize.Start(RollDown, t =>
            {
                SetHeight((int)Math.Round(height * (1 - Tween.EaseInOut(t))), scale);
                SetOpacity(opacity * (1 - Math.Pow(t, 4)));
            }, FinishClosing);
        }
    }

    private void FinishClosing()
    {
        _windowFade.Stop();
        _resize.Stop();
        _isClosing = false;
        AppWindow.Hide();
        SetOpacity(1);
        Model.Closed();
        ShowPage(FlyoutPage.Home, animate: false);   // In case a panel was still gliding shut.
        _idle.Start();
    }

    /// <summary>Fades from the current opacity, or jumps there when animations are turned off in Windows.</summary>
    private void Fade(double target, TimeSpan duration, Action? done)
    {
        if (!_uiSettings.AnimationsEnabled)
        {
            _windowFade.Stop();
            SetOpacity(target);
            done?.Invoke();
            return;
        }

        double from = _opacity;
        _windowFade.Start(duration, t => SetOpacity(from + (target - from) * Tween.EaseOut(t)), done);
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
            ShowPage(Model.Page, animate: _isOpen && _uiSettings.AnimationsEnabled);
        }
        else if (e.PropertyName == nameof(FlyoutViewModel.Opacity))
        {
            ApplyTheme();
        }
    }

    /// <summary>Shows a panel above the home controls, or nothing there for the home page itself.</summary>
    private void ShowPage(FlyoutPage page, bool animate)
    {
        if (page == FlyoutPage.Home)
        {
            // The panel stays until it has faded, while the rest closes over it.
            FadePanel(0, animate ? PanelFadeOut : null, ClearPanel);
            Fit();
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
                FlyoutPage.Power => new PowerPage(Model),
                _ => new MenuPage(Model),
            };
        }

        if (!ReferenceEquals(Body.Content, view))
        {
            if (animate && Body.Content is not null && Body.Opacity > 0)
            {
                // Straight from one panel to another: let the first fade away, then come back here.
                FadePanel(0, PanelSwap, () => ShowPage(Model.Page, animate: true));
                return;
            }

            SetPanelOpacity(0);
        }

        Model.Visible = page;
        Body.Content = view;
        FadePanel(1, animate ? PanelFadeIn : null, null);
        Fit();
    }

    private void ClearPanel()
    {
        Body.Content = null;
        Model.Visible = FlyoutPage.Home;
    }

    private void FadePanel(double target, TimeSpan? duration, Action? done)
    {
        double from = Body.Opacity;
        double divider = Divider.Opacity;
        double dividerTarget = Model.IsPanelOpen ? 1 : 0;
        if (duration is not TimeSpan time)
        {
            _panelFade.Stop();
            SetPanelOpacity(target);
            Divider.Opacity = dividerTarget;
            done?.Invoke();
            return;
        }

        _panelFade.Start(time, t =>
        {
            SetPanelOpacity(from + (target - from) * Tween.EaseInOut(t));
            Divider.Opacity = divider + (dividerTarget - divider) * t;
        }, done);
    }

    private void SetPanelOpacity(double opacity) => Header.Opacity = Body.Opacity = opacity;

    private void OnPartSizeChanged(object sender, SizeChangedEventArgs e) => Fit();

    /// <summary>
    /// Sizes the panel to its content. While it is open it glides there from wherever it is now.
    /// The window keeps the tallest size that fits, so it stays still meanwhile.
    /// </summary>
    private void Fit()
    {
        if (_isClosing)
        {
            return;
        }

        ScreenInfo screen = Screens.At(_anchor);
        double width = Model.IsMenu ? FlyoutPlacement.MenuWidthDips : FlyoutPlacement.WidthDips;
        PixelRect room = FlyoutPlacement.Place(screen.Monitor, screen.Work, screen.Scale, width, screen.Monitor.Height);
        bool moved = AppWindow.Position.X != room.X || AppWindow.Position.Y != room.Y || AppWindow.Size.Width != room.Width || AppWindow.Size.Height != room.Height;
        if (moved)
        {
            AppWindow.MoveAndResize(new RectInt32(room.X, room.Y, room.Width, room.Height));
        }

        bool closingPanel = Model.Page == FlyoutPage.Home && Model.HasHeader;
        double panel = closingPanel ? Top.ActualHeight - Header.ActualHeight : Top.ActualHeight + Body.ActualHeight;
        double content = Math.Max(panel + (Model.IsMenu ? 0 : Base.ActualHeight), 80);
        int target = Math.Min((int)Math.Ceiling(content * screen.Scale), room.Height);
        bool fromTop = screen.Work.Y > screen.Monitor.Y;
        Panel.VerticalAlignment = fromTop ? VerticalAlignment.Top : VerticalAlignment.Bottom;

        if (!_isOpen || moved || !_uiSettings.AnimationsEnabled)
        {
            _resize.Stop();
            _targetHeight = target;
            SetHeight(target, screen.Scale);
            Shape(target);
        }
        else if (target != _targetHeight)
        {
            _targetHeight = target;
            int from = _height;
            Shape(Math.Max(from, target));
            bool rolling = from == 0;
            _resize.Start(rolling ? RollUp : Glide, t =>
            {
                double eased = rolling ? Tween.EaseOut(t) : Tween.EaseInOut(t);
                SetHeight((int)Math.Round(from + (target - from) * eased), screen.Scale);
            }, () => Shape(target));
        }

        void Shape(int height) => Screens.SetShape(_handle, new PixelRect(0, fromTop ? 0 : room.Height - height, room.Width, height));
    }

    /// <summary>Whole pixels only, or the controls would tremble by one.</summary>
    private void SetHeight(int pixels, double scale)
    {
        _height = pixels;
        Panel.Height = pixels / scale;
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

    private void OnSoundSettings(object sender, RoutedEventArgs e) => Model.OpenSettings(SettingsPage.Sound);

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

    private async void OnPowerSwitch(object sender, RoutedEventArgs e)
    {
        bool wanted = ((ToggleSwitch)sender).IsOn;
        if (wanted != Model.Power.IsOn)
        {
            await Model.Power.SetAsync(wanted);
        }
    }

    private void OnMessageClosed(InfoBar sender, object args) => Model.ClearMessage();

    private void OnMessageSettings(object sender, RoutedEventArgs e) => Model.OpenMessageSettings();
}
