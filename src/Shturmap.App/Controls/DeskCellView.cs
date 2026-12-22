using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.App.Rules;
using Shturmap.Core.Desk;
using Shturmap.Data.Images;
using Windows.Foundation;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Shturmap.App.Controls;

/// <summary>
/// One cell of the stash desk (docs/DESIGN.md §4, *The cell*, B1): the game's layout, with the price where the game
/// prints the short name. The item's art from the catalogue (tarkov.dev's grid image at the footprint read, turned where
/// the cell is; a slot's item icon), at half strength for a cell that fits several items; the ink tint over it by value
/// per slot (the grid images bring the game's own ground, so the tint can't lie behind the art); a dark band across the
/// top where the grid image prints the short name, the figure on it at the right after its source; the keep notch and
/// the "?" plate at the upper left; the count or condition at the lower right and the change at the lower left, each on
/// a dark plate. Marks and their room: <see cref="DeskCells.Of"/>. Step C (2026-10-19): a click copies the cell's list
/// price (its frame flashes gold once and its figure decodes), a right-click pins its card in the rail, and a pinned cell
/// carries the pin's tab on its top edge. Without a board (the in-raid glance's plate, <see cref="GlancePlate"/>) the cell
/// is a picture alone: nothing points at it, clicks or pins it (no click in a raid, principle 1).
/// </summary>
public sealed partial class DeskCellView : Grid
{
    private readonly DeskBoard? _board;

