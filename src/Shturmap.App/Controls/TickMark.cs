using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Shturmap.App.Controls;

/// <summary>
/// The box of a tick in settings and in the report's dialog, inside the toggle that also holds its words: filled amber with
/// a check while on; off, an empty box with a <c>Muted</c> edge, <c>Ink</c> with the pointer anywhere on the toggle
/// (docs/DESIGN.md §4, "Shape and spacing"; an objective's own box is <see cref="TickBox"/>).
/// </summary>
public sealed partial class TickMark : Grid
{
    public static readonly DependencyProperty OnProperty = DependencyProperty.Register(
        nameof(On), typeof(bool), typeof(TickMark), new PropertyMetadata(false, (d, _) => ((TickMark)d).Update()));

    private readonly Border _box = new() { Width = 13, Height = 13, BorderThickness = new Thickness(1) };
    private readonly FontIcon _check = new() { Glyph = char.ConvertFromUtf32(0xE73E), FontSize = 9, Foreground = Resource("GroundBrush") };
    private ToggleButton? _toggle;
    private bool _over;

    public TickMark()
    {
        VerticalAlignment = VerticalAlignment.Center;
        _box.Child = _check;
        Children.Add(_box);
        Update();
        Loaded += (_, _) =>
        {
            if (_toggle is not null)
                return;
            DependencyObject? up = this;
            while (up is not null and not ToggleButton)
                up = VisualTreeHelper.GetParent(up);
            _toggle = up as ToggleButton;
            if (_toggle is null)
                return;
            _toggle.PointerEntered += (_, _) => Over(true);
            _toggle.PointerExited += (_, _) => Over(false);
            _toggle.PointerCanceled += (_, _) => Over(false);
        };
    }

    /// <summary>Whether it is ticked.</summary>
    public bool On
    {
        get => (bool)GetValue(OnProperty);
        set => SetValue(OnProperty, value);
    }

    private static Brush Resource(string key) => (Brush)Application.Current.Resources[key];

    private void Over(bool over)
    {
        _over = over;
        Update();
    }

    private void Update()
    {
        _box.BorderBrush = Resource(On ? "AmberBrush" : _over ? "InkBrush" : "MutedBrush");
        _box.Background = On ? Resource("AmberBrush") : null;
        _check.Visibility = On ? Visibility.Visible : Visibility.Collapsed;
    }
}
