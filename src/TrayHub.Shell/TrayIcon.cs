using System.ComponentModel;
using System.Runtime.InteropServices;
using TrayHub.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace TrayHub.Shell;

/// <summary>
/// The notification area icon and the hidden window that receives its messages.
/// Create and use it on the UI thread, whose message loop also serves this window.
/// </summary>
public sealed unsafe partial class TrayIcon : IDisposable
{
    internal const string WindowClass = "TrayHub.TrayWindow";
    internal const uint OpenMessage = PInvoke.WM_APP + 2;
    internal const uint ExitMessage = PInvoke.WM_APP + 3;
    private const uint IconMessage = PInvoke.WM_APP + 1;
    private const uint IconId = 1;

    // Source: https://learn.microsoft.com/en-us/windows/win32/shutdown/wm-queryendsession
    private const uint WM_QUERYENDSESSION = 0x0011;

    // Source: https://learn.microsoft.com/en-us/windows/win32/shutdown/wm-endsession
    private const uint WM_ENDSESSION = 0x0016;
    private const nint ENDSESSION_CLOSEAPP = 1;

    private readonly WNDPROC _windowProcedure;   // Held so it is not collected while the window exists.
    private readonly uint _taskbarCreated;
    private readonly string _tip;
    private readonly Func<bool, string> _iconPath;
    private HWND _window;
    private HICON _icon;
    private BatteryState? _battery = Power.Read();
    private readonly nint[] _powerNotices;
    private TrayReading? _reading;
    private string? _wifiProblem;

    /// <param name="iconPath">For a PC without a battery. Returns the .ico path; the argument is true when the taskbar is light.</param>
    public TrayIcon(string tip, Func<bool, string> iconPath)
    {
        _tip = tip;
        _iconPath = iconPath;
        _windowProcedure = WindowProcedure;
        _taskbarCreated = PInvoke.RegisterWindowMessage("TaskbarCreated");
        HINSTANCE module = new((void*)Marshal.GetHINSTANCE(typeof(TrayIcon).Module));

        // An ordinary hidden window, not a message-only one: broadcasts such as TaskbarCreated skip those.
        fixed (char* name = WindowClass)
        {
            WNDCLASSEXW definition = new()
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = _windowProcedure,
                hInstance = module,
                lpszClassName = name,
            };
            if (PInvoke.RegisterClassEx(definition) == 0)
            {
                throw new Win32Exception();
            }

            _window = PInvoke.CreateWindowEx(WINDOW_EX_STYLE.WS_EX_TOOLWINDOW, name, name, WINDOW_STYLE.WS_POPUP,
                0, 0, 0, 0, HWND.Null, HMENU.Null, module, null);
        }

        if (_window.IsNull)
        {
            throw new Win32Exception();
        }

