using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media;
using TrayHub.Core;
using TrayHub.Shell;

namespace TrayHub.App.ViewModels;

public enum FlyoutPage { Home, Bluetooth, Wifi, Output, Input, Power, Menu }

/// <summary>One thing the tray icon can show.</summary>
/// <param name="example">A typical reading, or null for the battery, to show what the icon looks like.</param>
public sealed partial class TrayChoice(TrayIconKind kind, string name, string hint, TrayReading? example) : ObservableObject
{
    public TrayIconKind Kind { get; } = kind;

    public string Name { get; } = name;

    public string Hint { get; } = hint;

    [ObservableProperty]
    public partial bool IsChosen { get; set; }

    [ObservableProperty]
    public partial ImageSource? Picture { get; private set; }

    /// <summary>Draws the picture with the same code as the tray icon itself.</summary>
    /// <param name="size">In real pixels, so that it is as sharp as in the tray.</param>
    public void DrawPicture(int size, bool light) =>
        Picture = IconPicture.From(example is null ? BatteryIcon.Draw(size, new BatteryState(80, false), light) : StatusIcon.Draw(size, example, light), size);
}

/// <summary>One line that the panel over the tray icon can show.</summary>
public sealed partial class HoverChoice(HoverKind kind, string name) : ObservableObject
{
    public HoverKind Kind { get; } = kind;

    public string Name { get; } = name;

    public string Glyph { get; } = Glyphs.For(kind);

    [ObservableProperty]
    public partial bool IsChosen { get; set; }
}

/// <summary>Owns the services, the current page and the one inline message.</summary>
public sealed partial class FlyoutViewModel : ObservableObject, IDisposable
{
    private readonly DispatcherQueue _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly ISoundService _sound;
    private readonly IBluetoothService _bluetooth;
    private readonly IWifiService _wifi;
    private readonly IBrightnessService _brightness;
    private readonly IPowerSavingService _power;
    private readonly IAppLoadService _apps;
    private readonly DispatcherQueueTimer _appCheck;
    private readonly DispatcherQueueTimer _liveCheck;
    private readonly DispatcherQueueTimer _levelTimer;
    private long _levelsShown;
    private int _liveChecks;
    private bool _isOpen;
    private bool _opacityUnsaved;
    private readonly TrayIconChooser _trayIcon = new();
    private readonly AutoOutputRule _autoOutput = new();
    private int _outputPicks;
    private int _inputPicks;
    private SettingsPage _messageSettings;
    private OperationResult? _missed;

    public FlyoutViewModel(ISoundService sound, IBluetoothService bluetooth, IWifiService wifi, IBrightnessService brightness, IPowerSavingService power, IAppLoadService apps)
    {
        (_sound, _bluetooth, _wifi, _brightness, _power, _apps) = (sound, bluetooth, wifi, brightness, power, apps);
        Settings = AppSettings.Load(AppSettings.DefaultPath);
        MarkTrayChoice();
        foreach (HoverChoice choice in HoverChoices)
        {
            choice.IsChosen = Settings.ShowsOnHover(choice.Kind);
        }

        Output = new SoundViewModel(this, sound, SoundDirection.Output);
        Input = new SoundViewModel(this, sound, SoundDirection.Input);
        Bluetooth = new BluetoothViewModel(this, bluetooth);
        Wifi = new WifiViewModel(this, wifi);
        Brightness = new BrightnessViewModel(brightness);
        Power = new PowerSavingViewModel(this, power);
        Apps = new AppsViewModel(this, apps, power);
        Page = FlyoutPage.Home;
        Message = "";
        sound.Changed += FollowHeadsets;
        sound.Changed += Follow(() => { Output.Update(); Input.Update(); });
        bluetooth.Changed += Follow(Bluetooth.Update);
        wifi.Changed += Follow(Wifi.Update);
        brightness.Changed += Follow(Brightness.Update);
        power.Changed += Follow(Power.Update);
        power.Changed += () => _dispatcher.TryEnqueue(() => _ = Apps.MatchSavingAsync());   // Open or not.
        apps.Changed += Follow(Apps.Update);

        // Neither the brightness keys, the Wi-Fi signal nor Travel Mode announce changes here, so look while the flyout is open.
        _liveCheck = _dispatcher.CreateTimer();
        _liveCheck.Interval = TimeSpan.FromMilliseconds(500);
        _liveCheck.Tick += (_, _) =>
        {
            Brightness.Update();
            _brightness.Refresh();
            _power.Refresh();
            if (++_liveChecks % 4 == 0)
            {
                _wifi.Refresh();   // Every two seconds.
                if (Page == FlyoutPage.Power)
                {
                    _apps.Look();
                }
            }
        };

        // One look a minute is what makes the list right the moment it opens.
        _appCheck = _dispatcher.CreateTimer();
        _appCheck.Interval = TimeSpan.FromMinutes(1);
        _appCheck.Tick += (_, _) =>
        {
            _apps.Look();
            if (Settings.ClosedToSave is not null || Settings.CloseToSave is { Count: > 0 })
            {
                _ = Apps.MatchSavingAsync();
                _power.Refresh();   // Travel Mode may have switched by itself.
            }
        };

        _levelTimer = _dispatcher.CreateTimer();
        _levelTimer.Interval = TimeSpan.FromMilliseconds(33);
        _levelTimer.Tick += (_, _) => ShowLevels();
    }

