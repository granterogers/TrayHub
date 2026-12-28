using Microsoft.Win32;
using TrayHub.Core;

namespace TrayHub.Shell;

/// <summary>
/// Light and dark mode. Windows has no API to change it. Microsoft's PowerToys does it as here: two values, then a broadcast.
/// Source: https://github.com/microsoft/PowerToys (Light Switch)
/// </summary>
public static class SystemTheme
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string System = "SystemUsesLightTheme";
    private const string Apps = "AppsUseLightTheme";

    /// <summary>Whether the taskbar and Quick Settings are light. Apps have a separate setting.</summary>
    public static bool IsLight
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue(System) is 1;
        }
    }

    /// <summary>Changes Windows and apps together, then tells every window. A window that hangs is skipped.</summary>
    public static Task<OperationResult> SetLightAsync(bool light) => Task.Run(() =>
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(PersonalizeKey);
            key.SetValue(Apps, light ? 1 : 0, RegistryValueKind.DWord);
            key.SetValue(System, light ? 1 : 0, RegistryValueKind.DWord);
            Broadcast.SendMessageTimeout(Broadcast.HWND_BROADCAST, Broadcast.WM_SETTINGCHANGE, 0, "ImmersiveColorSet", Broadcast.SMTO_ABORTIFHUNG, 200, out _);
            return OperationResult.Success();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or global::System.Security.SecurityException)
        {
            Log.Error("Shell", "Changing between light and dark mode failed", ex);
            return OperationResult.Failure("Couldn't change between light and dark mode.", SettingsPage.None, ex.HResult);
        }
    });
}
