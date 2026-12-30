namespace TrayHub.Core;

/// <param name="Cores">Processor cores kept busy, on average over the last few minutes.</param>
public sealed record BusyApp(string Path, string Name, double Cores);

/// <summary>An app the user wants closed while power is being saved.</summary>
/// <param name="Key">From <see cref="AppLoad.KeyOf"/>.</param>
public sealed record AppToClose(string Key, string Name);

/// <summary>An app that was closed to save power, and how to start it again.</summary>
/// <param name="StoreId">What Windows calls a Store app. Those do not start from their file.</param>
public sealed record ClosedApp(string Path, string? StoreId = null);

public enum AppOutcome
{
    /// <summary>Closed or paused, as asked.</summary>
    Done,
    NotRunning,

    /// <summary>It stayed, perhaps to ask about unsaved work.</summary>
    StillRunning,

    /// <summary>Left alone because it is playing or recording sound, as in a call.</summary>
    UsingSound,

    /// <summary>Left alone because its window is the one in use.</summary>
    InUse,

    /// <summary>It handles every key press or mouse movement, so pausing it would hold up the whole PC.</summary>
    HandlesInput,

    /// <summary>Windows does not allow it, or a closed one could not be opened again.</summary>
    NotPossible,
}

/// <summary>Finds the apps that keep the processor busy, and closes, reopens, pauses or wakes them.</summary>
public interface IAppLoadService : IDisposable
{
    /// <summary>The busiest first. Empty until there is something to compare.</summary>
    IReadOnlyList<BusyApp> Busiest { get; }

    /// <summary>Those paused at the moment. One wakes by itself when its window is brought up, and all do when TrayHub ends.</summary>
    IReadOnlyList<BusyApp> Paused { get; }

    /// <summary>Raised on a background thread.</summary>
    event Action? Changed;

    /// <summary>Looks again. A look takes a few milliseconds.</summary>
    void Look();

    /// <summary>Asks an app to close, as a click on its X does. Forcing ends it, and loses anything unsaved.</summary>
    Task<AppOutcome> CloseAsync(string path, bool force);

    /// <summary>Closes every running app with one of these keys, but none that is using sound. Never forces.</summary>
    Task<(IReadOnlyList<ClosedApp> Closed, IReadOnlyList<(string Key, AppOutcome Outcome)> Left)> CloseAllAsync(IReadOnlyList<string> keys);

    /// <summary>Minimises an app and stops it using the processor. It stays in memory, and loses nothing.</summary>
    Task<AppOutcome> PauseAsync(string path);

    /// <summary>Pauses every running app with one of these keys, but none that is using sound or in use.</summary>
    Task<(IReadOnlyList<string> Paused, IReadOnlyList<(string Key, AppOutcome Outcome)> Left)> PauseAllAsync(IReadOnlyList<string> keys);

    /// <summary>Lets paused apps carry on, with their windows back as they were.</summary>
    Task WakeAsync(IReadOnlyList<string> paths);

    /// <summary>At once, for when Windows is about to sign out, which a paused app would hold up.</summary>
    void WakeAll();

    /// <summary>Starts the ones that are not running, minimised and without taking over the keyboard.</summary>
    Task ReopenAsync(IReadOnlyList<ClosedApp> apps);
}
