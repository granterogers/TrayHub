using System.Runtime.InteropServices;

namespace TrayHub.Shell;

/// <summary>Telling every window about a change. Source: winuser.h, Windows SDK 10.0.26100.0</summary>
internal static partial class Broadcast
{
    public const nint HWND_BROADCAST = 0xffff;
    public const uint WM_SETTINGCHANGE = 0x001A;
    public const uint SMTO_ABORTIFHUNG = 0x0002;

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendmessagetimeoutw
    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint SendMessageTimeout(nint window, uint message, nuint wParam, string lParam, uint flags, uint milliseconds, out nuint result);
}
