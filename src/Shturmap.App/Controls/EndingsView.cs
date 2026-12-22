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
using static Shturmap.App.Controls.EndingsPieces;

namespace Shturmap.App.Controls;

/// <summary>
/// A story chapter's endings in the middle of Quests (docs/QUESTVIEW.md §21): the graph of its decisions, from the first part at
/// the top to the endings at the foot, scrolling down only. What the player unfolded stays until another chapter or game mode.
/// Choosing an ending, a decision or a part paints the graph and moves nothing; a graph with other boxes uses §12's motion.
/// </summary>
internal sealed partial class EndingsView : Grid
{
    // A box travelling further than this draws above the rest (§12).
    private const double Raise = 8;

    // The least height the head leaves the graph; under it the head scrolls with the graph.
    private const double LeastGraph = 200;

    // How far down the player's place stands once it is brought into view.
    private const double BringTo = 0.12;

    private readonly EndingsHeadView _head = new();
    private readonly StackPanel _page = new() { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly ScrollViewer _scroll;
    private readonly GrabCanvas _content = new() { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), HorizontalAlignment = HorizontalAlignment.Left };
    private readonly Canvas _lines = new() { IsHitTestVisible = false };
    private readonly Canvas _boxes = new();
    private readonly Canvas _leaving = new() { IsHitTestVisible = false };
    private readonly Rectangle _fade;
    private readonly Dictionary<string, EndingsBoxView> _shown = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Rectangle> _drawn = new(StringComparer.Ordinal);
    private readonly HashSet<string> _open = new(StringComparer.Ordinal);
    private readonly LayPasses _passes = new();
    private bool _doneShown;
    private StoryPath? _path;
    private string? _chosen;
    private string? _details;
    private string? _language;

    // The head's height where it scrolls with the graph, else 0; the viewport's height.
    private double _above, _view;

    // Where the player stood when the graph last brought it into view; null before it did.
    private string? _brought;
    private (uint Pointer, Point At, double Y)? _drag;

