using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Shturmap.App.Controls;

/// <summary>
/// Halloween's pumpkin: in the status bar, beside the input lights, and smaller in the graveyard at the map's foot
/// (MapDeco). Only made in the season (MainWindow.HalloweenDeco).
/// </summary>
public sealed partial class Lantern : UserControl
{
    // The glow is rings of the pumpkin's colour, each adding a little towards the middle: about the panel's radial glow at
    // 32 % in the middle, and unlike a composition brush a snapshot's render draws them.
    private const int Rings = 8;
    private const byte RingAlpha = 0x0C;

    public Lantern()
    {
        InitializeComponent();
        Glow(22);
    }

    /// <summary>The pumpkin's size, 1 for about 26 DIP wide, and its glow's radius.</summary>
    public void Set(double size, double glow)
    {
        Size.ScaleX = Size.ScaleY = size;
        Glow(glow);
    }

    private void Glow(double radius)
    {
        GlowRings.Children.Clear();
        var pumpkin = (Windows.UI.Color)Application.Current.Resources["PumpkinColor"];
        var brush = new SolidColorBrush(Windows.UI.Color.FromArgb(RingAlpha, pumpkin.R, pumpkin.G, pumpkin.B));
        for (var ring = 0; ring < Rings; ring++)
        {
            var r = radius * (Rings - ring) / Rings;
            var circle = new Ellipse { Width = 2 * r, Height = 2 * r, Fill = brush };
            Canvas.SetLeft(circle, -r);
            Canvas.SetTop(circle, -r);
            GlowRings.Children.Add(circle);
        }
    }
}
