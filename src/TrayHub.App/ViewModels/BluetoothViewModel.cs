using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TrayHub.Core;

namespace TrayHub.App.ViewModels;

public sealed partial class BluetoothRow(string key) : ObservableObject
{
    public string Key { get; } = key;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Glyph { get; set; } = "";

    /// <summary>The few words that fit on the row: a battery level, or what is happening.</summary>
    [ObservableProperty]
    public partial string Detail { get; set; } = "";

    /// <summary>The whole state, for the hover text and Narrator.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    public partial string Status { get; set; } = "";

    [ObservableProperty]
    public partial string ActionGlyph { get; set; } = Glyphs.Link;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    public partial string Action { get; set; } = "";

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    /// <summary>The list is being edited, so the row is a tick box.</summary>
    [ObservableProperty]
    public partial bool IsChoosing { get; set; }

    [ObservableProperty]
    public partial bool IsShown { get; set; }

    /// <summary>Headphones and speakers can take over the sound output when they connect.</summary>
    [ObservableProperty]
    public partial bool PlaysSound { get; set; }

    [ObservableProperty]
    public partial bool TakesOutput { get; set; }

    /// <summary>What Windows calls the device.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditLabel))]
    public partial string OriginalName { get; set; } = "";

    /// <summary>The name being typed. It is kept when editing ends.</summary>
    [ObservableProperty]
    public partial string EditedName { get; set; } = "";

    public string EditLabel => $"Name for {OriginalName}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLinked))]
    public partial bool IsConnected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLinked))]
    public partial bool CanConnect { get; set; }

    /// <summary>The link button is blue: pressing it disconnects.</summary>
    public bool IsLinked => IsConnected && CanConnect;

    public string ActionLabel => $"{Action}, {Name}, {Status}";
}

public sealed partial class BluetoothViewModel(FlyoutViewModel flyout, IBluetoothService service) : ObservableObject
{
    public ObservableCollection<BluetoothRow> Devices { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Description))]
    public partial string Summary { get; private set; } = "";

    /// <summary>For the hover text and Narrator, as the button is only an icon.</summary>
    public string Description => $"Bluetooth: {Summary}";

    [ObservableProperty]
    public partial bool IsOn { get; private set; }

    [ObservableProperty]
    public partial bool CanToggle { get; private set; }

    [ObservableProperty]
    public partial string EmptyText { get; private set; } = "";

    /// <summary>Choosing which devices the list includes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChooseLabel))]
    public partial bool IsChoosing { get; set; }

    public string ChooseLabel => IsChoosing ? "Done" : "Edit devices";

    public void Update()
    {
        BluetoothState state = service.State;
        IsOn = state.Radio == RadioStatus.On;
        CanToggle = state.Radio is RadioStatus.On or RadioStatus.Off;
        BluetoothItem[] connected = [.. state.Devices.Where(d => d.Connected && !flyout.IsHidden(d.Key))];
        Summary = state.Radio switch
        {
            RadioStatus.Missing => "Not available on this PC",
            RadioStatus.Blocked => "Turned off by this PC",
            RadioStatus.Off => "Off",
            _ => connected.Length switch { 0 => state.Devices.Any(d => d.Connected) ? "On" : "Not connected", 1 => flyout.NameFor(connected[0].Key, connected[0].Name), _ => $"{connected.Length} connected" },
        };

        // While names are being edited the order stays put, so rows do not jump about.
        BluetoothItem[] shown = !IsOn ? [] : IsChoosing
            ? [.. state.Devices]
            : [.. state.Devices.Where(d => !flyout.IsHidden(d.Key)).OrderByDescending(d => d.Connected).ThenByDescending(d => d.CanConnect)
                .ThenBy(d => flyout.NameFor(d.Key, d.Name), StringComparer.CurrentCultureIgnoreCase)];
        EmptyText = !IsOn ? $"Bluetooth: {Summary.ToLowerInvariant()}" : shown.Length > 0 ? "" : state.Devices.Count > 0 ? "All devices are hidden" : "No paired devices";
        ListSync.Apply(Devices, shown, (row, d) => row.Key == d.Key, d => new BluetoothRow(d.Key), (row, d) =>
        {
            (row.Name, row.OriginalName) = (flyout.NameFor(d.Key, d.Name), d.Name);
            (row.Glyph, row.IsConnected, row.CanConnect) = (Glyphs.For(d.Kind), d.Connected, d.CanConnect);
            if (IsChoosing && !row.IsChoosing)
            {
                row.EditedName = row.Name;
            }

            row.PlaysSound = d.CanConnect && d.Kind is DeviceKind.Headphones or DeviceKind.Speaker;
            row.TakesOutput = flyout.TakesOutput(d.Key);
            (row.IsChoosing, row.IsShown) = (IsChoosing, !flyout.IsHidden(d.Key));
            row.Action = !d.CanConnect ? "Settings" : d.Connected ? "Disconnect" : "Connect";
            row.ActionGlyph = d.CanConnect ? Glyphs.Link : Glyphs.Settings;
            if (!row.IsBusy)
            {
                row.Detail = d.Connected && d.Battery is int battery ? $"{battery}%" : "";
                row.Status = Describe(d);
            }
        });
        OnPropertyChanged(nameof(IsOn));
    }

    partial void OnIsChoosingChanged(bool value)
    {
        if (!value)
        {
            foreach (BluetoothRow row in Devices)
            {
                flyout.SetName(row.Key, row.OriginalName, row.EditedName);
            }
        }

        Update();
    }

    public async Task ToggleRadioAsync()
    {
        flyout.Report(await service.SetRadioAsync(!IsOn));
        Update();
    }

    public async Task ActAsync(BluetoothRow row)
    {
        if (!row.CanConnect)
        {
            flyout.OpenSettings(SettingsPage.Bluetooth);
            return;
        }

        flyout.ClearMessage();
        bool connect = !row.IsConnected;
        row.IsBusy = true;
        row.Detail = row.Status = connect ? "Connecting" : "Disconnecting";
        OperationResult result = await (connect ? service.ConnectAsync(row.Key) : service.DisconnectAsync(row.Key));
        row.IsBusy = false;
        Update();
        flyout.Report(result with { Message = result.Message.Replace(row.OriginalName, row.Name) });
    }

    private static string Describe(BluetoothItem d) =>
        !d.Connected ? "Not connected" : d.Battery is int battery ? $"Connected, {battery}%" : "Connected";
}