    /// <param name="board">The desk the cell stands on, which its pointer, click and right-click go to; null for a cell
    /// nothing operates (the in-raid glance's plate).</param>
    /// <param name="inset">How far it stands in from its place: a grid of several compartments sets them apart
    /// (<see cref="DeskPageRules.Inset"/>).</param>
    /// <param name="box">A slot's box on the desk (owner, 2026-10-25: LOADOUT as the game's slot grid, a container's slot
    /// beside its grid): the cell drawn at the box's size, its art the item's grid image as the game shows it; without, a
    /// grid's cell at its footprint or a strip's slot (<see cref="DeskCells.Width"/>).</param>
    /// <param name="outline">An item's outline while a screenshot is read (<see cref="DeskReadingRules.OutlineFill"/>): a
    /// frame of the screenshot's with no item read in it yet, in its own still look.</param>
    public DeskCellView(DeskRegion region, DeskCellSheet sheet, double size, DeskBoard? board, Thickness inset = default, Windows.Foundation.Size? box = null,
        bool outline = false)
    {
        Region = region;
        Sheet = sheet;
        Size = size;
        Outline = outline;
        _board = board;
        var cell = sheet.Cell;
        Width = (box?.Width ?? DeskCells.Width(cell, size)) - inset.Left - inset.Right;
        Height = (box?.Height ?? DeskCells.Height(cell, size)) - inset.Top - inset.Bottom;
        // The marks' room by the size the window's text size draws them at (QA pass of 2026-10-19, F6).
        Marks = DeskCells.Of(sheet, size, TextScale.Drawn, inset.Left + inset.Right, box?.Width);
        Background = new SolidColorBrush(Colors.Transparent);

        Children.Add(new Border
        {
            Background = DeskBoard.Brush(outline ? DeskReadingRules.OutlineFill : "CellBrush"),
            BorderBrush = DeskBoard.Brush(outline ? DeskReadingRules.OutlineFrame : "LineStrongBrush"),
            BorderThickness = new Thickness(1),
        });
        var art = cell.ItemId ?? cell.Ids.FirstOrDefault();
        if (art is not null)
        {
            var canvas = new Canvas { IsHitTestVisible = false, Opacity = Marks.ArtOpacity };
            Children.Add(canvas);
            // A slot's box shows the item as the game's box does, its grid image (a weapon's wide); a strip's slot its icon.
            // A gun's is its default preset's, the gun assembled (§3, "Trader portraits and item icons").
            Load(canvas, sheet.PictureId is { } picture ? [picture, art] : [art], slot: cell.IsSlot);
        }
        if (Marks.Tint > 0)
            Children.Add(new Border { Background = Ink(Marks.Tint), Margin = new Thickness(1), IsHitTestVisible = false });
        if (art is not null || Marks.Figure is not null)
        {
            // Where the grid image prints the short name: the figure stands here, on the ground's dark.
            Children.Add(new Rectangle
            {
                Fill = Ground(0.88), Height = Band, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(1, 1, 1, 0), IsHitTestVisible = false,
            });
        }
        if (Marks.Notch != DeskNotch.None)
            Children.Add(Notch(Marks.Notch, DeskCells.NotchAt(size)));
        if (Marks.Plate)
            Children.Add(Plate(Marks.PlateLow ? 2 : Marks.Notch != DeskNotch.None ? DeskCells.NotchAt(size) + 2 : 2, Marks.PlateLow, size));
        if (Marks.Figure is { } figure)
            Children.Add(Figure(FigureRow(figure)));
        if (Marks.Count is { } count)
            Children.Add(Figure(Corner(count, HorizontalAlignment.Right)));
        if (Marks.Change is { } change)
            Children.Add(Figure(Corner(change, HorizontalAlignment.Left)));
        // The linked highlight: gold at 18 % over the cell while its window's head is pointed at (DeskBoard).
        Light = new Border { Background = DeskBoard.Brush("LinkBrush"), BorderBrush = DeskBoard.Brush("AmberBrush"), BorderThickness = new Thickness(1), Opacity = 0, IsHitTestVisible = false };
        Children.Add(Light);
        // A pinned cell: the pin's tab, a short amber bar on its top edge ("Visual language", *One symbol, one meaning*).
        PinMark = new Rectangle
        {
            Fill = DeskBoard.Brush("AmberBrush"), Height = 3, Width = Math.Min(16, Math.Max(8, Width * 0.4)), HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Visibility = Visibility.Collapsed,
        };
        Children.Add(PinMark);
        // The copy's flash: the frame in gold, once (DeskBoard.Flash).
        FlashFrame = new Border { BorderBrush = DeskBoard.Brush("AmberBrush"), BorderThickness = new Thickness(2), Opacity = 0, IsHitTestVisible = false };
        Children.Add(FlashFrame);
        if (_board is not { } desk)
        {
            IsHitTestVisible = false;
            return;
        }
        PointerEntered += (_, _) => desk.OnCellEntered(this);
        Tapped += (_, e) =>
        {
            e.Handled = true;
            desk.OnCellClicked(this);
        };
        RightTapped += (_, e) =>
        {
            e.Handled = true;
            desk.OnCellPinned(this);
        };
    }

    /// <summary>The pin's tab on the cell's top edge: its card is pinned in the rail.</summary>
    public Rectangle PinMark { get; }

    /// <summary>An item's outline while a screenshot is read: no item read in it yet (its look, and the sweep over it).</summary>
    public bool Outline { get; }

    /// <summary>The gold frame a copy flashes once.</summary>
    public Border FlashFrame { get; }

    /// <summary>The figure's number, for the copy's decode; null where the cell shows no figure.</summary>
    public TextBlock? FigureBlock { get; private set; }

    /// <summary>The figure's number as shown, without its "~".</summary>
    public string? FigureNumber { get; private set; }

    // The figure, the count and the change: hidden while the cell's region steps back (Hushed).
    private readonly List<FrameworkElement> _figures = [];
    private bool _hushed;

    private FrameworkElement Figure(FrameworkElement figure)
    {
        _figures.Add(figure);
        return figure;
    }

