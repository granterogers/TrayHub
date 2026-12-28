namespace TrayHub.Core;

/// <summary>A network in range that is saved to connect automatically.</summary>
public sealed record WifiSwitchOption(string Ssid, string Profile, int Quality, bool Secured);

public sealed record WifiSwitchView(WifiSwitchOption Current, IReadOnlyList<WifiSwitchOption> Others);

/// <summary>
/// Decides when moving to a stronger network is worth the short interruption. Two networks of similar
/// strength must not cause endless switching, so the other one has to be clearly stronger, twice running.
/// </summary>
public sealed class WifiSwitchRule
{
    public const int Margin = 15;
    private static readonly TimeSpan RestAfterSwitch = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan AvoidAfterFailure = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan RespectChoice = TimeSpan.FromMinutes(30);

    private readonly Dictionary<string, TimeSpan> _avoidUntil = [];
    private HashSet<string> _strongerLastTime = [];
    private string? _currentLastTime;
    private TimeSpan _restUntil;
    private string? _chosen;
    private TimeSpan _chosenUntil;

    /// <summary>Call after each scan. Returns the network to move to, or null to stay.</summary>
    /// <param name="view">Null when not connected, or when the current network is not an automatic one.</param>
    public WifiSwitchOption? Next(TimeSpan now, WifiSwitchView? view)
    {
        if (view is null || now < _restUntil || (view.Current.Profile == _chosen && now < _chosenUntil))
        {
            _strongerLastTime = [];
            return null;
        }

        // Never trade a secured network for an open one, however strong it is.
        WifiSwitchOption[] stronger = [.. view.Others.Where(o =>
            o.Quality >= view.Current.Quality + Margin
            && (o.Secured || !view.Current.Secured)
            && now >= _avoidUntil.GetValueOrDefault(o.Profile))];
        WifiSwitchOption? best = view.Current.Profile == _currentLastTime
            ? stronger.Where(o => _strongerLastTime.Contains(o.Profile)).MaxBy(o => o.Quality)
            : null;
        _currentLastTime = view.Current.Profile;
        _strongerLastTime = [.. stronger.Select(o => o.Profile)];
        return best;
    }

    public void Attempted(TimeSpan now, string profile, bool worked)
    {
        _restUntil = now + RestAfterSwitch;
        if (!worked)
        {
            _avoidUntil[profile] = now + AvoidAfterFailure;
        }
    }

    /// <summary>The user picked this network by hand, so leave them on it for a while.</summary>
    public void ChosenByUser(TimeSpan now, string profile) => (_chosen, _chosenUntil) = (profile, now + RespectChoice);
}
