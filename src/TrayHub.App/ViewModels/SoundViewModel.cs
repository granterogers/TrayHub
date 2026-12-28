using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TrayHub.Core;

namespace TrayHub.App.ViewModels;

public sealed partial class SoundDeviceRow(string id) : ObservableObject
{
    public string Id { get; } = id;

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpokenName))]
    public partial bool IsDefault { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    public string SpokenName => IsDefault ? $"{Name}, in use" : Name;
}

public sealed partial class SoundViewModel(FlyoutViewModel flyout, ISoundService service, SoundDirection direction) : ObservableObject
{
    private bool _updating;
    private double _volume;

    public ObservableCollection<SoundDeviceRow> Devices { get; } = [];

    public bool IsOutput => direction == SoundDirection.Output;

    public string VolumeLabel => IsOutput ? "Output volume" : "Input volume";

    public string OpenLabel => $"Choose sound {(IsOutput ? "output" : "input")}, {DeviceName}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OpenLabel))]
    public partial string DeviceName { get; private set; } = "";

    [ObservableProperty]
    public partial bool HasDevice { get; private set; }

    [ObservableProperty]
    public partial bool IsMuted { get; private set; }

    [ObservableProperty]
    public partial string Glyph { get; private set; } = Glyphs.Volume;

    public string MuteLabel => $"{(IsMuted ? "Unmute" : "Mute")} sound {(IsOutput ? "output" : "input")}";

    public string VolumeText => $"{Math.Round(_volume)}";

    /// <summary>0 to 100. Setting it from the slider changes Windows; updates from Windows do not echo back.</summary>
    public double Volume
    {
        get => _volume;
        set
        {
            if (Math.Abs(value - _volume) < 0.5)
            {
                return;
            }

            _volume = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(VolumeText));
            if (!_updating)
            {
                service.SetVolume(direction, (float)(value / 100));
            }
        }
    }

    public void Update()
    {
        _updating = true;
        SoundChannel channel = service.State[direction];
        HasDevice = channel.Default is not null;
        DeviceName = channel.Default?.Name ?? $"No sound {(IsOutput ? "output" : "input")}";
        IsMuted = channel.Muted;
        Glyph = IsOutput ? (IsMuted ? Glyphs.Mute : Glyphs.Volume) : (IsMuted ? Glyphs.MicrophoneOff : Glyphs.Microphone);
        Volume = Math.Round(channel.Volume * 100);
        ListSync.Apply(Devices, channel.Devices, (row, d) => row.Id == d.Id, d => new SoundDeviceRow(d.Id),
            (row, d) => (row.Name, row.IsDefault) = (d.Name, d.IsDefault));
        OnPropertyChanged(nameof(MuteLabel));

        // A toggle button flips itself when clicked, so always restate the real value.
        OnPropertyChanged(nameof(IsMuted));
        _updating = false;
    }

    public void ToggleMute() => service.SetMuted(direction, !IsMuted);

    public async Task ChooseAsync(SoundDeviceRow row)
    {
        if (row.IsDefault || Devices.Any(d => d.IsBusy))
        {
            return;
        }

        row.IsBusy = true;
        OperationResult result = await service.SetDefaultAsync(direction, row.Id, flyout.AlsoUseForCalls);
        row.IsBusy = false;
        flyout.Report(result);
    }
}
