using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Shturmap.Data.Wiki;
using Shturmap.Session;
using Windows.Foundation;

namespace Shturmap.App.Controls;

/// <summary>Brushes, styles and small parts the quest view's briefs and pictures share.</summary>
internal static class Wiki
{
    public static Brush Brush(string key) => (Brush)Application.Current.Resources[key];

    public static Style Style(string key) => (Style)Application.Current.Resources[key];

    /// <param name="brush">Its colour; without one a style's own, or Ink without a style.</param>
    public static TextBlock Text(string text, double size, string? brush = null, string? style = null)
    {
        var block = new TextBlock
        {
            Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap,
            FontFamily = (FontFamily)Application.Current.Resources["UiFont"],
            Style = style is null ? null : Style(style),
        };
        if (brush is not null || style is null)
            block.Foreground = Brush(brush ?? "InkBrush");
        return block;
    }

    /// <summary>A link in the note style that opens an address on the wiki in the browser, its words wrapping.</summary>
    public static HyperlinkButton Link(string text, Uri? to, double size, string brush = "MutedBrush")
    {
        var words = Text(text, size, brush);
        var link = new HyperlinkButton { Content = words, NavigateUri = to, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(link, text);
        Underlined(link, words);
        return link;
    }

    /// <summary>Its words underlined under the pointer.</summary>
    public static void Underlined(UIElement target, TextBlock words)
    {
        target.PointerEntered += (_, _) => words.TextDecorations = Windows.UI.Text.TextDecorations.Underline;
        target.PointerExited += (_, _) => words.TextDecorations = Windows.UI.Text.TextDecorations.None;
    }
}

/// <summary>
/// A quest's raid brief (docs/QUESTVIEW.md §9): on Panel with a 3 DIP LineStrong bar at its left, its head, its lines in
/// body type with a source mark after each that opens the wiki at the line's section, and the credit under them.
/// </summary>
public sealed partial class BriefView : Grid
{
    /// <summary>A source mark's name: it stands inline in its line's text, deliberately over that text's box (the layout
    /// check's layers).</summary>
    public const string MarkName = "BriefSourceMark";

    /// <param name="otherMaps">In a raid, whether the fold of other maps' lines is open (§23).</param>
    /// <param name="folded">That fold opened (true) or closed.</param>
    public BriefView(RaidBrief brief, bool otherMaps = false, Action<bool>? folded = null)
    {
        var frame = new Border
        {
            Background = Wiki.Brush("CardBrush"), BorderBrush = Wiki.Brush("LineStrongBrush"), BorderThickness = new Thickness(3, 0, 0, 0),
            Padding = new Thickness(10, 8, 10, 8),
        };
        Children.Add(frame);
        var body = new StackPanel { Spacing = 4 };
        var head = Wiki.Text(SessionTexts.QuestViewBriefHead, 11, "InkBrush", "EyebrowText");
        head.Margin = new Thickness(0);
        head.Text = Caps.Of(head.Text);
        body.Children.Add(head);
        var n = 0;
        var elsewhere = new List<UIElement>();
        foreach (var line in brief.Lines)
        {
            n++;
            if (n <= brief.Lines.Count - brief.Elsewhere)
                body.Children.Add(Line(brief, line, n));
            else
                elsewhere.Add(Line(brief, line, n));
        }
        if (elsewhere.Count > 0)
            body.Children.Add(new OtherMapsFold(elsewhere, 4, otherMaps, folded));
        body.Children.Add(Wiki.Text(SessionTexts.QuestViewBriefCredit(licence: brief.Licence), 12.5, style: "NoteText"));
        frame.Child = body;
        AutomationProperties.SetName(this, SessionTexts.QuestViewBriefHead);
    }

