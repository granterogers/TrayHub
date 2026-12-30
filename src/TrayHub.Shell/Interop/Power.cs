using System.Runtime.InteropServices;
using TrayHub.Core;

namespace TrayHub.Shell;

/// <summary>Battery level and its notifications. Source: winbase.h, winuser.h and winnt.h, Windows SDK 10.0.26100.0</summary>
internal static partial class Power
{
    public const uint WM_POWERBROADCAST = 0x0218;
    public const nuint PBT_APMRESUMEAUTOMATIC = 0x0012;
    public const nuint PBT_POWERSETTINGCHANGE = 0x8013;
    public const uint DEVICE_NOTIFY_WINDOW_HANDLE = 0;
    public const byte AC_LINE_ONLINE = 1;
    public const byte BATTERY_FLAG_NO_BATTERY = 0x80;
    public const byte BATTERY_FLAG_UNKNOWN = 0xFF;

    public static readonly Guid GUID_BATTERY_PERCENTAGE_REMAINING = new("A7AD8041-B45A-4CAE-87A3-EECBB468A9E1");
    public static readonly Guid GUID_ACDC_POWER_SOURCE = new("5D3E9A59-E9D5-4B00-A6BD-FF34FF516548");

    [StructLayout(LayoutKind.Sequential)]
    public struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    // https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-getsystempowerstatus
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerpowersettingnotification
    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial nint RegisterPowerSettingNotification(nint recipient, in Guid setting, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool UnregisterPowerSettingNotification(nint registration);

    /// <summary>How long the battery will last, or null when plugged in or not worked out yet, which is reported as -1.</summary>
    public static TimeSpan? TimeLeft() =>
        GetSystemPowerStatus(out SYSTEM_POWER_STATUS s) && s.ACLineStatus != AC_LINE_ONLINE && s.BatteryLifeTime != uint.MaxValue
            ? TimeSpan.FromSeconds(s.BatteryLifeTime)
            : null;

    /// <summary>The battery now, or null on a PC without one.</summary>
    public static BatteryState? Read() =>
        GetSystemPowerStatus(out SYSTEM_POWER_STATUS s) && s.BatteryLifePercent <= 100
        && s.BatteryFlag != BATTERY_FLAG_UNKNOWN && (s.BatteryFlag & BATTERY_FLAG_NO_BATTERY) == 0
            ? new BatteryState(s.BatteryLifePercent, s.ACLineStatus == AC_LINE_ONLINE)
            : null;
}
