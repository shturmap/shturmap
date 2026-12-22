using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Shturmap.App.Rules;
using Shturmap.Session;
using Windows.Foundation;

namespace Shturmap.App.Controls;

/// <summary>
/// A quest's pictures over the middle (docs/QUESTVIEW.md §16): on <c>Ground</c>, 22 DIP in, the head (the quest's name,
/// the title and at the right the button back to what it covers, with <c>Esc</c>), the two views' switch with its hint,
/// then all pictures at once in the balanced grid (<see cref="PictureGrid"/>) or one large with ← Previous, k / n and
/// Next →; or the offline line in place of the grid. Left and Right step through one large.
/// </summary>
public sealed partial class PictureBoard : Grid
{
    private readonly TextBlock _eyebrow, _title, _backWords, _hint;
    private readonly Button _gridSwitch, _largeSwitch;
    private readonly Grid _content = new();
    private PictureBoardFrames _frames = PictureBoardFrames.None;
    private Func<PictureFrame, string> _maps = _ => "";
    private string _quest = "";
    private bool _motion;
    private int _total;

    public PictureBoard()
    {
        Background = Wiki.Brush("GroundBrush");
        Padding = new Thickness(22);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Visibility = Visibility.Collapsed;

        var head = new Grid { ColumnSpacing = 12 };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var names = new StackPanel { Spacing = 0 };
        _eyebrow = Wiki.Text("", 11, style: "EyebrowText");
        _eyebrow.Margin = new Thickness(0);
        names.Children.Add(_eyebrow);
        _title = Wiki.Text("", 17, style: "TitleText");
        names.Children.Add(_title);
        head.Children.Add(names);
        _backWords = Wiki.Text("", 13);
        _backWords.TextLineBounds = TextLineBounds.Tight;
        var esc = Wiki.Text(ViewTexts.PicturesEsc, 11.5, "MutedBrush");
        esc.VerticalAlignment = VerticalAlignment.Center;
        esc.TextLineBounds = TextLineBounds.Tight;
        var back = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        back.Children.Add(_backWords);
        back.Children.Add(esc);
        BackButton = new Button
        {
            Content = back, Padding = new Thickness(10, 9, 10, 9), BorderBrush = Wiki.Brush("LineStrongBrush"), Background = Wiki.Brush("CardBrush"),
            VerticalAlignment = VerticalAlignment.Top,
        };
        BackButton.Click += (_, _) => BackClicked?.Invoke();
        SetColumn(BackButton, 1);
        head.Children.Add(BackButton);
        Children.Add(head);

        var switches = new Grid { ColumnSpacing = 12, Margin = new Thickness(0, 14, 0, 0) };
        switches.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        switches.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var pair = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        _gridSwitch = Switch(ViewTexts.PicturesGrid);
        _gridSwitch.Click += (_, _) => ShowGrid("switch");
        _largeSwitch = Switch(ViewTexts.PicturesLarge);
        _largeSwitch.Click += (_, _) => ShowLarge(Current, "switch");
        pair.Children.Add(_gridSwitch);
        pair.Children.Add(_largeSwitch);
        switches.Children.Add(pair);
        _hint = Wiki.Text("", 12.5, "MutedBrush", "NoteText");
        _hint.HorizontalAlignment = HorizontalAlignment.Right;
        _hint.TextAlignment = TextAlignment.Right;
        _hint.VerticalAlignment = VerticalAlignment.Center;
        SetColumn(_hint, 1);
        switches.Children.Add(_hint);
        SetRow(switches, 1);
        Children.Add(switches);

        _content.Margin = new Thickness(0, 14, 0, 0);
        SetRow(_content, 2);
        Children.Add(_content);
        PreviewKeyDown += OnKey;
    }

    /// <summary>The button back to what the pictures cover; it takes the focus as they open.</summary>
    public Button BackButton { get; }

    /// <summary>The back button was clicked.</summary>
    public event Action? BackClicked;

    /// <summary>One large shows (else all pictures).</summary>
    public bool Large { get; private set; }

    /// <summary>The picture one large shows, or shows next: 1 to n.</summary>
    public int Current { get; private set; } = 1;

    /// <summary>The quest's pictures as they stand.</summary>
    public PictureBoardFrames Frames => _frames;

    private static Button Switch(string words) => new()
    {
        Content = Wiki.Text(words, 12.5), Padding = new Thickness(10, 5, 10, 5), BorderThickness = new Thickness(1),
        BorderBrush = Wiki.Brush("LineStrongBrush"),
    };

