namespace TrayHub.Core;

/// <summary>Turns Windows Wi-Fi codes into plain English and the most useful settings page.</summary>
public static class WifiErrors
{
    // Source: winerror.h (SDK 10.0.26100.0)
    public const uint AccessDenied = 5;
    public const uint NotFound = 1168;
    public const uint AlreadyExists = 183;
    public const uint ServiceNotActive = 1062;

    // Source: wlanapi.h and l2cmn.h (SDK 10.0.26100.0). Each group is 0x10000 wide and its connect codes start halfway.
    private const uint AcConnectBase = 0x28000;
    private const uint MsmConnectBase = 0x38000;
    private const uint MsmSecurityConnectBase = 0x48000;
    public const uint NetworkNotAvailable = AcConnectBase + 11;
    public const uint KeyMismatch = AcConnectBase + 13;
    public const uint SecurityTimeout = MsmConnectBase + 7;
    public const uint KeyStartTimeout = MsmSecurityConnectBase + 4;
    public const uint KeySuccessTimeout = MsmSecurityConnectBase + 5;
    public const uint PasswordMismatchSuspected = MsmSecurityConnectBase + 20;

    public static OperationResult FromReason(uint reason, string network) => reason switch
    {
        0 => OperationResult.Success($"Connected to {network}"),
        KeyMismatch or SecurityTimeout or KeyStartTimeout or KeySuccessTimeout or PasswordMismatchSuspected =>
            Failure($"Couldn't connect to {network}. Check the password and try again.", reason),
        NetworkNotAvailable => Failure($"{network} is out of range.", reason),
        _ => Failure($"Couldn't connect to {network}.", reason),
    };

    public static OperationResult FromError(uint error, string action) => error switch
    {
        0 => OperationResult.Success(),
        AccessDenied => Failure($"Windows didn't allow this app to {action}.", error),
        ServiceNotActive => Failure("The Windows Wi-Fi service isn't running.", error),
        NotFound => Failure("That network is no longer saved.", error),
        _ => Failure($"Couldn't {action}.", error),
    };

    private static OperationResult Failure(string message, uint code) => OperationResult.Failure(message, SettingsPage.Wifi, code);
}
