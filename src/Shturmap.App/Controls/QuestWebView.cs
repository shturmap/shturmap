using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.App.Rules;
using Shturmap.Session;
using Windows.Foundation;

namespace Shturmap.App.Controls;

/// <summary>
/// The web around the chosen quest (docs/QUESTVIEW.md §5; the model in <see cref="QuestWeb"/>): columns from "and
/// before" to "and after" with their heads, a tile per quest shown, "+ n more" where a column is longer than the place,
/// and curved lines from what is needed to what needs it. A native two-axis scroller: the wheel, the keys and a drag on
/// empty space move it; fades of Ground at the right and the foot say more lies there. A tile is a Tab stop and a
/// button: a click, Enter or Space chooses its quest. Tiles are kept by quest, so on another quest those that stay travel
/// to their new places, new ones come in from 6 DIP below, leaving ones fade where they stood and the lines wait (§12).
/// </summary>
internal sealed partial class QuestWebView : Grid
{
    // A tile travelling further than this draws above the rest (§12).
    private const double Raise = 8;

    private readonly ScrollViewer _scroll;
    private readonly WebCanvas _content;
    private readonly Canvas _lines = new() { IsHitTestVisible = false };
    private readonly Canvas _tiles = new();
    private readonly Canvas _leaving = new() { IsHitTestVisible = false };
    private readonly Rectangle _fadeRight;
    private readonly Rectangle _fadeFoot;
    private readonly Dictionary<string, FrameworkElement> _shown = new(StringComparer.Ordinal);
    private QuestWebGraph? _graph;
    private IReadOnlySet<string>? _matching;
    private QuestWebLayout? _layout;
    private (uint Pointer, Point At, double X, double Y)? _drag;

