using System.Runtime.InteropServices;

namespace TrayHub.Shell;

/// <summary>Sending a few bytes to another program's window. Source: winuser.h, Windows SDK 10.0.26100.0</summary>
internal static partial class CopyData
{
    public const uint WM_COPYDATA = 0x004A;
    public const uint SMTO_ABORTIFHUNG = 0x0002;

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-copydatastruct
    [StructLayout(LayoutKind.Sequential)]
    public struct COPYDATASTRUCT
    {
        public nuint dwData;
        public uint cbData;
        public nint lpData;
    }

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-findwindoww
    [LibraryImport("user32.dll", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint FindWindow(string className, string? title);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendmessagetimeoutw
    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    public static partial nint SendMessageTimeout(nint window, uint message, nint wParam, in COPYDATASTRUCT data, uint flags, uint milliseconds, out nint reply);
}