        SetProcessShutdownParameters(AskedFirst, 0);
        Add();
        _powerNotices =
        [
            Power.RegisterPowerSettingNotification((nint)_window.Value, Power.GUID_BATTERY_PERCENTAGE_REMAINING, Power.DEVICE_NOTIFY_WINDOW_HANDLE),
            Power.RegisterPowerSettingNotification((nint)_window.Value, Power.GUID_ACDC_POWER_SOURCE, Power.DEVICE_NOTIFY_WINDOW_HANDLE),
        ];
        if (_powerNotices.Contains(0))
        {
            Log.Info("Shell", "Windows will not report battery changes, so the icon may be out of date");
        }
    }

    // Windows asks the highest number first. Programs start at 0x280, and may choose up to 0x3FF.
    // Source: https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-setprocessshutdownparameters
    private const uint AskedFirst = 0x3FF;

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetProcessShutdownParameters(uint level, uint flags);

    public event Action? Clicked;

    public event Action? MenuRequested;

    /// <summary>The pointer is resting on the icon, or the keyboard has reached it.</summary>
    public event Action? HoverStarted;

    public event Action? HoverEnded;

    /// <summary>Another copy of the app was started and has asked this one to open.</summary>
    public event Action? OpenRequested;

    /// <summary>The installer asked this copy to close.</summary>
    public event Action? ExitRequested;

    /// <summary>The PC was plugged in (true) or unplugged (false).</summary>
    public event Action<bool>? PowerSourceChanged;

    /// <summary>The PC woke up, or a screen was added, removed or changed.</summary>
    public event Action? WokeOrScreensChanged;

    /// <summary>
    /// Windows is about to sign out, restart or shut down. It waits for this to return. True if it closes only this app, to update or remove it.
    /// </summary>
    public event Action<bool>? SessionEnding;

    /// <summary>The theme, accent colour, contrast or display layout may have changed.</summary>
    public event Action? SystemSettingsChanged;

    /// <summary>Where the icon is on screen, or null when Windows can't say.</summary>
    public PixelRect? Bounds
    {
        get
        {
            NOTIFYICONIDENTIFIER id = new() { cbSize = (uint)sizeof(NOTIFYICONIDENTIFIER), hWnd = _window, uID = IconId };
            return PInvoke.Shell_NotifyIconGetRect(id, out RECT r).Succeeded ? new PixelRect(r.left, r.top, r.Width, r.Height) : null;
        }
    }

    /// <summary>Null on a PC without one.</summary>
    public BatteryState? Battery => _battery;

    public static TimeSpan? BatteryTimeLeft => Power.TimeLeft();

    public bool IsPointerOver => PInvoke.GetCursorPos(out System.Drawing.Point p) && Bounds is PixelRect bounds && bounds.Contains(p.X, p.Y);

    /// <summary>Shows this instead of the battery, or the battery again when null.</summary>
    public void Show(TrayReading? reading)
    {
        if (reading != _reading)
        {
            _reading = reading;
            RefreshIcon();
        }
    }

    /// <summary>What is wrong with the Wi-Fi connection, which puts a mark on the icon, or null.</summary>
    public string? WifiProblem
    {
        get => _wifiProblem;
        set
        {
            if (value != _wifiProblem)
            {
                _wifiProblem = value;
                RefreshIcon();
            }
        }
    }

    /// <summary>Redraws the icon in the colour that suits the current taskbar.</summary>
    public void RefreshIcon()
    {
        HICON old = _icon;
        NOTIFYICONDATAW data = Describe();
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, data);
        if (!old.IsNull)
        {
            PInvoke.DestroyIcon(old);
        }
    }

    /// <summary>Shows a Windows notification. Windows drops it while Do not disturb is on, and never lists it afterwards.</summary>
    public void Notify(string title, string text)
    {
        // Source: https://learn.microsoft.com/en-us/windows/win32/api/shellapi/ns-shellapi-notifyicondataw (64 and 256 characters)
        NOTIFYICONDATAW data = new()
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = _window,
            uID = IconId,
            uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_INFO,
            szInfoTitle = title,
            szInfo = text,
            dwInfoFlags = NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING,
        };
        if (!PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, data))
        {
            Log.Info("Shell", "Windows did not accept the notification");
        }
    }

    public void Dispose()
    {
        if (_window.IsNull)
        {
            return;
        }

        foreach (nint notice in _powerNotices.Where(n => n != 0))
        {
            Power.UnregisterPowerSettingNotification(notice);
        }

        NOTIFYICONDATAW data = new() { cbSize = (uint)sizeof(NOTIFYICONDATAW), hWnd = _window, uID = IconId };
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_DELETE, data);
        PInvoke.DestroyWindow(_window);
        _window = HWND.Null;
        if (!_icon.IsNull)
        {
            PInvoke.DestroyIcon(_icon);
        }
    }

    private void Add()
    {
        NOTIFYICONDATAW data = Describe();
        if (!PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_ADD, data))
        {
            // At sign-in the taskbar may not be ready. TaskbarCreated arrives when it is, and adds the icon then.
            Log.Info("Shell", "The taskbar did not accept the icon yet");
            return;
        }

        data.Anonymous.uVersion = PInvoke.NOTIFYICON_VERSION_4;
        PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_SETVERSION, data);
    }

    private NOTIFYICONDATAW Describe()
    {
        int size = PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CXSMICON, Screens.TaskbarDpi());
        if (_reading is TrayReading reading)
        {
            _icon = IconMaker.Create(StatusIcon.Draw(size, reading, SystemTheme.IsLight, _wifiProblem is not null), size);
        }
        else if (_battery is BatteryState battery)
        {
            _icon = IconMaker.Create(BatteryIcon.Draw(size, battery, SystemTheme.IsLight, _wifiProblem is not null), size);
        }
        else
        {
            fixed (char* path = _iconPath(SystemTheme.IsLight))
            _icon = new HICON(PInvoke.LoadImage(HINSTANCE.Null, path, GDI_IMAGE_TYPE.IMAGE_ICON, size, size, IMAGE_FLAGS.LR_LOADFROMFILE).Value);
        }

        string tip = _reading?.Description ?? _battery?.Description ?? _tip;   // The name only when there is nothing to show.
        return new NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(NOTIFYICONDATAW),
            hWnd = _window,
            uID = IconId,
            uFlags = NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON | NOTIFY_ICON_DATA_FLAGS.NIF_TIP,
            uCallbackMessage = IconMessage,
            hIcon = _icon,

            // Only Narrator uses this. Without NIF_SHOWTIP Windows leaves the hover text to HoverStarted.
            szTip = _wifiProblem is null || _reading?.Kind == TrayIconKind.Wifi ? tip : $"{tip}. Wi-Fi: {_wifiProblem}",
        };
    }

    private LRESULT WindowProcedure(HWND window, uint message, WPARAM wParam, LPARAM lParam)
    {
        try
        {
            if (message == IconMessage)
            {
                // Version 4 puts the event in the low word of lParam.
                // Source: https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shell_notifyiconw
                switch ((uint)(lParam.Value & 0xFFFF))
                {
                    case PInvoke.NIN_SELECT or (PInvoke.NIN_SELECT | PInvoke.NINF_KEY):
                        Clicked?.Invoke();
                        break;
                    case PInvoke.WM_CONTEXTMENU:
                        MenuRequested?.Invoke();
                        break;
                    case IconHover.NIN_POPUPOPEN:
                        HoverStarted?.Invoke();
                        break;
                    case IconHover.NIN_POPUPCLOSE:
                        HoverEnded?.Invoke();
                        break;
                }

                return new LRESULT(0);
            }

            if (message == WM_QUERYENDSESSION)
            {
                SessionEnding?.Invoke((lParam.Value & ENDSESSION_CLOSEAPP) != 0);
                return new LRESULT(1);   // Nothing here stands in the way.
            }

            if (message == WM_ENDSESSION && wParam.Value != 0 && (lParam.Value & ENDSESSION_CLOSEAPP) != 0)
            {
                Log.Info("Shell", "Windows closes this app to update or remove it");
                ExitRequested?.Invoke();
                return default;
            }

            if (message == ExitMessage)
            {
                ExitRequested?.Invoke();
                return default;
            }

            if (message == OpenMessage)
            {
                OpenRequested?.Invoke();
                return new LRESULT(0);
            }

            if (message == _taskbarCreated)
            {
                Log.Info("Shell", "The taskbar restarted, so the icon is being added again");
                Add();
            }
            else if (message == Power.WM_POWERBROADCAST && wParam.Value == Power.PBT_POWERSETTINGCHANGE)
            {
                BatteryState? now = Power.Read();
                if (now != _battery)
                {
                    bool switched = now is not null && _battery is not null && now.PluggedIn != _battery.PluggedIn;
                    _battery = now;
                    if (_reading is null)
                    {
                        RefreshIcon();
                    }

                    if (switched)
                    {
                        PowerSourceChanged?.Invoke(now!.PluggedIn);
                    }
                }
            }
            else if (message == Power.WM_POWERBROADCAST && wParam.Value == Power.PBT_APMRESUMEAUTOMATIC)
            {
                WokeOrScreensChanged?.Invoke();
            }
            else if (message is PInvoke.WM_SETTINGCHANGE or PInvoke.WM_DISPLAYCHANGE)
            {
                SystemSettingsChanged?.Invoke();
                if (message == PInvoke.WM_DISPLAYCHANGE)
                {
                    WokeOrScreensChanged?.Invoke();
                }
            }
        }
        catch (Exception ex)
        {
            // An exception must not cross back into Windows.
            Log.Error("Shell", "A tray message failed", ex);
        }

        return PInvoke.DefWindowProc(window, message, wParam, lParam);
    }
}