    public QuestWebView()
    {
        _content = new WebCanvas { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        _content.Children.Add(_lines);
        _content.Children.Add(_tiles);
        _content.Children.Add(_leaving);
        _scroll = new ScrollViewer
        {
            Content = _content,
            HorizontalScrollMode = ScrollMode.Enabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Enabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            ZoomMode = ZoomMode.Disabled,
            IsTabStop = true,
            UseSystemFocusVisuals = true,
            FontFamily = (FontFamily)Application.Current.Resources["UiFont"],
            Foreground = Res("InkBrush"),
        };
        AutomationProperties.SetName(_scroll, ViewTexts.QuestsWebName);
        Children.Add(_scroll);
        // Ground fading in at the right (48 DIP) and the foot (40 DIP) while more of the web lies there.
        _fadeRight = Fade(horizontal: true);
        _fadeFoot = Fade(horizontal: false);
        Children.Add(_fadeRight);
        Children.Add(_fadeFoot);

        _scroll.ViewChanged += (_, _) => ShowFades();
        SizeChanged += (_, e) =>
        {
            if (Math.Abs(e.NewSize.Width - e.PreviousSize.Width) >= 0.5 || Math.Abs(e.NewSize.Height - e.PreviousSize.Height) >= 0.5)
                Lay(motion: false, centre: true);
        };
        _content.PointerPressed += OnPressed;
        _content.PointerMoved += OnMoved;
        _content.PointerReleased += (_, e) => EndDrag(e.Pointer.PointerId);
        _content.PointerCaptureLost += (_, e) => EndDrag(e.Pointer.PointerId);
    }

    /// <summary>A tile was chosen (a click, Enter or Space): its quest.</summary>
    public event Action<string>? Chosen;

    /// <summary>The web's scroller: PgUp and PgDn while the focus is in it.</summary>
    public ScrollViewer Scroll => _scroll;

    /// <summary>The web as laid out last, or null: the developer script's line.</summary>
    public QuestWebLayout? Layout => _layout;

    /// <summary>
    /// Shows the web around a quest: <paramref name="matching"/> lights the quests a search matches (null while none is
    /// typed). <paramref name="centre"/> scrolls the chosen quest into the middle where the web is wider or taller than
    /// its place; <paramref name="motion"/> moves the tiles from where they were drawn (§12).
    /// </summary>
    public void Show(QuestWebGraph? graph, IReadOnlySet<string>? matching, bool motion, bool centre)
    {
        _graph = graph;
        _matching = matching;
        Lay(motion, centre);
    }

    /// <summary>The text size changed: every tile measured again at it, the web where it stands.</summary>
    public void Refit() => Lay(motion: false, centre: false);

    /// <summary>A shown tile's button, or null.</summary>
    public Button? TileOf(string questId) => _shown.GetValueOrDefault("tile:" + questId) as Button;

#if DEVTOOLS
    /// <summary>The developer script's "quests tile": a tile clicked, through the code its click calls.</summary>
    public bool DevClick(string questId)
    {
        if (TileOf(questId) is not QuestTile tile || tile.QuestId is null)
            return false;
        Chosen?.Invoke(tile.QuestId);
        return true;
    }
#endif

    // ---- the layout ----

    private void Lay(bool motion, bool centre)
    {
        var (width, height) = (ActualWidth, ActualHeight);
        if (_graph is not { } graph || width < 1 || height < 1)
        {
            if (_graph is null)
                Clear();
            return;
        }

        // Where everything is drawn now in the viewport, travel included, before anything changes.
        var (oldX, oldY) = (_scroll.HorizontalOffset, _scroll.VerticalOffset);
        var before = new Dictionary<string, Point>(StringComparer.Ordinal);
        if (motion)
        {
            foreach (var (key, element) in _shown)
                before[key] = Drawn(element, oldX, oldY);
        }
        var focused = _shown.Values.OfType<Control>().FirstOrDefault(c => c.FocusState != FocusState.Unfocused);
        var focusState = focused?.FocusState ?? FocusState.Unfocused;

        // The tiles of the columns that fit, filled and measured at their width: the web takes its tallest (§1, *Content fit*).
        var kept = QuestWeb.Kept(graph, width);
        var tileWidth = QuestWeb.ColumnWidth(width, kept.Count) - QuestWeb.TileInset;
        var made = new HashSet<string>(StringComparer.Ordinal);
        var tallest = QuestWeb.TileHeight;
        foreach (var tile in kept.SelectMany(c => c.Tiles))
        {
            var element = (QuestTile)Element("tile:" + tile.QuestId, made);
            element.Fill(tile, tile.QuestId == graph.Chosen, _matching?.Contains(tile.QuestId) == true);
            element.Width = tileWidth;
            element.Stretch(double.NaN);
            // A new tile takes the window's text size before it is measured, as those already shown have it (§1).
            TextScale.Probe(element);
            element.Measure(new Size(tileWidth, double.PositiveInfinity));
            tallest = Math.Max(tallest, Math.Ceiling(element.DesiredSize.Height));
        }
        var layout = QuestWeb.Lay(graph, width, height, tallest);
        _layout = layout;
        _content.Width = layout.Width;
        _content.Height = layout.Height;

        // Heads, tiles and summaries in their places, in Tab order: column by column, top to bottom.
        var order = new List<string>();
        foreach (var column in layout.Columns)
        {
            var head = (TextBlock)Element("head:" + column.Depth, made);
            head.Text = Caps.Of(Head(column.Depth));
            Place(head, column.X + QuestWeb.TileInset / 2, QuestWeb.HeadTop);
            head.Width = layout.TileWidth;
            order.Add("head:" + column.Depth);
            foreach (var placed in column.Tiles)
            {
                var key = "tile:" + placed.QuestId;
                var tile = (QuestTile)_shown[key];
                tile.Stretch(layout.TileHeight);
                Place(tile, placed.X, placed.Y);
                order.Add(key);
            }
            if (column.More > 0)
            {
                var more = (MoreTile)Element("more:" + column.Depth, made);
                more.Fill(column.More, layout.TileWidth);
                Place(more, column.X + QuestWeb.TileInset / 2, column.MoreY);
                order.Add("more:" + column.Depth);
            }
        }

        // What isn't in the web any more leaves it, fading where it stood (§12).
        var wanted = order.ToHashSet(StringComparer.Ordinal);
        var (newX, newY) = centre ? QuestWeb.Centre(layout, graph.Chosen, width, height) : (Math.Min(oldX, Math.Max(0, layout.Width - width)), Math.Min(oldY, Math.Max(0, layout.Height - height)));
        foreach (var key in _shown.Keys.Where(k => !wanted.Contains(k)).ToList())
        {
            var element = _shown[key];
            _shown.Remove(key);
            _tiles.Children.Remove(element);
            if (motion && before.TryGetValue(key, out var at))
                Leave(element, at.X + newX, at.Y + newY);
        }
        if (!_tiles.Children.Cast<FrameworkElement>().Select(e => (string)e.Tag).SequenceEqual(order))
        {
            _tiles.Children.Clear();
            foreach (var key in order)
                _tiles.Children.Add(_shown[key]);
        }

        DrawLines(layout);

        // The chosen quest scrolled into the middle where it must; a live update keeps where the web stood.
        _scroll.UpdateLayout();
        _scroll.ChangeView(newX, newY, null, disableAnimation: true);
        ShowFades(newX, newY);

        // The keyboard focus stays on its tile; where that went, on the web's scroller (§5).
        if (focused is not null)
        {
            if (_shown.ContainsValue(focused))
            {
                if (focused.FocusState == FocusState.Unfocused)
                    focused.Focus(focusState);
            }
            else if (focused is QuestTile)
            {
                _scroll.Focus(focusState == FocusState.Unfocused ? FocusState.Programmatic : focusState);
            }
        }

        if (!motion)
        {
            foreach (var element in _shown.Values)
                QuestMotion.Settle(element);
            QuestMotion.Settle(_lines);
            return;
        }
        // Another quest: those that stay travel from where they were drawn, new ones come in from 6 DIP below; the lines
        // wait hidden while the tiles travel, then fade in (§12).
        foreach (var key in order)
        {
            var element = _shown[key];
            var now = new Point(Canvas.GetLeft(element) - newX, Canvas.GetTop(element) - newY);
            if (made.Contains(key) || !before.TryGetValue(key, out var was))
            {
                QuestMotion.Stop(element);
                var shift = QuestMotion.Shift(element);
                (shift.X, shift.Y) = (0, 6);
                element.Opacity = 0;
                QuestMotion.Run(element, 0, 0, 1, 180, QuestMotion.Out, delay: 60);
                continue;
            }
            var (dx, dy) = (was.X - now.X, was.Y - now.Y);
            if (Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5)
            {
                QuestMotion.Settle(element);
                continue;
            }
            QuestMotion.Stop(element);
            var travel = QuestMotion.Shift(element);
            (travel.X, travel.Y) = (dx, dy);
            element.Opacity = 1;
            Canvas.SetZIndex(element, Math.Sqrt(dx * dx + dy * dy) > Raise ? 1 : 0);
            QuestMotion.Run(element, 0, 0, 1, 280, QuestMotion.InOut, done: () => Canvas.SetZIndex(element, 0));
        }
        QuestMotion.Stop(_lines);
        _lines.Opacity = 0;
        QuestMotion.Run(_lines, null, null, 1, 120, QuestMotion.Out, delay: 280);
    }

    // Where an element is drawn in the viewport now: its place, its travel, less the scroll.
    private static Point Drawn(FrameworkElement element, double scrollX, double scrollY)
    {
        var shift = QuestMotion.Shift(element);
        return new Point(Canvas.GetLeft(element) + shift.X - scrollX, Canvas.GetTop(element) + shift.Y - scrollY);
    }

    private static void Place(FrameworkElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
    }

    private void Clear()
    {
        _shown.Clear();
        _tiles.Children.Clear();
        _lines.Children.Clear();
        _leaving.Children.Clear();
        _layout = null;
        _content.Width = _content.Height = 0;
        ShowFades(0, 0);
    }

    // An element that goes fades where it stood, over the web, and is gone (§12).
    private void Leave(FrameworkElement element, double x, double y)
    {
        var shift = QuestMotion.Shift(element);
        QuestMotion.Stop(element);
        (shift.X, shift.Y) = (0, 0);
        element.IsHitTestVisible = false;
        Place(element, x, y);
        _leaving.Children.Add(element);
        QuestMotion.Run(element, null, null, 0, 150, QuestMotion.Out, done: () => _leaving.Children.Remove(element));
    }

    private FrameworkElement Element(string key, HashSet<string> made)
    {
        if (_shown.TryGetValue(key, out var element))
            return element;
        element = key.StartsWith("tile:", StringComparison.Ordinal) ? NewTile(key)
            : key.StartsWith("more:", StringComparison.Ordinal) ? new MoreTile { Tag = key }
            : Heading(key);
        _shown[key] = element;
        _tiles.Children.Add(element);
        made.Add(key);
        return element;
    }

    private QuestTile NewTile(string key)
    {
        var tile = new QuestTile { Tag = key };
        tile.Click += (_, _) =>
        {
            if (tile.QuestId is { } quest)
                Chosen?.Invoke(quest);
        };
        return tile;
    }

    // A column's head: a section label, 8 DIP from the top, over its tiles' left edge.
    private static TextBlock Heading(string key)
    {
        var head = new TextBlock { Tag = key, Style = (Style)Application.Current.Resources["EyebrowText"], Margin = new Thickness(0), TextTrimming = TextTrimming.CharacterEllipsis, IsHitTestVisible = false };
        Fit.SetMayTrim(head, true);
        AutomationProperties.SetHeadingLevel(head, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
        return head;
    }

    private static string Head(int depth) => depth switch
    {
        <= -2 => ViewTexts.QuestsWebBefore,
        -1 => ViewTexts.QuestsWebNeeds,
        0 => ViewTexts.QuestsWebThis,
        1 => ViewTexts.QuestsWebLeadsTo,
        _ => ViewTexts.QuestsWebAfter,
    };

    // ---- the lines ----

    // A curve from what is needed (its right middle) to what needs it (the left middle), bending halfway; a line to or
    // from the chosen quest Amber 2.5 DIP over the rest, LineStrong 1.5 DIP (§5).
    private void DrawLines(QuestWebLayout layout)
    {
        _lines.Children.Clear();
        foreach (var line in layout.Lines.OrderBy(l => l.Chosen))
        {
            var (c1, c2) = QuestWeb.Bends(line);
            var figure = new PathFigure { StartPoint = new Point(line.X1, line.Y1) };
            figure.Segments.Add(new BezierSegment { Point1 = new Point(c1, line.Y1), Point2 = new Point(c2, line.Y2), Point3 = new Point(line.X2, line.Y2) });
            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            _lines.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
            {
                Data = geometry,
                Stroke = Res(line.Chosen ? "AmberBrush" : "LineStrongBrush"),
                StrokeThickness = line.Chosen ? 2.5 : 1.5,
            });
        }
    }

    // ---- scrolling ----

    private static Rectangle Fade(bool horizontal)
    {
        var ground = ((SolidColorBrush)Res("GroundBrush")).Color;
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = horizontal ? new Point(1, 0) : new Point(0, 1) };
        brush.GradientStops.Add(new GradientStop { Color = Windows.UI.Color.FromArgb(0, ground.R, ground.G, ground.B), Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = ground, Offset = 1 });
        return new Rectangle
        {
            Fill = brush,
            IsHitTestVisible = false,
            Width = horizontal ? 48 : double.NaN,
            Height = horizontal ? double.NaN : 40,
            HorizontalAlignment = horizontal ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
            VerticalAlignment = horizontal ? VerticalAlignment.Stretch : VerticalAlignment.Bottom,
            Visibility = Visibility.Collapsed,
        };
    }

