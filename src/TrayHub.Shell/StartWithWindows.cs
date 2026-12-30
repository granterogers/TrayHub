using Microsoft.Win32;
using TrayHub.Core;
using Windows.ApplicationModel;

namespace TrayHub.Shell;

/// <summary>
/// Starts the app at sign-in, through the current user's Run key or, for the Store copy, its package's startup task.
/// Off unless the user turns it on.
/// </summary>
public static class StartWithWindows
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "TrayHub";
    private const string TaskId = "TrayHub";   // The same as in store\Package.appxmanifest.

    private static volatile bool _isEnabled;

    /// <summary>As it was at the last <see cref="RefreshAsync"/>.</summary>
    public static bool IsEnabled => _isEnabled;

    private static string Command => $"\"{Environment.ProcessPath}\"";

    public static Task RefreshAsync() => Task.Run(async () =>
    {
        try
        {
            _isEnabled = AppPackage.IsPackaged ? IsOn((await StartupTask.GetAsync(TaskId)).State) : ReadKey();
        }
        catch (Exception ex)
        {
            Log.Error("Shell", "Could not read whether it starts with Windows", ex);
        }
    });

    public static Task<OperationResult> SetAsync(bool on) => Task.Run(async () =>
    {
        try
        {
            if (AppPackage.IsPackaged)
            {
                StartupTask task = await StartupTask.GetAsync(TaskId);
                if (on)
                {
                    await task.RequestEnableAsync();
                }
                else
                {
                    task.Disable();
                }

                _isEnabled = IsOn((await StartupTask.GetAsync(TaskId)).State);
            }
            else
            {
                WriteKey(on);
                _isEnabled = ReadKey();
            }

            // Once the user has turned it off in Windows' own list, only they can turn it on again.
            return _isEnabled == on ? OperationResult.Success()
                : OperationResult.Failure($"Windows didn't allow that. Turn TrayHub {(on ? "on" : "off")} under Startup in Settings.", SettingsPage.Startup);
        }
        catch (Exception ex)
        {
            Log.Error("Shell", "Could not change whether it starts with Windows", ex);
            return OperationResult.Failure("Couldn't change \"Start with Windows\".", SettingsPage.Startup, ex.HResult);
        }
    });

    private static bool IsOn(StartupTaskState state) => state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;

    private static bool ReadKey()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey);
        return string.Equals(key?.GetValue(ValueName) as string, Command, StringComparison.OrdinalIgnoreCase);
    }

    private static void WriteKey(bool on)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on)
        {
            key.SetValue(ValueName, Command);
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
