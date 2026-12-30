using System.Runtime.InteropServices;

namespace TrayHub.Shell;

/// <summary>Listing, closing and starting other programs. Source: the Windows SDK 10.0.26100.0 headers named below</summary>
internal static unsafe partial class OtherApps
{
    // tlhelp32.h
    public const uint TH32CS_SNAPPROCESS = 0x00000002;

    // winnt.h
    public const uint PROCESS_TERMINATE = 0x0001;
    public const uint PROCESS_QUERY_INFORMATION = 0x0400;
    public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    // winuser.h
    public const int SW_SHOWMINNOACTIVE = 7;

    // RestartManager.h: CCH_RM_SESSION_KEY is twice the size of a GUID.
    public const int CCH_RM_SESSION_KEY = 32;

    // tlhelp32.h
    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESSENTRY32W
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public nuint th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        public fixed char szExeFile[260];
    }

    // RestartManager.h. The start time is a FILETIME, which is two 32-bit halves.
    [StructLayout(LayoutKind.Sequential)]
    public struct RM_UNIQUE_PROCESS
    {
        public uint dwProcessId;
        public uint StartTimeLow;
        public uint StartTimeHigh;
    }

    // https://learn.microsoft.com/en-us/windows/win32/api/tlhelp32/nf-tlhelp32-createtoolhelp32snapshot
    [LibraryImport("kernel32.dll")]
    public static partial nint CreateToolhelp32Snapshot(uint flags, uint process);

    // https://learn.microsoft.com/en-us/windows/win32/api/tlhelp32/nf-tlhelp32-process32firstw
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool Process32FirstW(nint snapshot, PROCESSENTRY32W* entry);

    // https://learn.microsoft.com/en-us/windows/win32/api/tlhelp32/nf-tlhelp32-process32nextw
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool Process32NextW(nint snapshot, PROCESSENTRY32W* entry);

    // https://learn.microsoft.com/en-us/windows/win32/api/psapi/nf-psapi-enumprocesses
    // psapi.h renames it to K32EnumProcesses, which is in kernel32.dll.
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool K32EnumProcesses(uint* processes, uint size, out uint needed);

    // https://learn.microsoft.com/en-us/windows/win32/api/handleapi/nf-handleapi-closehandle
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool CloseHandle(nint handle);

    // https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-openprocess
    [LibraryImport("kernel32.dll")]
    public static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint process);

    // https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-terminateprocess
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool TerminateProcess(nint process, uint exitCode);

    // https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getprocesstimes
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetProcessTimes(nint process, out long created, out long ended, out long kernel, out long user);

    // https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-processidtosessionid
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ProcessIdToSessionId(uint process, out uint session);

    // https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-queryfullprocessimagenamew
    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool QueryFullProcessImageNameW(nint process, uint flags, char* name, ref uint size);

    // https://learn.microsoft.com/en-us/windows/win32/api/appmodel/nf-appmodel-getapplicationusermodelid
    [LibraryImport("kernel32.dll")]
    public static partial int GetApplicationUserModelId(nint process, ref uint length, char* id);

    // https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-enumwindows
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool EnumWindows(delegate* unmanaged<nint, nint, int> each, nint parameter);

    // https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-shellexecutew
    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint ShellExecuteW(nint window, string? verb, string file, string? parameters, string? folder, int show);

    // https://learn.microsoft.com/en-us/windows/win32/api/restartmanager/nf-restartmanager-rmstartsession
    [LibraryImport("rstrtmgr.dll")]
    public static partial uint RmStartSession(out uint session, uint flags, char* key);

    // https://learn.microsoft.com/en-us/windows/win32/api/restartmanager/nf-restartmanager-rmregisterresources
    [LibraryImport("rstrtmgr.dll")]
    public static partial uint RmRegisterResources(uint session, uint files, nint fileNames, uint applications, RM_UNIQUE_PROCESS* processes, uint services, nint serviceNames);

    // https://learn.microsoft.com/en-us/windows/win32/api/restartmanager/nf-restartmanager-rmshutdown
    [LibraryImport("rstrtmgr.dll")]
    public static partial uint RmShutdown(uint session, uint flags, nint progress);

    // https://learn.microsoft.com/en-us/windows/win32/api/restartmanager/nf-restartmanager-rmendsession
    [LibraryImport("rstrtmgr.dll")]
    public static partial uint RmEndSession(uint session);
}
