using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using TrayHub.Core;

namespace TrayHub.Shell;

/// <summary>
/// Windows 11's own "Add a device" window. It belongs to the Settings app, which has to stay open behind it, and there is
/// no link or public call for it. So this opens Settings unseen, presses its "Add device" button, and closes Settings again
/// once the window has gone. Checked on build 26300. If any step fails, Settings is left showing at the right page.
/// </summary>
public static class AddDeviceWindow
{
    private const string FrameClass = "ApplicationFrameWindow";
    private const string ButtonId = "SystemSettings_Device_Discovery_Button";   // Read from Settings on build 26300.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PressAgain = TimeSpan.FromSeconds(2.5);
    private static readonly TimeSpan Glance = TimeSpan.FromMilliseconds(15);
    private static readonly Dictionary<nint, nint> Hidden = [];
    private static nint _open;
    private static int _busy;

    static AddDeviceWindow() => AppDomain.CurrentDomain.ProcessExit += (_, _) => ShowAll();

    /// <summary>Finishes once the window is showing. False means that Settings may not even have opened.</summary>
    public static async Task<bool> OpenAsync()
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            Screens.BringToFront(_open);
            return true;
        }

        bool waiting = false;
        try
        {
            (nint dialog, nint settings, bool ours) = await Task.Run(StartAsync);
            _open = dialog;
            waiting = true;
            _ = Task.Run(() => TidyAsync(dialog, settings, ours));
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or COMException or TimeoutException or InvalidOperationException or ArgumentException or UnauthorizedAccessException)
        {
            Log.Error("Shell", "Could not open the Add a device window", ex);
            bool settingsShown = Hidden.Count > 0;
            ShowAll();
            return settingsShown;
        }
        finally
        {
            if (!waiting)
            {
                _busy = 0;
            }
        }
    }

    private static async Task<(nint Dialog, nint Settings, bool Ours)> StartAsync()
    {
        long started = Stopwatch.GetTimestamp();
        HashSet<nint> before = [.. ShowingFrames()];
        nint settings = before.FirstOrDefault(IsSettings);
        bool ours = settings == 0;

        Automation.IUIAutomation automation = Automation.Create();
        Automation.IUIAutomationCondition isButton = automation.CreatePropertyCondition(Automation.UIA_AutomationIdPropertyId, ButtonId);

        // If Settings is already showing the button, just press it. Opening the page again would only disturb it.
        long pressed = !ours && TryPress() ? Stopwatch.GetTimestamp() : 0;

        // Starting it can take longer than Settings takes to appear, so watch for the window meanwhile.
        Task launch = pressed != 0 ? Task.CompletedTask
            : Task.Run(() => Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true })?.Dispose());
        while (settings == 0)
        {
            // Hide a new window at once, then check whose it is, as Settings joins its frame a little later.
            foreach (nint frame in ShowingFrames().Where(f => !before.Contains(f)))
            {
                Hide(frame);
                if (IsSettings(frame))
                {
                    settings = frame;
                }
                else if (AppIn(frame) != 0)
                {
                    Show(frame);
                    before.Add(frame);
                }
            }

            await WaitAsync(started);
        }

        await launch;

        // If Settings was already open, Windows reloads its page or even swaps its window, which can lose a press. So press again if nothing comes.
        nint dialog;
        while ((dialog = ShowingFrames().FirstOrDefault(f => OtherWindows.GetWindow(f, OtherWindows.GW_OWNER) is not 0 and nint owner && IsSettings(owner))) == 0)
        {
            if (!IsShowing(settings) && ShowingFrames().FirstOrDefault(IsSettings) is not 0 and nint next)
            {
                settings = next;
            }

            if ((pressed == 0 || Stopwatch.GetElapsedTime(pressed) > PressAgain) && TryPress())
            {
                pressed = Stopwatch.GetTimestamp();
            }

            await WaitAsync(started);
        }

        settings = OtherWindows.GetWindow(dialog, OtherWindows.GW_OWNER);
        Screens.BringToFront(dialog);
        Log.Info("Shell", $"Add a device window shown in {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms");
        return (dialog, settings, ours);

        bool TryPress()
        {
            try
            {
                if (automation.ElementFromHandle(settings).FindFirst(Automation.TreeScope_Descendants, isButton)?.GetCurrentPattern(Automation.UIA_InvokePatternId)
                    is not Automation.IUIAutomationInvokePattern press)
                {
                    return false;
                }

                press.Invoke();
                return true;
            }
            catch (COMException)
            {
                return false;   // The window went away, or the page is still loading.
            }
        }
    }

    private static async Task TidyAsync(nint dialog, nint settings, bool ours)
    {
        while (OtherWindows.GetWindow(dialog, OtherWindows.GW_OWNER) == settings && IsShowing(dialog))
        {
            await Task.Delay(300);
        }

        if (ours)
        {
            OtherWindows.PostMessageW(settings, OtherWindows.WM_CLOSE, 0, 0);
            lock (Hidden)
            {
                Hidden.Remove(settings);
            }
        }

        _open = 0;
        _busy = 0;
    }

    private static async Task WaitAsync(long started)
    {
        if (Stopwatch.GetElapsedTime(started) > Patience)
        {
            throw new TimeoutException("Settings did not respond in time");
        }

        await Task.Delay(Glance);
    }

    private static IEnumerable<nint> ShowingFrames()
    {
        for (nint frame = 0; (frame = OtherWindows.FindWindowExW(0, frame, FrameClass, null)) != 0;)
        {
            if (IsShowing(frame))
            {
                yield return frame;
            }
        }
    }

    // Suspended Store apps keep a "visible" window that Windows has cloaked.
    private static bool IsShowing(nint window) => OtherWindows.IsWindowVisible(window)
        && OtherWindows.DwmGetWindowAttribute(window, OtherWindows.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked == 0;

    private static uint AppIn(nint frame)
    {
        nint app = OtherWindows.FindWindowExW(frame, 0, "Windows.UI.Core.CoreWindow", null);
        if (app == 0)
        {
            return 0;
        }

        _ = OtherWindows.GetWindowThreadProcessId(app, out uint process);
        return process;
    }

    private static bool IsSettings(nint frame)
    {
        if (AppIn(frame) is not (> 0 and uint id))
        {
            return false;
        }

        using Process process = Process.GetProcessById((int)id);
        return process.ProcessName == "SystemSettings";
    }

    /// <summary>Makes a window invisible and lets clicks through it.</summary>
    private static void Hide(nint window)
    {
        lock (Hidden)
        {
            nint style = LayeredWindow.GetWindowLongPtrW(window, LayeredWindow.GWL_EXSTYLE);
            if (Hidden.TryAdd(window, style))
            {
                LayeredWindow.SetWindowLongPtrW(window, LayeredWindow.GWL_EXSTYLE, style | LayeredWindow.WS_EX_LAYERED | OtherWindows.WS_EX_TRANSPARENT);
                LayeredWindow.SetLayeredWindowAttributes(window, 0, 0, LayeredWindow.LWA_ALPHA);
            }
        }
    }

    private static void Show(nint window)
    {
        lock (Hidden)
        {
            if (Hidden.Remove(window, out nint style))
            {
                LayeredWindow.SetLayeredWindowAttributes(window, 0, 255, LayeredWindow.LWA_ALPHA);
                LayeredWindow.SetWindowLongPtrW(window, LayeredWindow.GWL_EXSTYLE, style);
            }
        }
    }

    /// <summary>Never leaves someone's window invisible, whatever went wrong.</summary>
    private static void ShowAll()
    {
        lock (Hidden)
        {
            foreach (nint window in Hidden.Keys.ToArray())
            {
                Show(window);
            }
        }
    }
}
