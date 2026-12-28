using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace TrayHub.Shell;

/// <summary>
/// The built-in screen's backlight. Source: ntddvdeo.h, Windows SDK 10.0.26100.0, and
/// https://learn.microsoft.com/en-us/windows/win32/power/backlight-control-interface
/// </summary>
internal static unsafe partial class Backlight
{
    // CTL_CODE(FILE_DEVICE_VIDEO, 0x125 to 0x127, METHOD_BUFFERED, FILE_ANY_ACCESS)
    private const uint QuerySupported = 0x00230494;
    private const uint QueryCurrent = 0x00230498;
    private const uint SetCurrent = 0x0023049C;

    // DISPLAYPOLICY_AC and DISPLAYPOLICY_BOTH
    private const byte PolicyPluggedIn = 1;
    private const byte PolicyBoth = 3;

    // Source: winnt.h and fileapi.h, FILE_SHARE_READ | FILE_SHARE_WRITE and OPEN_EXISTING
    private const uint ShareReadWrite = 0x3;
    private const uint OpenExisting = 3;

    // DISPLAY_BRIGHTNESS
    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayBrightness
    {
        public byte Policy;
        public byte PluggedIn;
        public byte Battery;
    }

    /// <summary>The current level, or null when no built-in screen answers.</summary>
    public static int? Read()
    {
        using SafeFileHandle screen = Open();
        DisplayBrightness now = default;
        return !screen.IsInvalid && DeviceIoControl(screen, QueryCurrent, null, 0, &now, (uint)sizeof(DisplayBrightness), out _, 0)
            ? now.Policy == PolicyPluggedIn ? now.PluggedIn : now.Battery
            : null;
    }

    /// <summary>Sets the nearest level the screen supports; others are refused. Windows remembers it. Returns the level sent, or null if refused.</summary>
    public static int? Write(int level)
    {
        using SafeFileHandle screen = Open();
        byte* levels = stackalloc byte[256];
        if (screen.IsInvalid || !DeviceIoControl(screen, QuerySupported, null, 0, levels, 256, out uint count, 0) || count == 0)
        {
            return null;
        }

        byte nearest = levels[0];
        for (uint i = 1; i < count; i++)
        {
            nearest = Math.Abs(levels[i] - level) < Math.Abs(nearest - level) ? levels[i] : nearest;
        }

        DisplayBrightness wanted = new() { Policy = PolicyBoth, PluggedIn = nearest, Battery = nearest };
        return DeviceIoControl(screen, SetCurrent, &wanted, (uint)sizeof(DisplayBrightness), null, 0, out _, 0) ? nearest : null;
    }

    private static SafeFileHandle Open() => CreateFileW(@"\\.\LCD", 0, ShareReadWrite, 0, OpenExisting, 0, 0);

    // https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-createfilew
    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    // https://learn.microsoft.com/en-us/windows/win32/api/ioapiset/nf-ioapiset-deviceiocontrol
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeviceIoControl(SafeFileHandle device, uint code, void* input, uint inputSize, void* output, uint outputSize, out uint returned, nint overlapped);
}