    // The line in body type 14 at 1.4, its source mark after its last word and never on a line without it (the no-break
    // space): [n] in Amber 11, underlined under the pointer, a hit box of at least 26 × 26 DIP.
    private static RichTextBlock Line(RaidBrief brief, RaidBriefLine line, int n)
    {
        var block = new RichTextBlock
        {
            FontFamily = (FontFamily)Application.Current.Resources["UiFont"], FontSize = 14, LineHeight = 19.6, Foreground = Wiki.Brush("InkBrush"),
            TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = false,
        };
        var paragraph = new Paragraph();
        paragraph.Inlines.Add(new Run { Text = line.Text + "\u00A0" });
        var words = Wiki.Text(SessionTexts.QuestViewBriefSource(n: n), 11, "AmberBrush");
        words.TextWrapping = TextWrapping.NoWrap;
        words.VerticalAlignment = VerticalAlignment.Center;
        var mark = new HyperlinkButton
        {
            Name = MarkName, Content = words, NavigateUri = brief.SourceOf(line), Padding = new Thickness(2, 0, 2, 0),
            MinWidth = 26, MinHeight = 26, Margin = new Thickness(0, -9, 0, -9),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
        };
        ToolTipService.SetToolTip(mark, SessionTexts.QuestViewBriefSourceTip(section: line.Section));
        AutomationProperties.SetName(mark, SessionTexts.QuestViewBriefSourceName(n: n, section: line.Section));
        Wiki.Underlined(mark, words);
        mark.Click += (_, _) => Study.Ui("brief.source", ("quest", brief.Quest), ("line", n));
        paragraph.Inlines.Add(new InlineUIContainer { Child = mark });
        block.Blocks.Add(paragraph);
        return block;
    }
}

/// <summary>
/// In a raid what the brief or an objective's pictures say of other maps (docs/QUESTVIEW.md §23): one row that opens or
/// closes it, as the pane's Done objectives.
/// </summary>
public sealed partial class OtherMapsFold : StackPanel
{
    private readonly StackPanel _rows;
    private readonly FontIcon _chevron = new() { FontSize = 9, Foreground = Wiki.Brush("MutedBrush"), VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _row;
    private readonly Action<bool>? _changed;

    public OtherMapsFold(IEnumerable<UIElement> rows, double spacing, bool open, Action<bool>? changed)
    {
        _changed = changed;
        _rows = new StackPanel { Spacing = spacing };
        foreach (var row in rows)
            _rows.Children.Add(row);
        var words = Wiki.Text(ViewTexts.RaidDetailsOtherMaps, 12.5, style: "NoteText");
        words.VerticalAlignment = VerticalAlignment.Center;
        _row = new Button
        {
            Style = Wiki.Style("BareRowButton"),
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, MinHeight = 28, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), Children = { _chevron, words } },
        };
        AutomationProperties.SetName(_row, words.Text);
        _row.Click += (_, _) => Toggle();
        Children.Add(_row);
        Children.Add(_rows);
        Show(open);
    }

    /// <summary>Opened or closed again.</summary>
    internal void Toggle()
    {
        var open = _rows.Visibility != Visibility.Visible;
        Show(open);
        _changed?.Invoke(open);
    }

    private void Show(bool open)
    {
        _rows.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetItemStatus(_row, open ? "Expanded" : "Collapsed");
        _chevron.Glyph = open ? "\uE70D" : "\uE76C";
    }
}

/// <summary>
/// A fact the sources disagree on, in the details (docs/QUESTVIEW.md §7.4, §8; DESIGN.md, "Quest cards", *Sources differ*):
/// the mark, its words in the status words' style in Ink in a 1 DIP LineStrong frame with square corners, 5 DIP under the
/// line above it; 4 DIP under it the line in the note style, 8 DIP in from a 1 DIP LineStrong hairline. Here, as in the
/// raid card, the line always stands and the mark has no chevron and is no button (§7).
/// </summary>
public sealed partial class SourcesDifferView : StackPanel
{
    public SourcesDifferView(SourcesDifference difference)
    {
        Margin = new Thickness(0, 5, 0, 0);
        Spacing = 4;
        var words = Wiki.Text(Caps.Of(difference.Mark), 12, style: "StatusText");
        words.VerticalAlignment = VerticalAlignment.Top;
        Children.Add(new Border
        {
            Child = words, BorderBrush = Wiki.Brush("LineStrongBrush"), BorderThickness = new Thickness(1), Padding = new Thickness(7, 2, 6, 2),
            HorizontalAlignment = HorizontalAlignment.Left,
        });
        var line = Wiki.Text(difference.Line, 12.5, style: "NoteText");
        Children.Add(new Border
        {
            Child = line, BorderBrush = Wiki.Brush("LineStrongBrush"), BorderThickness = new Thickness(1, 0, 0, 0), Padding = new Thickness(8, 0, 0, 0),
        });
        AutomationProperties.SetName(this, difference.Mark + ". " + difference.Line);
    }
}

/// <summary>Lays its one child out at a width-fitted 16 : 9, or at a fixed height where one is given.</summary>
public sealed partial class AspectBox : Panel
{
    /// <summary>A fixed height in DIP (a raid's 64 DIP thumbnails); NaN for 16 : 9 of the width.</summary>
    public double FixedHeight { get; init; } = double.NaN;

