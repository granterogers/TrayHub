using System.ComponentModel;
using System.Diagnostics;
using TrayHub.Core;

namespace TrayHub.Shell;

/// <summary>
/// Windows' "Add a device" window. Microsoft documents no link to it, only to the Bluetooth settings page,
/// so this starts the program behind it. Checked on build 26300.
/// </summary>
public static class AddDeviceWindow
{
    private const string Program = "DevicePairingWizard.exe";

    public static bool TryOpen()
    {
        try
        {
            using Process? started = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, Program)) { UseShellExecute = false });
            return started is not null;
        }
        catch (Exception ex) when (ex is Win32Exception or FileNotFoundException)
        {
            Log.Error("Shell", "Could not open the Add a device window", ex);
            return false;
        }
    }
}
