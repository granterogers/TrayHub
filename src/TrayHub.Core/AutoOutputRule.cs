namespace TrayHub.Core;

/// <summary>
/// Notices when a chosen headset's sound output appears. It reacts once per connection, so picking other
/// speakers afterwards is respected until the headset next connects. It never looks at microphones.
/// </summary>
public sealed class AutoOutputRule
{
    // Some headsets drop out for a moment when a call starts or ends. That is not a new connection.
    private static readonly TimeSpan BriefDropout = TimeSpan.FromSeconds(5);
    private readonly Dictionary<string, TimeSpan> _lastSeen = [];
    private HashSet<string>? _present;

    /// <summary>Call on every sound change. Returns the output to switch to, or null.</summary>
    public SoundDevice? Next(TimeSpan now, SoundChannel output, Func<string, bool> isChosen)
    {
        HashSet<string>? before = _present;
        foreach (string id in before ?? [])
        {
            if (!output.Devices.Any(d => d.Id == id))
            {
                _lastSeen[id] = now;
            }
        }

        _present = [.. output.Devices.Select(d => d.Id)];
        if (before is null)
        {
            return null;   // Whatever is already connected when the app starts is left alone.
        }

        return output.Devices.FirstOrDefault(d =>
            !before.Contains(d.Id) && !d.IsDefault && !d.CallQuality
            && d.Owner is string owner && isChosen(owner)
            && !(_lastSeen.TryGetValue(d.Id, out TimeSpan gone) && now - gone < BriefDropout));
    }
}
