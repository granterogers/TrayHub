using Microsoft.UI.Xaml;

namespace TrayHub.App.ViewModels;

/// <summary>Small functions for bindings.</summary>
public static class Say
{
    /// <summary>A control's spoken name: what it is, then its state.</summary>
    public static string Row(string name, string detail) => detail.Length > 0 ? $"{name}, {detail}" : name;

    public static string Tile(string description, bool open) => open ? $"{description}, open" : description;

    public static Style TileStyle(bool on) => (Style)Application.Current.Resources[on ? "AccentButtonStyle" : "DefaultButtonStyle"];

    // Functions must return Visibility themselves; only plain bool properties are converted for you.
    public static Visibility ShowIfAny(string text) => text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility ShowUnless(bool value) => value ? Visibility.Collapsed : Visibility.Visible;

    public static string OnOff(string name, bool on) => $"{name}, {(on ? "on" : "off")}";

    public static bool Not(bool value) => !value;
}
