namespace TrayHub.Core;

public readonly record struct LinkSnapshot(bool LinkUp, bool OutputActive, bool InputActive, TimeSpan LinkHeldFor);

public enum AttemptStep { Wait, SendAgain, Succeeded, Failed }

/// <summary>
/// Decides what to do after a connect or disconnect request. Windows accepting a request proves nothing,
/// so only the observed state counts: confirm for up to 15 seconds and send once more after 5.
/// </summary>
public sealed class ConnectionAttempt(bool connecting)
{
    public static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan Settled = TimeSpan.FromSeconds(1);
    private bool _retried;

    public AttemptStep Next(TimeSpan elapsed, LinkSnapshot now)
    {
        if (connecting ? IsConnected(now) : IsDisconnected(now))
        {
            return AttemptStep.Succeeded;
        }

        if (elapsed >= GiveUpAfter)
        {
            return AttemptStep.Failed;
        }

        if (!_retried && elapsed >= RetryAfter)
        {
            _retried = true;
            return AttemptStep.SendAgain;
        }

        return AttemptStep.Wait;
    }

    /// <summary>Sound can play and the link has settled. A slow microphone must not fail a working headset.</summary>
    public static bool IsConnected(LinkSnapshot now) => now.LinkUp && now.OutputActive && now.LinkHeldFor >= Settled;

    public static bool IsDisconnected(LinkSnapshot now) => now is { LinkUp: false, OutputActive: false, InputActive: false };
}
