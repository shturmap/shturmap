using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace Shturmap.App.Controls;

/// <summary>
/// The quest view's motions (docs/QUESTVIEW.md §12): two easings, out (0.2, 0.7, 0.2, 1) and in-out (0.45, 0, 0.2, 1),
/// on opacity and translation only, so nothing with text in it is ever scaled. A motion started on an element stops the
/// one it ran before and starts from what is drawn.
/// </summary>
/// <summary>An element that can be lifted while it travels (§12): the panel first in its contents and the colour of its ground.</summary>
internal interface ILiftable
{
    Microsoft.UI.Xaml.Controls.Panel LiftHost { get; }

    Windows.UI.Color LiftGround { get; }
}

internal static class QuestMotion
{
    public static readonly KeySpline Out = new() { ControlPoint1 = new(0.2, 0.7), ControlPoint2 = new(0.2, 1) };

    public static readonly KeySpline InOut = new() { ControlPoint1 = new(0.45, 0), ControlPoint2 = new(0.2, 1) };

    // The storyboard running on each element, so the next one takes over from where it is.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<UIElement, Storyboard> Running = new();

    /// <summary>The element's translation, made once and kept.</summary>
    public static TranslateTransform Shift(UIElement element)
    {
        if (element.RenderTransform is TranslateTransform shift)
            return shift;
        shift = new TranslateTransform();
        element.RenderTransform = shift;
        return shift;
    }

    /// <summary>Stops what moves the element and leaves it where it is drawn.</summary>
    public static void Stop(UIElement element)
    {
        if (!Running.TryGetValue(element, out var running))
            return;
        var shift = Shift(element);
        var (x, y, opacity) = (shift.X, shift.Y, element.Opacity);
        running.Stop();
        Running.Remove(element);
        (shift.X, shift.Y, element.Opacity) = (x, y, opacity);
    }

    /// <summary>Stops what moves the element and puts it at its own place, whole.</summary>
    public static void Settle(UIElement element)
    {
        if (Running.TryGetValue(element, out var running))
        {
            running.Stop();
            Running.Remove(element);
        }
        var shift = Shift(element);
        (shift.X, shift.Y) = (0, 0);
        element.Opacity = 1;
        if (element is ILiftable lifted)
            Drop(lifted.LiftHost);
    }

    /// <summary>
    /// Moves the element from where it is drawn to (<paramref name="x"/>, <paramref name="y"/>) and the opacity to
    /// <paramref name="opacity"/>, over <paramref name="ms"/> after <paramref name="delay"/>; null leaves a value as it is.
    /// </summary>
    public static Storyboard Run(UIElement element, double? x, double? y, double? opacity, int ms, KeySpline ease, int delay = 0, Action? done = null)
    {
        Stop(element);
        var shift = Shift(element);
        var board = new Storyboard();
        void Add(DependencyObject target, string property, double? to)
        {
            if (to is not { } value)
                return;
            var frames = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(delay) };
            frames.KeyFrames.Add(new SplineDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(ms), Value = value, KeySpline = Copy(ease) });
            Storyboard.SetTarget(frames, target);
            Storyboard.SetTargetProperty(frames, property);
            board.Children.Add(frames);
        }
        Add(shift, "X", x);
        Add(shift, "Y", y);
        Add(element, "Opacity", opacity);
        board.Completed += (_, _) =>
        {
            // The end values become the element's own, so nothing is left held by a finished storyboard.
            if (Running.TryGetValue(element, out var now) && ReferenceEquals(now, board))
            {
                Running.Remove(element);
                var (endX, endY, endOpacity) = (x ?? shift.X, y ?? shift.Y, opacity ?? element.Opacity);
                board.Stop();
                (shift.X, shift.Y, element.Opacity) = (endX, endY, endOpacity);
            }
            done?.Invoke();
        };
        Running.AddOrUpdate(element, board);
        board.Begin();
        return board;
    }

    /// <summary>A travel further than this, in DIP, casts a shadow for the travel only (§12).</summary>
    public const double ShadowBeyond = 60;

    /// <summary>
    /// A travelling row, tile or tab lifted (§12): a black shadow at 40 %, offset (0, 6 DIP), blur 10 DIP, under its contents
    /// and around it. It is drawn by a sprite of the element's own ground in a holder put first in its contents, so the
    /// contents stand over it; the travel's end takes it away (<see cref="Drop"/>), as does the next lift.
    /// </summary>
    public static void Lift(ILiftable element)
    {
        var host = element.LiftHost;
        Drop(host);
        if (host.ActualWidth <= 0 || host.ActualHeight <= 0)
            return;
        var holder = new Microsoft.UI.Xaml.Controls.Border { IsHitTestVisible = false, Tag = LiftTag };
        if (host is Microsoft.UI.Xaml.Controls.Grid grid)
        {
            Microsoft.UI.Xaml.Controls.Grid.SetRowSpan(holder, Math.Max(1, grid.RowDefinitions.Count));
            Microsoft.UI.Xaml.Controls.Grid.SetColumnSpan(holder, Math.Max(1, grid.ColumnDefinitions.Count));
            holder.Margin = new Thickness(-grid.Padding.Left, -grid.Padding.Top, -grid.Padding.Right, -grid.Padding.Bottom);
        }
        host.Children.Insert(0, holder);
        var compositor = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(host).Compositor;
        var sprite = compositor.CreateSpriteVisual();
        sprite.Size = new System.Numerics.Vector2((float)host.ActualWidth, (float)host.ActualHeight);
        sprite.Brush = compositor.CreateColorBrush(element.LiftGround);
        var shadow = compositor.CreateDropShadow();
        shadow.Color = Microsoft.UI.Colors.Black;
        shadow.Opacity = 0.4f;
        shadow.Offset = new System.Numerics.Vector3(0, 6, 0);
        shadow.BlurRadius = 10;
        sprite.Shadow = shadow;
        Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.SetElementChildVisual(holder, sprite);
    }

    /// <summary>Takes a lift's shadow away at once (an interrupted travel).</summary>
    public static void Drop(Microsoft.UI.Xaml.Controls.Panel host)
    {
        for (var i = host.Children.Count - 1; i >= 0; i--)
            if (host.Children[i] is FrameworkElement { Tag: LiftTag })
                host.Children.RemoveAt(i);
    }

    private const string LiftTag = "quest-motion-lift";

    // A key spline belongs to one key frame.
    private static KeySpline Copy(KeySpline spline) => new() { ControlPoint1 = spline.ControlPoint1, ControlPoint2 = spline.ControlPoint2 };
}
