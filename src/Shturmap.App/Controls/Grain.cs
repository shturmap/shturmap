using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Shturmap.App.Rules;

namespace Shturmap.App.Controls;

/// <summary>Whether the window's grounds carry their grain and the worn sign: not in a Windows contrast theme.</summary>
internal static class Atmosphere
{
    private static ThemeSettings? _theme;

    public static event Action? Changed;

    public static bool Shown(XamlRoot root)
    {
        if (_theme is null)
        {
            _theme = ThemeSettings.CreateForWindowId(root.ContentIslandEnvironment.AppWindowId);
            _theme.Changed += (_, _) => Changed?.Invoke();
        }
        return !_theme.HighContrast;
    }
}

/// <summary>
/// The film grain on a ground of the window (docs/DESIGN.md §4, *Grain and the worn sign*; owner, 2026-12-22): the first child
/// of the panel whose ground it lies on, so everything else stands over it. One square of <see cref="FilmGrain"/> for all of
/// them, a dot one pixel of the screen at any scaling, laid side by side. It is still, takes no pointer and no room, and is
/// nothing to a screen reader.
/// </summary>
public sealed partial class Grain : Panel
{
    private static readonly Dictionary<int, WriteableBitmap> Squares = [];
    private static sbyte[]? _dots;
    private readonly RectangleGeometry _clip = new();
    private XamlRoot? _root;
    private double _scale;

    public Grain()
    {
        IsHitTestVisible = false;
        Clip = _clip;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        Loaded += (_, _) =>
        {
            Atmosphere.Changed += Lay;
            _root = XamlRoot;
            _root.Changed += OnRootChanged;
            Lay();
        };
        Unloaded += (_, _) =>
        {
            Atmosphere.Changed -= Lay;
            if (_root is not null)
                _root.Changed -= OnRootChanged;
            _root = null;
        };
    }

    /// <summary>The level of 255 of the ground it lies on.</summary>
    public int Ground { get; set; } = 16;

    private void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs e)
    {
        if (sender.RasterizationScale != _scale)
            Lay();
    }

    private void Lay()
    {
        if (_root is not { } root)
            return;
        _scale = root.RasterizationScale;
        Visibility = Atmosphere.Shown(root) ? Visibility.Visible : Visibility.Collapsed;
        InvalidateArrange();
    }

    protected override Windows.Foundation.Size MeasureOverride(Windows.Foundation.Size availableSize) => new(0, 0);

    protected override Windows.Foundation.Size ArrangeOverride(Windows.Foundation.Size finalSize)
    {
        _clip.Rect = new(0, 0, finalSize.Width, finalSize.Height);
        if (_scale <= 0)
            return finalSize;
        var side = FilmGrain.Side / _scale;
        var across = (int)Math.Ceiling(finalSize.Width / side);
        var count = across * (int)Math.Ceiling(finalSize.Height / side);
        while (Children.Count < count)
            Children.Add(new Image { Source = Square(Ground), Stretch = Stretch.Fill });
        for (var i = 0; i < Children.Count; i++)
        {
            Children[i].Measure(new(side, side));
            Children[i].Arrange(i < count ? new(i % across * side, i / across * side, side, side) : new(0, 0, 0, 0));
        }
        return finalSize;
    }

    private static WriteableBitmap Square(int ground)
    {
        if (Squares.TryGetValue(ground, out var square))
            return square;
        square = new WriteableBitmap(FilmGrain.Side, FilmGrain.Side);
        using (var stream = square.PixelBuffer.AsStream())
            stream.Write(FilmGrain.Pixels(_dots ??= FilmGrain.Dots(), ground), 0, FilmGrain.Side * FilmGrain.Side * 4);
        return Squares[ground] = square;
    }
}