    /// <summary>
    /// The quest's pictures: opened (<paramref name="start"/> given, the thumbnail clicked) they start in all pictures,
    /// with one large's start at that picture; shown again (a picture loaded or failed meanwhile) they keep their view and
    /// picture.
    /// </summary>
    /// <param name="maps">The line under a picture's caption: its objective's maps and place.</param>
    /// <param name="back">The back button's words, for what the pictures cover.</param>
    /// <param name="total">The quest's pictures, for the title where none can be shown (offline, none kept).</param>
    public void Show(string questId, string quest, PictureBoardFrames frames, Func<PictureFrame, string> maps, string back, bool motion, int total,
        int? start = null)
    {
        _total = total;
        var same = questId == _quest;
        _quest = questId;
        _frames = frames;
        _maps = maps;
        _motion = motion;
        _eyebrow.Text = Caps.Of(quest);
        _backWords.Text = back;
        AutomationProperties.SetName(BackButton, back);
        if (start is { } k)
            Current = k;
        else if (!same)
            Current = 1;
        Current = Math.Clamp(Current, 1, Math.Max(1, frames.Frames.Count));
        if (start is not null || !same)
            Large = false;
        Draw();
    }

    /// <summary>All pictures at once.</summary>
    public void ShowGrid(string how)
    {
        Study.Ui("pictures.grid", ("how", how));
        Large = false;
        Draw();
        if (how == "switch")
            _gridSwitch.Focus(FocusState.Programmatic);
    }

    /// <summary>Picture <paramref name="k"/> large.</summary>
    public void ShowLarge(int k, string how)
    {
        if (_frames.Frames.Count == 0)
            return;
        Study.Ui("pictures.large", ("k", k), ("how", how));
        Large = true;
        Current = Math.Clamp(k, 1, _frames.Frames.Count);
        Draw();
        if (how == "switch")
            _largeSwitch.Focus(FocusState.Programmatic);
    }

    /// <summary>One large: the next (+1) or previous (−1) picture; no wrap round. False at an end or in all pictures.</summary>
    public bool Step(int by, string how)
    {
        if (!Large || Current + by < 1 || Current + by > _frames.Frames.Count)
            return false;
        Current += by;
        Study.Ui("pictures.step", ("k", Current), ("how", how));
        Draw();
        return true;
    }

    // Left and Right step through one large, with the focus anywhere in the view.
    private void OnKey(object sender, KeyRoutedEventArgs e)
    {
        if (!Large || e.Key is not (Windows.System.VirtualKey.Left or Windows.System.VirtualKey.Right))
            return;
        Step(e.Key == Windows.System.VirtualKey.Right ? 1 : -1, "key");
        e.Handled = true;
    }

    private Button? _previous, _next;

    // The focus last on ← Previous: after a step it stays there while it can still be pressed.
    private bool _back1;

    private void Draw()
    {
        // The focus inside the pictures is made again with them: onto the step buttons in one large (the one pressed while
        // it can still be pressed), onto the picture in all pictures.
        var focusInside = XamlRoot is { } root && FocusManager.GetFocusedElement(root) is DependencyObject focused && Within(focused, _content);
        DrawContent();
        if (!focusInside)
            return;
        if (Large && _previous is not null && _next is not null)
        {
            var mine = _back1 ? _previous : _next;
            var other = _back1 ? _next : _previous;
            (mine.IsEnabled ? mine : other.IsEnabled ? other : (Control)_largeSwitch).Focus(FocusState.Programmatic);
        }
        else
            _gridSwitch.Focus(FocusState.Programmatic);
    }

    private static bool Within(DependencyObject element, DependencyObject part)
    {
        for (var at = element; at is not null; at = VisualTreeHelper.GetParent(at))
            if (at == part)
                return true;
        return false;
    }

    private void DrawContent()
    {
        _previous = _next = null;
        var n = _frames.Frames.Count;
        var large = Large && n > 0;
        _title.Text = large ? ViewTexts.PicturesOne(k: Current, n: n) : ViewTexts.PicturesAll(count: n > 0 ? n : _total);
        _hint.Text = large ? ViewTexts.PicturesLargeHint : ViewTexts.PicturesGridHint;
        _hint.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
        Chosen(_gridSwitch, !large);
        Chosen(_largeSwitch, large);
        _largeSwitch.IsEnabled = n > 0;
        _content.Children.Clear();
        if (n == 0)
        {
            // Offline with nothing kept: the line once, in place of the grid (§10, *States*).
            if (_frames.OfflineLine is { } line)
                _content.Children.Add(Wiki.Text(line, 12.5, "MutedBrush", "NoteText"));
            return;
        }
        _content.Children.Add(large ? LargeView() : GridView());
    }

