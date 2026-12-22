using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Shturmap.Core.Quests;
using Shturmap.Map;

namespace Shturmap.App.Controls;

/// <summary>The glyph for a quest type (docs/DESIGN.md §5), the same one the map draws in its markers.</summary>
public sealed partial class KindGlyph : Grid
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(ObjectiveKind), typeof(KindGlyph), new PropertyMetadata(ObjectiveKind.Trader, (d, _) => ((KindGlyph)d).KindChanged()));

    public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(
        nameof(Brush), typeof(Brush), typeof(KindGlyph), new PropertyMetadata(null, (d, _) => ((KindGlyph)d).Recolour()));

    public KindGlyph()
    {
        Width = 16;
        Height = 16;
        VerticalAlignment = VerticalAlignment.Top;
        // Its tooltip names the type in the language in use.
        SaidAgain.OnLanguage(this, Say);
    }

    public ObjectiveKind Kind
    {
        get => (ObjectiveKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public Brush? Brush
    {
        get => (Brush?)GetValue(BrushProperty);
        set => SetValue(BrushProperty, value);
    }

    // The shape is made at the first layout, of the type it has by then, and again only for another type: made at once, then
    // for its type and again as it came into the window, each glyph read its shape's markup three times.
    protected override Windows.Foundation.Size MeasureOverride(Windows.Foundation.Size availableSize)
    {
        if (_icon is null)
            Make();
        return base.MeasureOverride(availableSize);
    }

    private void KindChanged()
    {
        if (_icon is not null)
            Make();
        // In the window by now it has its tooltip, of the type before; otherwise it gets it as it comes in.
        if (IsLoaded)
            Say();
    }

    private void Say() => ToolTipService.SetToolTip(this, QuestTaxonomy.Tip(Kind));

    private void Make()
    {
        // The breath's transform goes to the new shape.
        if (_icon is not null)
            _icon.RenderTransform = null;
        Children.Clear();
        // The type's shape, fitted into 15 px by its own bounds, as the map fits it into a marker. XAML path markup
        // fills even-odd unless told otherwise; the shapes are drawn for nonzero ("F1").
        var icon = new Microsoft.UI.Xaml.Shapes.Path
        {
            Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), "F1 " + Glyphs.Path(Kind)),
            Stretch = Stretch.Uniform,
            Width = 15,
            Height = 15,
            Fill = FillBrush(),
        };
        Children.Add(icon);
        _icon = icon;
        Breathe(_scale?.ScaleX ?? 1, _opacity);
    }

    private Brush FillBrush() => Brush ?? (Brush)Application.Current.Resources["InkBrush"];

    // A new brush only recolours the shape; its tooltip stays. A highlighted row puts its glyph's brush back as it leaves
    // the window, and a tooltip set on a glyph leaving the window can throw: Shturmap closed when a task was unticked
    // (Sentry SHTURMAP-9).
    private void Recolour()
    {
        if (_icon is not null)
            _icon.Fill = FillBrush();
    }

    private Microsoft.UI.Xaml.Shapes.Path? _icon;
    private ScaleTransform? _scale;
    private double _opacity = 1;

    /// <summary>
    /// The linked highlight's breath (Linked, <see cref="Shturmap.Map.LinkedBreath"/>): the glyph at this scale about its
    /// middle and this opacity, 1 and 1 at rest. Its own opacity is left to the row's stepping back.
    /// </summary>
    internal void Breathe(double scale, double opacity)
    {
        _opacity = opacity;
        if (_icon is null)
            return;
        if (scale == 1 && opacity == 1)
        {
            _icon.RenderTransform = null;
            _icon.Opacity = 1;
            if (_scale is not null)
                _scale.ScaleX = _scale.ScaleY = 1;
            return;
        }
        _scale ??= new ScaleTransform { CenterX = 7.5, CenterY = 7.5 };
        _scale.ScaleX = _scale.ScaleY = scale;
        _icon.RenderTransform = _scale;
        _icon.Opacity = opacity;
    }
}