    /// <summary>The live levels are the only part that works the whole time the flyout is open, so they can be turned off.</summary>
    public bool LiveLevels
    {
        get => Settings.LiveLevels;
        set
        {
            if (value != Settings.LiveLevels)
            {
                Settings = Settings with { LiveLevels = value };
                Settings.Save(AppSettings.DefaultPath);
                MeasureLevels(value && _isOpen);
                OnPropertyChanged();
            }
        }
    }

    private void MeasureLevels(bool on)
    {
        if (on == _levelTimer.IsRunning)
        {
            return;
        }

        if (on)
        {
            _levelsShown = Stopwatch.GetTimestamp();
            _sound.StartMetering(MayListen);
            _levelTimer.Start();
        }
        else
        {
            _levelTimer.Stop();
            _sound.StopMetering();
            Output.ClearLevel();
            Input.ClearLevel();
        }
    }

    private void ShowLevels()
    {
        TimeSpan passed = Stopwatch.GetElapsedTime(_levelsShown);
        _levelsShown = Stopwatch.GetTimestamp();
        SoundLevels levels = _sound.Levels;
        Output.ShowLevel(levels.Output, passed);
        Input.ShowLevel(levels.Input, passed);
    }

    // Listening to a Bluetooth headset would drop its music to call quality, so its level shows only while something else listens.
    private bool MayListen(SoundDevice microphone) =>
        !microphone.CallQuality && !_bluetooth.State.Devices.Any(d => string.Equals(d.Key, microphone.Owner, StringComparison.OrdinalIgnoreCase));

    /// <summary>Text for Narrator to speak that needs no visible message.</summary>
    public event Action<string>? Announced;

    public event Action? CloseRequested;

    public event Action? ExitRequested;

    public SoundViewModel Output { get; }

    public SoundViewModel Input { get; }

    public BluetoothViewModel Bluetooth { get; }

    public WifiViewModel Wifi { get; }

    public BrightnessViewModel Brightness { get; }

    public PowerSavingViewModel Power { get; }

    public AppsViewModel Apps { get; }

    public AppSettings Settings { get; private set; }

    public TrayChoice[] TrayChoices { get; } =
    [
        new(TrayIconKind.Battery, "Battery", "How full the battery is, with a bolt while charging", null),
        new(TrayIconKind.Headphones, "Headphone battery", "How full your Bluetooth headphones are. Grey when none are connected, or they don't say.", TrayReading.Headphones("", 70)),
        new(TrayIconKind.Wifi, "Wi-Fi signal", "How strong the Wi-Fi signal is, from red to green", TrayReading.Wifi("", 5)),
        new(TrayIconKind.Internet, "Internet quality", "How quickly the internet answers. Checked every 15 seconds with the Microsoft server that Windows itself uses. Takes next to no data.", TrayReading.Internet(40)),
        new(TrayIconKind.Download, "Download speed", "How fast this PC is downloading at the moment. Grey when it isn't.", TrayReading.Download(20)),
        new(TrayIconKind.Volume, "Volume", "How loud the sound is set, and whether it is muted", TrayReading.Volume(70, false)),
    ];

