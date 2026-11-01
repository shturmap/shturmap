using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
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

    // The candle's flicker (owner, 2026-11-01: "The spider and the halloween graveyard should be animated"): the glow's
    // strength over one round of 3.4 s, its changes unevenly spaced, about 2.6 a second, so that no beat shows; the carved
    // face's light wavers with it, half as deep.
    private static readonly (double Second, double Glow)[] Candle =
    [
        (0, 1), (0.38, 0.74), (0.62, 0.94), (1.05, 0.68), (1.4, 0.9), (1.78, 0.8), (2.1, 1), (2.6, 0.72), (2.95, 0.92), (3.4, 1),
    ];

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

    /// <summary>
    /// The candle inside flickers, round after round, until the storyboard is stopped: the glow and the carved face waver
    /// unevenly. On the compositor, so nothing is drawn again on the window's thread. Only the graveyard's (MapDeco).
    /// </summary>
    public Storyboard Flicker()
    {
        DoubleAnimationUsingKeyFrames Wavers(UIElement part, double depth)
        {
            var animation = new DoubleAnimationUsingKeyFrames();
            foreach (var (second, glow) in Candle)
                animation.KeyFrames.Add(new EasingDoubleKeyFrame
                {
                    KeyTime = TimeSpan.FromSeconds(second),
                    Value = 1 - depth * (1 - glow),
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                });
            Storyboard.SetTarget(animation, part);
            Storyboard.SetTargetProperty(animation, "Opacity");
            return animation;
        }
        return new Storyboard { Children = { Wavers(GlowRings, 1), Wavers(Face, 0.5) }, RepeatBehavior = RepeatBehavior.Forever };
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