    /// <summary>Taller than its height where its words need it (a frame without its picture; §1's *Content fit*); a picture
    /// keeps the frame's height.</summary>
    public bool Grows { get; init; }

    private double HeightFor(double width) => double.IsNaN(FixedHeight) ? Math.Round(width * 9 / 16) : FixedHeight;

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 320 : availableSize.Width;
        var size = new Size(width, HeightFor(width));
        foreach (var child in Children)
        {
            child.Measure(Grows ? new Size(width, double.PositiveInfinity) : size);
            if (Grows)
                size.Height = Math.Max(size.Height, Math.Ceiling(child.DesiredSize.Height));
        }
        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = new Size(finalSize.Width, Grows ? Math.Max(HeightFor(finalSize.Width), finalSize.Height) : HeightFor(finalSize.Width));
        foreach (var child in Children)
            child.Arrange(new Rect(new Point(0, 0), size));
        return size;
    }
}

/// <summary>
/// One of the wiki's pictures in its frame (docs/QUESTVIEW.md §10): a 1 DIP LineStrong frame with square corners on
/// Raised, the complete picture contained in it, never cropped; while loading its words and a quiet sweep, failed the sign,
/// its words and the wiki's link; under it the caption. Its credit stands once for all of them under the objectives in the
/// pane (<see cref="QuestPictureShelf.Credits"/>), and under each picture on a card, which has no such line: whoever shows
/// one shows a credit. A shown picture is a button: a click or Enter shows it larger.
/// </summary>
public sealed partial class PictureFrameView : StackPanel
{
    public PictureFrame Frame { get; }

    /// <summary>The frame's button, for the focus to come back to; null where the picture isn't shown.</summary>
    public Button? Thumb { get; }

    /// <summary>A click or Enter on the picture.</summary>
    public event Action<PictureFrameView>? Opened;

    /// <param name="card">On a quest card: 64 DIP high, with its own credit.</param>
    public PictureFrameView(PictureFrame frame, bool card, bool motion)
    {
        Frame = frame;
        Spacing = 3;
        var box = new AspectBox { FixedHeight = card ? 64 : double.NaN, Grows = frame.State != PictureFrameState.Picture };
        box.Children.Add(Ground(frame, card ? 11 : 12, motion));
        var picture = frame.Picture;
        if (frame.State == PictureFrameState.Picture)
        {
            var thumb = new Button
            {
                Content = box, Padding = new Thickness(0), BorderThickness = new Thickness(0), Background = Wiki.Brush("RaisedBrush"),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch, CornerRadius = new CornerRadius(0),
            };
            ToolTipService.SetToolTip(thumb, ViewTexts.PicturesThumbTip);
            AutomationProperties.SetName(thumb, SessionTexts.QuestViewPictureName(caption: picture.Shown));
            thumb.Click += (_, _) => Opened?.Invoke(this);
            Thumb = thumb;
            Children.Add(thumb);
        }
        else
            Children.Add(box);
        Children.Add(Wiki.Text(picture.Shown, 11));
        if (card)
            Children.Add(Wiki.Link(QuestPictureShelf.Credit(picture), picture.FilePage, 9.5));
    }

    /// <summary>A frame's ground: on Raised in a 1 DIP LineStrong frame, the picture contained and centred, never cropped;
    /// while loading its words and the quiet sweep; failed the sign, its words and the wiki's link. <paramref name="size"/>:
    /// the words' size.</summary>
    public static Grid Ground(PictureFrame frame, double size, bool motion)
    {
        var ground = new Grid { Background = Wiki.Brush("RaisedBrush"), BorderBrush = Wiki.Brush("LineStrongBrush"), BorderThickness = new Thickness(1) };
        var picture = frame.Picture;
        switch (frame.State)
        {
            case PictureFrameState.Picture:
                ground.Children.Add(new Image { Source = new BitmapImage(new Uri(frame.Path!)), Stretch = Stretch.Uniform });
                break;
            case PictureFrameState.Loading:
                ground.Children.Add(Sweep(motion));
                ground.Children.Add(Centred(Wiki.Text(SessionTexts.QuestViewPictureLoading, size, "MutedBrush")));
                break;
            default:
                var failed = new StackPanel { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 2, 6, 2) };
                // The sign and its words, which wrap beside it where the frame is narrow.
                var sign = new Grid { ColumnSpacing = 5, HorizontalAlignment = HorizontalAlignment.Center };
                sign.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                sign.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var glyph = new FontIcon { Glyph = "", FontSize = size + 1, Foreground = Wiki.Brush("MutedBrush") };
                AutomationProperties.SetAccessibilityView(glyph, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
                sign.Children.Add(glyph);
                var words = Wiki.Text(SessionTexts.QuestViewPictureFailed, size, "MutedBrush");
                Grid.SetColumn(words, 1);
                sign.Children.Add(words);
                failed.Children.Add(sign);
                var open = Wiki.Link(SessionTexts.QuestViewPictureOpenOnWiki, picture.FilePage, size, "AmberBrush");
                open.HorizontalAlignment = HorizontalAlignment.Center;
                failed.Children.Add(open);
                ground.Children.Add(failed);
                break;
        }
        return ground;
    }