    /// <summary>The cell's figures not shown, its region stepped back (owner, 2026-10-27, D1 B: "no figures, faint"); shown
    /// again while the region is pointed at. Its art, notch and pin stay.</summary>
    public bool Hushed
    {
        get => _hushed;
        set
        {
            _hushed = value;
            foreach (var figure in _figures)
                figure.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Marks the cell as pinned or not.</summary>
    public bool Pinned
    {
        get => PinMark.Visibility == Visibility.Visible;
        set => PinMark.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    public DeskRegion Region { get; }

    public DeskCellSheet Sheet { get; }

    /// <summary>The cell's place on the page.</summary>
    public DeskCellKey Key => DeskCellKey.Of(Region, Sheet.Cell);

    /// <summary>The page's cell size, 40 to 80 DIP (<see cref="DeskPageRules.Sizes"/>).</summary>
    public double Size { get; }

    public DeskCellMarks Marks { get; }

    /// <summary>The gold over the cell while its window is pointed at.</summary>
    public Border Light { get; }

    // The band's height: the figure's line, taller where the window's text size draws the figure larger.
    internal double Band => Math.Max(Size >= DeskCells.Large ? 16 : 13.5, Math.Ceiling(TextScale.Drawn(Marks.FigureSize) + 3));

    private FrameworkElement FigureRow(string figure)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 1, 3, 0),
            Height = Band,
            IsHitTestVisible = false,
        };
        switch (Marks.Source)
        {
            case DeskSourceMark.Portrait:
                row.Children.Add(new Picture { TraderId = Marks.TraderId, Size = DeskCells.PortraitAt(Size), VerticalAlignment = VerticalAlignment.Center });
                break;
            case DeskSourceMark.Flea or DeskSourceMark.Trader:
                row.Children.Add(new FontIcon
                {
                    // The flea's price tag, a trader's person ("Visual language", "One symbol, one meaning").
                    Glyph = char.ConvertFromUtf32(Marks.Source == DeskSourceMark.Flea ? 0xE8EC : 0xE77B),
                    FontFamily = new FontFamily("Segoe Fluent Icons"),
                    FontSize = DeskCells.GlyphAt(Size),
                    Foreground = DeskBoard.Brush("MutedBrush"),
                    VerticalAlignment = VerticalAlignment.Center,
                });
                break;
        }
        TextBlock Words() => new()
        {
            FontSize = Marks.FigureSize,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontStretch = Windows.UI.Text.FontStretch.SemiCondensed,
            Foreground = DeskBoard.Brush("InkBrush"),
            VerticalAlignment = VerticalAlignment.Center,
            // One line as tall as the band: Segoe UI's "~" would raise it past the band.
            LineHeight = Band - 1,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        };
        // "~" in Segoe UI's fuller wave: Bahnschrift's, at the figure's 10.5 px, reads as a minus. The number stands apart,
        // so a copy's decode runs through it alone.
        var group = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (figure.StartsWith('~'))
        {
            var wave = Words();
            wave.FontFamily = new FontFamily("Segoe UI");
            wave.FontWeight = Microsoft.UI.Text.FontWeights.Bold;
            wave.Text = "~";
            group.Children.Add(wave);
            figure = figure[1..];
        }
        var words = Words();
        words.Text = figure;
        group.Children.Add(words);
        row.Children.Add(group);
        FigureBlock = words;
        FigureNumber = figure;
        return row;
    }

    // The count or condition, and the change: small, in ink, each on a plate of the ground's dark at its corner.
    private FrameworkElement Corner(string text, HorizontalAlignment side) => new Border
    {
        Background = Ground(0.7),
        Padding = new Thickness(2, 0, 2, 0),
        Margin = new Thickness(1),
        HorizontalAlignment = side,
        VerticalAlignment = VerticalAlignment.Bottom,
        IsHitTestVisible = false,
        Child = new TextBlock
        {
            Text = text,
            FontSize = DeskCells.SmallSizeAt(Size),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontStretch = Windows.UI.Text.FontStretch.SemiCondensed,
            Foreground = DeskBoard.Brush("InkBrush"),
        },
    };

