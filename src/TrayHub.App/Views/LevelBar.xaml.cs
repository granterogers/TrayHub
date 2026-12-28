using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Windows.Foundation;

namespace TrayHub.App.Views;

/// <summary>The bar behind a sound slider. The colours span the part up to the handle, so red always means near the top.</summary>
public sealed partial class LevelBar : UserControl
{
    // The slider keeps its handle inside its own width. Source: SliderHorizontalThumbWidth in WinUI's generic.xaml.
    private const double Handle = 18;

    // Moving the edge of a clip is far cheaper than resizing the bar, which would lay out the page again each time.
    private readonly RectangleClip _shown;

    public LevelBar()
    {
        InitializeComponent();
        Visual live = ElementCompositionPreview.GetElementVisual(Live);
        System.Numerics.Vector2 corner = new((float)Height / 2);
        _shown = live.Compositor.CreateRectangleClip(0, 0, 0, (float)Height, corner, corner, corner, corner);
        live.Clip = _shown;
    }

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
            ShowLevel();
        }
    }

    /// <summary>The part up to the handle is dimmed only when a live level shows on top of it.</summary>
    public bool IsLive
    {
        get;
        set
        {
            field = value;
            Set.Opacity = value ? 0.35 : 1;
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => Arrange();

    private void Arrange()
    {
        Set.Width = Handle / 2 + Math.Max(0, ActualWidth - Handle) * Math.Clamp(Volume / 100, 0, 1);
        Colours.EndPoint = new Point(Set.Width, 0);
        Live.Width = Set.Width;
        ShowLevel();
    }

    private void ShowLevel() => _shown.Right = (float)(Live.Width * Level);
}
