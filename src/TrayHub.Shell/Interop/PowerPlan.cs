using System.Runtime.InteropServices;

namespace TrayHub.Shell;

/// <summary>Power plan values and the Windows 11 power mode. Source: powrprof.h, powersetting.h and winnt.h, Windows SDK 10.0.26100.0</summary>
internal static unsafe partial class PowerPlan
{
    public const uint ERROR_SUCCESS = 0;
    public const uint ERROR_FILE_NOT_FOUND = 2;
    public const uint ERROR_ACCESS_DENIED = 5;
    public const uint ERROR_NOT_SUPPORTED = 50;
    public const uint ERROR_ACCESS_DISABLED_BY_POLICY = 1260;

    // POWER_DATA_ACCESSOR
    public const int ACCESS_AC_POWER_SETTING_INDEX = 0;
    public const int ACCESS_DC_POWER_SETTING_INDEX = 1;

    public static readonly Guid GUID_PROCESSOR_SETTINGS_SUBGROUP = new("54533251-82BE-4824-96C1-47B60B740D00");
    public static readonly Guid GUID_PROCESSOR_PERF_ENERGY_PERFORMANCE_PREFERENCE = new("36687F9E-E3A5-4DBF-B1DC-15EB381C6863");
    public static readonly Guid GUID_PROCESSOR_PERF_ENERGY_PERFORMANCE_PREFERENCE_1 = new("36687F9E-E3A5-4DBF-B1DC-15EB381C6864");
    public static readonly Guid GUID_PROCESSOR_PERF_BOOST_MODE = new("BE337238-0D82-4146-A960-4F3749D470C7");
    public static readonly Guid GUID_PROCESSOR_THREAD_SCHEDULING_POLICY = new("93B8B6DC-0698-4D1C-9EE4-0644E900C85D");
    public static readonly Guid GUID_PROCESSOR_SHORT_THREAD_SCHEDULING_POLICY = new("BAE08B81-2D5E-4688-AD6A-13243356654B");
    public static readonly Guid GUID_ENERGY_SAVER_SUBGROUP = new("DE830923-A562-41AF-A086-E3A2C6BAD2DA");
    public static readonly Guid GUID_ENERGY_SAVER_BATTERY_THRESHOLD = new("E69653CA-CF7F-4F05-AA73-CB833FA90AD4");
    public static readonly Guid GUID_PCIEXPRESS_SETTINGS_SUBGROUP = new("501A4D13-42AF-4429-9FD1-A8218C268E20");
    public static readonly Guid GUID_PCIEXPRESS_ASPM_POLICY = new("EE12F906-D277-404B-B6DA-E5FA1A576DF5");
    public static readonly Guid GUID_VIDEO_SUBGROUP = new("7516B95F-F776-4464-8C53-06167F40CC99");
    public static readonly Guid GUID_VIDEO_POWERDOWN_TIMEOUT = new("3C0BC021-C8A8-4E07-A973-6B14CBCB2B7E");
    public static readonly Guid GUID_SLEEP_SUBGROUP = new("238C9FA8-0AAD-41ED-83F4-97BE242C8F20");
    public static readonly Guid GUID_STANDBY_TIMEOUT = new("29F6C1DB-86DA-48C5-9FDB-F2B67B1F44DA");

    // Not in the headers. Source: "powercfg /qh" on build 26300, which calls them Wireless Adapter Settings and Power Saving Mode.
    public static readonly Guid WirelessSubgroup = new("19CBB8FA-5279-450E-9FAC-8A3D5FEDD0C1");
    public static readonly Guid WirelessPowerSaving = new("12BBEBE6-58D6-4636-95BB-3217EF867C1A");

    // The first and last are GUID_POWER_MODE_BEST_EFFICIENCY and GUID_POWER_MODE_BEST_PERFORMANCE.
    // Source for the one between, which is all zeros: GUID_POWER_MODE_NONE in winnt.h
    public static readonly Guid[] Modes = [new("961CC777-2547-4F9D-8174-7D86181B8A7A"), Guid.Empty, new("DED574B5-45A0-4F42-8737-46345C09C238")];

    // https://learn.microsoft.com/en-us/windows/win32/api/powersetting/nf-powersetting-powergetactivescheme
    [LibraryImport("powrprof.dll")]
    public static partial uint PowerGetActiveScheme(nint userRoot, out Guid* scheme);

    // https://learn.microsoft.com/en-us/windows/win32/api/powersetting/nf-powersetting-powersetactivescheme
    [LibraryImport("powrprof.dll")]
    public static partial uint PowerSetActiveScheme(nint userRoot, in Guid scheme);

    // https://learn.microsoft.com/en-us/windows/win32/api/powrprof/nf-powrprof-powerreadacvalueindex
    [LibraryImport("powrprof.dll")]
    public static partial uint PowerReadACValueIndex(nint root, in Guid scheme, in Guid subgroup, in Guid setting, out uint value);

    [LibraryImport("powrprof.dll")]
    public static partial uint PowerReadDCValueIndex(nint root, in Guid scheme, in Guid subgroup, in Guid setting, out uint value);

    // https://learn.microsoft.com/en-us/windows/win32/api/powersetting/nf-powersetting-powerwriteacvalueindex
    [LibraryImport("powrprof.dll")]
    public static partial uint PowerWriteACValueIndex(nint root, in Guid scheme, in Guid subgroup, in Guid setting, uint value);

    [LibraryImport("powrprof.dll")]
    public static partial uint PowerWriteDCValueIndex(nint root, in Guid scheme, in Guid subgroup, in Guid setting, uint value);

    // https://learn.microsoft.com/en-us/windows/win32/api/powrprof/nf-powrprof-powersettingaccesscheck
    [LibraryImport("powrprof.dll")]
    public static partial uint PowerSettingAccessCheck(int access, in Guid setting);

    // Older versions of Windows 11 lack these four, and calling them there throws EntryPointNotFoundException.
    // https://learn.microsoft.com/en-us/windows/win32/api/powrprof/nf-powrprof-powergetuserconfiguredacpowermode
    [LibraryImport("powrprof.dll")]
    public static partial uint PowerGetUserConfiguredACPowerMode(out Guid mode);

    [LibraryImport("powrprof.dll")]
    public static partial uint PowerGetUserConfiguredDCPowerMode(out Guid mode);

    [LibraryImport("powrprof.dll")]
    public static partial uint PowerSetUserConfiguredACPowerMode(in Guid mode);

    [LibraryImport("powrprof.dll")]
    public static partial uint PowerSetUserConfiguredDCPowerMode(in Guid mode);

    // https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-localfree
    [LibraryImport("kernel32.dll")]
    public static partial nint LocalFree(void* memory);
}