    /// <summary>What the tray icon shows. While unplugged that is the battery, unless the user picks something else.</summary>
    public TrayIconKind TrayIcon
    {
        get => _trayIcon.Shown(Settings.TrayIcon);
        set
        {
            _trayIcon.Picked();
            if (value != Settings.TrayIcon)
            {
                Settings = Settings with { TrayIcon = value };
                Settings.Save(AppSettings.DefaultPath);
            }

            TrayIconChanged();
        }
    }

    public void NotePower(bool pluggedIn)
    {
        _trayIcon.PowerChanged(pluggedIn);
        TrayIconChanged();
    }

    private void TrayIconChanged()
    {
        MarkTrayChoice();
        OnPropertyChanged(nameof(TrayIcon));
    }

    /// <summary>The list of tray icons is open in the right-click menu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrayArrow))]
    public partial bool IsPickingTray { get; set; }

    public HoverChoice[] HoverChoices { get; } =
    [
        new(HoverKind.Battery, "Battery"),
        new(HoverKind.TimeLeft, "Battery time left"),
        new(HoverKind.Headphones, "Headphones"),
        new(HoverKind.OtherBatteries, "Other batteries"),
        new(HoverKind.Wifi, "Wi-Fi"),
        new(HoverKind.Internet, "Internet quality"),
        new(HoverKind.Download, "Download speed"),
        new(HoverKind.Volume, "Volume"),
        new(HoverKind.Output, "Sound output"),
        new(HoverKind.Input, "Sound input"),
    ];

    public bool ShowsOnHover(HoverKind kind) => Settings.ShowsOnHover(kind);

    public void ToggleHover(HoverChoice choice)
    {
        choice.IsChosen = !choice.IsChosen;
        Settings = Settings.WithHover(choice.Kind, choice.IsChosen);
        Settings.Save(AppSettings.DefaultPath);
    }

    /// <summary>The list of hover lines is open in the right-click menu. Only one list is open at a time, or the menu gets very tall.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HoverArrow))]
    public partial bool IsPickingHover { get; set; }

    public string HoverArrow => IsPickingHover ? Glyphs.ChevronUp : Glyphs.ChevronDown;

    /// <summary>The list of what power saving changes is open in the right-click menu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PowerArrow))]
    public partial bool IsPickingPower { get; set; }

    public string PowerArrow => IsPickingPower ? Glyphs.ChevronUp : Glyphs.ChevronDown;

    partial void OnIsPickingHoverChanged(bool value) => (IsPickingTray, IsPickingPower) = (IsPickingTray && !value, IsPickingPower && !value);

    partial void OnIsPickingTrayChanged(bool value) => (IsPickingHover, IsPickingPower) = (IsPickingHover && !value, IsPickingPower && !value);

    partial void OnIsPickingPowerChanged(bool value) => (IsPickingHover, IsPickingTray) = (IsPickingHover && !value, IsPickingTray && !value);

    public string TrayArrow => IsPickingTray ? Glyphs.ChevronUp : Glyphs.ChevronDown;

