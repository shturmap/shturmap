using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.App.Rules;
using Shturmap.Session;

namespace Shturmap.App.Controls;

/// <summary>
/// The quest view's list, the rail's scrolling part (docs/QUESTVIEW.md §3): while a search is typed its count line and the
/// Unlocks group, then Active and a group per trader; while an answer shows, the answer instead, in its groups (§6). A row
/// is a Tab stop and a button: a click, Enter or Space chooses its quest. Rows are kept by (group, quest), so a row that stays travels from where it was drawn to its new place, new
/// rows and heads come in from 6 DIP below and rows that go fade where they stood (§12, *The list re-orders*); a layout
/// that isn't the player's own waits while the pointer is over the list, its rows' words and marks changing at once.
/// </summary>
internal sealed partial class QuestRows : Grid
{
    // Rows travelling further than this draw above the rest (§12).
    private const double Raise = 8;

    private readonly ScrollViewer _scroll;
    private readonly StackPanel _panel;
    private readonly Canvas _leaving;
    private readonly Dictionary<string, FrameworkElement> _shown = new(StringComparer.Ordinal);
    private IReadOnlyList<string> _order = [];
    private (QuestListView View, QuestAnswer? Answer, string? Chosen, string? Way)? _pending;
    private bool _over;

    public QuestRows()
    {
        _panel = new StackPanel { Padding = new Thickness(16, 0, 16, 20) };
        _leaving = new Canvas { IsHitTestVisible = false };
        var content = new Grid();
        content.Children.Add(_panel);
        content.Children.Add(_leaving);
        // The rail's own face and ink: the implicit text style doesn't reach text made here.
        _scroll = new ScrollViewer
        {
            Content = content,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            FontFamily = (FontFamily)Application.Current.Resources["UiFont"],
            Foreground = Brush("InkBrush"),
        };
        Children.Add(_scroll);
        PointerEntered += (_, _) => _over = true;
        PointerExited += (_, _) => Left();
        PointerCanceled += (_, _) => Left();
        PointerCaptureLost += (_, _) => Left();
    }

    /// <summary>A row was chosen (a click, Enter or Space): its quest.</summary>
    public event Action<string>? Chosen;

    /// <summary>A row on the way through a chapter with endings was chosen (§21): its key.</summary>
    public event Action<string>? WayChosen;

    /// <summary>The way to an ending: {n} done · Show, or · Fold.</summary>
    public event Action? DoneToggled;

    /// <summary>A story chapter opened (Right on its row) or closed (Left on its row or a step's): the chapter.</summary>
    public event Action<string, bool>? ChapterToggled;

    /// <summary>An unlock's What do I still need? (§4, §6).</summary>
    public event Action<QuestUnlock>? UnlockAsked;

    /// <summary>What a quest opens: Show {n} later quests, or Hide later quests.</summary>
    public event Action? LaterToggled;

    /// <summary>The focus has nowhere left in the list: the window puts it on QUESTS.</summary>
    public event Action? FocusLost;

    /// <summary>The list's scroller, kept with the view's memory.</summary>
    public ScrollViewer Scroll => _scroll;

    /// <summary>The rows shown, by key ("row:active:q1"), in their order: the developer script's and the replay's.</summary>
    public IReadOnlyList<string> Order => _order;

    /// <summary>A shown row's button, or null.</summary>
    public Button? RowOf(string questId, string? groupId = null) =>
        _order.Where(k => k.StartsWith("row:", StringComparison.Ordinal) && k.EndsWith(":" + questId, StringComparison.Ordinal)
                && (groupId is null || k == RowKey(groupId, questId)))
            .Select(k => _shown[k]).OfType<Button>().FirstOrDefault();

    /// <summary>
    /// Shows the list. The player's own change moves it at once; another waits while the pointer is over the list, its
    /// rows' words and marks taking the new state at once (§3, *Re-orders*).
    /// </summary>
    /// <param name="way">What the details show of a chapter with endings, by its key (§21); null for any other quest.</param>
    public void Show(QuestListView view, QuestAnswer? answer, string? chosen, string? way, bool fromPlayer, bool motion)
    {
        var keys = Keys(view, answer);
        if (QuestsSwitch.Waits(fromPlayer, _over) && !keys.SequenceEqual(_order))
        {
            _pending = (view, answer, chosen, way);
            Fill(view, answer, chosen, way);
            return;
        }
        _pending = null;
        // The same rows in the same order: only their words and marks change, nothing moves.
        if (keys.SequenceEqual(_order))
        {
            Fill(view, answer, chosen, way);
            return;
        }
        Apply(view, answer, chosen, way, keys, motion && _order.Count > 0);
    }

    private bool _motionOnLeave;

