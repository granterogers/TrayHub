using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TrayHub.Core;

namespace TrayHub.App.ViewModels;

public sealed partial class WifiRow(string ssid) : ObservableObject
{
    public string Ssid { get; } = ssid;

    public WifiNetwork Network { get; set; } = null!;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hover))]
    public partial string Name { get; set; } = ssid;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsActions))]
    public partial bool IsRenaming { get; set; }

    /// <summary>The name being typed. It is kept when renaming ends.</summary>
    [ObservableProperty]
    public partial string EditedName { get; set; } = "";

    /// <summary>A renamed network still says what it is really called.</summary>
    public string Hover => Say.Row(Name == Ssid ? Ssid : $"{Name} ({Ssid})", Status);

    public bool ShowsActions => !IsRenaming && !IsConfirmingForget;

    [ObservableProperty]
    public partial string Glyph { get; set; } = Glyphs.Wifi;

    /// <summary>The one word that fits on the row.</summary>
    [ObservableProperty]
    public partial string Detail { get; set; } = "";

    /// <summary>The whole state, for the hover text and Narrator.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hover))]
    public partial string Status { get; set; } = "";

    [ObservableProperty]
    public partial bool IsConnected { get; set; }

    [ObservableProperty]
    public partial string ActionGlyph { get; set; } = Glyphs.Link;

    [ObservableProperty]
    public partial bool IsSecured { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsActions))]
    public partial bool IsConfirmingForget { get; set; }

    [ObservableProperty]
    public partial bool NeedsPassword { get; set; }

    [ObservableProperty]
    public partial bool CanForget { get; set; }

    [ObservableProperty]
    public partial bool AutoSwitchUses { get; set; } = true;

    [ObservableProperty]
    public partial string Action { get; set; } = "";
}

public sealed partial class WifiViewModel(FlyoutViewModel flyout, IWifiService service) : ObservableObject
{
    public ObservableCollection<WifiRow> Networks { get; } = [];

    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    [ObservableProperty]
    public partial bool IsOn { get; private set; }

    [ObservableProperty]
    public partial bool CanToggle { get; private set; }

    [ObservableProperty]
    public partial bool IsScanning { get; private set; }

    [ObservableProperty]
    public partial bool IsLocationDenied { get; private set; }

    [ObservableProperty]
    public partial bool NeedsSignIn { get; private set; }

    [ObservableProperty]
    public partial string EmptyText { get; private set; } = "";

    /// <summary>The solid arcs of the icon. Empty when not connected, which leaves only the faint ones.</summary>
    [ObservableProperty]
    public partial string SignalGlyph { get; private set; } = "";

    /// <summary>For the hover text and Narrator, as the button is only an icon.</summary>
    [ObservableProperty]
    public partial string Description { get; private set; } = "Wi-Fi";

    public void Update()
    {
        WifiState state = service.State;
        IsOn = state.Radio == RadioStatus.On;
        CanToggle = state.Radio is RadioStatus.On or RadioStatus.Off;
        NeedsSignIn = IsOn && state.NeedsSignIn;
        IsScanning = IsOn && state.ListStatus == WifiListStatus.Scanning;
        IsLocationDenied = IsOn && state.ListStatus == WifiListStatus.LocationDenied;
        string? current = state.CurrentName is string name ? NameFor(name) : null;
        Summary = state.Radio switch
        {
            RadioStatus.Missing => "Not available on this PC",
            RadioStatus.Blocked => "Turned off by this PC",
            RadioStatus.Off => "Off",
            _ => current is null ? "Not connected" : state.Problem is string problem ? $"{current}, {problem}" : current,
        };

        bool connected = IsOn && state.CurrentName is not null;
        SignalGlyph = connected ? Glyphs.ForBars(state.SignalBars ?? 5) : "";
        Description = $"Wi-Fi: {Summary}{(connected && state.SignalBars is int bars ? $", {Strength(bars)} signal" : "")}";


        // The strongest come first, so the list would move about under someone typing a name.
        if (!Networks.Any(r => r.IsRenaming))
        {
            ListSync.Apply(Networks, state.Networks, (row, n) => row.Ssid == n.Ssid, n => new WifiRow(n.Ssid), Fill);
        }

        EmptyText = !IsOn ? $"Wi-Fi: {Summary.ToLowerInvariant()}"
            : Networks.Count > 0 ? ""
            : state.ListStatus switch
            {
                WifiListStatus.Ready => "No networks found",
                WifiListStatus.Failed => "Windows couldn't list networks",
                _ => "",
            };
        OnPropertyChanged(nameof(IsOn));
    }

