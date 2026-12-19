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

    public static TextBlock Text(string text, double size, string brush = "InkBrush", string? style = null) => new()
    {
        Text = text, FontSize = size, Foreground = Brush(brush), TextWrapping = TextWrapping.Wrap,
        FontFamily = (FontFamily)Application.Current.Resources["UiFont"],
        Style = style is null ? null : Style(style),
    };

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
/// body type with a source mark after each that opens the wiki at the line's section, and the credit under them. In a raid's
/// compact form (below 1100 DIP of width, §8) only its first line stands, with its mark and the credit.
/// </summary>
public sealed partial class BriefView : Grid
{
    /// <summary>A source mark's name: it stands inline in its line's text, deliberately over that text's box (the layout
    /// check's layers).</summary>
    public const string MarkName = "BriefSourceMark";

    public BriefView(RaidBrief brief, bool inRaid, bool compact)
    {
        var frame = new Border
        {
            Background = Wiki.Brush("CardBrush"), BorderBrush = Wiki.Brush("LineStrongBrush"), BorderThickness = new Thickness(3, 0, 0, 0),
            Padding = compact ? new Thickness(8, 4, 8, 4) : new Thickness(10, 8, 10, 8),
        };
        Children.Add(frame);
        var body = new StackPanel { Spacing = compact ? 2 : 4 };
        var head = Wiki.Text(SessionTexts.QuestViewBriefHead, 11, style: "EyebrowText");
        head.Margin = new Thickness(0);
        head.Text = Caps.Of(head.Text);
        body.Children.Add(head);
        var lines = compact ? brief.Lines.Take(1) : brief.Lines;
        var n = 0;
        foreach (var line in lines)
        {
            n++;
            body.Children.Add(Line(brief, line, n, inRaid));
        }
        body.Children.Add(Wiki.Text(SessionTexts.QuestViewBriefCredit(licence: brief.Licence), 12.5, style: "NoteText"));
        frame.Child = body;
        AutomationProperties.SetName(this, SessionTexts.QuestViewBriefHead);
    }