    /// <summary>Whether a layout that waited for the pointer moves as it comes (the window's effects and run).</summary>
    public bool MotionOnLeave
    {
        get => _motionOnLeave;
        set => _motionOnLeave = value;
    }

#if DEVTOOLS
    /// <summary>The developer script's "quests pointer on|off": the pointer onto the list or off it, as its events do.</summary>
    public void DevPointer(bool on)
    {
        if (on)
            _over = true;
        else
            Left();
    }
#endif

    // The pointer left the list: a layout that waited comes now.
    private void Left()
    {
        _over = false;
        if (_pending is not { } pending)
            return;
        _pending = null;
        Apply(pending.View, pending.Answer, pending.Chosen, pending.Way, Keys(pending.View, pending.Answer), _motionOnLeave);
    }

    // ---- the layout ----

    private static string RowKey(string groupId, string questId) => $"row:{groupId}:{questId}";

    // A part that goes on behind a decision has two rows, and a decision one beside its part's.
    private static string RowKey(string groupId, QuestRow row) => RowKey(groupId, row.Way?.Key ?? row.QuestId);

    private static string OverKey(string groupId, QuestRow row, int i) => $"over:{groupId}:{row.Way!.Key}:{i}";

    // A row's small heads (§21), then the row.
    private static IEnumerable<string> RowKeys(string groupId, QuestRow row) =>
        Enumerable.Range(0, row.Way?.Over.Count ?? 0).Select(i => OverKey(groupId, row, i)).Append(RowKey(groupId, row));

    private static string UnlockKey(QuestUnlock u) => $"unlock:{u.ItemId}|{u.Barter}|{u.TraderId}|{u.Loyalty}|{u.QuestId}";

    private static List<string> Keys(QuestListView view, QuestAnswer? answer)
    {
        var keys = new List<string>();
        if (answer is not null)
        {
            // The answer in place of the search's line, its unlocks and the groups (§3, item 2).
            if (answer.Nothing)
                keys.Add("nothing");
            if (answer.Done > 0)
                keys.Add("done");
            foreach (var group in answer.Groups)
            {
                if (group.Head.Length > 0)
                    keys.Add("head:" + group.Id);
                keys.AddRange(group.Rows.SelectMany(r => RowKeys(group.Id, r.Row)));
                if (group.Id == QuestAnswers.Direct && answer.Later > 0)
                    keys.Add("later");
            }
            keys.AddRange(answer.Notes.Select((_, i) => "note:" + i));
            return keys;
        }
        if (view.SearchLine is not null || view.MapLine is not null)
            keys.Add("line");
        if (view.Empty)
            keys.Add("empty");
        // An item chosen: Need {item} before Unlock {item} (§18); else the unlocks first (§4).
        var unlocksLast = view.UnlockHead is not null;
        if (view.Unlocks.Count > 0 && !unlocksLast)
        {
            keys.Add("head:unlocks");
            keys.AddRange(view.Unlocks.Select(UnlockKey));
        }
        foreach (var group in view.Groups)
        {
            keys.Add("head:" + group.Id);
            // The Story group's how-to under its head (docs/QUESTVIEW.md §19).
            if (group.Note is not null)
                keys.Add("howto:" + group.Id);
            keys.AddRange(group.Rows.SelectMany(r => RowKeys(group.Id, r)));
        }
        if (view.Unlocks.Count > 0 && unlocksLast)
        {
            keys.Add("head:unlocks");
            keys.AddRange(view.Unlocks.Select(UnlockKey));
        }
        if (view.MapNote)
            keys.Add("mapnote");
        return keys;
    }

    private void Apply(QuestListView view, QuestAnswer? answer, string? chosen, string? way, List<string> keys, bool motion)
    {
        // Where each element is drawn now, travel and fade included, before anything changes.
        var before = new Dictionary<string, double>(StringComparer.Ordinal);
        if (motion)
        {
            foreach (var key in _order)
                before[key] = Top(_shown[key]);
        }
        var focusedKey = _order.FirstOrDefault(k => _shown[k] is Control { FocusState: not FocusState.Unfocused });
        var focusState = focusedKey is null ? FocusState.Unfocused : ((Control)_shown[focusedKey]).FocusState;
        var oldOrder = _order;

        var wanted = keys.ToHashSet(StringComparer.Ordinal);
        var made = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            if (!_shown.ContainsKey(key))
            {
                _shown[key] = Make(key);
                made.Add(key);
            }
        }
        _order = keys;
        Fill(view, answer, chosen, way);

