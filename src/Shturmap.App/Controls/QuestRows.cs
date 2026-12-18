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
/// Unlocks group, then Active and a group per trader. A row is a Tab stop and a button: a click, Enter or Space chooses
/// its quest. Rows are kept by (group, quest), so a row that stays travels from where it was drawn to its new place, new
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
    private (QuestListView View, string? Chosen)? _pending;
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
    public void Show(QuestListView view, string? chosen, bool fromPlayer, bool motion)
    {
        var keys = Keys(view);
        if (QuestsSwitch.Waits(fromPlayer, _over) && !keys.SequenceEqual(_order))
        {
            _pending = (view, chosen);
            Fill(view, chosen);
            return;
        }
        _pending = null;
        // The same rows in the same order: only their words and marks change, nothing moves.
        if (keys.SequenceEqual(_order))
        {
            Fill(view, chosen);
            return;
        }
        Apply(view, chosen, keys, motion && _order.Count > 0);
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
        Apply(pending.View, pending.Chosen, Keys(pending.View), _motionOnLeave);
    }

    // ---- the layout ----

    private static string RowKey(string groupId, string questId) => $"row:{groupId}:{questId}";

    private static string UnlockKey(QuestUnlock u) => $"unlock:{u.ItemId}|{u.Barter}|{u.TraderId}|{u.Loyalty}|{u.QuestId}";

    private static List<string> Keys(QuestListView view)
    {
        var keys = new List<string>();
        if (view.SearchLine is not null)
            keys.Add("line");
        if (view.Unlocks.Count > 0)
        {
            keys.Add("head:unlocks");
            keys.AddRange(view.Unlocks.Select(UnlockKey));
        }
        foreach (var group in view.Groups)
        {
            keys.Add("head:" + group.Id);
            keys.AddRange(group.Rows.Select(r => RowKey(group.Id, r.QuestId)));
        }
        return keys;
    }

    private void Apply(QuestListView view, string? chosen, List<string> keys, bool motion)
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
        Fill(view, chosen);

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
            QuestMotion.Run(element, null, 0, 1, 280, QuestMotion.InOut, done: () => Canvas.SetZIndex(element, 0));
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
        if (key == "line")
            return new TextBlock { Tag = key, Style = StyleOf("NoteText"), Margin = new Thickness(0, 14, 0, 0) };
        if (key.StartsWith("head:", StringComparison.Ordinal))
        {
            var head = new TextBlock { Tag = key, Style = StyleOf("EyebrowText"), Margin = new Thickness(0, 20, 0, 4), TextWrapping = TextWrapping.Wrap };
            AutomationProperties.SetHeadingLevel(head, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
            return head;
        }
        if (key.StartsWith("unlock:", StringComparison.Ordinal))
            return new UnlockLine(key);
        var row = new QuestRowButton(key);
        row.Click += (_, _) =>
        {
            if (row.QuestId is { } quest)
                Chosen?.Invoke(quest);
        };
        return row;
    }

    // Every shown element takes the view's words and marks.
    private void Fill(QuestListView view, string? chosen)
    {
        void Set(string key, Action<FrameworkElement> fill)
        {
            if (_shown.TryGetValue(key, out var element))
                fill(element);
        }
        Set("line", e => ((TextBlock)e).Text = view.SearchLine ?? "");
        Set("head:unlocks", e => ((TextBlock)e).Text = ViewTexts.QuestsUnlocks);
        foreach (var unlock in view.Unlocks)
            Set(UnlockKey(unlock), e => ((UnlockLine)e).Fill(unlock));
        var first = true;
        foreach (var group in view.Groups)
        {
            Set("head:" + group.Id, e => ((TextBlock)e).Text = Caps.Of(group.Head));
            foreach (var row in group.Rows)
                Set(RowKey(group.Id, row.QuestId), e => ((QuestRowButton)e).Fill(row, row.QuestId == chosen, group.Id == QuestList.ActiveGroup));
        }
        // The first element stands closer to the fixed part above it.
        foreach (var key in _order)
        {
            if (_shown.TryGetValue(key, out var element) && element is TextBlock { Tag: string tag } text && tag.StartsWith("head:", StringComparison.Ordinal))
                text.Margin = new Thickness(0, first ? 14 : 20, 0, 4);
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
        var state = QuestList.StateWord(row.Mark);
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
        return string.Join(", ", said);
    }

    /// <summary>A quest's row (§3, *A row*): type glyph, name, K and L marks, level, state mark, and in Active the trader's
    /// portrait; Raised while chosen, the linked tint under the pointer.</summary>
    private sealed partial class QuestRowButton : Button
    {
        private readonly Grid _ground = new();
        private readonly Rectangle _tint = new() { Fill = Brush("LinkBrush"), Opacity = 0, IsHitTestVisible = false };
        private readonly KindGlyph _glyph = new() { VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _name = new() { FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center };
        private readonly Border _kappa = Mark();
        private readonly Border _lightkeeper = Mark();
        private readonly TextBlock _level = new() { FontSize = 12, Foreground = Brush("MutedBrush"), MinWidth = 16, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        private readonly Grid _state = new() { MinWidth = 12, VerticalAlignment = VerticalAlignment.Center };
        private readonly Picture _trader = new() { Size = 16, VerticalAlignment = VerticalAlignment.Center };
        private QuestMark? _mark;
        private string? _language;

        public QuestRowButton(string key)
        {
            Tag = key;
            Style = (Style)Application.Current.Resources["BareRowButton"];
            var line = new Grid { Padding = new Thickness(10, 3, 10, 3), ColumnSpacing = 8 };
            foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto })
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            Fit.SetMayTrim(_name, true);
            Add(line, _glyph, 0);
            Add(line, _name, 1);
            Add(line, _kappa, 2);
            Add(line, _lightkeeper, 3);
            Add(line, _level, 4);
            Add(line, _state, 5);
            Add(line, _trader, 6);
            _ground.Children.Add(_tint);
            _ground.Children.Add(line);
            Content = _ground;
            PointerEntered += (_, _) => _tint.Opacity = 1;
            PointerExited += (_, _) => _tint.Opacity = 0;
            PointerCanceled += (_, _) => _tint.Opacity = 0;
        }

        public string? QuestId { get; private set; }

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

        public void Fill(QuestRow row, bool chosen, bool showTrader)
        {
            QuestId = row.QuestId;
            var quiet = row.Mark is QuestMark.Done;
            _ground.Background = chosen ? Brush("RaisedBrush") : null;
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
                _trader.TraderId = row.TraderId;
                _trader.Title = row.TraderName;
            }
            AutomationProperties.SetName(this, SpokenName(row));
            AutomationProperties.SetItemStatus(this, chosen ? ViewTexts.QuestsChosen : "");
        }

        private static void SetMark(Border mark, bool shown, string letter, string meaning)
        {
            mark.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            if (!shown)
                return;
            ((TextBlock)mark.Child).Text = letter;
            ToolTipService.SetToolTip(mark, meaning);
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

    /// <summary>An unlock the search matches (§4): the item's cell, its name and "{trader} · loyalty {n} · after {quest}".
    /// It chooses nothing: its way comes with §6.</summary>
    private sealed partial class UnlockLine : Grid
    {
        private readonly Picture _cell = new() { Size = 30, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _name = new() { FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        private readonly TextBlock _line = new() { Style = StyleOf("NoteText") };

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
            SetColumn(words, 1);
            Children.Add(_cell);
            Children.Add(words);
        }

        public void Fill(QuestUnlock unlock)
        {
            _cell.ItemId = unlock.ItemId;
            _cell.PictureId = unlock.PictureId;
            _name.Text = unlock.ItemName;
            _line.Text = unlock.Line;
        }
    }
}
