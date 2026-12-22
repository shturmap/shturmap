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
/// A stable quest graph (§5), or an answer's goal graph (§6), in downward steps with rows fitting the width.
/// Selecting a drawn quest updates only its outline and paths, preserving tile positions and the scroll.
/// A new graph uses §12's tile motion; the native vertical scroller supports the wheel, keys and dragging empty space.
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
    private QuestGoalGraph? _goal;
    private string? _goalChosen;
    private IReadOnlySet<string>? _matching;
    private QuestWebLayout? _layout;
    private QuestGraphLayout? _goalLayout;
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
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollMode = ScrollMode.Enabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            ZoomMode = ZoomMode.Disabled,
            IsTabStop = false,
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

    /// <summary>The drawn web, retained while another of its quests is selected.</summary>
    public QuestWebGraph? Graph => _graph;

    /// <summary>
    /// Shows the web around a quest: <paramref name="matching"/> lights the quests a search matches (null while none is
    /// typed). A drawn choice keeps its layout and scroll. For a new graph, <paramref name="centre"/> brings the choice
    /// into view and <paramref name="motion"/> moves the tiles from where they were drawn (§12).
    /// </summary>
    public void Show(QuestWebGraph? graph, IReadOnlySet<string>? matching, bool motion, bool centre)
    {
        var retained = graph is not null && _goal is null && _graph is not null
            && _graph.Columns.SelectMany(c => c.Tiles).Any(t => t.QuestId == graph.Chosen);
        var selectionChanged = _graph?.Chosen != graph?.Chosen;
        _graph = graph is null ? null : QuestWeb.Select(_goal is null ? _graph : null, graph);
        _goal = null;
        Reach();
        _matching = matching;
        if (retained && _layout is not null)
        {
            if (selectionChanged)
                PaintWeb();
            else
                Lay(motion: false, centre: false);
            return;
        }
        Lay(motion, centre);
    }

    // With nothing drawn, or another view in its place, it takes no focus and isn't read out.
    private void Reach()
    {
        var drawn = _graph is not null || _goal is not null;
        _scroll.IsTabStop = drawn;
        AutomationProperties.SetAccessibilityView(_scroll, drawn ? Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Content : Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
    }

    // No measuring, placement or scroll change when choosing a tile already in the drawing.
    private void PaintWeb()
    {
        if (_graph is not { } graph || _layout is null)
            return;
        var paths = QuestWeb.Paths(graph);
        foreach (var tile in graph.Columns.SelectMany(c => c.Tiles))
        {
            if (_shown.GetValueOrDefault("tile:" + tile.QuestId) is QuestTile element)
            {
                element.Fill(tile, tile.QuestId == graph.Chosen, _matching?.Contains(tile.QuestId) == true);
                element.Dim(!paths.Contains(tile.QuestId));
            }
        }
        var fresh = graph.Columns.SelectMany(c => c.Tiles).ToDictionary(t => t.QuestId, StringComparer.Ordinal);
        _layout = QuestWeb.Highlight(_layout with
        {
            Columns = _layout.Columns.Select(c => c with
            {
                Tiles = c.Tiles.Select(p => p with { Tile = fresh[p.QuestId] }).ToList(),
            }).ToList(),
        }, graph);
        DrawLines(_layout);
    }

    /// <summary>
    /// Shows an answer's goal graph (§6): <paramref name="chosen"/> wears the chosen outline; <paramref name="top"/>
    /// scrolls to its first steps; <paramref name="motion"/> moves the tiles from where they were drawn (§12).
    /// </summary>
    public void ShowGraph(QuestGoalGraph graph, string? chosen, IReadOnlySet<string>? matching, bool motion, bool top)
    {
        var retained = _goal is { } drawn && _goalLayout is not null && chosen is not null
            && drawn.Tiles.Any(t => t.QuestId == chosen)
            && drawn.Tiles.Select(t => (t.QuestId, t.Step)).SequenceEqual(graph.Tiles.Select(t => (t.QuestId, t.Step)))
            && drawn.Edges.SequenceEqual(graph.Edges);
        var selectionChanged = _goalChosen != chosen;
        _goal = graph;
        _goalChosen = chosen;
        _graph = null;
        Reach();
        _matching = matching;
        if (retained && selectionChanged && !top)
        {
            var fresh = graph.Tiles.ToDictionary(t => t.QuestId, StringComparer.Ordinal);
            var layout = _goalLayout!;
            _goalLayout = layout with
            {
                Tiles = layout.Tiles.Select(t => t with { Tile = fresh[t.QuestId] }).ToList(),
            };
            PaintGoal();
            return;
        }
        Lay(motion, top);
    }

    private IReadOnlySet<string>? GoalPaths()
    {
        if (_goal is not { } graph || _goalChosen is not { } chosen || !graph.Tiles.Any(t => t.QuestId == chosen))
            return null;
        var web = new QuestWebGraph(chosen, graph.Tiles.GroupBy(t => t.Step).Select(g => new QuestWebColumnTiles(g.Key,
            g.Select(t => new QuestWebTile(t.Row, t.Step, t.Needs, t.LeadsTo)).ToList())).ToList());
        return QuestWeb.Paths(web);
    }

    private void PaintGoal()
    {
        if (_goal is not { } graph || _goalLayout is null)
            return;
        var paths = GoalPaths();
        foreach (var tile in graph.Tiles)
        {
            if (_shown.GetValueOrDefault("tile:" + tile.QuestId) is QuestTile element)
            {
                element.Fill(tile, tile.QuestId == _goalChosen, _matching?.Contains(tile.QuestId) == true);
                element.Dim(paths is not null && !paths.Contains(tile.QuestId));
            }
        }
        DrawGoalLines(_goalLayout);
    }

    /// <summary>The goal graph as laid out last, or null: the developer script's line.</summary>
    public QuestGraphLayout? GoalLayout => _goal is null ? null : _goalLayout;

    /// <summary>First steps: the graph scrolled to its top.</summary>
    public void FirstSteps() => _scroll.ChangeView(null, 0, null, disableAnimation: !Motion);

    /// <summary>Go to goal →: the tile brought into view, in the middle where it can.</summary>
    public void GoTo(string questId)
    {
        if (_goalLayout?.Tiles.FirstOrDefault(t => t.QuestId == questId) is not { } tile)
            return;
        var y = Math.Clamp(tile.Y + _goalLayout.TileHeight / 2 - _scroll.ViewportHeight / 2, 0, Math.Max(0, _goalLayout.Height - _scroll.ViewportHeight));
        _scroll.ChangeView(null, y, null, disableAnimation: !Motion);
    }

    /// <summary>Whether the scroller's own moves animate (the window's effects).</summary>
    public bool Motion { get; set; }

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

    // Each layout pass, so that one begun inside another (the size changing as the window's layout catches up) stops the
    // outer one.
    private readonly LayPasses _passes = new();
    private int _pass;

    private void Lay(bool motion, bool centre)
    {
        _pass = _passes.Begin();
        var (width, height) = (Math.Min(ActualWidth, _scroll.ViewportWidth > 0 ? _scroll.ViewportWidth : ActualWidth), ActualHeight);
        if (_goal is not null)
        {
            if (width >= 1 && height >= 1)
                LayGoal(motion, centre);
            return;
        }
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

        // Every tile, measured at the wrapping layout's width: the web takes its tallest (§1, *Content fit*).
        var tileWidth = QuestWeb.Lay(graph, width, height).TileWidth;
        var made = new HashSet<string>(StringComparer.Ordinal);
        var tallest = QuestWeb.TileHeight;
        foreach (var tile in graph.Columns.SelectMany(c => c.Tiles))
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
        _goalLayout = null;
        _content.Width = layout.Width;
        _content.Height = layout.Height;

        // Step heads and wrapped tiles, in Tab order from top to bottom.
        var order = new List<string>();
        var paths = QuestWeb.Paths(graph);
        var step = 0;
        foreach (var column in layout.Columns)
        {
            var head = (TextBlock)Element("head:" + column.Depth, made);
            head.Text = Caps.Of(ViewTexts.QuestsStep(n: ++step));
            Place(head, column.X, column.HeadY + 4);
            head.Width = Math.Max(1, width - QuestAnswers.InsetLeft - QuestAnswers.InsetRight);
            order.Add("head:" + column.Depth);
            foreach (var placed in column.Tiles)
            {
                var key = "tile:" + placed.QuestId;
                var tile = (QuestTile)_shown[key];
                tile.Stretch(layout.TileHeight);
                tile.Dim(!paths.Contains(placed.QuestId));
                Place(tile, placed.X, placed.Y);
                order.Add(key);
            }
        }

        var (newX, newY) = centre ? QuestWeb.Centre(layout, graph.Chosen, width, height) : (0, Math.Min(oldY, Math.Max(0, layout.Height - height)));
        DrawLines(layout);
        Finish(order, made, before, focused, focusState, newX, newY, motion);
        PaintWeb();
    }

    // The goal graph (§6): per step a head, then its tiles across in rows; lines from a tile's foot to the next one's top.
    private void LayGoal(bool motion, bool top)
    {
        var graph = _goal!;
        var (width, height) = (Math.Min(ActualWidth, _scroll.ViewportWidth > 0 ? _scroll.ViewportWidth : ActualWidth), ActualHeight);
        var oldY = _scroll.VerticalOffset;
        var before = new Dictionary<string, Point>(StringComparer.Ordinal);
        if (motion)
        {
            foreach (var (key, element) in _shown)
                before[key] = Drawn(element, _scroll.HorizontalOffset, oldY);
        }
        var focused = _shown.Values.OfType<Control>().FirstOrDefault(c => c.FocusState != FocusState.Unfocused);
        var focusState = focused?.FocusState ?? FocusState.Unfocused;

        // Every tile at the width the layout gives it, measured: the graph takes its tallest (§1, *Content fit*).
        var tileWidth = QuestAnswers.Lay(graph, width).TileWidth;
        var made = new HashSet<string>(StringComparer.Ordinal);
        var tallest = QuestAnswers.TileHeight;
        foreach (var tile in graph.Tiles)
        {
            var element = (QuestTile)Element("tile:" + tile.QuestId, made);
            element.Fill(tile, tile.QuestId == _goalChosen, _matching?.Contains(tile.QuestId) == true);
            element.Width = tileWidth;
            element.Stretch(double.NaN);
            TextScale.Probe(element);
            element.Measure(new Size(tileWidth, double.PositiveInfinity));
            tallest = Math.Max(tallest, Math.Ceiling(element.DesiredSize.Height));
        }
        var layout = QuestAnswers.Lay(graph, width, tallest);
        _goalLayout = layout;
        _layout = null;
        _content.Width = Math.Min(width, Math.Max(layout.Width, width));
        _content.Height = Math.Max(height, layout.Height);

        var order = new List<string>();
        var steps = layout.Tiles.GroupBy(t => t.Tile.Step).OrderBy(g => g.Key).ToList();
        for (var i = 0; i < layout.Heads.Count; i++)
        {
            var key = "step:" + i;
            var head = (TextBlock)Element(key, made);
            var n = i + 1;
            head.Text = Caps.Of(graph.GoalStep && i == layout.Heads.Count - 1 ? ViewTexts.QuestsStepGoal(n: n) : ViewTexts.QuestsStep(n: n));
            head.Width = Math.Max(1, width - QuestAnswers.InsetLeft - QuestAnswers.InsetRight);
            Place(head, Math.Min(QuestAnswers.InsetLeft, Math.Max(0, width - 1)), layout.Heads[i].Y + 4);
            order.Add(key);
            if (i < steps.Count)
            {
                foreach (var placed in steps[i])
                {
                    var tileKey = "tile:" + placed.QuestId;
                    var tile = (QuestTile)_shown[tileKey];
                    tile.Stretch(layout.TileHeight);
                    Place(tile, placed.X, placed.Y);
                    order.Add(tileKey);
                }
            }
        }
        var newY = top ? 0 : Math.Min(oldY, Math.Max(0, _content.Height - height));
        DrawGoalLines(layout);
        Finish(order, made, before, focused, focusState, 0, newY, motion);
        PaintGoal();
    }

    // What both forms share once placed: what isn't shown any more leaves, fading where it stood; the Tab order; the scroll;
    // the focus kept; and the travel of those that stay (§12).
    private void Finish(List<string> order, HashSet<string> made, Dictionary<string, Point> before, Control? focused, FocusState focusState,
        double newX, double newY, bool motion)
    {
        var pass = _pass;
        // What isn't shown any more leaves, fading where it stood (§12).
        var wanted = order.ToHashSet(StringComparer.Ordinal);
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

        // The chosen quest scrolled into the middle where it must; a live update keeps where the web stood.
        _scroll.UpdateLayout();
        // The web's size changed in that layout and it was laid out again at its new size: that pass did it all.
        if (!_passes.Current(pass))
            return;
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
            // Beyond 60 DIP it casts a shadow for the travel only (§12).
            if (Math.Sqrt(dx * dx + dy * dy) > QuestMotion.ShadowBeyond && element is ILiftable lifted)
                QuestMotion.Lift(lifted);
            QuestMotion.Run(element, 0, 0, 1, 280, QuestMotion.InOut, done: () =>
            {
                Canvas.SetZIndex(element, 0);
                if (element is ILiftable landed)
                    QuestMotion.Drop(landed.LiftHost);
            });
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

    // A step's head above its rows of tiles.
    private static TextBlock Heading(string key)
    {
        var head = new TextBlock { Tag = key, Style = (Style)Application.Current.Resources["EyebrowText"], Margin = new Thickness(0), TextTrimming = TextTrimming.CharacterEllipsis, IsHitTestVisible = false };
        Fit.SetMayTrim(head, true);
        AutomationProperties.SetHeadingLevel(head, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
        return head;
    }

    // ---- the lines ----

    // Foot to top, routing past intervening tiles; the selected paths Amber over the remaining lines (§5).
    private void DrawLines(QuestWebLayout layout)
    {
        _lines.Children.Clear();
        foreach (var line in layout.Lines.OrderBy(l => l.Chosen))
        {
            var figure = new PathFigure { StartPoint = new Point(line.X1, line.Y1) };
            if (line.Via is { } via)
            {
                var (down, up) = (line.Y1 + QuestAnswers.RowGap / 2, line.Y2 - QuestAnswers.RowGap / 2);
                foreach (var point in new[] { new Point(line.X1, down), new Point(via, down), new Point(via, up), new Point(line.X2, up), new Point(line.X2, line.Y2) })
                    figure.Segments.Add(new LineSegment { Point = point });
            }
            else
            {
                var middle = (line.Y1 + line.Y2) / 2;
                figure.Segments.Add(new BezierSegment { Point1 = new Point(line.X1, middle), Point2 = new Point(line.X2, middle), Point3 = new Point(line.X2, line.Y2) });
            }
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

    // The goal graph's lines (§6): from a tile's foot centre to the next one's top centre, bending halfway; on the longest
    // chain Amber 2.5 DIP over the rest, LineStrong 1.5 DIP; a need for an active or failed state, and a route's line into
    // the quest where the routes join, dashed 4, 4.
    private void DrawGoalLines(QuestGraphLayout layout)
    {
        _lines.Children.Clear();
        var paths = GoalPaths();
        foreach (var line in layout.Lines.OrderBy(l => l.OnChain))
        {
            var middle = (line.Y1 + line.Y2) / 2;
            var figure = new PathFigure { StartPoint = new Point(line.X1, line.Y1) };
            if (line.Via is { } via)
            {
                // Past tiles: under its start into the gap between columns, down it, and over to its end (build ruling).
                var (down, up) = (line.Y1 + QuestAnswers.RowGap / 2, line.Y2 - QuestAnswers.RowGap / 2);
                foreach (var point in new[] { new Point(line.X1, down), new Point(via, down), new Point(via, up), new Point(line.X2, up), new Point(line.X2, line.Y2) })
                    figure.Segments.Add(new LineSegment { Point = point });
            }
            else
                figure.Segments.Add(new BezierSegment { Point1 = new Point(line.X1, middle), Point2 = new Point(line.X2, middle), Point3 = new Point(line.X2, line.Y2) });
            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            var thickness = line.OnChain ? 2.5 : 1.5;
            var path = new Microsoft.UI.Xaml.Shapes.Path
            {
                Data = geometry, Stroke = Res(line.OnChain ? "AmberBrush" : "LineStrongBrush"), StrokeThickness = thickness,
                Opacity = paths is not null && (!paths.Contains(line.From) || !paths.Contains(line.To)) ? 0.72 : 1,
            };
            // A dash array counts in strokes: 4 DIP on, 4 off.
            if (line.Dashed)
                path.StrokeDashArray = new DoubleCollection { 4 / thickness, 4 / thickness };
            _lines.Children.Add(path);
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
        var (width, height) = _layout is null && _goalLayout is null ? (0, 0) : (_content.Width, _content.Height);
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
    private sealed partial class QuestTile : Button, ILiftable
    {
        public Panel LiftHost => (Panel)_frame.Child;

        public Windows.UI.Color LiftGround => (_frame.Background as SolidColorBrush)?.Color ?? Microsoft.UI.Colors.Black;

        private readonly Border _frame = new() { BorderThickness = new Thickness(1) };
        private readonly Rectangle _tint = new() { Fill = Res("LinkBrush"), IsHitTestVisible = false };
        private readonly KindGlyph _glyph = new() { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) };
        private readonly TextBlock _name = new() { FontSize = 12.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly TextBlock _line = new() { FontSize = 11, Foreground = Res("MutedBrush"), TextWrapping = TextWrapping.Wrap };
        private readonly TextBlock _stateLine = new() { FontSize = 11, Foreground = Res("MutedBrush"), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };

        // A story quest's progress possibly out of date (§19): POSSIBLY OUT OF DATE behind a dotted 2 DIP Amber rule, over
        // its state line.
        private readonly Grid _stale = StaleMark();
        private readonly TextBlock _chainWord = new() { FontSize = 11, Foreground = Res("AmberBrush"), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 2, 0, 0) };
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
            // The name and trader line beside the marks; the state lines under both, the marks' width theirs too, so a
            // narrow tile at a large text size keeps their words whole.
            var body = new Grid { VerticalAlignment = VerticalAlignment.Center, ColumnSpacing = 8, RowSpacing = 1 };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
            words.Children.Add(_name);
            words.Children.Add(_line);
            var lower = new StackPanel { Spacing = 1 };
            lower.Children.Add(_stale);
            lower.Children.Add(_stateLine);
            lower.Children.Add(_chainWord);
            var marks = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, HorizontalAlignment = HorizontalAlignment.Right };
            marks.Children.Add(_kappa);
            marks.Children.Add(_lightkeeper);
            var side = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
            side.Children.Add(marks);
            side.Children.Add(_state);
            Grid.SetColumn(side, 1);
            Grid.SetRow(lower, 1);
            Grid.SetColumnSpan(lower, 2);
            body.Children.Add(words);
            body.Children.Add(side);
            body.Children.Add(lower);
            Grid.SetColumn(body, 1);
            face.Children.Add(_glyph);
            face.Children.Add(body);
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

        public void Dim(bool dim) => _frame.Opacity = dim ? 0.72 : 1;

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

        private static Grid StaleMark()
        {
            var mark = new Grid { Margin = new Thickness(0, 2, 0, 1), Visibility = Visibility.Collapsed };
            mark.Children.Add(new Microsoft.UI.Xaml.Shapes.Line
            {
                X1 = 1, Y1 = 0, X2 = 1, Y2 = 1, Stretch = Microsoft.UI.Xaml.Media.Stretch.Fill, Stroke = Res("AmberBrush"), StrokeThickness = 2,
                StrokeDashArray = new Microsoft.UI.Xaml.Media.DoubleCollection { 1, 1 }, HorizontalAlignment = HorizontalAlignment.Left,
            });
            mark.Children.Add(new TextBlock
            {
                Text = Caps.Of(SessionTexts.StoryStale), Style = (Style)Application.Current.Resources["StatusText"], Foreground = Res("AmberBrush"),
                Margin = new Thickness(8, 0, 0, 0), TextWrapping = TextWrapping.Wrap,
            });
            return mark;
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
            // A story quest's progress in the state's place, on a line of its own (§3, §5, §19).
            _stateLine.Text = tile.Row.Progress?.Word ?? "";
            _stateLine.Visibility = tile.Row.Progress is not null ? Visibility.Visible : Visibility.Collapsed;
            _stale.Visibility = tile.Row.Progress is { Stale: true } ? Visibility.Visible : Visibility.Collapsed;
            _chainWord.Visibility = Visibility.Collapsed;
            Fill(tile.Row, tile.Needs, tile.LeadsTo, chosen, match, onChain: false);
            _line.Text = tile.Row.Level > 0 ? ViewTexts.QuestsWebTileLine(trader: tile.Row.TraderName, level: tile.Row.Level) : tile.Row.TraderName;
        }

        /// <summary>A goal graph's tile (§6): §5's tile with its state on a line of its own, "━ Longest chain" at its foot
        /// on the chain and a 1 DIP Amber frame; "No level" where the data names none.</summary>
        public void Fill(QuestGraphTile tile, bool chosen, bool match)
        {
            Dim(false);
            Fill(tile.Row, tile.Needs, tile.LeadsTo, chosen, match, tile.OnChain);
            var row = tile.Row;
            _line.Text = ViewTexts.QuestsWebTileLine(trader: row.TraderName, level: row.Level > 0 ? row.Level.ToString(Core.UiLanguage.Culture) : SessionTexts.QuestViewNoLevel);
            _stateLine.Text = tile.Row.Progress is { Stale: true } progress ? progress.Word : tile.State;
            _stateLine.Visibility = Visibility.Visible;
            _stale.Visibility = tile.Row.Progress is { Stale: true } ? Visibility.Visible : Visibility.Collapsed;
            _chainWord.Text = ViewTexts.QuestsTileChain;
            _chainWord.Visibility = tile.OnChain ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Fill(QuestRow row, IReadOnlyList<QuestLink> needs, IReadOnlyList<QuestLink> leadsTo, bool chosen, bool match, bool onChain)
        {
            QuestId = row.QuestId;
            var quiet = row.Mark == QuestMark.Done;
            // The chosen outline over the chain's frame over the active one over the plain one.
            _frame.Background = Res(chosen ? "RaisedBrush" : "CardBrush");
            _frame.BorderBrush = Res(chosen || onChain ? "AmberBrush" : row.Mark == QuestMark.Active ? "LineStrongBrush" : "LineBrush");
            _frame.BorderThickness = new Thickness(chosen ? 1.5 : 1);
            _match = match;
            _tint.Opacity = _match || _over ? 1 : 0;
            _glyph.Kind = row.Kind;
            _glyph.Brush = Res(quiet ? "MutedBrush" : "AmberBrush");
            _name.Text = row.Name;
            _name.Foreground = Res(quiet || row.Mark == QuestMark.Failed ? "MutedBrush" : "InkBrush");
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
            AutomationProperties.SetHelpText(this, ViewTexts.QuestsWebRelations(needs: List(needs), leadsTo: List(leadsTo)));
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

}
