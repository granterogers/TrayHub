namespace TrayHub.Core;

/// <param name="Cores">Processor cores kept busy, on average over the last few minutes.</param>
public sealed record BusyApp(string Path, string Name, double Cores);

/// <summary>An app the user wants closed while power is being saved.</summary>
/// <param name="Key">From <see cref="AppLoad.KeyOf"/>.</param>
public sealed record AppToClose(string Key, string Name);

/// <summary>An app that was closed to save power, and how to start it again.</summary>
/// <param name="StoreId">What Windows calls a Store app. Those do not start from their file.</param>
public sealed record ClosedApp(string Path, string? StoreId = null);

public enum CloseOutcome
{
    Closed,
    NotRunning,

    /// <summary>It stayed, perhaps to ask about unsaved work.</summary>
    StillRunning,

    /// <summary>Left alone because it is playing or recording sound, as in a call.</summary>
    UsingSound,
}

/// <summary>Finds the apps that keep the processor busy, and closes or reopens them.</summary>
public interface IAppLoadService : IDisposable
{
    /// <summary>The busiest first. Empty until there is something to compare.</summary>
    IReadOnlyList<BusyApp> Busiest { get; }

    /// <summary>Raised on a background thread.</summary>
    event Action? Changed;

    /// <summary>Looks again. A look takes a few milliseconds.</summary>
    void Look();

    /// <summary>Asks an app to close, as a click on its X does. Forcing ends it, and loses anything unsaved.</summary>
    Task<CloseOutcome> CloseAsync(string path, bool force);

    /// <summary>Closes every running app with one of these keys, but none that is using sound. Never forces.</summary>
    Task<(IReadOnlyList<ClosedApp> Closed, IReadOnlyList<(string Key, CloseOutcome Outcome)> Left)> CloseAllAsync(IReadOnlyList<string> keys);

    /// <summary>Starts the ones that are not running, minimised and without taking over the keyboard.</summary>
    Task ReopenAsync(IReadOnlyList<ClosedApp> apps);
}