    private void MarkTrayChoice()
    {
        // A number from a newer version has no choice here, and the icon falls back to the battery.
        TrayChoice chosen = TrayChoices.FirstOrDefault(c => c.Kind == TrayIcon) ?? TrayChoices[0];
        foreach (TrayChoice choice in TrayChoices)
        {
            choice.IsChosen = choice == chosen;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMenu), nameof(IsBluetoothOpen), nameof(IsWifiOpen), nameof(IsPowerOpen), nameof(OutputArrow), nameof(InputArrow))]
    public partial FlyoutPage Page { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; }

    [ObservableProperty]
    public partial bool MessageHasSettings { get; private set; }

    [ObservableProperty]
    public partial string MessageAction { get; private set; } = "";

    public bool HasMessage => Message.Length > 0;

    /// <summary>The panel still in view. While one closes, this lags behind <see cref="Page"/> until it has faded.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(HasHeader), nameof(ShowsBluetooth), nameof(ShowsWifi), nameof(ShowsSound), nameof(ShowsPower))]
    public partial FlyoutPage Visible { get; set; }

    public bool HasHeader => Visible is not (FlyoutPage.Home or FlyoutPage.Menu);

    public bool ShowsBluetooth => Visible == FlyoutPage.Bluetooth;

    public bool ShowsWifi => Visible == FlyoutPage.Wifi;

    public bool ShowsPower => Visible == FlyoutPage.Power;

    public bool ShowsSound => Visible is FlyoutPage.Output or FlyoutPage.Input;

    /// <summary>A panel is open above the home controls.</summary>
    public bool IsPanelOpen => Page is not (FlyoutPage.Home or FlyoutPage.Menu);

    /// <summary>The right-click menu replaces the home controls.</summary>
    public bool IsMenu => Page == FlyoutPage.Menu;

    public bool IsBluetoothOpen => Page == FlyoutPage.Bluetooth;

    public bool IsWifiOpen => Page == FlyoutPage.Wifi;

    public bool IsPowerOpen => Page == FlyoutPage.Power;

    public string OutputArrow => Page == FlyoutPage.Output ? Glyphs.ChevronDown : Glyphs.ChevronUp;

    public string InputArrow => Page == FlyoutPage.Input ? Glyphs.ChevronDown : Glyphs.ChevronUp;

    public string Title => Visible switch
    {
        FlyoutPage.Bluetooth => "Bluetooth",
        FlyoutPage.Wifi => "Wi-Fi",
        FlyoutPage.Output => "Sound output",
        FlyoutPage.Input => "Sound input",
        FlyoutPage.Power => "Power saving",
        _ => "TrayHub",
    };

    public bool StrongestWifi
    {
        get => Settings.StrongestWifi;
        set
        {
            if (value != Settings.StrongestWifi)
            {
                Settings = Settings with { StrongestWifi = value };
                Settings.Save(AppSettings.DefaultPath);
                _wifi.SetAutoSwitch(value, AutoSwitchUses, _power.IsSaving);
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Asked on the Wi-Fi service's thread too. The settings are replaced whole, never changed, so that is safe.</summary>
    public bool AutoSwitchUses(string ssid) => Settings.AutoSwitchUses(ssid);

    public void SetAutoSwitchUse(string ssid, bool use)
    {
        Settings = Settings.WithAutoSwitchUse(ssid, use);
        Settings.Save(AppSettings.DefaultPath);
    }

    /// <summary>How solid the background is, as a percentage. Saved on closing, as a drag changes it many times.</summary>
    public double Opacity
    {
        get => Math.Clamp(Settings.Opacity, AppSettings.LowestOpacity, 100);
        set
        {
            int percent = (int)Math.Round(value);
            if (percent != Settings.Opacity)
            {
                Settings = Settings with { Opacity = percent };
                _opacityUnsaved = true;
                OnPropertyChanged();
                OnPropertyChanged(nameof(OpacityText));
            }
        }
    }

    public string OpacityText => $"{Opacity:F0}%";

    private void SaveOpacity()
    {
        if (_opacityUnsaved)
        {
            _opacityUnsaved = false;
            Settings.Save(AppSettings.DefaultPath);
        }
    }

    public bool IsHidden(string id) => Settings.Hides(id);

    public void SetHidden(string id, bool hidden)
    {
        Settings = Settings.WithHidden(id, hidden);
        Settings.Save(AppSettings.DefaultPath);
    }

    public bool TakesOutput(string id) => Settings.TakesOutput(id);

    public void SetTakesOutput(string id, bool on)
    {
        Settings = Settings.WithAutoOutput(id, on);
        Settings.Save(AppSettings.DefaultPath);
    }

    public void SetCloseToSave(AppToClose app, bool on)
    {
        Settings = Settings.WithCloseToSave(app, on);
        Settings.Save(AppSettings.DefaultPath);
    }

    public void SetPauseToSave(bool pause)
    {
        Settings = Settings with { PauseToSave = pause };
        Settings.Save(AppSettings.DefaultPath);
    }

    /// <summary>Windows is about to sign out or restart.</summary>
    public void SessionEnding() => _apps.WakeAll();

    public void SetClosedToSave(IReadOnlyList<ClosedApp>? closed)
    {
        Settings = Settings with { ClosedToSave = closed };
        Settings.Save(AppSettings.DefaultPath);
    }

    public string NameFor(string id, string original) => Settings.NameFor(id, original);

    public void SetName(string id, string original, string name)
    {
        AppSettings changed = Settings.WithName(id, original, name);
        if (changed.NameFor(id, original) != Settings.NameFor(id, original))
        {
            Settings = changed;
            Settings.Save(AppSettings.DefaultPath);
        }
    }

    public bool StartsWithWindows
    {
        get => StartWithWindows.IsEnabled;
        set
        {
            if (value != StartWithWindows.IsEnabled)
            {
                StartWithWindows.IsEnabled = value;
                OnPropertyChanged();
            }
        }
    }

    public void Start()
    {
        _sound.Start();
        _bluetooth.Start();
        _wifi.Start();
        _brightness.Refresh();
        _power.Refresh();
        _apps.Look();
        _appCheck.Start();
        _wifi.SetAutoSwitch(Settings.StrongestWifi, AutoSwitchUses, _power.IsSaving);
    }

    public void Dispose()
    {
        _levelTimer.Stop();
        SaveOpacity();
        _sound.Dispose();
        _bluetooth.Dispose();
        _wifi.Dispose();
        _liveCheck.Stop();
        _appCheck.Stop();
        _apps.Dispose();
        _brightness.Dispose();
        _power.Dispose();
    }

    /// <summary>Brings every section up to date. While closed, changes are ignored so the app stays idle.</summary>
    public void Opened(FlyoutPage page)
    {
        _isOpen = true;
        Page = page;
        UpdateAll();
        _ = _bluetooth.RefreshBatteriesAsync();
        _brightness.Refresh();
        _power.Refresh();
        _wifi.Refresh();
        _liveCheck.Start();
        MeasureLevels(Settings.LiveLevels);
        if (_missed is OperationResult missed)
        {
            _missed = null;
            Report(missed);
        }

        OnPropertyChanged(nameof(StartsWithWindows));
    }

    public void Closed()
    {
        _isOpen = false;
        SaveOpacity();
        _liveCheck.Stop();
        MeasureLevels(false);
        ClearMessage();
        Wifi.Collapse();
        StopChoosing();
        Page = FlyoutPage.Home;
    }

    public void UpdateAll()
    {
        Output.Update();
        Input.Update();
        Bluetooth.Update();
        Wifi.Update();
        Brightness.Update();
        Power.Update();
        Apps.Update();
    }

    /// <summary>Opens a panel, or closes it if it is already open.</summary>
    public void TogglePanel(FlyoutPage page) => GoTo(Page == page ? FlyoutPage.Home : page);

    public void GoTo(FlyoutPage page)
    {
        ClearMessage();
        Wifi.Collapse();
        StopChoosing();
        Page = page;
        if (page == FlyoutPage.Wifi)
        {
            // The first scan can bring up the Windows location prompt, which makes sense only from here.
            _ = _wifi.ScanAsync();
        }
        else if (page == FlyoutPage.Power)
        {
            _apps.Look();
        }
    }

    private void StopChoosing()
    {
        Output.IsChoosing = Input.IsChoosing = Bluetooth.IsChoosing = IsPickingTray = IsPickingHover = IsPickingPower = false;
        Apps.Collapse();
    }

    /// <summary>Failures show in the flyout; successes are visible in the rows, so they are only spoken.</summary>
    public void Report(OperationResult result)
    {
        if (result.Succeeded)
        {
            ClearMessage();
            if (result.Message.Length > 0)
            {
                Announced?.Invoke(result.Message);
            }

            return;
        }

        _messageSettings = result.Settings;
        MessageAction = result.Settings == SettingsPage.TravelMode ? "See Travel Mode" : "Open settings";
        MessageHasSettings = result.Settings != SettingsPage.None;
        Message = result.Message;
    }

    /// <summary>For something the user did not just ask for. Nobody may be looking, so it is kept until the flyout next opens.</summary>
    public void ReportOrKeep(OperationResult result)
    {
        if (_isOpen)
        {
            Report(result);
        }
        else
        {
            _missed = result;
        }
    }

    public void ClearMessage() => Message = "";

    public void OpenMessageSettings() => OpenSettings(_messageSettings);

    // Source: https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-settings
    public void OpenSettings(SettingsPage page) => Launch(page switch
    {
        SettingsPage.Bluetooth => "ms-settings:bluetooth",
        SettingsPage.Wifi => "ms-settings:network-wifi",
        SettingsPage.Sound => "ms-settings:sound",
        SettingsPage.Location => "ms-settings:privacy-location",
        SettingsPage.AvailableNetworks => "ms-availablenetworks:",
        SettingsPage.TravelMode => "https://github.com/granterogers/EnergySaverSwitch",
        _ => "ms-settings:network-status",
    }, page == SettingsPage.AvailableNetworks ? "ms-settings:network-wifi" : null);

    public async void Launch(string uri, string? fallback = null)
    {
        try
        {
            CloseRequested?.Invoke();
            if (!await Windows.System.Launcher.LaunchUriAsync(new Uri(uri)) && fallback is not null)
            {
                await Windows.System.Launcher.LaunchUriAsync(new Uri(fallback));
            }
        }
        catch (Exception ex)
        {
            Log.Error("App", "Could not open a link", ex);
        }
    }

    /// <summary>Opens Windows' own window for pairing, or its settings page if that will not start.</summary>
    public async void AddDevice()
    {
        CloseRequested?.Invoke();
        if (!await AddDeviceWindow.OpenAsync())
        {
            OpenSettings(SettingsPage.Bluetooth);
        }
    }

    public void RequestExit() => ExitRequested?.Invoke();

    /// <summary>The window sets this whenever Windows reports a change.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThemeGlyph), nameof(ThemeLabel))]
    public partial bool IsLight { get; set; }

    public string ThemeGlyph => IsLight ? Glyphs.Sun : Glyphs.Moon;

    public string ThemeLabel => IsLight ? "Switch to dark mode" : "Switch to light mode";

    public async Task ToggleThemeAsync()
    {
        OperationResult result = await SystemTheme.SetLightAsync(!SystemTheme.IsLight);
        if (!result.Succeeded)
        {
            Report(result);
        }
    }

    /// <summary>The user is choosing a device, which overrules anything a connecting headset would change.</summary>
    public void NotePick(SoundDirection direction) => Interlocked.Increment(ref direction == SoundDirection.Output ? ref _outputPicks : ref _inputPicks);

    // Runs on the sound thread, whether or not the flyout is open.
    private void FollowHeadsets()
    {
        AppSettings settings = Settings;
        if (_autoOutput.Next(TimeSpan.FromMilliseconds(Environment.TickCount64), _sound.State.Output, settings.TakesOutput) is SoundDevice headset)
        {
            _ = SwitchAsync();

            async Task SwitchAsync()
            {
                Log.Info("App", "A chosen headset connected, so the sound output is moving to it");
                (int outputPicks, int inputPicks) = (Volatile.Read(ref _outputPicks), Volatile.Read(ref _inputPicks));
                HeadsetArrival arrival = new(_sound, headset, d => d == SoundDirection.Output
                    ? Volatile.Read(ref _outputPicks) != outputPicks
                    : Volatile.Read(ref _inputPicks) != inputPicks, Task.Delay);
                OperationResult? result = await arrival.RunAsync();
                Log.Info("App", result is null ? "The headset left or the user chose another output" : result.Succeeded ? "The sound output stayed on the headset" : "The sound output did not stay on the headset");
                if (result is { Succeeded: false })
                {
                    result = result with { Message = result.Message.Replace(headset.Name, settings.NameFor(headset.Id, headset.Name)) };
                    _dispatcher.TryEnqueue(() => ReportOrKeep(result));
                }
            }
        }
    }

    // Services raise Changed on their own threads, often in bursts. Move to the UI thread and merge each burst.
    private Action Follow(Action update)
    {
        int queued = 0;
        return () =>
        {
            if (Volatile.Read(ref _isOpen) && Interlocked.Exchange(ref queued, 1) == 0)
            {
                _dispatcher.TryEnqueue(() =>
                {
                    Volatile.Write(ref queued, 0);
                    update();
                });
            }
        };
    }
}
