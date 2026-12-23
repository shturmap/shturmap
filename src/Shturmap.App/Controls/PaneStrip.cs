using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace Shturmap.App.Controls;

/// <summary>
/// The strip a closed quest pane leaves at the right edge (docs/QUESTVIEW.md §15, *The strip*; owner, 2026-12-22): 18 DIP on
/// <c>Panel</c> behind the splitter's 1 DIP <c>Line</c> rule, a chevron where the pane's × stands, and under it the pane's
/// name set upright; in a window narrower than 1100 DIP one line along the bottom edge. A click anywhere on it opens the
/// pane.
/// </summary>
public sealed partial class PaneStrip : Button
{
    private readonly Border _ground = new() { MinWidth = 18, MinHeight = 18 };
    private readonly StackPanel _parts = new();
    private readonly FontIcon _chevron = new() { FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Upright _upright = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock _words;
    // The keyboard's focus ring, inside: the window's edge is right beside the strip, and the system's isn't drawn there.
    private readonly Border _ring = new()
    {
        BorderBrush = (Brush)Application.Current.Resources["SystemControlFocusVisualPrimaryBrush"],
        BorderThickness = new Thickness(2),
        Child = new Border { BorderBrush = (Brush)Application.Current.Resources["GroundBrush"], BorderThickness = new Thickness(1) },
        IsHitTestVisible = false,
        Visibility = Visibility.Collapsed,
    };
    private bool _lying;
    private bool _over;

    public PaneStrip()
    {
        Style = (Style)Application.Current.Resources["BareRowButton"];
        _words = new TextBlock
        {
            Style = (Style)Application.Current.Resources["EyebrowText"],
            Margin = new Thickness(0),
            TextWrapping = TextWrapping.NoWrap,
        };
        _upright.Children.Add(_words);
        _parts.Children.Add(_chevron);
        _parts.Children.Add(_upright);
        var all = new Grid();
        all.Children.Add(_parts);
        all.Children.Add(_ring);
        _ground.Child = all;
        Content = _ground;
        UseSystemFocusVisuals = false;
        GotFocus += (_, _) => _ring.Visibility = FocusState == FocusState.Keyboard ? Visibility.Visible : Visibility.Collapsed;
        LostFocus += (_, _) => _ring.Visibility = Visibility.Collapsed;
        Say();
        AutomationProperties.SetAccessibilityView(_chevron, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        PointerEntered += (_, _) => Over(true);
        PointerExited += (_, _) => Over(false);
        PointerCanceled += (_, _) => Over(false);
        Lay();
        Paint();
    }

    /// <summary>Its words, in the language in use.</summary>
    public void Say()
    {
        _words.Text = Caps.Of(ViewTexts.PaneName);
        AutomationProperties.SetName(this, ViewTexts.PaneName);
    }

    /// <summary>Whether it lies along the bottom edge.</summary>
    public bool Lying
    {
        get => _lying;
        set
        {
            if (_lying == value)
                return;
            _lying = value;
            Lay();
        }
    }

    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];

    /// <summary>As the pointer's coming onto it or leaving it makes it look.</summary>
    internal void Over(bool over)
    {
        _over = over;
        Paint();
    }

    private void Paint()
    {
        _ground.Background = Res(_over ? "RaisedBrush" : "CardBrush");
        _ground.BorderBrush = Res(_over ? "LineStrongBrush" : "LineBrush");
        _chevron.Foreground = Res("InkBrush");
        _words.Foreground = Res(_over ? "InkBrush" : "MutedOnMarkBrush");
    }

    private void Lay()
    {
        HorizontalAlignment = _lying ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
        VerticalAlignment = _lying ? VerticalAlignment.Bottom : VerticalAlignment.Stretch;
        _ground.BorderThickness = _lying ? new Thickness(0, 1, 0, 0) : new Thickness(1, 0, 0, 0);
        // It opens to where the pane will stand: ‹ from the right edge, ︿ from the bottom one.
        _chevron.Glyph = char.ConvertFromUtf32(_lying ? 0xE70E : 0xE76B);
        _upright.On = !_lying;
        _parts.Orientation = _lying ? Orientation.Horizontal : Orientation.Vertical;
        _parts.Spacing = _lying ? 8 : 0;
        _parts.Margin = _lying ? new Thickness(14, 5, 14, 5) : new Thickness(0);
        _chevron.Margin = _lying ? new Thickness(0) : new Thickness(0, 16, 0, 12);
    }

    // Its one child turned a quarter to the right while on, taking the room it then covers: a render transform takes none.
    private sealed partial class Upright : Panel
    {
        private bool _on;

        public bool On
        {
            get => _on;
            set
            {
                _on = value;
                InvalidateMeasure();
            }
        }

        protected override Size MeasureOverride(Size room)
        {
            var child = Children[0];
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var size = child.DesiredSize;
            return _on ? new Size(size.Height, size.Width) : size;
        }

        protected override Size ArrangeOverride(Size room)
        {
            var child = Children[0];
            var size = child.DesiredSize;
            child.RenderTransform = _on ? new RotateTransform { Angle = 90 } : null;
            // Turned about its own top left, its text runs down at the left of that point. Capitals have nothing below their
            // line, an eighth of its height: without that they stand in the middle.
            child.Arrange(new Rect(new Point(_on ? size.Height * 0.875 : 0, 0), size));
            return room;
        }
    }
}
