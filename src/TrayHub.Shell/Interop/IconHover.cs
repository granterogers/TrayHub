namespace TrayHub.Shell;

/// <summary>
/// Sent to the icon's window when its hover text should show and hide, if the icon asks to draw its own.
/// Source: shellapi.h, Windows SDK 10.0.26100.0 (WM_USER + 6 and + 7), and
/// https://learn.microsoft.com/en-us/windows/win32/api/shellapi/ns-shellapi-notifyicondataw (NIF_SHOWTIP)
/// </summary>
internal static class IconHover
{
    public const uint NIN_POPUPOPEN = 0x0406;
    public const uint NIN_POPUPCLOSE = 0x0407;
}
