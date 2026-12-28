/// <summary>What Windows reports about a headset at one moment.</summary>
/// <param name="LinkUp">The Bluetooth radio link is up.</param>
/// <param name="OutputActive">At least one of its output (music or call) endpoints is active.</param>
/// <param name="InputActive">Its microphone endpoint is active.</param>
/// <param name="HasInput">The device has a microphone endpoint at all; a plain speaker does not.</param>
/// <param name="LinkHeldFor">How long the link has been up without a break.</param>
internal readonly record struct HeadsetSnapshot(bool LinkUp, bool OutputActive, bool InputActive, bool HasInput, TimeSpan LinkHeldFor);

internal static class ConnectionRule
{
    /// <summary>Decides when a connect attempt has truly worked. Checked every half second for up to 15 seconds.</summary>
    public static bool IsReallyConnected(HeadsetSnapshot now)
    {
        // Sound can play and the link has settled. A slow microphone must not fail a working headset.
        return now.LinkUp && now.OutputActive && now.LinkHeldFor >= TimeSpan.FromSeconds(1);
    }

    /// <summary>A disconnect only counts when everything has gone, so the app never claims one that didn't happen.</summary>
    public static bool IsReallyDisconnected(HeadsetSnapshot now) => !now.LinkUp && !now.OutputActive && !now.InputActive;
}