    // The keep notch, 11 DIP at the upper left: a filled corner triangle (now; in ink for a hideout module), an open
    // one (next), a corner bracket (later).
    private static FrameworkElement Notch(DeskNotch notch, double s)
    {
        var figure = new PathFigure { StartPoint = notch == DeskNotch.Later ? new Point(0.75, s) : new Point(0.75, 0.75) };
        if (notch == DeskNotch.Later)
        {
            figure.Segments.Add(new LineSegment { Point = new Point(0.75, 0.75) });
            figure.Segments.Add(new LineSegment { Point = new Point(s, 0.75) });
        }
        else
        {
            figure.Segments.Add(new LineSegment { Point = new Point(s, 0.75) });
            figure.Segments.Add(new LineSegment { Point = new Point(0.75, s) });
            figure.IsClosed = true;
        }
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        var colour = DeskBoard.Brush(notch == DeskNotch.Hideout ? "InkBrush" : "AmberBrush");
        var filled = notch is DeskNotch.Now or DeskNotch.Hideout;
        return new Path
        {
            Data = geometry,
            Fill = filled ? colour : null,
            Stroke = colour,
            StrokeThickness = filled ? 0.5 : 1.5,
            Margin = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
        };
    }

    // The "?" plate: the small dark plate with a gold hairline, "one of N items" (as the map's "maybe here").
    private static FrameworkElement Plate(double left, bool low, double cell) => new Border
    {
        Width = DeskCells.PlateAt(cell),
        Height = DeskCells.PlateAt(cell),
        Margin = low ? new Thickness(left, 0, 0, 2) : new Thickness(left, 2, 0, 0),
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = low ? VerticalAlignment.Bottom : VerticalAlignment.Top,
        Background = DeskBoard.Brush("GroundBrush"),
        BorderBrush = DeskBoard.Brush("AmberBrush"),
        BorderThickness = new Thickness(1),
        IsHitTestVisible = false,
        Child = new TextBlock
        {
            Text = "?",
            FontSize = 9 + (DeskCells.PlateAt(cell) - DeskCells.PlateWidth) * 0.75,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = DeskBoard.Brush("AmberBrush"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            LineHeight = 10,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        },
    };

    // The art: the grid image, placed so the short name it prints never shows, or the icon where that rule says so
    // (DeskCells.Art): of the first of the ids whose grid image can be had, else the first icon, fitted; with none, the cell
    // stays its ground. A slot in the in-raid glance's strip had the square icon until 2026-12-22, a rifle a sliver in it.
    private async void Load(Canvas canvas, IReadOnlyList<string> ids, bool slot)
    {
        if (Picture.Art() is not { } art)
            return;
        try
        {
            string? path = null;
            var pictured = "";
            var kindOf = ArtKind.Item;
            foreach (var kind in new[] { ArtKind.Grid, ArtKind.Item })
            {
                foreach (var id in ids)
                {
                    if (path is null && (path = art.Cached(kind, id) ?? await art.GetAsync(kind, id)) is not null)
                        (kindOf, pictured) = (kind, id);
                }
            }
            if (path is null)
                return;
            var w = Width - 2;
            var h = Height - 2;
            // By the file's own size (the bitmap's, decoded smaller, comes later and says less); null: the icon instead.
            var place = kindOf == ArtKind.Grid && PngSize(path) is var (pixelWidth, pixelHeight) ? DeskCells.Art(w, h, Band, pixelWidth, pixelHeight, slot) : null;
            if (kindOf == ArtKind.Grid && place is null)
                path = art.Cached(ArtKind.Item, pictured) ?? await art.GetAsync(ArtKind.Item, pictured) ?? path;
            var scale = XamlRoot?.RasterizationScale ?? 1.5;
            var width = (int)Math.Ceiling(Math.Max(w, h) * scale);
            // On the desk, the bitmap the page already has for the file (DeskBoard.ArtOf): a page built again draws the
            // picture in its first frame, so new prices don't make it blink.
            var bitmap = _board?.ArtOf(path, width) ?? new BitmapImage(new Uri(path)) { DecodePixelWidth = width };
            var image = new Image { Source = bitmap, Stretch = Stretch.Uniform, Width = w, Height = h };
            Canvas.SetLeft(image, 1);
            Canvas.SetTop(image, 1);
            // In a grid's cell an image drawn without its name's strip leaves room at its sides: the image's own ground and frame
            // go on over the cell there, as the game draws the item's (UI QA pass, 2026-12-22: a graphics card turned a quarter
            // stood between two grey strips), and its own frame isn't drawn inside.
            var ground = place is { Cut: > 0 } && !slot ? GroundOf(path) : null;
            if (ground is var (fill, line))
            {
                var under = new Rectangle { Width = w, Height = h, Fill = new SolidColorBrush(fill), Stroke = new SolidColorBrush(line), StrokeThickness = 1 };
                Canvas.SetLeft(under, 1);
                Canvas.SetTop(under, 1);
                canvas.Children.Add(under);
            }
            if (place is not null)
            {
                (image.Width, image.Height) = (place.Width, place.Height);
                Canvas.SetLeft(image, 1 + place.Left);
                Canvas.SetTop(image, 1 + place.Top);
                if (place.Cut > 0)
                {
                    var frame = ground is null ? 0 : place.FramePixel;
                    image.Clip = new RectangleGeometry
                    {
                        Rect = new Rect(frame, place.Cut, Math.Max(0, place.Width - 2 * frame), Math.Max(0, place.Height - place.Cut - frame)),
                    };
                }
                if (place.Turned)
                {
                    image.RenderTransformOrigin = new Point(0.5, 0.5);
                    image.RenderTransform = new RotateTransform { Angle = 90 };
                }
            }
            canvas.Children.Add(image);
        }
        catch (Exception e)
        {
            Shturmap.Session.AppLog.Debug("Desk cell art failed: " + e.Message);
        }
    }

    // A grid image's ground and its frame's colour, by file: the middle colour down its two sides under the name, inside the
    // frame, where the game leaves its ground bare; null where the file can't be read.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (Windows.UI.Color Ground, Windows.UI.Color Frame)?> Grounds = new();

    private static (Windows.UI.Color Ground, Windows.UI.Color Frame)? GroundOf(string path) => Grounds.GetOrAdd(path, static file =>
    {
        using var image = SkiaSharp.SKBitmap.Decode(file);
        if (image is null || image.Width < 8 || image.Height <= DeskCells.NameRows + 4)
            return null;
        var sides = Enumerable.Range(DeskCells.NameRows, image.Height - DeskCells.NameRows - 2)
            .SelectMany(y => new[] { image.GetPixel(2, y), image.GetPixel(image.Width - 3, y) }).ToList();
        byte Middle(Func<SkiaSharp.SKColor, byte> channel) => sides.Select(channel).Order().ElementAt(sides.Count / 2);
        var line = image.GetPixel(0, image.Height - 1);
        return (Windows.UI.Color.FromArgb(Middle(c => c.Alpha), Middle(c => c.Red), Middle(c => c.Green), Middle(c => c.Blue)),
            Windows.UI.Color.FromArgb(line.Alpha, line.Red, line.Green, line.Blue));
    });

    // A PNG's size from its header; null for any other file.
    private static (int Width, int Height)? PngSize(string path)
    {
        Span<byte> head = stackalloc byte[24];
        using var file = File.OpenRead(path);
        if (file.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) < head.Length || !head[1..4].SequenceEqual("PNG"u8))
            return null;
        return (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(head[16..]), System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(head[20..]));
    }

    private static SolidColorBrush Ink(double opacity) => new((Windows.UI.Color)Application.Current.Resources["InkColor"]) { Opacity = opacity };

    private static SolidColorBrush Ground(double opacity) => new((Windows.UI.Color)Application.Current.Resources["GroundColor"]) { Opacity = opacity };
}