    public EndingsView()
    {
        _content.Children.Add(_lines);
        _content.Children.Add(_boxes);
        _content.Children.Add(_leaving);
        _page.Children.Add(_content);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Children.Add(_head);
        _head.Pressed += key =>
        {
            Pressed?.Invoke(key);
            // What the next step or the next decision names lies somewhere in the graph.
            if (key.StartsWith("part:", StringComparison.Ordinal) || key.StartsWith("fork:", StringComparison.Ordinal))
                Bring(key);
        };
        _scroll = new ScrollViewer
        {
            Content = _page,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollMode = ScrollMode.Enabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            ZoomMode = ZoomMode.Disabled,
            IsTabStop = true,
            UseSystemFocusVisuals = true,
            FontFamily = (FontFamily)Application.Current.Resources["UiFont"],
            Foreground = Res("InkBrush"),
        };
        SetRow(_scroll, 1);
        Children.Add(_scroll);
        // Ground fading in at the foot (40 DIP) while more of the graph lies there.
        var ground = Colour("GroundBrush");
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        brush.GradientStops.Add(new GradientStop { Color = Windows.UI.Color.FromArgb(0, ground.R, ground.G, ground.B), Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = ground, Offset = 1 });
        _fade = new Rectangle { Fill = brush, Height = 40, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        SetRow(_fade, 1);
        Children.Add(_fade);

        _scroll.ViewChanged += (_, _) => ShowFade(_scroll.VerticalOffset);
        SizeChanged += (_, e) =>
        {
            if (Math.Abs(e.NewSize.Width - e.PreviousSize.Width) >= 0.5 || Math.Abs(e.NewSize.Height - e.PreviousSize.Height) >= 0.5)
                Lay(motion: false);
        };
        _content.PointerPressed += OnPressed;
        _content.PointerMoved += OnMoved;
        _content.PointerReleased += (_, e) => EndDrag(e.Pointer.PointerId);
        _content.PointerCaptureLost += (_, e) => EndDrag(e.Pointer.PointerId);
    }

    /// <summary>Something clicked, by its key: a part's row, a decision or one of its answers, or an ending in the graph
    /// ("part:…", "fork:…", "end:…"), the same of a box above it, a card ("card:…") or <see cref="EndingsHeadView.All"/>.</summary>
    public event Action<string>? Pressed;

    /// <summary>The graph's scroller: PgUp and PgDn while the focus is in it.</summary>
    public ScrollViewer Scroll => _scroll;

    /// <summary>Whether the scroller's own moves animate (the window's effects).</summary>
    public bool Motion { get; set; }

    /// <summary>The graph as laid out last, or null: the developer script's line.</summary>
    public EndingsLayout? Layout { get; private set; }

    /// <summary>The chapter drawn; null for none.</summary>
    public StoryPath? Path => _path;

    /// <param name="chosen">The ending whose way is lit.</param>
    /// <param name="details">What the details show, by its key.</param>
    public void Show(StoryPath path, string? chosen, string? details, bool motion)
    {
        if (ReferenceEquals(path, _path) && chosen == _chosen && details == _details && _language == Core.UiLanguage.Code)
            return;
        if (_path is { } was && was.Endings.Chapter != path.Endings.Chapter)
            Forget();
        (_path, _chosen, _details, _language) = (path, chosen, details, Core.UiLanguage.Code);
        AutomationProperties.SetName(_scroll, ViewTexts.EndingsGraphName(chapter: path.ChapterName));
        Lay(motion);
    }

    /// <summary>Nothing drawn and nothing unfolded: another chapter or game mode.</summary>
    public void Forget()
    {
        (_path, _chosen, _details, _brought, Layout) = (null, null, null, null, null);
        _open.Clear();
        _doneShown = false;
        _shown.Clear();
        _drawn.Clear();
        _boxes.Children.Clear();
        _lines.Children.Clear();
        _leaving.Children.Clear();
        _content.Height = 0;
        ShowFade(0);
    }

    /// <summary>The text size changed: every box measured again at it.</summary>
    public void Refit() => Lay(motion: false);

    /// <summary>Brings a part, a decision or an ending into view, where the graph shows it; a part folded away, its stretch.</summary>
    public void Bring(string key)
    {
        if (Layout is not { } layout || _path is not { } path)
            return;
        var place = layout.Boxes.FirstOrDefault(b => _shown[b.Box.Key].Buttons.Any(x => x.Action == key))
            ?? layout.Boxes.FirstOrDefault(b => b.Box is EndingsStretchBox stretch && path.Words.Stretches.First(s => s.Id == stretch.Id).Parts.Any(p => key == "part:" + p.Part + (p.Continued ? "+" : "")));
        if (place is not null)
            _scroll.ChangeView(null, Top(place.Y), null, disableAnimation: !Motion);
    }

    /// <summary>A shown button in the graph, else above it, by what it does; or null.</summary>
    public EndingsButton? ButtonOf(string action) => _shown.Values.SelectMany(b => b.Buttons).FirstOrDefault(b => b.Action == action) ?? _head.ButtonOf(action);

#if DEVTOOLS
    /// <summary>The developer script's "quests endings": something in the graph clicked, through the code its click calls.</summary>
    public bool DevClick(string action)
    {
        if (action.StartsWith("done:", StringComparison.Ordinal) ? !_shown.ContainsKey("stretch:" + action[5..]) : ButtonOf(action) is null)
            return false;
        OnPressedBox(action);
        return true;
    }
#endif

    private void OnPressedBox(string action)
    {
        if (action == "past")
            _doneShown = !_doneShown;
        else if (action.StartsWith("done:", StringComparison.Ordinal))
            _open.Add(action);
        else if (action.StartsWith("stretch:", StringComparison.Ordinal))
        {
            var id = action["stretch:".Length..];
            if (!_open.Remove(id))
                _open.Add(id);
            else
                _open.Remove("done:" + id);
        }
        else
        {
            Pressed?.Invoke(action);
            return;
        }
        Lay(Motion);
    }

    // ---- the layout ----

    private double Top(double y) => Math.Clamp(_above + y - _view * BringTo, 0, Math.Max(0, _above + (Layout?.Height ?? 0) - _view));

    // The head over the graph, or in a low window at the top of what scrolls.
    private void PlaceHead(StoryPath path, double width, double height, bool motion)
    {
        _head.Show(EndingsHead.Of(path, _chosen), width, motion);
        TextScale.Probe(_head);
        _head.Width = width;
        _head.Measure(new Size(width, double.PositiveInfinity));
        var tall = _head.DesiredSize.Height;
        var inside = height - tall < LeastGraph;
        if (inside != ReferenceEquals(_head.Parent, _page))
        {
            var focused = FocusManager.GetFocusedElement(XamlRoot) as EndingsButton;
            var how = focused is not null && Holds(_head, focused) ? focused.FocusState : FocusState.Unfocused;
            ((Panel)_head.Parent).Children.Remove(_head);
            (inside ? _page.Children : Children).Insert(0, _head);
            if (how != FocusState.Unfocused)
                focused!.Focus(how);
        }
        (_above, _view) = inside ? (tall, height) : (0, height - tall);
    }

    private void Lay(bool motion)
    {
        var pass = _passes.Begin();
        var (width, height) = (Math.Min(ActualWidth, _scroll.ViewportWidth > 0 ? _scroll.ViewportWidth : ActualWidth), ActualHeight);
        if (_path is not { } path || width < 1 || height < 1)
            return;
        PlaceHead(path, ActualWidth, height, motion);
        var graph = EndingsGraph.Build(path, _chosen, _doneShown, _open);
        var oldY = _scroll.VerticalOffset;
        // Where everything is drawn now in the viewport, travel included, before anything changes.
        var before = motion ? _shown.ToDictionary(b => b.Key, b => Canvas.GetTop(b.Value) + QuestMotion.Shift(b.Value).Y - oldY, StringComparer.Ordinal) : [];
        var beforeX = motion ? _shown.ToDictionary(b => b.Key, b => Canvas.GetLeft(b.Value) + QuestMotion.Shift(b.Value).X, StringComparer.Ordinal) : [];
        var focused = FocusManager.GetFocusedElement(XamlRoot) as Control;
        var focusBox = focused is null ? null : _shown.FirstOrDefault(b => Holds(b.Value, focused)).Key;
        var focusState = focused?.FocusState ?? FocusState.Unfocused;
        var focusAction = (focused as EndingsButton)?.Action;

        var made = new HashSet<string>(StringComparer.Ordinal);
        var layout = EndingsLayout.Of(graph, width, TextScale.Effective, (box, room) =>
        {
            var view = View(box.Key, made);
            view.Fill(box, room);
            view.Width = room;
            view.Height = double.NaN;
            // A new box takes the window's text size before it is measured, as those already shown have it (§1).
            TextScale.Probe(view);
            view.Measure(new Size(room, double.PositiveInfinity));
            return Math.Ceiling(view.DesiredSize.Height);
        });
        Layout = layout;
        _page.Width = _content.Width = layout.Width;
        _content.Height = layout.Height;
        var way = _chosen is { } chosen && !path.IsOpen(chosen) ? "MutedBrush" : "AmberBrush";
        var order = new List<string>();
        foreach (var place in layout.Boxes)
        {
            var view = _shown[place.Box.Key];
            // The same key can stand at another width than it was measured at last.
            view.Fill(place.Box, place.Width);
            (view.Width, view.Height) = (place.Width, place.Height);
            Canvas.SetLeft(view, place.X);
            Canvas.SetTop(view, place.Y);
            view.Paint(_details, way, motion && !made.Contains(place.Box.Key));
            order.Add(place.Box.Key);
        }
        var wanted = order.ToHashSet(StringComparer.Ordinal);
        var moved = made.Count > 0 || _shown.Keys.Any(k => !wanted.Contains(k));

        // Where the player is comes into view the first time the graph shows, and after a reading moved it.
        var now = layout.Boxes.FirstOrDefault(b => b.Box.Now);
        var at = now is null ? "" : now.Box is EndingsStretchBox stretch ? stretch.Rows.FirstOrDefault(r => r.Step.Now)?.Key ?? now.Box.Key : now.Box.Key;
        var newY = Math.Min(oldY, Math.Max(0, _above + layout.Height - _view));
        if (_brought != at)
        {
            newY = now is null ? 0 : Top(now.Y);
            _brought = at;
        }

        Leave(wanted, motion, before, newY);
        DrawLines(layout, way, motion && !moved);
        if (!_boxes.Children.Cast<FrameworkElement>().Select(e => (string)e.Tag).SequenceEqual(order))
        {
            _boxes.Children.Clear();
            foreach (var key in order)
                _boxes.Children.Add(_shown[key]);
        }
        _scroll.UpdateLayout();
        // The graph's size changed in that layout and it was laid out again: that pass did it all.
        if (!_passes.Current(pass))
            return;
        // A scroll under way goes on where nothing moved.
        if (Math.Abs(newY - _scroll.VerticalOffset) >= 0.5)
            _scroll.ChangeView(null, newY, null, disableAnimation: true);
        ShowFade(newY);
        KeepFocus(focusBox, focusAction, focusState);
        Travel(order, made, before, beforeX, newY, motion);
    }

    private EndingsBoxView View(string key, HashSet<string> made)
    {
        if (_shown.TryGetValue(key, out var view))
            return view;
        view = new EndingsBoxView { Tag = key };
        view.Pressed += OnPressedBox;
        _shown[key] = view;
        _boxes.Children.Add(view);
        made.Add(key);
        return view;
    }

    // What isn't shown any more fades where it stood (§12).
    private void Leave(HashSet<string> wanted, bool motion, Dictionary<string, double> before, double newY)
    {
        foreach (var key in _shown.Keys.Where(k => !wanted.Contains(k)).ToList())
        {
            var view = _shown[key];
            _shown.Remove(key);
            _boxes.Children.Remove(view);
            if (!motion || !before.TryGetValue(key, out var top))
                continue;
            var shift = QuestMotion.Shift(view);
            QuestMotion.Stop(view);
            Canvas.SetLeft(view, Canvas.GetLeft(view) + shift.X);
            Canvas.SetTop(view, top + newY);
            (shift.X, shift.Y) = (0, 0);
            view.IsHitTestVisible = false;
            _leaving.Children.Add(view);
            QuestMotion.Run(view, null, null, 0, 150, QuestMotion.Out, done: () => _leaving.Children.Remove(view));
        }
    }

    // The keyboard's focus stays on what had it; where that went, on its box, else on the graph's scroller.
    private void KeepFocus(string? box, string? action, FocusState state)
    {
        if (box is null)
            return;
        var how = state == FocusState.Unfocused ? FocusState.Programmatic : state;
        var to = action is null ? null : ButtonOf(action);
        to ??= _shown.GetValueOrDefault(box)?.Buttons.FirstOrDefault();
        if (to is null)
            _scroll.Focus(how);
        else if (to.FocusState == FocusState.Unfocused)
            to.Focus(how);
    }

    // Those that stay travel from where they were drawn, new ones come in from 6 DIP below; the lines wait hidden while the
    // boxes travel, then fade in (§12). Where nothing travels, nothing hides.
    private void Travel(List<string> order, HashSet<string> made, Dictionary<string, double> before, Dictionary<string, double> beforeX, double newY, bool motion)
    {
        if (!motion)
        {
            foreach (var view in _shown.Values)
                QuestMotion.Settle(view);
            QuestMotion.Settle(_lines);
            return;
        }
        var travels = false;
        foreach (var key in order)
        {
            var view = _shown[key];
            if (made.Contains(key) || !before.TryGetValue(key, out var was))
            {
                QuestMotion.Stop(view);
                var shift = QuestMotion.Shift(view);
                (shift.X, shift.Y) = (0, 6);
                view.Opacity = 0;
                QuestMotion.Run(view, 0, 0, 1, 180, QuestMotion.Out, delay: 60);
                travels = true;
                continue;
            }
            var (dx, dy) = (beforeX[key] - Canvas.GetLeft(view), was - (Canvas.GetTop(view) - newY));
            if (Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5)
            {
                QuestMotion.Settle(view);
                continue;
            }
            travels = true;
            QuestMotion.Stop(view);
            var travel = QuestMotion.Shift(view);
            (travel.X, travel.Y) = (dx, dy);
            view.Opacity = 1;
            var far = Math.Sqrt(dx * dx + dy * dy);
            Canvas.SetZIndex(view, far > Raise ? 1 : 0);
            // Beyond 60 DIP it casts a shadow for the travel only (§12).
            if (far > QuestMotion.ShadowBeyond)
                QuestMotion.Lift(view);
            QuestMotion.Run(view, 0, 0, 1, 280, QuestMotion.InOut, done: () =>
            {
                Canvas.SetZIndex(view, 0);
                QuestMotion.Drop(view.LiftHost);
            });
        }
        if (!travels)
            return;
        QuestMotion.Stop(_lines);
        _lines.Opacity = 0;
        QuestMotion.Run(_lines, null, null, 1, 120, QuestMotion.Out, delay: 280);
    }

    // The lit way's lines over the others, each fading from its old colour where the graph stands still.
    private void DrawLines(EndingsLayout layout, string way, bool motion)
    {
        var wanted = layout.Lines.Select(l => l.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var key in _drawn.Keys.Where(k => !wanted.Contains(k)).ToList())
        {
            _lines.Children.Remove(_drawn[key]);
            _drawn.Remove(key);
        }
        foreach (var line in layout.Lines)
        {
            if (!_drawn.TryGetValue(line.Key, out var drawn))
            {
                _drawn[line.Key] = drawn = new Rectangle { Fill = Own("LineStrongBrush") };
                _lines.Children.Add(drawn);
            }
            (drawn.Width, drawn.Height) = (line.Width, line.Height);
            Canvas.SetLeft(drawn, line.X);
            Canvas.SetTop(drawn, line.Y);
            Canvas.SetZIndex(drawn, line.Light == EndingsLight.Way ? 1 : 0);
            Fade((SolidColorBrush)drawn.Fill, Colour(line.Light == EndingsLight.Way ? way : "LineStrongBrush"), motion);
            var opacity = line.Light != EndingsLight.Dim ? 1 : line.Across ? DimAcross : DimLine;
            if (motion && Math.Abs(drawn.Opacity - opacity) > 0.01)
                QuestMotion.Run(drawn, null, null, opacity, 180, QuestMotion.Out);
            else
            {
                QuestMotion.Stop(drawn);
                drawn.Opacity = opacity;
            }
        }
    }

    // ---- scrolling ----

    private void ShowFade(double y) =>
        _fade.Visibility = Layout is { } layout && _above + layout.Height - y - _scroll.ActualHeight > 0.5 ? Visibility.Visible : Visibility.Collapsed;

    // A drag on the graph's empty space moves it (a mouse or a pen; touch pans the scroller itself).
    private void OnPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType == PointerDeviceType.Touch || !e.GetCurrentPoint(_content).Properties.IsLeftButtonPressed)
            return;
        _drag = (e.Pointer.PointerId, e.GetCurrentPoint(this).Position, _scroll.VerticalOffset);
        _content.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void OnMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_drag is not { } drag || drag.Pointer != e.Pointer.PointerId)
            return;
        _scroll.ChangeView(null, drag.Y - (e.GetCurrentPoint(this).Position.Y - drag.At.Y), null, disableAnimation: true);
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

    private static bool Holds(DependencyObject root, DependencyObject? element)
    {
        for (; element is not null; element = VisualTreeHelper.GetParent(element))
            if (ReferenceEquals(element, root))
                return true;
        return false;
    }

    /// <summary>The grab pointer over the graph's empty space, as over the web's.</summary>
    private sealed partial class GrabCanvas : Canvas
    {
        public GrabCanvas() => ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeAll);
    }
}
