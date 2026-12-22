using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Shturmap.App.Controls;

/// <summary>
/// The highlighter that marks a quest for the raid (docs/QUESTVIEW.md §15, *Marking*), on the row's marker and on Mark for
/// raid: a slanted pen over the line it draws, in outline, and filled with a thicker line once marked. Our own drawing, in
/// a 20 × 20 box shown 18 wide; Windows' "Highlight" glyph, whose pen stands upright, looked like a bucket at this size.
/// </summary>
public sealed partial class MarkerGlyph : Grid
{
    private const double Side = 18, Box = 20;

    private readonly Path _pen = new()
    {
        Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), "M12.6,2.8 L17.2,7.4 L10.2,14 L6.4,14 L5.9,13.5 L5.9,9.7 Z"),
        StrokeThickness = 1.5,
        StrokeLineJoin = PenLineJoin.Round,
    };
    private readonly Line _line = new() { X1 = 3, X2 = 17, Y1 = 17.5, Y2 = 17.5 };

    public MarkerGlyph()
    {
        Width = Height = Side;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        var canvas = new Canvas { RenderTransform = new ScaleTransform { ScaleX = Side / Box, ScaleY = Side / Box } };
        canvas.Children.Add(_pen);
        canvas.Children.Add(_line);
        Children.Add(canvas);
    }

    public void Show(Brush brush, bool marked)
    {
        _pen.Stroke = _line.Stroke = brush;
        _pen.Fill = marked ? brush : null;
        _line.StrokeThickness = marked ? 2.6 : 1.5;
    }
}