        // The elements in their new order; those that go leave the list.
        var going = oldOrder.Where(k => !wanted.Contains(k)).ToList();
        if (!_panel.Children.Cast<FrameworkElement>().Select(Key).SequenceEqual(keys))
        {
            _panel.Children.Clear();
            foreach (var key in keys)
                _panel.Children.Add(_shown[key]);
        }
        foreach (var key in going)
        {
            var element = _shown[key];
            _shown.Remove(key);
            if (motion && before.TryGetValue(key, out var top) && element.ActualWidth > 0)
                Leave(element, top);
        }

        // The keyboard focus stays on its row; where that went, on the next row of its group, else the one before.
        if (focusedKey is not null)
        {
            var target = _shown.ContainsKey(focusedKey) ? focusedKey : Successor(oldOrder, focusedKey, wanted);
            if (target is not null && _shown[target] is Control control)
                control.Focus(focusState == FocusState.Unfocused ? FocusState.Programmatic : focusState);
            else if (target is null)
                FocusLost?.Invoke();
        }

        if (!motion)
        {
            foreach (var key in keys)
                QuestMotion.Settle(_shown[key]);
            return;
        }
        _panel.UpdateLayout();
        var (from, to) = (_scroll.VerticalOffset - _scroll.ViewportHeight, _scroll.VerticalOffset + 2 * _scroll.ViewportHeight);
        foreach (var key in keys)
        {
            var element = _shown[key];
            var now = Top(element) - QuestMotion.Shift(element).Y;
            if (made.Contains(key) || !before.TryGetValue(key, out var was))
            {
                // A new row or head comes in from 6 DIP below (§12).
                if (now < from || now > to)
                    continue;
                QuestMotion.Shift(element).Y = 6;
                element.Opacity = 0;
                QuestMotion.Run(element, null, 0, 1, 180, QuestMotion.Out, delay: 60);
                continue;
            }
            var travel = was - now;
            if (Math.Abs(travel) < 0.5 || (now < from || now > to) && (was < from || was > to))
            {
                QuestMotion.Settle(element);
                continue;
            }
            // One that stays travels from where it was drawn; a long way, above the rest.
            QuestMotion.Stop(element);
            QuestMotion.Shift(element).Y = travel;
            Canvas.SetZIndex(element, Math.Abs(travel) > Raise ? 1 : 0);
            // Beyond 60 DIP it casts a shadow for the travel only (§12).
            if (Math.Abs(travel) > QuestMotion.ShadowBeyond && element is ILiftable lifted)
                QuestMotion.Lift(lifted);
            QuestMotion.Run(element, null, 0, 1, 280, QuestMotion.InOut, done: () =>
            {
                Canvas.SetZIndex(element, 0);
                if (element is ILiftable landed)
                    QuestMotion.Drop(landed.LiftHost);
            });
        }
    }

    private static string? Successor(IReadOnlyList<string> oldOrder, string gone, IReadOnlySet<string> wanted)
    {
        // Its old group: the rows after its head up to the next head.
        var at = oldOrder.ToList().IndexOf(gone);
        var start = at;
        while (start > 0 && !oldOrder[start - 1].StartsWith("head:", StringComparison.Ordinal))
            start--;
        var end = at;
        while (end + 1 < oldOrder.Count && !oldOrder[end + 1].StartsWith("head:", StringComparison.Ordinal))
            end++;
        var group = oldOrder.Skip(start).Take(end - start + 1).Where(k => k.StartsWith("row:", StringComparison.Ordinal)).ToList();
        return QuestsSwitch.FocusAfter(group, gone, wanted);
    }

    // An element that goes fades where it stood, over the list, and is gone (§12).
    private void Leave(FrameworkElement element, double top)
    {
        var width = element.ActualWidth;
        QuestMotion.Stop(element);
        if (element.Parent is Panel parent)
            parent.Children.Remove(element);
        element.Width = width;
        Canvas.SetLeft(element, _panel.Padding.Left);
        Canvas.SetTop(element, top - QuestMotion.Shift(element).Y);
        _leaving.Children.Add(element);
        QuestMotion.Run(element, null, null, 0, 150, QuestMotion.Out, done: () => _leaving.Children.Remove(element));
    }

    // Where an element is drawn in the list, its travel included.
    private double Top(FrameworkElement element) =>
        element.Parent is null ? 0 : element.TransformToVisual(_panel).TransformPoint(default).Y;

    private static string Key(FrameworkElement element) => (string)element.Tag;

    // ---- the elements ----

    private FrameworkElement Make(string key)
    {
        if (key is "line" or "empty" or "nothing" or "mapnote" || key.StartsWith("note:", StringComparison.Ordinal))
            return new TextBlock { Tag = key, Style = StyleOf("NoteText"), Margin = new Thickness(0, key is "line" or "nothing" ? 14 : 12, 0, 0) };
        if (key.StartsWith("howto:", StringComparison.Ordinal))
            return new TextBlock { Tag = key, Style = StyleOf("NoteText"), Foreground = Brush("MutedBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
        if (key.StartsWith("over:", StringComparison.Ordinal))
            return new TextBlock
            {
                Tag = key, FontSize = 11.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontStretch = Windows.UI.Text.FontStretch.SemiCondensed,
                Foreground = Brush("MutedBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(10, 8, 10, 3),
            };
        if (key is "later" or "done")
        {
            var later = new Button
            {
                Tag = key,
                Margin = new Thickness(0, 8, 0, 0),
                Padding = new Thickness(10, 8, 10, 8),
                FontSize = 12.5,
                BorderBrush = Brush("LineStrongBrush"),
                Content = new TextBlock { TextWrapping = TextWrapping.Wrap, TextLineBounds = TextLineBounds.Tight },
            };
            later.Click += (_, _) => (key == "done" ? DoneToggled : LaterToggled)?.Invoke();
            return later;
        }
        if (key.StartsWith("head:", StringComparison.Ordinal))
        {
            var head = new TextBlock { Tag = key, Style = StyleOf("EyebrowText"), Margin = new Thickness(0, 20, 0, 4), TextWrapping = TextWrapping.Wrap };
            AutomationProperties.SetHeadingLevel(head, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
            return head;
        }
        if (key.StartsWith("unlock:", StringComparison.Ordinal))
        {
            var unlock = new UnlockLine(key);
            unlock.Asked += u => UnlockAsked?.Invoke(u);
            return unlock;
        }
        var row = new QuestRowButton(key);
        row.Toggled += (chapter, open) => ChapterToggled?.Invoke(chapter, open);
        row.Click += (_, _) =>
        {
            if (row.Way is { } way)
                WayChosen?.Invoke(way);
            else if (row.QuestId is { } quest)
                Chosen?.Invoke(quest);
        };
        return row;
    }

    // Every shown element takes the view's words and marks.
    private void Fill(QuestListView view, QuestAnswer? answer, string? chosen, string? way)
    {
        // A decision or an ending shown is a step of its chapter: its row is the one shown, not the chapter's.
        var step = way is not null && !way.StartsWith("part:", StringComparison.Ordinal);
        bool Shown(QuestRow row) => row.Way is { } own ? own.Key == way : row.QuestId == chosen && !step;
        void Over(string groupId, QuestRow row)
        {
            for (var i = 0; i < row.Way?.Over.Count; i++)
            {
                var text = row.Way.Over[i];
                Set(OverKey(groupId, row, i), e => ((TextBlock)e).Text = text);
            }
        }
        void Set(string key, Action<FrameworkElement> fill)
        {
            if (_shown.TryGetValue(key, out var element))
                fill(element);
        }
        var subs = new HashSet<string>(StringComparer.Ordinal);
        if (answer is not null)
        {
            Set("nothing", e => ((TextBlock)e).Text = ViewTexts.QuestsNothing);
            foreach (var group in answer.Groups)
            {
                if (group.Sub)
                    subs.Add("head:" + group.Id);
                // A route's sub-head too is in status words, upper case (§6, *As built, the view of slice 3*).
                Set("head:" + group.Id, e => ((TextBlock)e).Text = Caps.Of(group.Head));
                foreach (var row in group.Rows)
                {
                    Over(group.Id, row.Row);
                    Set(RowKey(group.Id, row.Row), e => ((QuestRowButton)e).Fill(row.Row, Shown(row.Row), false, row));
                }
            }
            Set("done", e => ((TextBlock)((Button)e).Content).Text = answer.DoneShown ? ViewTexts.EndingsDoneFold(count: answer.Done) : ViewTexts.EndingsDone(count: answer.Done));
            Set("later", e => ((TextBlock)((Button)e).Content).Text = answer.LaterShown ? ViewTexts.QuestsHideLater : ViewTexts.QuestsShowLater(count: answer.Later));
            for (var i = 0; i < answer.Notes.Count; i++)
            {
                var note = answer.Notes[i];
                Set("note:" + i, e => ((TextBlock)e).Text = note);
            }
        }
        else
        {
            Set("line", e => ((TextBlock)e).Text = view.SearchLine ?? view.MapLine ?? "");
            Set("empty", e => ((TextBlock)e).Text = ViewTexts.QuestsNoMatch);
            Set("mapnote", e => ((TextBlock)e).Text = SessionTexts.QuestViewMapNote);
            Set("head:unlocks", e => ((TextBlock)e).Text = view.UnlockHead is { } head ? Caps.Of(head) : ViewTexts.QuestsUnlocks);
            foreach (var unlock in view.Unlocks)
                Set(UnlockKey(unlock), e => ((UnlockLine)e).Fill(unlock));
            foreach (var group in view.Groups)
            {
                Set("head:" + group.Id, e => ((TextBlock)e).Text = Caps.Of(group.Head));
                Set("howto:" + group.Id, e => ((TextBlock)e).Text = group.Note ?? "");
                foreach (var row in group.Rows)
                {
                    Over(group.Id, row);
                    Set(RowKey(group.Id, row), e => ((QuestRowButton)e).Fill(row, Shown(row), group.Id == QuestList.ActiveGroup, null));
                }
            }
        }
        // The first element stands closer to the fixed part above it; a route's sub-head closer to its group's head.
        var first = true;
        foreach (var key in _order)
        {
            if (_shown.TryGetValue(key, out var element) && element is TextBlock { Tag: string tag } text && tag.StartsWith("head:", StringComparison.Ordinal))
            {
                var sub = subs.Contains(tag);
                text.Style = StyleOf(sub ? "StatusText" : "EyebrowText");
                if (sub)
                {
                    text.Foreground = Brush("InkBrush");
                    text.FontSize = 11;
                }
                text.Margin = new Thickness(sub ? 6 : 0, first ? 14 : sub ? 10 : 20, 0, 4);
            }
            first = false;
        }
    }

    private static Style StyleOf(string key) => (Style)Application.Current.Resources[key];

    private static Brush Brush(string key) => (Brush)Application.Current.Resources[key];

    // ---- a row ----

    /// <summary>
    /// A quest's name for a screen reader, a row's and a web tile's alike (§3, §5): its name, trader, level and state, the
    /// level left out where the data names none, then what it is needed for.
    /// </summary>
    internal static string SpokenName(QuestRow row)
    {
        if (row.Way is { } way)
            return way.Said;
        var state = QuestList.StateWord(row);
        var said = new List<string>
        {
            row.Level > 0
                ? ViewTexts.QuestsRowName(quest: row.Name, trader: row.TraderName, level: row.Level, state: state)
                : ViewTexts.QuestsRowNameNoLevel(quest: row.Name, trader: row.TraderName, state: state),
        };
        if (row.Kappa)
            said.Add(SessionTexts.QuestForKappa);
        if (row.Lightkeeper)
            said.Add(SessionTexts.QuestForLightkeeper);
        if (row.Steps > 0)
            said.Add(SessionTexts.QuestViewStorySteps(count: row.Steps));
        return string.Join(", ", said);
    }

    /// <summary>A quest's row (§3, *A row*): type glyph, name (wrapping to two lines, then trimmed), K and L marks, level,
    /// state mark, and in Active the trader's portrait; under the name its notes (Could start, objectives on the chosen
    /// map), or in an answer its lines (§6, *Rows*). Raised while chosen, the linked tint under the pointer; on an
    /// answer's longest remaining chain a 3 DIP Amber bar at its left.</summary>
    private sealed partial class QuestRowButton : Button, ILiftable
    {
        public Panel LiftHost => _ground;

        // Its ground while lifted: Raised when chosen, else the rail's.
        public Windows.UI.Color LiftGround => (_ground.Background as SolidColorBrush ?? Brush("RailBrush") as SolidColorBrush)?.Color ?? Microsoft.UI.Colors.Black;

        private readonly Grid _ground = new();
        private readonly Rectangle _tint = new() { Fill = Brush("LinkBrush"), Opacity = 0, IsHitTestVisible = false };
        private readonly Rectangle _chain = new() { Width = 3, Fill = Brush("AmberBrush"), HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed };
        private readonly StackPanel _lines = new() { Spacing = 1, Margin = new Thickness(0, 1, 0, 0) };
        private string _linesOf = "";
        private readonly KindGlyph _glyph = new() { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -1, 0, 0) };
        private readonly TextBlock _name = new() { FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.Wrap, MaxLines = 2, VerticalAlignment = VerticalAlignment.Top };
        private readonly Border _kappa = Mark();
        private readonly Border _lightkeeper = Mark();
        private readonly TextBlock _level = new() { FontSize = 12, Foreground = Brush("MutedBrush"), MinWidth = 16, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) };
        private readonly Grid _state = new() { MinWidth = 12, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) };
        private readonly Picture _trader = new() { Size = 16, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) };

        // A story chapter's fold: a chevron, right while folded, down while open (decorative: the row's keys and click
        // open and close it).
        private readonly FontIcon _chevron = new() { FontSize = 10, Foreground = Brush("MutedBrush"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0) };
        private readonly Grid _line = new() { Padding = new Thickness(10, 3, 10, 3), ColumnSpacing = 8 };
        private QuestRow? _row;
        private QuestMark? _mark;
        private string? _language;

        public QuestRowButton(string key)
        {
            Tag = key;
            Style = (Style)Application.Current.Resources["BareRowButton"];
            var line = _line;
            AutomationProperties.SetAccessibilityView(_chevron, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto })
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            line.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            line.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Fit.SetMayTrim(_name, true);
            Add(line, _glyph, 0);
            Add(line, _name, 1);
            Add(line, _kappa, 2);
            Add(line, _lightkeeper, 3);
            Add(line, _level, 4);
            Add(line, _state, 5);
            Add(line, _trader, 6);
            Add(line, _chevron, 6);
            Grid.SetRow(_lines, 1);
            Grid.SetColumn(_lines, 1);
            Grid.SetColumnSpan(_lines, 6);
            line.Children.Add(_lines);
            _ground.Children.Add(_tint);
            _ground.Children.Add(_chain);
            _ground.Children.Add(line);
            Content = _ground;
            PointerEntered += (_, _) => _tint.Opacity = 1;
            PointerExited += (_, _) => _tint.Opacity = 0;
            PointerCanceled += (_, _) => _tint.Opacity = 0;
            KeyDown += OnKey;
        }

        /// <summary>Right opens a folded chapter, Left closes an open one, and on a step its chapter.</summary>
        public event Action<string, bool>? Toggled;

        private void OnKey(object sender, KeyRoutedEventArgs e)
        {
            if (_row is not { } row)
                return;
            var (chapter, open) = (e.Key, row) switch
            {
                (Windows.System.VirtualKey.Right, { Steps: > 0, Open: false }) => (row.QuestId, true),
                (Windows.System.VirtualKey.Left, { Steps: > 0, Open: true }) => (row.QuestId, false),
                (Windows.System.VirtualKey.Left, { Chapter: { } of }) => (of, false),
                _ => ((string?)null, false),
            };
            if (chapter is null)
                return;
            e.Handled = true;
            Toggled?.Invoke(chapter, open);
        }

        public string? QuestId { get; private set; }

        /// <summary>What it shows of a chapter with endings, by its key; null for any other row.</summary>
        public string? Way => _row?.Way?.Key;

        private static void Add(Grid grid, FrameworkElement element, int column)
        {
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }

        // K or L: 9.5 bold in a 1 DIP LineStrong frame; its tooltip says what it means (both set as the row is filled, so a
        // new language reaches them).
        private static Border Mark()
        {
            var mark = new Border
            {
                BorderBrush = Brush("LineStrongBrush"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(3, 0, 3, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { FontSize = 9.5, FontWeight = Microsoft.UI.Text.FontWeights.Bold },
            };
            AutomationProperties.SetAccessibilityView(mark, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            return mark;
        }

        public void Fill(QuestRow row, bool chosen, bool showTrader, QuestAnswerRow? answer)
        {
            QuestId = row.QuestId;
            // Resting on a row opens its quest's preview card, as Plan's rows do (docs/QUESTVIEW.md §15, *Hover*); the
            // shown quest's opens none. Its click shows it (the window's Chosen), never holds the card.
            if (row.Way is null or { Step: not null } && Linked.GetQuest(this) != row.QuestId)
                Linked.SetQuest(this, row.QuestId);
            _row = row;
            // An open chapter's steps stand 16 DIP further in (build ruling, 2026-12-19).
            var inset = row.Chapter is null ? 10 : 26;
            if (_line.Padding.Left != inset)
                _line.Padding = new Thickness(inset, 3, 10, 3);
            _chevron.Visibility = row.Steps > 0 ? Visibility.Visible : Visibility.Collapsed;
            _chevron.Glyph = row.Open ? "\uE70D" : "\uE76C";
            _chain.Visibility = answer?.OnChain == true ? Visibility.Visible : Visibility.Collapsed;
            if (row.Way is { } way)
                FillWay(row, way);
            else
                FillLines(row, answer);
            var quiet = row.Mark is QuestMark.Done;
            _ground.Background = chosen || answer is not null && row.Way is not null && row.Mark == QuestMark.Active ? Brush("RaisedBrush") : null;
            _glyph.Kind = row.Kind;
            _glyph.Brush = Brush(quiet ? "MutedBrush" : "AmberBrush");
            _name.Text = row.Name;
            _name.Foreground = Brush(quiet || row.Mark == QuestMark.Failed ? "MutedBrush" : "InkBrush");
            ToolTipService.SetToolTip(_name, row.Name);
            SetMark(_kappa, row.Kappa, ViewTexts.QuestsMarkKappaLetter, ViewTexts.QuestsMarkKappaTip);
            SetMark(_lightkeeper, row.Lightkeeper, ViewTexts.QuestsMarkLightkeeperLetter, ViewTexts.QuestsMarkLightkeeperTip);
            _level.Text = row.Level > 0 ? row.Level.ToString(Core.UiLanguage.Culture) : "";
            if (_mark != row.Mark || _language != Core.UiLanguage.Code)
            {
                _mark = row.Mark;
                _language = Core.UiLanguage.Code;
                _state.Children.Clear();
                if (StateMark(row.Mark) is { } mark)
                {
                    ToolTipService.SetToolTip(mark, QuestList.StateWord(row.Mark));
                    AutomationProperties.SetAccessibilityView(mark, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
                    _state.Children.Add(mark);
                }
            }
            _trader.Visibility = showTrader ? Visibility.Visible : Visibility.Collapsed;
            if (showTrader)
            {
                // A story step's is the Story book, as its details' head has it (§7).
                _trader.TraderId = row.TraderId;
                _trader.Glyph = row.Story ? "\uE736" : null;
                _trader.Title = row.TraderName;
            }
            AutomationProperties.SetName(this, SpokenName(row));
            AutomationProperties.SetItemStatus(this, chosen ? ViewTexts.QuestsShown : "");
        }

        // On the way through a chapter with endings (§21): a decision's mark or the way out in the glyph's place, and one line
        // under the name, "Part 6 · Active", with what a narrowed list says of a part.
        private void FillWay(QuestRow row, QuestWay way)
        {
            var words = string.Join("\n", row.Notes.Prepend(way.Line).Prepend(way.Step?.Name).Prepend(way.Step?.Step.State + Core.UiLanguage.Code + TextScale.Effective));
            if (words == _linesOf)
                return;
            _linesOf = words;
            _lines.Children.Clear();
            _lines.Children.Add(way.Step is { } step ? EndingsPieces.Meta(step) : EndingsPieces.Text(way.Line ?? "", 11, "MutedBrush"));
            foreach (var note in row.Notes)
                _lines.Children.Add(EndingsPieces.Text(note, 11, "MutedBrush"));
            _lines.Visibility = Visibility.Visible;
            _level.Visibility = Visibility.Collapsed;
            if (way.Step is not null)
                return;
            _glyph.Visibility = Visibility.Collapsed;
            if (_drawn is not null)
                _line.Children.Remove(_drawn);
            // A decision's mark is larger than a part's glyph and stands over the same middle.
            _drawn = way.Decides is { } decides ? EndingsPieces.ForkMark(decides, 23, quiet: row.Mark == QuestMark.Done) : EndingsPieces.Exit(16);
            _drawn.Margin = way.Decides is null ? new Thickness(0, 2, 0, 0) : new Thickness(-3.5, 1, -3.5, 0);
            Grid.SetRowSpan(_drawn, 2);
            _line.Children.Add(_drawn);
        }

        private FrameworkElement? _drawn;

        private static void SetMark(Border mark, bool shown, string letter, string meaning)
        {
            mark.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            if (!shown)
                return;
            ((TextBlock)mark.Child).Text = letter;
            ToolTipService.SetToolTip(mark, meaning);
        }

        // The lines under the name: a list row's notes (11, Muted); an answer row's meta (11, Muted), Longest chain (11
        // semibold, Amber), its gates (11, Ink) and each need the logs can't show, behind a dotted 2 DIP Amber rule:
        // STATE NEED and its sentence (§6). A story quest's progress possibly out of date stands behind the same rule:
        // POSSIBLY OUT OF DATE, its chapter's line and the drift's sentence (§19); a list's step under its open chapter
        // leaves it to the chapter's row. Made again only when their words change.
        private void FillLines(QuestRow row, QuestAnswerRow? answer)
        {
            var progress = row.Progress;
            var stale = progress is { Stale: true } && (answer is not null || row.Chapter is null) ? progress : null;
            var under = answer is not null ? progress?.Under : null;
            var words = (answer is null ? string.Join("\n", row.Notes)
                : string.Join("\n", new[] { answer.Meta, answer.OnChain ? "chain" : "", answer.Gates ?? "" }.Concat(answer.StateNeeds)) + Core.UiLanguage.Code)
                + "\n" + under + "\n" + stale?.Line + stale?.DriftLine;
            if (words == _linesOf)
                return;
            _linesOf = words;
            _lines.Children.Clear();
            TextBlock Words(string text, string brush, bool strong = false) => new()
            {
                Text = text,
                FontSize = 11,
                Foreground = Brush(brush),
                FontWeight = strong ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap,
            };
            // A block behind a dotted 2 DIP Amber rule: its status words (StatusText, Amber), then its sentences (Ink).
            FrameworkElement Block(string head, IEnumerable<string> sentences)
            {
                var rule = new Line { X1 = 1, Y1 = 0, X2 = 1, Y2 = 1, Stretch = Stretch.Fill, Stroke = Brush("AmberBrush"), StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 1, 1 }, HorizontalAlignment = HorizontalAlignment.Left };
                var block = new StackPanel { Padding = new Thickness(8, 2, 0, 2) };
                block.Children.Add(new TextBlock { Text = Caps.Of(head), Style = StyleOf("StatusText"), Foreground = Brush("AmberBrush"), HorizontalAlignment = HorizontalAlignment.Left });
                foreach (var sentence in sentences)
                    block.Children.Add(Words(sentence, "InkBrush"));
                var frame = new Grid { Margin = new Thickness(0, 3, 0, 0) };
                frame.Children.Add(rule);
                frame.Children.Add(block);
                return frame;
            }
            if (answer is null)
            {
                foreach (var note in row.Notes)
                    _lines.Children.Add(Words(note, "MutedBrush"));
                if (stale is not null)
                    _lines.Children.Add(Block(SessionTexts.StoryStale, new[] { stale.Line, stale.DriftLine }.OfType<string>()));
            }
            else
            {
                _lines.Children.Add(Words(answer.Meta, "MutedBrush"));
                if (under is not null)
                    _lines.Children.Add(Words(under, "MutedBrush"));
                if (stale is not null)
                    _lines.Children.Add(Block(SessionTexts.StoryStale, new[] { stale.Line, stale.DriftLine }.OfType<string>()));
                if (answer.OnChain)
                    _lines.Children.Add(Words(ViewTexts.QuestsLongestChain, "AmberBrush", strong: true));
                if (answer.Gates is { } gates)
                    _lines.Children.Add(Words(gates, "InkBrush"));
                foreach (var need in answer.StateNeeds)
                    _lines.Children.Add(Block(ViewTexts.QuestsStateNeed, [need]));
            }
            _lines.Visibility = _lines.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // Active: a filled 9 DIP square in amber; done: a check, muted; failed: the word, muted; not started: none.
        private static FrameworkElement? StateMark(QuestMark mark) => mark switch
        {
            QuestMark.Active => new Rectangle { Width = 9, Height = 9, Fill = Brush("AmberBrush"), HorizontalAlignment = HorizontalAlignment.Center },
            QuestMark.Done => new FontIcon { Glyph = "", FontSize = 11, Foreground = Brush("MutedBrush"), HorizontalAlignment = HorizontalAlignment.Center },
            QuestMark.Failed => new TextBlock { Text = Caps.Of(QuestList.StateWord(mark)), Style = StyleOf("StatusText"), FontSize = 10.5, Foreground = Brush("MutedBrush") },
            _ => null,
        };
    }

    // ---- an unlock ----

    /// <summary>An unlock the search matches (§4): the item's cell, its name, "{trader} · loyalty {n} · after {quest}" and
    /// What do I still need?, which shows the answer To unlock {item} (§6).</summary>
    private sealed partial class UnlockLine : Grid
    {
        private readonly Picture _cell = new() { Size = 30, VerticalAlignment = VerticalAlignment.Top };
        private readonly TextBlock _name = new() { FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        private readonly TextBlock _line = new() { Style = StyleOf("NoteText") };
        private readonly Button _ask = new()
        {
            Padding = new Thickness(8, 4, 8, 4),
            FontSize = 12,
            Margin = new Thickness(0, 4, 0, 0),
            BorderBrush = Brush("LineStrongBrush"),
            Content = new TextBlock { Text = ViewTexts.QuestsAskNeeds, TextWrapping = TextWrapping.Wrap },
        };
        private QuestUnlock? _unlock;

        /// <summary>Its What do I still need? was clicked.</summary>
        public event Action<QuestUnlock>? Asked;

        public UnlockLine(string key)
        {
            Tag = key;
            Padding = new Thickness(10, 3, 10, 3);
            ColumnSpacing = 10;
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(_name);
            words.Children.Add(_line);
            words.Children.Add(_ask);
            _ask.Click += (_, _) =>
            {
                if (_unlock is { } unlock)
                    Asked?.Invoke(unlock);
            };
            SetColumn(words, 1);
            Children.Add(_cell);
            Children.Add(words);
        }

        public void Fill(QuestUnlock unlock)
        {
            _unlock = unlock;
            ((TextBlock)_ask.Content).Text = ViewTexts.QuestsAskNeeds;
            _cell.ItemId = unlock.ItemId;
            _cell.PictureId = unlock.PictureId;
            _name.Text = unlock.ItemName;
            _line.Text = unlock.Line;
        }
    }
}
