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

    [ObservableProperty]
    public partial string Detail { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActionLabel))]
    public partial string Action { get; set; } = "";

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    public bool IsConnected { get; set; }

    public bool CanConnect { get; set; }

    public string ActionLabel => $"{Action}, {Name}";
}

public sealed partial class BluetoothViewModel(FlyoutViewModel flyout, IBluetoothService service) : ObservableObject
{
    public ObservableCollection<BluetoothRow> Devices { get; } = [];

    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    [ObservableProperty]
    public partial bool IsOn { get; private set; }

    [ObservableProperty]
    public partial bool CanToggle { get; private set; }

    [ObservableProperty]
    public partial string EmptyText { get; private set; } = "";

    public void Update()
    {
        BluetoothState state = service.State;
        IsOn = state.Radio == RadioStatus.On;
        CanToggle = state.Radio is RadioStatus.On or RadioStatus.Off;
        BluetoothItem[] connected = [.. state.Devices.Where(d => d.Connected)];
        Summary = state.Radio switch
        {
            RadioStatus.Missing => "Not available on this PC",
            RadioStatus.Blocked => "Turned off by this PC",
            RadioStatus.Off => "Off",
            _ => connected.Length switch { 0 => "Not connected", 1 => connected[0].Name, _ => $"{connected.Length} connected" },
        };

        IReadOnlyList<BluetoothItem> shown = IsOn ? state.Devices : [];
        EmptyText = !IsOn ? $"Bluetooth: {Summary.ToLowerInvariant()}" : shown.Count == 0 ? "No paired devices" : "";
        ListSync.Apply(Devices, shown, (row, d) => row.Key == d.Key, d => new BluetoothRow(d.Key), (row, d) =>
        {
            (row.Name, row.Glyph, row.IsConnected, row.CanConnect) = (d.Name, Glyphs.For(d.Kind), d.Connected, d.CanConnect);
            row.Action = !d.CanConnect ? "Settings" : d.Connected ? "Disconnect" : "Connect";
            if (!row.IsBusy)
            {
                row.Detail = Describe(d);
            }
        });
        OnPropertyChanged(nameof(IsOn));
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
        row.Detail = connect ? "Connecting" : "Disconnecting";
        OperationResult result = await (connect ? service.ConnectAsync(row.Key) : service.DisconnectAsync(row.Key));
        row.IsBusy = false;
        Update();
        flyout.Report(result);
    }

    private static string Describe(BluetoothItem d) =>
        !d.Connected ? "Not connected" : d.Battery is int battery ? $"Connected, {battery}%" : "Connected";
}
