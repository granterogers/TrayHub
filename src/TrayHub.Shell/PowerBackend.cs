using System.Globalization;
using TrayHub.Core;
using Windows.Devices.Radios;
using static TrayHub.Shell.DisplayRate;
using static TrayHub.Shell.PowerPlan;

namespace TrayHub.Shell;

/// <summary>Reads and changes the Windows settings that save power. It needs no administrator rights, and is used on one thread.</summary>
/// <remarks>Source: crates/win/src in github.com/granterogers/EnergySaverSwitch</remarks>
/// <param name="usingSound">The programs that play or record sound right now.</param>
public sealed unsafe class PowerBackend(Func<IReadOnlyCollection<int>> usingSound) : IPowerBackend
{
    private const string BuiltInScreen = "built-in";
    private static readonly TimeSpan Beat = TimeSpan.FromMilliseconds(250);

    public bool IsEnergySaverOn => Power.GetSystemPowerStatus(out Power.SYSTEM_POWER_STATUS status) && status.SystemStatusFlag == 1;

    public void Pause() => Thread.Sleep(Beat);

    public IReadOnlyList<string>? Targets(PowerSettingId setting)
    {
        try
        {
            return setting switch
            {
                PowerSettingId.PowerMode => ReadMode(PowerScope.Battery).Fault == PowerFault.Unsupported ? null : ["user"],
                PowerSettingId.Brightness => Backlight.Read() is null ? null : [BuiltInScreen],
                PowerSettingId.RefreshRate => ScreenName() is null ? null : [BuiltInScreen],
                PowerSettingId.WifiRadio or PowerSettingId.BluetoothRadio => [.. Radios(setting).Select(r => r.Name)],
                PowerSettingId.AppEfficiency => BackgroundApps.Find(usingSound()),   // If that fails nothing is slowed, as one of them may be in a call.
                _ => ActivePlan() is Guid plan ? [plan.ToString()] : null,
            };
        }
        catch (Exception ex)
        {
            Log.Error("Power saving", $"Could not look for {setting}", ex);
            return null;
        }
    }

    public PowerAnswer Read(PowerKey key) => Try(() => key.Setting switch
    {
        PowerSettingId.PowerMode => ReadMode(key.Scope),
        PowerSettingId.Brightness => Backlight.Read() is int level ? new PowerAnswer((uint)level) : PowerAnswer.Not(PowerFault.Gone),
        PowerSettingId.RefreshRate => ScreenName() is string screen && Mode(screen, ENUM_CURRENT_SETTINGS) is DEVMODEW mode ? new PowerAnswer(mode.dmDisplayFrequency) : PowerAnswer.Not(PowerFault.Gone),
        PowerSettingId.WifiRadio or PowerSettingId.BluetoothRadio => ReadRadio(key),
        PowerSettingId.AppEfficiency => BackgroundApps.Read(key.Target),
        _ => ReadPlan(key),
    });

    public PowerAnswer Write(PowerKey key, uint value) => Try(() => key.Setting switch
    {
        PowerSettingId.PowerMode => value >= Modes.Length ? PowerAnswer.Not(PowerFault.Unsupported)
            : Check(key.Scope == PowerScope.PluggedIn ? PowerSetUserConfiguredACPowerMode(Modes[value]) : PowerSetUserConfiguredDCPowerMode(Modes[value])),
        PowerSettingId.Brightness => WriteBrightness((int)value),
        PowerSettingId.RefreshRate => WriteRate(value),
        PowerSettingId.WifiRadio or PowerSettingId.BluetoothRadio => WriteRadio(key, value),
        PowerSettingId.AppEfficiency => BackgroundApps.Write(key.Target, value),
        _ => WritePlan(key, value),
    });

    // Windows takes notice of changed values when their plan is made the active one again.
    public PowerAnswer Commit() => Try(() => ActivePlan() is Guid plan ? Check(PowerSetActiveScheme(0, plan)) : PowerAnswer.Not(PowerFault.Gone));

    private static PowerAnswer Try(Func<PowerAnswer> ask)
    {
        try
        {
            return ask();
        }
        catch (EntryPointNotFoundException)
        {
            return PowerAnswer.Not(PowerFault.Unsupported);   // An older Windows 11.
        }
        catch (Exception ex)
        {
            return PowerAnswer.Not(ex is UnauthorizedAccessException ? PowerFault.Denied : PowerFault.Failed, ex.Message);
        }
    }

    private static PowerAnswer Check(uint error, uint value = 0) => error switch
    {
        ERROR_SUCCESS => new PowerAnswer(value),
        ERROR_ACCESS_DENIED or ERROR_ACCESS_DISABLED_BY_POLICY => PowerAnswer.Not(PowerFault.Denied),
        ERROR_FILE_NOT_FOUND or ERROR_NOT_SUPPORTED => PowerAnswer.Not(PowerFault.Unsupported),
        _ => PowerAnswer.Not(PowerFault.Failed, string.Create(CultureInfo.InvariantCulture, $"error {error}")),
    };

