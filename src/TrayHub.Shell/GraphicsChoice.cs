using Microsoft.Win32;
using TrayHub.Core;

namespace TrayHub.Shell;

/// <summary>
/// Keeps this app off the powerful graphics chip of a PC that has two. Windows may pick that one for a small panel, which wakes it
/// and loads its large driver.
/// </summary>
public static class GraphicsChoice
{
    // The same place that Settings > System > Display > Graphics writes to. 1 is "Power saving". Microsoft does not document it.
    // Checked on build 26300: DXGI then lists the power saving chip first, in this very process.
    private const string Key = @"Software\Microsoft\DirectX\UserGpuPreferences";

    /// <summary>Leaves a choice the user has made in Settings alone.</summary>
    public static void PreferPowerSaving()
    {
        if (AppPackage.IsPackaged)
        {
            return;   // A package's registry changes are its own, so Windows would not see this one.
        }

        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(Key);
            if (Environment.ProcessPath is string path && key.GetValue(path) is null)
            {
                key.SetValue(path, "GpuPreference=1;");
                Log.Info("Shell", "Chose the power saving graphics chip for this app");
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Log.Error("Shell", "Could not choose the power saving graphics chip", ex);
        }
    }
}
