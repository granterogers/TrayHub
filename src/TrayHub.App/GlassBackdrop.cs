using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace TrayHub.App;

/// <summary>
/// Frosted glass whose strength can be set, which DesktopAcrylicBackdrop does not allow.
/// It becomes a solid colour by itself when Windows transparency is off.
/// Source: https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.composition.systembackdrops.desktopacryliccontroller
/// </summary>
internal sealed partial class GlassBackdrop : SystemBackdrop
{
    // The flyout closes as soon as it loses focus. Staying active keeps the glass from turning solid on the way out.
    private readonly SystemBackdropConfiguration _configuration = new() { IsInputActive = true };
    private DesktopAcrylicController? _controller;
    private double _opacity = 1;
    private bool _light;

    /// <param name="opacity">0 is clear glass and 1 is solid.</param>
    public void Set(double opacity, bool light, bool highContrast)
    {
        (_opacity, _light) = (opacity, light);
        _configuration.Theme = light ? SystemBackdropTheme.Light : SystemBackdropTheme.Dark;
        _configuration.IsHighContrast = highContrast;
        Apply();
    }

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(connectedTarget, xamlRoot);
        _controller = new DesktopAcrylicController();
        Apply();
        _controller.SetSystemBackdropConfiguration(_configuration);
        _controller.AddSystemBackdropTarget(connectedTarget);
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
    {
        base.OnTargetDisconnected(disconnectedTarget);
        _controller?.RemoveSystemBackdropTarget(disconnectedTarget);
        _controller?.Dispose();
        _controller = null;
    }

    private void Apply()
    {
        if (_controller is not null)
        {
            Windows.UI.Color colour = _light ? Windows.UI.Color.FromArgb(255, 0xFC, 0xFC, 0xFC) : Windows.UI.Color.FromArgb(255, 0x2C, 0x2C, 0x2C);
            _controller.TintColor = colour;
            _controller.FallbackColor = colour;
            _controller.TintOpacity = (float)_opacity;
            _controller.LuminosityOpacity = (float)_opacity;
        }
    }
}