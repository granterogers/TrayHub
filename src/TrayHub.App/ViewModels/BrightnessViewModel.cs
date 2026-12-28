using CommunityToolkit.Mvvm.ComponentModel;
using TrayHub.Core;

namespace TrayHub.App.ViewModels;

public sealed partial class BrightnessViewModel(IBrightnessService service) : ObservableObject
{
    private readonly WheelSteps _wheel = new();
    private bool _updating;
    private double _level;
    private long _setByUser = long.MinValue / 2;

    /// <summary>False when the built-in screen is off or there isn't one, for example with the lid closed.</summary>
    [ObservableProperty]
    public partial bool IsAvailable { get; private set; }

    public string LevelText => $"{Math.Round(_level)}";

    /// <summary>0 to 100. Setting it from the slider changes the screen; updates from Windows do not echo back.</summary>
    public double Level
    {
        get => _level;
        set
        {
            if (Math.Abs(value - _level) < 0.5)
            {
                return;
            }

            _level = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(LevelText));
            if (!_updating)
            {
                _setByUser = Environment.TickCount64;
                service.Set((int)Math.Round(value));
            }
        }
    }

    public void Update()
    {
        IsAvailable = service.Level is not null;

        // While the user is moving it, reports of slightly older values must not pull it back.
        if (service.Level is int level && Environment.TickCount64 - _setByUser > 800)
        {
            _updating = true;
            Level = level;
            _updating = false;
        }
    }

    public void Scroll(int wheelDelta) => Level = Math.Clamp(Level + _wheel.Add(wheelDelta), 0, 100);
}
