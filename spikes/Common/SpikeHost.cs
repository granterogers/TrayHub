using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TrayHub.Spikes;

/// <summary>Shared console helpers: banner, argument parsing and the guard on disruptive commands.</summary>
public static class SpikeHost
{
    public static void Banner(string name)
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        Console.WriteLine($"{name} | Windows build {Environment.OSVersion.Version.Build}.{key?.GetValue("UBR")} | " +
                          $"{DateTime.Now:yyyy-MM-dd HH:mm} | administrator: {(Environment.IsPrivilegedProcess ? "yes" : "no")}");
        Console.WriteLine();
    }

    public static bool Has(string[] args, string flag) => args.Contains(flag, StringComparer.OrdinalIgnoreCase);

    public static string? Option(string[] args, string name)
    {
        int i = Array.FindIndex(args, a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    /// <summary>Returns true only when --go was passed; otherwise explains what would happen.</summary>
    public static bool Confirmed(string[] args, string effect)
    {
        if (Has(args, "--go"))
        {
            return true;
        }

        Console.WriteLine($"NOT RUN. This test will {effect}");
        Console.WriteLine("Add --go to run it.");
        return false;
    }

    public static string Hex(int hresult) => $"0x{hresult:X8}";

    /// <summary>Releases a COM object now rather than waiting for the garbage collector.</summary>
    public static void Release(object? com)
    {
        if (com is not null && Marshal.IsComObject(com))
        {
            Marshal.ReleaseComObject(com);
        }
    }
}
