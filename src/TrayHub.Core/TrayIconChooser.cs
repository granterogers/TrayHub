namespace TrayHub.Core;

/// <summary>
/// Unplugging brings up the battery icon, as that is when it matters. It lasts until the PC is plugged in again or the
/// user picks an icon, and never changes the saved choice.
/// </summary>
public sealed class TrayIconChooser
{
    private bool _unplugged;

    public TrayIconKind Shown(TrayIconKind saved) => _unplugged ? TrayIconKind.Battery : saved;

    /// <summary>Call only when the power source changes, not at the start, so that starting on battery changes nothing.</summary>
    public void PowerChanged(bool pluggedIn) => _unplugged = !pluggedIn;

    public void Picked() => _unplugged = false;
}