    // Today's switch: the chosen one on Raised, its word Amber in a 1 DIP Amber frame.
    private static void Chosen(Button button, bool chosen)
    {
        button.Background = Wiki.Brush(chosen ? "RaisedBrush" : "CardBrush");
        button.BorderBrush = Wiki.Brush(chosen ? "AmberBrush" : "LineStrongBrush");
        ((TextBlock)button.Content).Foreground = Wiki.Brush(chosen ? "AmberBrush" : "InkBrush");
        AutomationProperties.SetItemStatus(button, chosen ? "Selected" : "");
    }

    private FrameworkElement GridView()
    {
        var panel = new GridPanel();
        foreach (var frame in _frames.Frames)
        {
            var cell = Cell(frame, large: false);
            if (cell.Thumb is { } thumb)
            {
                var k = frame.Number;
                thumb.Click += (_, _) => ShowLarge(k, "picture");
            }
            panel.Children.Add(cell);
        }
        var scroll = new ScrollViewer
        {
            Content = panel, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        // The grid is sized to the room under the head; it scrolls down only under the frames' floor.
        scroll.SizeChanged += (_, e) =>
        {
            if (Math.Abs(panel.RoomHeight - e.NewSize.Height) < 0.5)
                return;
            panel.RoomHeight = e.NewSize.Height;
            panel.InvalidateMeasure();
        };
        return scroll;
    }

    private FrameworkElement LargeView()
    {
        var view = new Grid { RowSpacing = 14 };
        view.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        view.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var frame = _frames.Frames[Current - 1];
        view.Children.Add(Cell(frame, large: true));
        var steps = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, HorizontalAlignment = HorizontalAlignment.Center };
        var previous = StepButton(ViewTexts.PicturesPrevious, Current > 1, -1);
        var count = Wiki.Text(ViewTexts.PicturesCount(k: Current, n: _frames.Frames.Count), 13);
        count.VerticalAlignment = VerticalAlignment.Center;
        var next = StepButton(ViewTexts.PicturesNext, Current < _frames.Frames.Count, 1);
        steps.Children.Add(previous);
        steps.Children.Add(count);
        steps.Children.Add(next);
        SetRow(steps, 1);
        view.Children.Add(steps);
        return view;
    }

    private Button StepButton(string words, bool enabled, int by)
    {
        var face = Wiki.Text(words, 13);
        face.TextLineBounds = TextLineBounds.Tight;
        var button = new Button
        {
            Content = face, Padding = new Thickness(12, 9, 12, 9), BorderBrush = Wiki.Brush("LineStrongBrush"), IsEnabled = enabled,
        };
        button.Click += (_, _) =>
        {
            _back1 = by < 0;
            Step(by, "button");
        };
        if (by < 0)
            _previous = button;
        else
            _next = button;
        return button;
    }

    // A picture's cell: a 1 DIP LineStrong frame, the picture contained and centred on Raised (a button in all pictures,
    // which shows it large), under it on Panel, padding 10, behind a 1 DIP Line rule, "{k} · {caption}", its maps and the
    // credit; one large adds Open on the wiki ↗.
    private PictureCell Cell(PictureFrame frame, bool large)
    {
        var picture = frame.Picture;
        var ground = PictureFrameView.Ground(frame, 12.5, _motion);
        ground.BorderThickness = new Thickness(0);
        var name = ViewTexts.PicturesName(k: frame.Number, n: frame.Of, caption: picture.Shown);
        FrameworkElement shown = ground;
        Button? thumb = null;
        if (!large && frame.State == PictureFrameState.Picture)
        {
            thumb = new Button
            {
                Content = ground, Padding = new Thickness(0), BorderThickness = new Thickness(0), Background = Wiki.Brush("RaisedBrush"),
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
                CornerRadius = new CornerRadius(0),
            };
            AutomationProperties.SetName(thumb, name);
            shown = thumb;
        }
        else
            AutomationProperties.SetName(ground, name);
        var caption = new StackPanel { Spacing = 2, Padding = new Thickness(10), Background = Wiki.Brush("CardBrush"), BorderBrush = Wiki.Brush("LineBrush"), BorderThickness = new Thickness(0, 1, 0, 0) };
        var title = Wiki.Text(ViewTexts.PicturesCaption(k: frame.Number, caption: picture.Shown), 12.5);
        title.FontWeight = FontWeights.SemiBold;
        caption.Children.Add(title);
        if (_maps(frame) is { Length: > 0 } maps)
            caption.Children.Add(Wiki.Text(maps, 12.5, style: "NoteText"));
        caption.Children.Add(Wiki.Link(QuestPictureShelf.Credit(picture), picture.FilePage, 11.5));
        if (large)
            caption.Children.Add(Wiki.Link(SessionTexts.QuestViewPictureOpenOnWiki, picture.FilePage, 12, "AmberBrush"));
        return new PictureCell(shown, caption, thumb);
    }

