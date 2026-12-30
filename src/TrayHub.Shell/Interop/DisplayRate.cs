using System.Runtime.InteropServices;

namespace TrayHub.Shell;

/// <summary>
/// Refresh rate of the built-in screen. Source: wingdi.h and winuser.h, Windows SDK 10.0.26100.0. The offsets and sizes
/// were read from those headers with the C compiler; only the fields used here are named.
/// </summary>
internal static unsafe partial class DisplayRate
{
    public const uint QDC_ONLY_ACTIVE_PATHS = 2;
    public const uint DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1;
    public const int ModeInfoSize = 64;   // DISPLAYCONFIG_MODE_INFO, which is asked for but not used.

    // DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY of screens that are part of the PC
    public const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_LVDS = 6;
    public const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EMBEDDED = 11;
    public const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_UDI_EMBEDDED = 13;
    public const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL = 0x80000000;

    public const uint ENUM_CURRENT_SETTINGS = 0xFFFFFFFF;
    public const uint DM_BITSPERPEL = 0x00040000;
    public const uint DM_PELSWIDTH = 0x00080000;
    public const uint DM_PELSHEIGHT = 0x00100000;
    public const uint DM_DISPLAYFREQUENCY = 0x00400000;
    public const uint CDS_UPDATEREGISTRY = 1;
    public const uint CDS_TEST = 2;
    public const int DISP_CHANGE_SUCCESSFUL = 0;
    public const int DISP_CHANGE_BADMODE = -2;

    [StructLayout(LayoutKind.Explicit, Size = 72)]
    public struct DISPLAYCONFIG_PATH_INFO
    {
        [FieldOffset(0)]
        public long sourceAdapter;   // A LUID, which only needs copying.
        [FieldOffset(8)]
        public uint sourceId;
        [FieldOffset(36)]
        public uint outputTechnology;
    }

    [StructLayout(LayoutKind.Explicit, Size = 84, Pack = 4)]
    public struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
    {
        [FieldOffset(0)]
        public uint type;
        [FieldOffset(4)]
        public uint size;
        [FieldOffset(8)]
        public long adapter;
        [FieldOffset(16)]
        public uint id;
        [FieldOffset(20)]
        public fixed char viewGdiDeviceName[32];
    }

    [StructLayout(LayoutKind.Explicit, Size = 220)]
    public struct DEVMODEW
    {
        [FieldOffset(68)]
        public ushort dmSize;
        [FieldOffset(72)]
        public uint dmFields;
        [FieldOffset(168)]
        public uint dmBitsPerPel;
        [FieldOffset(172)]
        public uint dmPelsWidth;
        [FieldOffset(176)]
        public uint dmPelsHeight;
        [FieldOffset(184)]
        public uint dmDisplayFrequency;
    }

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getdisplayconfigbuffersizes
    [LibraryImport("user32.dll")]
    public static partial int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-querydisplayconfig
    [LibraryImport("user32.dll")]
    public static partial int QueryDisplayConfig(uint flags, ref uint pathCount, DISPLAYCONFIG_PATH_INFO* paths, ref uint modeCount, byte* modes, nint topology);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-displayconfiggetdeviceinfo
    [LibraryImport("user32.dll")]
    public static partial int DisplayConfigGetDeviceInfo(DISPLAYCONFIG_SOURCE_DEVICE_NAME* name);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-enumdisplaysettingsw
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool EnumDisplaySettingsW(string device, uint number, DEVMODEW* mode);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-changedisplaysettingsexw
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int ChangeDisplaySettingsExW(string device, DEVMODEW* mode, nint window, uint flags, nint parameter);
}