    private void ShowFades() => ShowFades(_scroll.HorizontalOffset, _scroll.VerticalOffset);

    // A fade shows while more of the web lies past that edge.
    private void ShowFades(double x, double y)
    {
        var (width, height) = (_layout?.Width ?? 0, _layout?.Height ?? 0);
        _fadeRight.Visibility = width - x - ActualWidth > 0.5 ? Visibility.Visible : Visibility.Collapsed;
        _fadeFoot.Visibility = height - y - ActualHeight > 0.5 ? Visibility.Visible : Visibility.Collapsed;
    }

    // A drag on the web's empty space moves it (a mouse or a pen; touch pans the scroller itself).
    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType == PointerDeviceType.Touch || !e.GetCurrentPoint(_content).Properties.IsLeftButtonPressed)
            return;
        _drag = (e.Pointer.PointerId, e.GetCurrentPoint(this).Position, _scroll.HorizontalOffset, _scroll.VerticalOffset);
        _content.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_drag is not { } drag || drag.Pointer != e.Pointer.PointerId)
            return;
        var at = e.GetCurrentPoint(this).Position;
        _scroll.ChangeView(drag.X - (at.X - drag.At.X), drag.Y - (at.Y - drag.At.Y), null, disableAnimation: true);
        e.Handled = true;
    }

    private void EndDrag(uint pointer)
    {
        if (_drag is { } drag && drag.Pointer == pointer)
        {
            _drag = null;
            _content.ReleasePointerCaptures();
        }
    }

    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];

    private static Style StyleOf(string key) => (Style)Application.Current.Resources[key];

    // ---- the parts ----

    /// <summary>The web's content: the grab pointer over its empty space (Windows has no grab hand; the move pointer).</summary>
    private sealed partial class WebCanvas : Canvas
    {
        public WebCanvas() => ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeAll);
    }

    /// <summary>
    /// A quest's tile (§5, *Tiles*): on Panel in a 1 DIP Line frame, padding 4 × 8: the type glyph, the name in up to two
    /// lines, "{trader} · {level}" under it, the K and L marks over the state mark at the right. Chosen: Raised with a
    /// 1.5 DIP Amber outline; active: a LineStrong frame; a search match and the pointer: the linked fill. Done: name and
    /// glyph Muted; failed: name Muted.
    /// </summary>
    private sealed partial class QuestTile : Button
    {
        private readonly Border _frame = new() { BorderThickness = new Thickness(1) };
        private readonly Rectangle _tint = new() { Fill = Res("LinkBrush"), IsHitTestVisible = false };
        private readonly KindGlyph _glyph = new() { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) };
        private readonly TextBlock _name = new() { FontSize = 12.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly TextBlock _line = new() { FontSize = 11, Foreground = Res("MutedBrush"), TextWrapping = TextWrapping.Wrap };
        private readonly Border _kappa = Mark();
        private readonly Border _lightkeeper = Mark();
        private readonly Grid _state = new() { MinWidth = 12, HorizontalAlignment = HorizontalAlignment.Right };
        private bool _match;
        private bool _over;

        public QuestTile()
        {
            Style = (Style)Application.Current.Resources["BareRowButton"];
            HorizontalAlignment = HorizontalAlignment.Left;
            VerticalContentAlignment = VerticalAlignment.Stretch;
            ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Arrow);
            var face = new Grid { Padding = new Thickness(8, 4, 8, 4), ColumnSpacing = 8 };
            face.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            face.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            face.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
            words.Children.Add(_name);
            words.Children.Add(_line);
            var marks = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, HorizontalAlignment = HorizontalAlignment.Right };
            marks.Children.Add(_kappa);
            marks.Children.Add(_lightkeeper);
            var side = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            side.Children.Add(marks);
            side.Children.Add(_state);
            Grid.SetColumn(words, 1);
            Grid.SetColumn(side, 2);
            face.Children.Add(_glyph);
            face.Children.Add(words);
            face.Children.Add(side);
            var ground = new Grid();
            ground.Children.Add(_tint);
            ground.Children.Add(face);
            _frame.Child = ground;
            Content = _frame;
            Fit.SetMayTrim(_name, true);
            AutomationProperties.SetAccessibilityView(_glyph, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            PointerEntered += (_, _) => Over(true);
            PointerExited += (_, _) => Over(false);
            PointerCanceled += (_, _) => Over(false);
        }

        public string? QuestId { get; private set; }

        /// <summary>Every tile of a web is as high as its tallest (NaN: as its words need, to measure them).</summary>
        public void Stretch(double height)
        {
            Height = height;
            _frame.Height = height;
        }

        private void Over(bool over)
        {
            _over = over;
            _tint.Opacity = _match || _over ? 1 : 0;
        }

        // K or L, as on a row: 9.5 bold in a 1 DIP LineStrong frame, its tooltip what it means.
        private static Border Mark()
        {
            var mark = new Border
            {
                BorderBrush = Res("LineStrongBrush"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(3, 0, 3, 0),
                Child = new TextBlock { FontSize = 9.5, FontWeight = Microsoft.UI.Text.FontWeights.Bold },
            };
            AutomationProperties.SetAccessibilityView(mark, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            return mark;
        }

        public void Fill(QuestWebTile tile, bool chosen, bool match)
        {
            var row = tile.Row;
            QuestId = row.QuestId;
            var quiet = row.Mark == QuestMark.Done;
            // The chosen outline over the active frame over the plain one.
            _frame.Background = Res(chosen ? "RaisedBrush" : "CardBrush");
            _frame.BorderBrush = Res(chosen ? "AmberBrush" : row.Mark == QuestMark.Active ? "LineStrongBrush" : "LineBrush");
            _frame.BorderThickness = new Thickness(chosen ? 1.5 : 1);
            _match = match;
            _tint.Opacity = _match || _over ? 1 : 0;
            _glyph.Kind = row.Kind;
            _glyph.Brush = Res(quiet ? "MutedBrush" : "AmberBrush");
            _name.Text = row.Name;
            _name.Foreground = Res(quiet || row.Mark == QuestMark.Failed ? "MutedBrush" : "InkBrush");
            _line.Text = row.Level > 0 ? ViewTexts.QuestsWebTileLine(trader: row.TraderName, level: row.Level) : row.TraderName;
            SetMark(_kappa, row.Kappa, ViewTexts.QuestsMarkKappaLetter, ViewTexts.QuestsMarkKappaTip);
            SetMark(_lightkeeper, row.Lightkeeper, ViewTexts.QuestsMarkLightkeeperLetter, ViewTexts.QuestsMarkLightkeeperTip);
            _state.Children.Clear();
            if (StateMark(row.Mark) is { } mark)
            {
                AutomationProperties.SetAccessibilityView(mark, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
                _state.Children.Add(mark);
            }
            var state = QuestList.StateWord(row.Mark);
            ToolTipService.SetToolTip(this, row.Level > 0
                ? ViewTexts.QuestsWebTileTip(quest: row.Name, trader: row.TraderName, level: row.Level, state: state)
                : ViewTexts.QuestsWebTileTipNoLevel(quest: row.Name, trader: row.TraderName, state: state));

            // A screen reader hears the row's name, Chosen, and what it needs and leads to, all of it (§5).
            AutomationProperties.SetName(this, QuestRows.SpokenName(row));
            AutomationProperties.SetItemStatus(this, chosen ? ViewTexts.QuestsChosen : "");
            AutomationProperties.SetHelpText(this, ViewTexts.QuestsWebRelations(needs: List(tile.Needs), leadsTo: List(tile.LeadsTo)));
        }

        private static string List(IReadOnlyList<QuestLink> links) =>
            links.Count == 0 ? ViewTexts.QuestsWebNone : string.Join(RuleTexts.ListSeparator, links.Select(l => l.Text).Distinct());

        private static void SetMark(Border mark, bool shown, string letter, string meaning)
        {
            mark.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            if (!shown)
                return;
            ((TextBlock)mark.Child).Text = letter;
            ToolTipService.SetToolTip(mark, meaning);
        }

        // As a row's: active a filled 9 DIP square in Amber, done a check in Muted, failed the word, not started none.
        private static FrameworkElement? StateMark(QuestMark mark) => mark switch
        {
            QuestMark.Active => new Rectangle { Width = 9, Height = 9, Fill = Res("AmberBrush"), HorizontalAlignment = HorizontalAlignment.Right },
            QuestMark.Done => new FontIcon { Glyph = "", FontSize = 11, Foreground = Res("MutedBrush"), HorizontalAlignment = HorizontalAlignment.Right },
            QuestMark.Failed => new TextBlock { Text = Caps.Of(QuestList.StateWord(mark)), Style = StyleOf("StatusText"), FontSize = 10.5, Foreground = Res("MutedBrush"), HorizontalAlignment = HorizontalAlignment.Right },
            _ => null,
        };
    }

    /// <summary>"+ n more" in a column's last slot (§5): 28 DIP high in a 1 DIP dashed LineStrong frame, Muted; not an
    /// action, no focus stop.</summary>
    private sealed partial class MoreTile : Grid
    {
        private readonly Rectangle _frame = new() { Stroke = Res("LineStrongBrush"), StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 3 } };
        private readonly TextBlock _words = new() { FontSize = 12, Foreground = Res("MutedBrush"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };

        public MoreTile()
        {
            MinHeight = QuestWeb.MoreHeight;
            IsHitTestVisible = false;
            Children.Add(_frame);
            Children.Add(_words);
        }

        public void Fill(int count, double width)
        {
            Width = width;
            _words.Text = ViewTexts.QuestsWebMore(count: count);
        }
    }
}