    /// <summary>A picture and its caption block in one frame; the picture takes the room the caption leaves.</summary>
    private sealed partial class PictureCell : Grid
    {
        public PictureCell(FrameworkElement picture, FrameworkElement caption, Button? thumb)
        {
            BorderBrush = Wiki.Brush("LineStrongBrush");
            BorderThickness = new Thickness(1);
            Background = Wiki.Brush("RaisedBrush");
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Children.Add(picture);
            SetRow(caption, 1);
            Children.Add(caption);
            Caption = caption;
            Thumb = thumb;
        }

        public FrameworkElement Caption { get; }

        public Button? Thumb { get; }
    }

    /// <summary>Lays the cells out by <see cref="PictureGrid"/>: the first down <c>FirstSpan</c> rows of the first column,
    /// the others row by row in the cells left; in each cell its 16 : 9 frame over its caption block, contained and
    /// centred, the caption measured at the frame's width.</summary>
    private sealed partial class GridPanel : Panel
    {
        public double RoomHeight { get; set; } = 600;

        private PictureGridLayout? _layout;
        private readonly List<Rect> _frames = [];

        // A caption block's height under a frame this wide, its 1 DIP frame above and below included.
        private static double CaptionHeight(PictureCell cell, double width)
        {
            cell.Caption.Measure(new Size(Math.Max(0, width - 2), double.PositiveInfinity));
            return cell.Caption.DesiredSize.Height + 2;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var width = double.IsInfinity(availableSize.Width) ? 800 : availableSize.Width;
            if (Children.Count == 0)
                return new Size(0, 0);
            var cells = Children.OfType<PictureCell>().ToList();
            // The caption blocks' tallest at the width tried.
            double Caption(double w) => cells.Count == 0 ? 0 : cells.Max(c => CaptionHeight(c, w));
            var layout = PictureGrid.Of(Children.Count, width, RoomHeight, Caption);
            _layout = layout;
            _frames.Clear();
            var i = 0;
            foreach (var child in Children)
            {
                var rect = Place(layout, i++);
                var frame = rect;
                if (child is PictureCell cell)
                {
                    var frameWidth = PictureGrid.FrameWidth(rect.Width, rect.Height, w => CaptionHeight(cell, w));
                    var height = Math.Min(rect.Height, Math.Round(frameWidth * 9 / 16) + CaptionHeight(cell, frameWidth));
                    frame = new Rect(rect.X + (rect.Width - frameWidth) / 2, rect.Y + (rect.Height - height) / 2, frameWidth, height);
                }
                _frames.Add(frame);
                child.Measure(new Size(frame.Width, frame.Height));
            }
            return new Size(width, layout.Rows * layout.CellHeight + (layout.Rows - 1) * PictureGrid.Gap);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (_layout is null)
                return finalSize;
            var i = 0;
            foreach (var child in Children)
                child.Arrange(i < _frames.Count ? _frames[i++] : new Rect(0, 0, 0, 0));
            return finalSize;
        }

        private static Rect Place(PictureGridLayout layout, int i)
        {
            double X(int column) => column * (layout.CellWidth + PictureGrid.Gap);
            double Y(int row) => row * (layout.CellHeight + PictureGrid.Gap);
            if (i == 0)
                return new Rect(0, 0, layout.CellWidth, layout.FirstSpan * layout.CellHeight + (layout.FirstSpan - 1) * PictureGrid.Gap);
            // The cells after the first, row by row, the first column's spanned rows left out.
            var at = 0;
            for (var row = 0; row < layout.Rows; row++)
                for (var column = 0; column < layout.Columns; column++)
                {
                    if (column == 0 && row < layout.FirstSpan)
                        continue;
                    if (++at == i)
                        return new Rect(X(column), Y(row), layout.CellWidth, layout.CellHeight);
                }
            return new Rect(0, 0, 0, 0);
        }
    }
}
