using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;
using TrayHub.Core;
using static TrayHub.Shell.CopyData;

namespace TrayHub.Shell;

/// <summary>
/// Switches the installed Travel Mode on and off, and reads what it is doing. It changes no setting itself.
/// Copied from docs/trayhub in that project, with the Win32 definitions moved to Interop/CopyData.cs.
/// Source: crates/core/src/command.rs, engine.rs and store.rs in github.com/granterogers/EnergySaverSwitch
/// </summary>
public static class TravelModeClient
{
    private const string TrayWindow = "TravelMode.Tray.Window";
    private const nuint CommandTag = 0x544D0001;
    private const nuint AverageTag = 0x544D0002;

    /// <summary>The folder that holds state.json. It may not exist until Travel Mode has run once.</summary>
    public static string DataFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TravelMode", "data");

    /// <summary>The installed program, or null.</summary>
    public static string? Program
    {
        get
        {
            string folder = Registry.GetValue(@"HKEY_CURRENT_USER\Software\TravelMode", "InstallDir", null) as string
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Travel Mode");
            string exe = Path.Combine(folder, "travelmode.exe");
            return File.Exists(exe) ? exe : null;
        }
    }

    /// <summary>Quick enough to call often, but it reads a file, so not on the UI thread.</summary>
    /// <exception cref="IOException">The file could not be read just now. Keep the last answer and try again.</exception>
    /// <exception cref="JsonException">The same.</exception>
    public static PowerSaving Read()
    {
        if (Program is null)
        {
            return PowerSaving.NotInstalled;
        }

        string path = Path.Combine(DataFolder, "state.json");
        if (!File.Exists(path))
        {
            return PowerSaving.Off;
        }

        // Travel Mode replaces this file while saving the user's original settings. Without FileShare.Delete that
        // would fail while we read, and it would refuse to make the change. File.ReadAllText does not share it.
        using FileStream file = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using JsonDocument state = JsonDocument.Parse(file);
        JsonElement[] journal = [.. state.RootElement.GetProperty("journal").EnumerateArray()];
        if (state.RootElement.GetProperty("active").GetString() == "normal")
        {
            return journal.Length == 0 ? PowerSaving.Off : PowerSaving.TurningOff;
        }

        // "active" changes before the settings do. Slowed background apps come and go all the time, so they don't count.
        bool working = journal.Any(e => e.GetProperty("status").GetString() == "pending" && e.GetProperty("setting").GetString() != "process_efficiency");
        return working ? PowerSaving.TurningOn : PowerSaving.On;
    }

    /// <summary>Asks for the change and waits until it is done. Returns what Travel Mode ended up doing.</summary>
    /// <remarks>
    /// The last radio can take several seconds. A result of TurningOn or TurningOff means it was still busy after
    /// <paramref name="limit"/>, not that it failed: keep reading.
    /// </remarks>
    public static async Task<PowerSaving> SetAsync(bool on, TimeSpan limit)
    {
        long start = Stopwatch.GetTimestamp();
        if (Program is not string exe)
        {
            return PowerSaving.NotInstalled;
        }

        if (FindWindow(TrayWindow, null) == 0)
        {
            Start(exe);
            while (FindWindow(TrayWindow, null) == 0 && Stopwatch.GetElapsedTime(start) < limit)
            {
                await Task.Delay(100).ConfigureAwait(false);
            }
        }

        // "endurance" is the internal name of the one power saving mode.
        byte[] request = on ? """{"activate":"endurance"}"""u8.ToArray() : "\"restore\""u8.ToArray();
        bool accepted = false;
        for (int attempt = 0; attempt < 5 && !accepted; attempt++)
        {
            // It turns a request down while it is in the middle of another one.
            accepted = await Task.Run(() => Send(CommandTag, request, 3000)).ConfigureAwait(false) == 1;
            if (!accepted)
            {
                await Task.Delay(100).ConfigureAwait(false);
            }
        }

        PowerSaving wanted = on ? PowerSaving.On : PowerSaving.Off;
        PowerSaving now = await Task.Run(TryRead).ConfigureAwait(false) ?? (on ? PowerSaving.TurningOn : PowerSaving.TurningOff);
        while (accepted && now != wanted && Stopwatch.GetElapsedTime(start) < limit)
        {
            await Task.Delay(150).ConfigureAwait(false);
            now = await Task.Run(TryRead).ConfigureAwait(false) ?? now;
        }

        return now;
    }

    /// <summary>Opens Travel Mode's own window, with the tick boxes and the list of costly apps.</summary>
    public static void OpenWindow()
    {
        if (Program is string exe)
        {
            // The first copy becomes the tray icon. Another one only opens the window.
            Start(exe);
        }
    }

    /// <summary>Average watts drawn from the battery, or null while plugged in or not known yet, which takes minutes.</summary>
    public static double? AverageWatts() => Send(AverageTag, [], 500) is > 0 and nint milliwatts ? milliwatts / 1000.0 : null;

    private static void Start(string exe) => Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true })?.Dispose();

    private static PowerSaving? TryRead()
    {
        try
        {
            return Read();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static unsafe nint Send(nuint tag, byte[] text, uint milliseconds)
    {
        nint window = FindWindow(TrayWindow, null);
        if (window == 0)
        {
            return 0;
        }

        fixed (byte* start = text)
        {
            COPYDATASTRUCT data = new() { dwData = tag, cbData = (uint)text.Length, lpData = (nint)start };
            return SendMessageTimeout(window, WM_COPYDATA, 0, in data, SMTO_ABORTIFHUNG, milliseconds, out nint reply) == 0 ? 0 : reply;
        }
    }
}
