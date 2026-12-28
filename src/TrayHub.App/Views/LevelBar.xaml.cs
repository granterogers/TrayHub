using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace TrayHub.App.Views;

/// <summary>The bar behind a sound slider. The colours span the part up to the handle, so red always means near the top.</summary>
public sealed partial class LevelBar : UserControl
{
    // The slider keeps its handle inside its own width. Source: SliderHorizontalThumbWidth in WinUI's generic.xaml.
    private const double Handle = 18;

    public LevelBar() => InitializeComponent();

    /// <summary>Where the slider is, from 0 to 100.</summary>
    public double Volume
    {
        get;
        set
        {
            field = value;
            Arrange();
        }
    }

    /// <summary>How loud it is right now, from 0 to 1.</summary>
    public double Level
    {
        get;
        set
        {
            field = value;
            Live.Width = Set.Width * value;
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => Arrange();

    private void Arrange()
    {
        Set.Width = Handle / 2 + Math.Max(0, ActualWidth - Handle) * Math.Clamp(Volume / 100, 0, 1);
        Colours.EndPoint = new Point(Set.Width, 0);
        Live.Width = Set.Width * Level;
    }
}