    // The same steps as the icon in Glyphs.ForBars.
    private static string Strength(int bars) => bars switch { >= 4 => "strong", 3 => "good", 2 => "fair", _ => "weak" };

    public async Task ToggleRadioAsync()
    {
        bool turnOn = !IsOn;
        flyout.Report(await service.SetRadioAsync(turnOn));
        Update();
        if (turnOn && flyout.Page == FlyoutPage.Wifi)
        {
            await service.ScanAsync();
        }
    }

    public void Rescan() => _ = service.ScanAsync();

    public void SignIn() => flyout.Launch("http://www.msftconnecttest.com/redirect");

    /// <summary>Opens one row at a time.</summary>
    public void Expand(WifiRow row)
    {
        bool open = !row.IsExpanded;
        Collapse();
        row.IsExpanded = open;
    }

    public void Collapse()
    {
        foreach (WifiRow row in Networks.ToArray())
        {
            FinishRename(row);
            row.IsExpanded = row.IsConfirmingForget = false;
        }
    }

    public void Rename(WifiRow row)
    {
        row.EditedName = row.Name;
        row.IsRenaming = true;
    }

    /// <summary>A blank name brings the real one back. Only TrayHub uses these names; Windows keeps its own.</summary>
    public void FinishRename(WifiRow row)
    {
        if (row.IsRenaming)
        {
            flyout.SetName(AppSettings.WifiKey(row.Ssid), row.Ssid, row.EditedName);
            row.IsRenaming = false;
            Update();
        }
    }

    private string NameFor(string ssid) => flyout.NameFor(AppSettings.WifiKey(ssid), ssid);

    public async Task<bool> ActAsync(WifiRow row, string password)
    {
        WifiNetwork n = row.Network;
        if (!n.Connected && IsHandedOff(n))
        {
            flyout.OpenSettings(SettingsPage.AvailableNetworks);
            return true;
        }

        return await RunAsync(row, n.Connected ? "Disconnecting" : "Connecting", () =>
            n.Connected ? service.DisconnectAsync()
            : n.Profile is string profile ? service.ConnectSavedAsync(profile)
            : service.ConnectNewAsync(n.Ssid, n.Security, password, hidden: false));
    }

    public async Task ForgetAsync(WifiRow row)
    {
        if (row.Network.Profile is string profile)
        {
            await RunAsync(row, "Forgetting", () => service.ForgetAsync(profile));
        }
    }

    private async Task<bool> RunAsync(WifiRow row, string doing, Func<Task<OperationResult>> work)
    {
        flyout.ClearMessage();
        row.IsBusy = true;
        row.Detail = row.Status = doing;
        OperationResult result = await work();
        row.IsBusy = false;
        if (result.Succeeded)
        {
            row.IsExpanded = row.IsConfirmingForget = false;
        }

        Update();
        flyout.Report(result with { Message = result.Message.Replace(row.Ssid, row.Name) });
        return result.Succeeded;
    }

    /// <summary>Work and older networks need set-up that Windows' own list already does well.</summary>
    private static bool IsHandedOff(WifiNetwork n) => n.Profile is null && (n.Security is WifiSecurity.Enterprise or WifiSecurity.Unsupported);

    private void Fill(WifiRow row, WifiNetwork n)
    {
        row.Network = n;
        row.Name = NameFor(n.Ssid);
        row.Glyph = Glyphs.ForSignal(n.Quality);
        bool open = n.Security is WifiSecurity.Open or WifiSecurity.EnhancedOpen;
        row.IsSecured = !open && n.Quality is not null;
        row.CanForget = n.Profile is not null;
        row.AutoSwitchUses = flyout.AutoSwitchUses(n.Ssid);
        row.NeedsPassword = n.Profile is null && !open && !IsHandedOff(n);
        row.IsConnected = n.Connected;
        row.ActionGlyph = !n.Connected && IsHandedOff(n) ? Glyphs.Settings : Glyphs.Link;
        row.Action = n.Connected ? "Disconnect" : IsHandedOff(n) ? "Open Windows list" : "Connect";
        if (!row.IsBusy)
        {
            string security = n.Quality is null ? "" : open ? ", open" : ", secured";
            row.Detail = !n.Connected && n.Profile is not null ? "Saved" : "";   // A blue icon means connected.
            row.Status = (n.Connected ? "Connected" : n.Profile is not null ? "Saved" : "Not saved") + security;
        }
    }
}