    // The line in body type 13 at 1.4, its source mark after its last word: [n] in Amber 11, underlined under the pointer, a
    // hit box of at least 26 × 26 DIP (22 × 20 in a raid).
    private static RichTextBlock Line(RaidBrief brief, RaidBriefLine line, int n, bool inRaid)
    {
        var block = new RichTextBlock
        {
            FontFamily = (FontFamily)Application.Current.Resources["UiFont"], FontSize = 13, LineHeight = 18.2, Foreground = Wiki.Brush("InkBrush"),
            TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = false,
        };
        var paragraph = new Paragraph();
        paragraph.Inlines.Add(new Run { Text = line.Text + " " });
        var words = Wiki.Text(SessionTexts.QuestViewBriefSource(n: n), 11, "AmberBrush");
        words.TextWrapping = TextWrapping.NoWrap;
        words.VerticalAlignment = VerticalAlignment.Center;
        var mark = new HyperlinkButton
        {
            Name = MarkName, Content = words, NavigateUri = brief.SourceOf(line), Padding = new Thickness(2, 0, 2, 0),
            MinWidth = inRaid ? 22 : 26, MinHeight = inRaid ? 20 : 26, Margin = new Thickness(0, inRaid ? -6 : -9, 0, inRaid ? -6 : -9),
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
/// its words and the wiki's link; under it the caption and the credit, a link to the file's page. A shown picture is a
/// button: a click or Enter shows it larger.
/// </summary>
public sealed partial class PictureFrameView : StackPanel
{
    public PictureFrame Frame { get; }

    /// <summary>The frame's button, for the focus to come back to; null where the picture isn't shown.</summary>
    public Button? Thumb { get; }

    /// <summary>A click or Enter on the picture.</summary>
    public event Action<PictureFrameView>? Opened;

    public PictureFrameView(PictureFrame frame, bool inRaid, bool motion)
    {
        Frame = frame;
        Spacing = 3;
        var box = new AspectBox { FixedHeight = inRaid ? 64 : double.NaN, Grows = frame.State != PictureFrameState.Picture };
        var ground = new Grid { Background = Wiki.Brush("RaisedBrush"), BorderBrush = Wiki.Brush("LineStrongBrush"), BorderThickness = new Thickness(1) };
        box.Children.Add(ground);
        var picture = frame.Picture;
        switch (frame.State)
        {
            case PictureFrameState.Picture:
                ground.Children.Add(new Image { Source = new BitmapImage(new Uri(frame.Path!)), Stretch = Stretch.Uniform });
                break;
            case PictureFrameState.Loading:
                ground.Children.Add(Sweep(motion));
                ground.Children.Add(Centred(Wiki.Text(SessionTexts.QuestViewPictureLoading, inRaid ? 11 : 12, "MutedBrush")));
                break;
            default:
                var failed = new StackPanel { Spacing = 2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 2, 6, 2) };
                // The sign and its words, which wrap beside it where the frame is narrow.
                var sign = new Grid { ColumnSpacing = 5, HorizontalAlignment = HorizontalAlignment.Center };
                sign.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                sign.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var glyph = new FontIcon { Glyph = "", FontSize = inRaid ? 11 : 13, Foreground = Wiki.Brush("MutedBrush") };
                AutomationProperties.SetAccessibilityView(glyph, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
                sign.Children.Add(glyph);
                var words = Wiki.Text(SessionTexts.QuestViewPictureFailed, inRaid ? 11 : 12, "MutedBrush");
                Grid.SetColumn(words, 1);
                sign.Children.Add(words);
                failed.Children.Add(sign);
                var open = Wiki.Link(SessionTexts.QuestViewPictureOpenOnWiki, picture.FilePage, inRaid ? 11 : 12, "AmberBrush");
                open.HorizontalAlignment = HorizontalAlignment.Center;
                failed.Children.Add(open);
                ground.Children.Add(failed);
                break;
        }
        if (frame.State == PictureFrameState.Picture)
        {
            var thumb = new Button
            {
                Content = box, Padding = new Thickness(0), BorderThickness = new Thickness(0), Background = Wiki.Brush("RaisedBrush"),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch, CornerRadius = new CornerRadius(0),
            };
            ToolTipService.SetToolTip(thumb, SessionTexts.QuestViewPictureShowLarger);
            AutomationProperties.SetName(thumb, SessionTexts.QuestViewPictureName(caption: picture.Shown));
            thumb.Click += (_, _) => Opened?.Invoke(this);
            Thumb = thumb;
            Children.Add(thumb);
        }
        else
            Children.Add(box);
        Children.Add(Wiki.Text(picture.Shown, inRaid ? 11 : 11.5));
        Children.Add(Wiki.Link(QuestPictureShelf.Credit(picture), picture.FilePage, inRaid ? 9.5 : 11));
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

/// <summary>A set's frames, two to a row, 8 DIP apart (§8, §10).</summary>
public sealed partial class PictureRows : Grid
{
    public PictureRows(IEnumerable<PictureFrameView> frames)
    {
        ColumnSpacing = 8;
        RowSpacing = 8;
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var i = 0;
        foreach (var frame in frames)
        {
            if (i % 2 == 0)
                RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            SetRow(frame, i / 2);
            SetColumn(frame, i % 2);
            Children.Add(frame);
            i++;
        }
    }
}

/// <summary>
/// A picture shown larger in the details' place (docs/QUESTVIEW.md §10, *A larger view*): its head, "{quest} · picture
/// {k} of {n}" with Close, the picture at 16 : 9 across the width, its caption and credit with Open on the wiki, and the
/// objective, map and place it shows. No zoom.
/// </summary>
public sealed partial class LargerPictureView : Grid
{
    public Button CloseButton { get; }

    public event Action? Closed;

    public LargerPictureView(string quest, PictureFrame frame, string context, Thickness padding)
    {
        var scroll = new ScrollViewer
        {
            HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        Children.Add(scroll);
        Background = Wiki.Brush("GroundBrush");
        var picture = frame.Picture;
        var body = new StackPanel { Spacing = 8, Padding = padding };
        var head = new Grid { ColumnSpacing = 10 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = Wiki.Text(SessionTexts.QuestViewPictureLargerHead(quest: quest, k: frame.Number, n: frame.Of), 17, style: "TitleText");
        title.VerticalAlignment = VerticalAlignment.Center;
        head.Children.Add(title);
        CloseButton = new Button
        {
            Content = Wiki.Text(SessionTexts.QuestViewPictureClose, 12.5), BorderBrush = Wiki.Brush("LineStrongBrush"), Padding = new Thickness(10, 5, 10, 5),
            VerticalAlignment = VerticalAlignment.Top,
        };
        CloseButton.Click += (_, _) => Closed?.Invoke();
        Grid.SetColumn(CloseButton, 1);
        head.Children.Add(CloseButton);
        body.Children.Add(head);
        var box = new AspectBox();
        var ground = new Grid { Background = Wiki.Brush("RaisedBrush"), BorderBrush = Wiki.Brush("LineStrongBrush"), BorderThickness = new Thickness(1) };
        if (frame.Path is { } path)
            ground.Children.Add(new Image { Source = new BitmapImage(new Uri(path)), Stretch = Stretch.Uniform });
        box.Children.Add(ground);
        AutomationProperties.SetName(box, SessionTexts.QuestViewPictureName(caption: picture.Shown));
        body.Children.Add(box);
        body.Children.Add(Wiki.Text(picture.Shown, 12.5));
        var credit = new StackPanel { Spacing = 2 };
        credit.Children.Add(Wiki.Link(QuestPictureShelf.Credit(picture), picture.FilePage, 12));
        credit.Children.Add(Wiki.Link(SessionTexts.QuestViewPictureOpenOnWiki, picture.FilePage, 12, "AmberBrush"));
        body.Children.Add(credit);
        body.Children.Add(Wiki.Text(context, 12.5, style: "NoteText"));
        scroll.Content = body;
        AutomationProperties.SetName(this, SessionTexts.QuestViewPictureName(caption: picture.Shown));
    }
}
