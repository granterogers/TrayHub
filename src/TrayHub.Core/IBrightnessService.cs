namespace TrayHub.Core;

/// <summary>The brightness of the PC's built-in screen.</summary>
public interface IBrightnessService : IDisposable
{
    /// <summary>0 to 100, or null when there is no built-in screen in use.</summary>
    int? Level { get; }

    /// <summary>Raised on a background thread.</summary>
    event Action? Changed;

    /// <summary>Reads the level again, for example after the keyboard's brightness keys were used.</summary>
    void Refresh();

    void Set(int level);
}
