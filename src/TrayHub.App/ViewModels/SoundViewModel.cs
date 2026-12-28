using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TrayHub.Core;

namespace TrayHub.App.ViewModels;

public sealed partial class SoundDeviceRow(string id) : ObservableObject
{
    public string Id { get; } = id;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpokenName), nameof(RenameLabel))]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SpokenName))]
    public partial bool IsDefault { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    /// <summary>The list is being edited, so the row is a tick box.</summary>
    [ObservableProperty]
    public partial bool IsChoosing { get; set; }

    [ObservableProperty]
    public partial bool IsShown { get; set; }

    /// <summary>What Windows calls the device.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditLabel))]
    public partial string OriginalName { get; set; } = "";

    /// <summary>The name being typed. It is kept when editing ends.</summary>
    [ObservableProperty]
    public partial string EditedName { get; set; } = "";

    public string EditLabel => $"Name for {OriginalName}";

    public string RenameLabel => $"Hide or rename, {Name}";

    public string SpokenName => IsDefault ? $"{Name}, in use" : Name;
}

public sealed partial class SoundViewModel(FlyoutViewModel flyout, ISoundService service, SoundDirection direction) : ObservableObject
{
    private bool _updating;
    private double _volume;
    private readonly WheelSteps _wheel = new();
    private long _setByUser = long.MinValue / 2;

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

    /// <summary>Choosing which devices the list includes.</summary>
    [ObservableProperty]
    public partial bool IsChoosing { get; set; }

    /// <summary>With every device hidden there is no row, and so no pencil, to bring them back with.</summary>
    [ObservableProperty]
    public partial bool AllHidden { get; private set; }

    [ObservableProperty]
    public partial string EmptyText { get; private set; } = "";

    public string MuteLabel => $"{(IsMuted ? "Unmute" : "Mute")} sound {(IsOutput ? "output" : "input")}";

    /// <summary>0 to 1: how loud it is right now.</summary>
    [ObservableProperty]
    public partial double Level { get; private set; }

    public void ClearLevel() => Level = 0;

    public void ShowLevel(float peak, TimeSpan passed)
    {
        double next = LevelMeter.Next(Level, LevelMeter.Scale(peak), passed);
        if ((next == 0 && Level != 0) || Math.Abs(next - Level) > 0.004)
        {
            Level = next;
        }
    }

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
                _setByUser = Environment.TickCount64;
                service.SetVolume(direction, (float)(value / 100));
            }
        }
    }

    public void Update()
    {
        _updating = true;
        SoundChannel channel = service.State[direction];
        HasDevice = channel.Default is not null;
        DeviceName = channel.Default is SoundDevice current ? flyout.NameFor(current.Id, current.Name) : $"No sound {(IsOutput ? "output" : "input")}";
        IsMuted = channel.Muted;
        Glyph = IsOutput ? (IsMuted ? Glyphs.Mute : Glyphs.Volume) : (IsMuted ? Glyphs.MicrophoneOff : Glyphs.Microphone);

        // While the user is moving it, reports of slightly older values must not pull it back.
        if (Environment.TickCount64 - _setByUser > 300)
        {
            Volume = Math.Round(channel.Volume * 100);
        }

        // While names are being edited the order stays put, so rows do not jump about.
        SoundDevice[] listed = IsChoosing
            ? [.. channel.Devices]
            : [.. channel.Devices.Where(d => !flyout.IsHidden(d.Id)).OrderBy(d => flyout.NameFor(d.Id, d.Name), StringComparer.CurrentCultureIgnoreCase)];
        AllHidden = listed.Length == 0 && channel.Devices.Count > 0;
        EmptyText = listed.Length > 0 ? "" : channel.Devices.Count > 0 ? "All devices are hidden" : "No devices";
        ListSync.Apply(Devices, listed, (row, d) => row.Id == d.Id, d => new SoundDeviceRow(d.Id),
            (row, d) =>
            {
                (row.Name, row.OriginalName, row.IsDefault) = (flyout.NameFor(d.Id, d.Name), d.Name, d.IsDefault);
                if (IsChoosing && !row.IsChoosing)
                {
                    row.EditedName = row.Name;
                }

                (row.IsChoosing, row.IsShown) = (IsChoosing, !flyout.IsHidden(d.Id));
            });
        OnPropertyChanged(nameof(MuteLabel));

        // A toggle button flips itself when clicked, so always restate the real value.
        OnPropertyChanged(nameof(IsMuted));
        _updating = false;
    }

    public void Scroll(int wheelDelta) => Volume = Math.Clamp(Volume + _wheel.Add(wheelDelta), 0, 100);

    public void ToggleMute() => service.SetMuted(direction, !IsMuted);

    partial void OnIsChoosingChanged(bool value)
    {
        if (!value)
        {
            foreach (SoundDeviceRow row in Devices)
            {
                flyout.SetName(row.Id, row.OriginalName, row.EditedName);
            }
        }

        Update();
    }

    public async Task ChooseAsync(SoundDeviceRow row)
    {
        if (row.IsDefault || Devices.Any(d => d.IsBusy))
        {
            return;
        }

        row.IsBusy = true;
        flyout.NotePick(direction);
        OperationResult result = await service.SetDefaultAsync(direction, row.Id);
        row.IsBusy = false;
        flyout.Report(result with { Message = result.Message.Replace(row.OriginalName, row.Name) });
    }
}
