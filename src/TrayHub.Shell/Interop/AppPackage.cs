using System.Runtime.InteropServices;

namespace TrayHub.Shell;

/// <summary>Whether this copy came as a package, as from the Microsoft Store. Windows treats those differently in a few places.</summary>
internal static partial class AppPackage
{
    // Source: winerror.h, SDK 10.0.26100
    private const int APPMODEL_ERROR_NO_PACKAGE = 15700;

    public static bool IsPackaged { get; } = NameLength() != APPMODEL_ERROR_NO_PACKAGE;

    private static int NameLength()
    {
        uint length = 0;
        return GetCurrentPackageFullName(ref length, 0);
    }

    // Source: appmodel.h, SDK 10.0.26100: LONG GetCurrentPackageFullName(UINT32* packageFullNameLength, PWSTR packageFullName)
    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetCurrentPackageFullName(ref uint length, nint name);
}
