using Microsoft.Win32;

namespace TrayHub.Shell;

public static class SystemTheme
{
    /// <summary>Whether the taskbar and Quick Settings are light. Apps have a separate setting, which is not used here.</summary>
    public static bool IsLight
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is 1;
        }
    }
}