    private static UIElement Centred(TextBlock words)
    {
        words.HorizontalAlignment = HorizontalAlignment.Center;
        words.VerticalAlignment = VerticalAlignment.Center;
        words.TextAlignment = TextAlignment.Center;
        words.Margin = new Thickness(6, 0, 6, 0);
        return words;
    }

    // The quiet sweep across a loading frame (§10, §12): a faint band crossing it every 1.6 s, linear, repeating; with effects
    // off, and in a still, the frame stands with its words.
    private static UIElement Sweep(bool motion)
    {
        var lane = new Grid { IsHitTestVisible = false };
        lane.SizeChanged += (_, e) => lane.Clip = new RectangleGeometry { Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
        if (!motion)
            return lane;
        var band = new Microsoft.UI.Xaml.Shapes.Rectangle
        {
            Width = 60, HorizontalAlignment = HorizontalAlignment.Left,
            Fill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5),
                GradientStops =
                {
                    new GradientStop { Color = Microsoft.UI.ColorHelper.FromArgb(0, 0xD9, 0xD5, 0xC4), Offset = 0 },
                    new GradientStop { Color = Microsoft.UI.ColorHelper.FromArgb(0x1C, 0xD9, 0xD5, 0xC4), Offset = 0.5 },
                    new GradientStop { Color = Microsoft.UI.ColorHelper.FromArgb(0, 0xD9, 0xD5, 0xC4), Offset = 1 },
                },
            },
        };
        var shift = new TranslateTransform();
        band.RenderTransform = shift;
        lane.Children.Add(band);
        Storyboard? board = null;
        lane.SizeChanged += (_, e) =>
        {
            board?.Stop();
            var run = new DoubleAnimation { From = -60, To = e.NewSize.Width, Duration = TimeSpan.FromSeconds(1.6), RepeatBehavior = RepeatBehavior.Forever };
            Storyboard.SetTarget(run, shift);
            Storyboard.SetTargetProperty(run, "X");
            board = new Storyboard();
            board.Children.Add(run);
            board.Begin();
        };
        lane.Unloaded += (_, _) => board?.Stop();
        return lane;
    }
}

/// <summary>A set's frames, 8 DIP apart (docs/QUESTVIEW.md §10): one or two half the width each, more as many to a row as
/// fit at 90 DIP or wider, at most <paramref name="most"/>.</summary>
public sealed partial class PictureRows : Panel
{
    private const double Gap = 8, Least = 90;
    private readonly int _most;

    public PictureRows(IEnumerable<PictureFrameView> frames, int most = int.MaxValue)
    {
        _most = most;
        foreach (var frame in frames)
            Children.Add(frame);
    }

    private int ColumnsAt(double width) =>
        Children.Count <= 2 ? 2 : Math.Clamp((int)((width + Gap) / (Least + Gap)), 2, Math.Min(_most, Children.Count));

    // Each row as high as its highest frame with its caption.
    private double Lay(double width, Action<UIElement, Rect>? arrange)
    {
        var columns = ColumnsAt(width);
        var each = Math.Max(0, (width - (columns - 1) * Gap) / columns);
        var y = 0.0;
        for (var at = 0; at < Children.Count; at += columns)
        {
            var row = Children.Skip(at).Take(columns).ToList();
            if (arrange is null)
                row.ForEach(f => f.Measure(new Size(each, double.PositiveInfinity)));
            var height = row.Max(f => f.DesiredSize.Height);
            for (var c = 0; c < row.Count; c++)
                arrange?.Invoke(row[c], new Rect(c * (each + Gap), y, each, height));
            y += height + Gap;
        }
        return Math.Max(0, y - Gap);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 340 : availableSize.Width;
        return new Size(width, Lay(width, null));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Lay(finalSize.Width, (frame, at) => frame.Arrange(at));
        return finalSize;
    }
}