    private static Guid? ActivePlan()
    {
        if (PowerGetActiveScheme(0, out Guid* plan) != ERROR_SUCCESS)
        {
            return null;
        }

        Guid found = *plan;
        LocalFree(plan);
        return found;
    }

    private static (Guid Subgroup, Guid Setting) IdsOf(PowerSettingId setting) => setting switch
    {
        PowerSettingId.EnergySaverThreshold => (GUID_ENERGY_SAVER_SUBGROUP, GUID_ENERGY_SAVER_BATTERY_THRESHOLD),
        PowerSettingId.ProcessorPreference => (GUID_PROCESSOR_SETTINGS_SUBGROUP, GUID_PROCESSOR_PERF_ENERGY_PERFORMANCE_PREFERENCE),
        PowerSettingId.ProcessorPreferenceFast => (GUID_PROCESSOR_SETTINGS_SUBGROUP, GUID_PROCESSOR_PERF_ENERGY_PERFORMANCE_PREFERENCE_1),
        PowerSettingId.ProcessorBoost => (GUID_PROCESSOR_SETTINGS_SUBGROUP, GUID_PROCESSOR_PERF_BOOST_MODE),
        PowerSettingId.LongTaskCores => (GUID_PROCESSOR_SETTINGS_SUBGROUP, GUID_PROCESSOR_THREAD_SCHEDULING_POLICY),
        PowerSettingId.ShortTaskCores => (GUID_PROCESSOR_SETTINGS_SUBGROUP, GUID_PROCESSOR_SHORT_THREAD_SCHEDULING_POLICY),
        PowerSettingId.LinkPower => (GUID_PCIEXPRESS_SETTINGS_SUBGROUP, GUID_PCIEXPRESS_ASPM_POLICY),
        PowerSettingId.ScreenTimeout => (GUID_VIDEO_SUBGROUP, GUID_VIDEO_POWERDOWN_TIMEOUT),
        PowerSettingId.WifiPowerSaving => (WirelessSubgroup, WirelessPowerSaving),
        PowerSettingId.SleepTimeout => (GUID_SLEEP_SUBGROUP, GUID_STANDBY_TIMEOUT),
        _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "Not part of a power plan"),
    };

    private static PowerAnswer ReadPlan(PowerKey key)
    {
        (Guid subgroup, Guid setting) = IdsOf(key.Setting);
        Guid plan = Guid.Parse(key.Target);
        uint error = key.Scope == PowerScope.PluggedIn ? PowerReadACValueIndex(0, plan, subgroup, setting, out uint value) : PowerReadDCValueIndex(0, plan, subgroup, setting, out value);
        return Check(error, value);
    }

    private static PowerAnswer WritePlan(PowerKey key, uint value)
    {
        (Guid subgroup, Guid setting) = IdsOf(key.Setting);
        Guid plan = Guid.Parse(key.Target);
        bool pluggedIn = key.Scope == PowerScope.PluggedIn;

        // Group Policy shows here, and not when writing.
        return PowerSettingAccessCheck(pluggedIn ? ACCESS_AC_POWER_SETTING_INDEX : ACCESS_DC_POWER_SETTING_INDEX, setting) != ERROR_SUCCESS ? PowerAnswer.Not(PowerFault.Denied)
            : Check(pluggedIn ? PowerWriteACValueIndex(0, plan, subgroup, setting, value) : PowerWriteDCValueIndex(0, plan, subgroup, setting, value));
    }

    private static PowerAnswer ReadMode(PowerScope scope)
    {
        try
        {
            uint error = scope == PowerScope.PluggedIn ? PowerGetUserConfiguredACPowerMode(out Guid mode) : PowerGetUserConfiguredDCPowerMode(out mode);
            int index = Array.IndexOf(Modes, mode);
            return error != ERROR_SUCCESS ? Check(error) : index >= 0 ? new PowerAnswer((uint)index)
                : PowerAnswer.Not(PowerFault.Failed, "unknown power mode");   // It could not be put back, so it is left alone.
        }
        catch (EntryPointNotFoundException)
        {
            return PowerAnswer.Not(PowerFault.Unsupported);
        }
    }

    private static PowerAnswer WriteBrightness(int level)
    {
        if (Backlight.Write(level) is not int written)
        {
            return PowerAnswer.Not(PowerFault.Failed, "the screen refused");
        }

        // It follows a moment after accepting.
        for (int i = 0; i < 20 && Backlight.Read() != written; i++)
        {
            Thread.Sleep(50);
        }

        return new PowerAnswer((uint)written);
    }

    /// <summary>What Windows calls the built-in screen, such as \\.\DISPLAY1. Null while it is off or closed.</summary>
    private static string? ScreenName()
    {
        if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out uint paths, out uint modes) != 0)
        {
            return null;
        }

        DISPLAYCONFIG_PATH_INFO[] all = new DISPLAYCONFIG_PATH_INFO[Math.Max(1, paths)];
        byte[] unused = new byte[Math.Max(1, modes) * ModeInfoSize];
        fixed (DISPLAYCONFIG_PATH_INFO* first = all)
        fixed (byte* mode = unused)
        {
            if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref paths, first, ref modes, mode, 0) != 0)
            {
                return null;
            }
        }

        foreach (DISPLAYCONFIG_PATH_INFO path in all.Take((int)paths).Where(p => p.outputTechnology is DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL
            or DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EMBEDDED or DISPLAYCONFIG_OUTPUT_TECHNOLOGY_UDI_EMBEDDED or DISPLAYCONFIG_OUTPUT_TECHNOLOGY_LVDS))
        {
            DISPLAYCONFIG_SOURCE_DEVICE_NAME name = new()
            {
                type = DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME, size = (uint)sizeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME), adapter = path.sourceAdapter, id = path.sourceId,
            };
            if (DisplayConfigGetDeviceInfo(&name) == 0)
            {
                return new string(name.viewGdiDeviceName);
            }
        }

        return null;
    }

    private static DEVMODEW? Mode(string screen, uint number)
    {
        DEVMODEW mode = new() { dmSize = (ushort)sizeof(DEVMODEW) };
        return EnumDisplaySettingsW(screen, number, &mode) ? mode : null;
    }

    private static PowerAnswer WriteRate(uint rate)
    {
        if (ScreenName() is not string screen || Mode(screen, ENUM_CURRENT_SETTINGS) is not DEVMODEW now)
        {
            return PowerAnswer.Not(PowerFault.Gone);
        }

        bool listed = false;
        for (uint i = 0; !listed && Mode(screen, i) is DEVMODEW mode; i++)
        {
            listed = mode.dmDisplayFrequency == rate && (mode.dmPelsWidth, mode.dmPelsHeight, mode.dmBitsPerPel) == (now.dmPelsWidth, now.dmPelsHeight, now.dmBitsPerPel);
        }

        if (!listed)
        {
            return PowerAnswer.Not(PowerFault.Unsupported);   // Only rates that the screen says it can do.
        }

        now.dmDisplayFrequency = rate;
        now.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_BITSPERPEL | DM_DISPLAYFREQUENCY;
        foreach (uint flags in new[] { CDS_TEST, CDS_UPDATEREGISTRY })
        {
            int result = ChangeDisplaySettingsExW(screen, &now, 0, flags, 0);
            if (result != DISP_CHANGE_SUCCESSFUL)
            {
                return PowerAnswer.Not(result == DISP_CHANGE_BADMODE ? PowerFault.Unsupported : PowerFault.Failed, string.Create(CultureInfo.InvariantCulture, $"display change {result}"));
            }
        }

        return new PowerAnswer(rate);
    }

    private static IEnumerable<Radio> Radios(PowerSettingId setting)
    {
        RadioKind kind = setting == PowerSettingId.WifiRadio ? RadioKind.WiFi : RadioKind.Bluetooth;
        return Radio.GetRadiosAsync().AsTask().GetAwaiter().GetResult().Where(r => r.Kind == kind);
    }

    private static PowerAnswer ReadRadio(PowerKey key) => Radios(key.Setting).FirstOrDefault(r => r.Name == key.Target)?.State switch
    {
        RadioState.On => new PowerAnswer(1),
        RadioState.Off => new PowerAnswer(0),
        RadioState.Disabled => PowerAnswer.Not(PowerFault.Denied),
        null => PowerAnswer.Not(PowerFault.Gone),
        _ => PowerAnswer.Not(PowerFault.Unsupported),
    };

    /// <summary>Windows answers before the radio has switched, and sometimes drops a request that comes soon after another. So wait, and ask again.</summary>
    private static PowerAnswer WriteRadio(PowerKey key, uint value)
    {
        if (Radio.RequestAccessAsync().AsTask().GetAwaiter().GetResult() != RadioAccessStatus.Allowed)
        {
            return PowerAnswer.Not(PowerFault.Denied);
        }

        PowerAnswer last = default;
        for (int attempt = 0; attempt < 4; attempt++)
        {
            Radio? radio = Radios(key.Setting).FirstOrDefault(r => r.Name == key.Target);
            last = radio is null ? PowerAnswer.Not(PowerFault.Gone)
                : radio.SetStateAsync(value == 1 ? RadioState.On : RadioState.Off).AsTask().GetAwaiter().GetResult() == RadioAccessStatus.Allowed ? new PowerAnswer(value)
                : PowerAnswer.Not(PowerFault.Denied);
            for (int i = 0; i < 10; i++)
            {
                if (ReadRadio(key) is { Ok: true, Value: uint now } && now == value)
                {
                    return new PowerAnswer(value);
                }

                Thread.Sleep(Beat);
            }
        }

        return last;
    }
}
