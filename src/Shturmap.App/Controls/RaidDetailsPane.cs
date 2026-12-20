using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.Core.Quests;
using Shturmap.Data.Wiki;
using Shturmap.Session;
using Windows.Foundation;

namespace Shturmap.App.Controls;

/// <summary>A tab of the raid's quest strip, as drawn (docs/QUESTVIEW.md §8).</summary>
/// <param name="Bar">Its pick colour's bar, Amber for a quest not picked.</param>
public sealed record RaidTabItem(string QuestId, string Name, RaidTabLabel Label, Brush Bar, bool Shown);

/// <summary>An objective of the shown quest, as the raid's details draw it.</summary>
/// <param name="Where">"{map} · {place}" where the data names it; left out in the compact form.</param>
/// <param name="Distance">The distance to its nearest place on this map, or empty.</param>
/// <param name="Instead">In the distance's place where it has none: After raid, Anywhere or another map's name.</param>
/// <param name="DoneLine">A done objective's line: ticked by the player, with its day, or Done.</param>
public sealed record RaidObjectiveRow(string ObjectiveId, ObjectiveKind Kind, string Text, string Where, string Distance, string Direction,
    string Instead, string DoneLine = "")
{
    /// <summary>Its facts the sources disagree on: mark and line always shown, across the row (§8, DESIGN.md "Screen
    /// anatomy", *Sources differ in a raid*).</summary>
    public IReadOnlyList<SourcesDifference> Differences { get; init; } = [];
}

/// <summary>A thing to bring for the shown quest: its cell, its name with the count, and what it is for.</summary>
public sealed record RaidBringRow(string ItemId, string? PictureId, string? Glyph, string Text, string Why);

/// <summary>The shown quest of the raid's details (§8, *The quest*).</summary>
public sealed record RaidQuestModel(string QuestId, string Name, ObjectiveKind Kind, string? TraderId, string Line, string FixAge, bool Pinned,
    RaidBrief? Brief, IReadOnlyList<RaidObjectiveRow> Open, IReadOnlyList<RaidObjectiveRow> Done, IReadOnlyList<RaidBringRow> Bring,
    IReadOnlyList<PictureShelfSet> Landmarks, string? PicturesOffline)
{
    public string Eyebrow { get; init; } = "";
    public bool Story { get; init; }
}

/// <summary>What the raid's details show now.</summary>
/// <param name="Message">In place of the quest: waiting for the first position, or no map objectives left; with its note.</param>
public sealed record RaidPaneModel(bool Pinned, bool CanPin, IReadOnlyList<RaidTabItem> Tabs, RaidQuestModel? Quest, string? Message,
    string? MessageNote, bool Compact);

/// <summary>
/// The raid's quest details in the rail (docs/QUESTVIEW.md §8, layout A; owner, 2026-12-12): under the raid card's head,
/// NEXT and EXIT as the glance pair, a LineStrong rule, the mode band (Nearest or Pinned, Pin or Unpin, Close details),
/// the quest strip wrapping into rows, never sideways, and the quest: its head, its raid brief, the open objectives with
/// distance and direction, what to bring, the landmarks' pictures and the done objectives, folded. Nothing in it needs a
/// click (principle 1). Below 1100 DIP of window width it takes its compact form, as §8 says what gives way.
/// </summary>
public sealed partial class RaidDetailsPane : Grid
{
    private readonly StackPanel _fixed = new();
    private readonly ScrollViewer _fixedScroll;
    private readonly Grid _glance = new();
    private readonly Grid _band = new() { MinHeight = 36, Padding = new Thickness(12, 4, 12, 4), ColumnSpacing = 8 };
    private readonly StripPanel _strip = new() { Margin = new Thickness(12, 0, 12, 0) };
    private readonly Grid _content = new();
    private readonly ScrollViewer _scroller;
    private RaidPaneModel? _model;
    private string? _contentOf;
    private bool _doneOpen;
    private Button? _pin, _close;

    /// <summary>Whether a change moves (§12): off with Windows' animation effects off and in a still.</summary>
    public bool Motion { get; set; }

    /// <summary>Pin (the shown quest) or a tab (its quest): that quest pinned.</summary>
    public event Action<string>? PinAsked;

    public event Action? UnpinAsked;

    public event Action? CloseAsked;

    /// <summary>The quest's name clicked: its quest card held beside it, where ticks and notes are (§2).</summary>
    public event Action<FrameworkElement, string>? CardAsked;

    public RaidDetailsPane()
    {
        Background = Wiki.Brush("RailBrush");
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _fixed.Children.Add(_glance);
        _fixed.Children.Add(new Rectangle { Height = 1, Fill = Wiki.Brush("LineStrongBrush") });
        _fixed.Children.Add(new Border { Child = _band, BorderBrush = Wiki.Brush("LineBrush"), BorderThickness = new Thickness(0, 0, 0, 1) });
        var strip = new Border { Child = _strip, BorderBrush = Wiki.Brush("LineBrush"), BorderThickness = new Thickness(0, 0, 0, 1) };
        AutomationProperties.SetName(_strip, ViewTexts.RaidDetailsStripName);
        _fixed.Children.Add(strip);
        // The fixed part stands whole while it leaves the quest a line; where it wouldn't, it scrolls in its own bounds
        // (§1, *Content fit*).
        _fixedScroll = new ScrollViewer
        {
            Content = _fixed, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, IsTabStop = false,
        };
        Children.Add(_fixedScroll);
        _scroller = new ScrollViewer
        {
            Content = _content, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, IsTabStop = true,
        };
        AutomationProperties.SetName(_scroller, ViewTexts.RaidDetailsOpen);
        SetRow(_scroller, 1);
        Children.Add(_scroller);
        SizeChanged += (_, e) => _fixedScroll.MaxHeight = Math.Max(0, e.NewSize.Height - 24);
        AutomationProperties.SetName(this, ViewTexts.RaidDetailsOpen);
    }

    /// <summary>The quest's scroller: explicit opening puts the focus here (§8, *Focus in a raid*).</summary>
    public ScrollViewer Scroll => _scroller;

    /// <summary>Close details, for the focus to come back to Quest details on the map.</summary>
    public Button? CloseButton => _close;

    /// <summary>The global hotkeys' combinations while they are on (docs/QUESTVIEW.md §17, *Key hints*), else null: under
    /// Pin or Unpin and Close details, and after the mode's word previous / next. Taken at the next Show.</summary>
    public IReadOnlyDictionary<HotkeyAction, string?>? KeyHints { get; set; }

    private TextBlock? _fixAge;

    /// <summary>The position's age at Open objectives' right, as the status bar says it now.</summary>
    public void ShowFixAge(string text)
    {
        if (_fixAge is { } age && age.Text != text)
            age.Text = text;
    }

    /// <summary>A landmark clicked or Enter on it (docs/QUESTVIEW.md §16): the quest's pictures over the map's room,
    /// starting at this one; the thumbnail, for the focus to come back to.</summary>
    public event Action<string, Shturmap.Data.Wiki.QuestPicture, Button>? PicturesAsked;

    // ---- the glance pair ----

    /// <summary>NEXT and EXIT as the raid card's glance gives them (§8): side by side in the compact form, without their
    /// sublines.</summary>
    public void ShowGlance(ObjectiveItem? next, ExtractItem? exit, bool compact)
    {
        _glance.Children.Clear();
        _glance.RowDefinitions.Clear();
        _glance.ColumnDefinitions.Clear();
        _glance.Padding = new Thickness(14, 4, 14, 6);
        if (compact)
        {
            _glance.ColumnSpacing = 12;
            _glance.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _glance.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            if (next is not null)
                _glance.Children.Add(Column(ViewTexts.RaidNextLabel, Wiki.Brush("AmberBrush"), next.Text, next.Distance, next.Direction, Wiki.Brush("AmberBrush"), 0));
            if (exit is not null)
                _glance.Children.Add(Column(ViewTexts.RaidExitLabel, exit.KindBrush, exit.Name, exit.Distance, exit.Direction, exit.KindBrush, 1));
            return;
        }
        _glance.ColumnDefinitions.Add(new ColumnDefinition { Width = Columns.Glance });
        _glance.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _glance.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var row = 0;
        if (next is not null)
            Row(ViewTexts.RaidNextLabel, Wiki.Brush("AmberBrush"), next.Text, next.Quest, next.Distance, next.Direction, Wiki.Brush("AmberBrush"), row++);
        if (exit is not null)
            Row(ViewTexts.RaidExitLabel, exit.KindBrush, exit.Name, exit.NearestNote, exit.Distance, exit.Direction, exit.KindBrush, row++);
    }

    private void Row(string label, Brush labelBrush, string name, string sub, string distance, string direction, Brush figure, int row)
    {
        _glance.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var head = Wiki.Text(label, 11, style: "EyebrowText");
        head.Foreground = labelBrush;
        head.Margin = new Thickness(0, 9, 0, 0);
        SetRow(head, row);
        _glance.Children.Add(head);
        var words = new StackPanel { Spacing = 1, Padding = new Thickness(0, 6, 0, 6) };
        var title = Wiki.Text(name, 15);
        title.FontWeight = FontWeights.SemiBold;
        words.Children.Add(title);
        if (sub.Length > 0)
            words.Children.Add(Wiki.Text(sub, 12.5, style: "NoteText"));
        SetRow(words, row);
        SetColumn(words, 1);
        _glance.Children.Add(words);
        var figures = Figures(distance, direction, figure);
        figures.Padding = new Thickness(10, 6, 0, 6);
        SetRow(figures, row);
        SetColumn(figures, 2);
        _glance.Children.Add(figures);
    }

    private static StackPanel Figures(string distance, string direction, Brush figure)
    {
        var figures = new StackPanel();
        var metres = Wiki.Text(distance, 22, style: "FigureText");
        metres.Foreground = figure;
        metres.TextWrapping = TextWrapping.NoWrap;
        figures.Children.Add(metres);
        var towards = Wiki.Text(Caps.Of(direction), 11, style: "StatusText");
        towards.FontSize = 11;
        towards.HorizontalAlignment = HorizontalAlignment.Right;
        towards.TextAlignment = TextAlignment.Right;
        figures.Children.Add(towards);
        return figures;
    }

    private static StackPanel Column(string label, Brush labelBrush, string name, string distance, string direction, Brush figure, int column)
    {
        var stack = new StackPanel { Spacing = 2, Padding = new Thickness(0, 6, 0, 6) };
        var head = Wiki.Text(label, 11, style: "EyebrowText");
        head.Foreground = labelBrush;
        head.Margin = new Thickness(0);
        stack.Children.Add(head);
        var line = new Grid { ColumnSpacing = 6 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var words = Wiki.Text(name, 12);
        words.FontWeight = FontWeights.SemiBold;
        line.Children.Add(words);
        var figures = Figures(distance, direction, figure);
        SetColumn(figures, 1);
        line.Children.Add(figures);
        stack.Children.Add(line);
        SetColumn(stack, column);
        return stack;
    }

    // ---- the band, the strip and the quest ----

    /// <summary>The details as the model says, made again only where it changed: the quest's contents keep their scroll
    /// and their focus through a new position, which updates the readouts at once, without motion (§12).</summary>
    public void Show(RaidPaneModel model)
    {
        var before = _model;
        _model = model;
        if (before is null || before.Pinned != model.Pinned || before.CanPin != model.CanPin || before.Quest?.QuestId != model.Quest?.QuestId)
            ShowBand(model);
        if (before is null || !before.Tabs.SequenceEqual(model.Tabs, TabComparer.Instance))
            ShowStrip(model.Tabs);
        var quest = model.Quest;
        var of = quest is null ? "message:" + model.Message : "quest:" + quest.QuestId;
        var changed = of != _contentOf;
        if (changed && quest?.QuestId != before?.Quest?.QuestId)
            _doneOpen = false;
        var focusInside = changed && FocusManager.GetFocusedElement(XamlRoot) is DependencyObject focused && IsInside(focused, _content);
        var old = changed && _content.Children.Count > 0 ? _content.Children[^1] : null;
        var body = quest is null ? Message(model) : Quest(quest, model.Compact);
        _contentOf = of;
        if (!changed && _content.Children.Count > 0)
        {
            // The same quest: what it says now, where it stood.
            var offset = _scroller.VerticalOffset;
            _content.Children.Clear();
            _content.Children.Add(body);
            _scroller.UpdateLayout();
            _scroller.ChangeView(null, offset, null, disableAnimation: true);
            return;
        }
        _content.Children.Add(body);
        _scroller.ChangeView(null, 0, null, disableAnimation: true);
        if (old is not null)
        {
            // The quest in a raid changes (§12): the new contents rise in from 6 DIP below and fade in over 220 ms; a copy of
            // the old fades over them in 132 ms.
            old.IsHitTestVisible = false;
            Canvas.SetZIndex(old, 1);
            if (Motion)
            {
                QuestMotion.Run(old, null, null, 0, 132, QuestMotion.Out, done: () => _content.Children.Remove(old));
                body.Opacity = 0;
                QuestMotion.Shift(body).Y = 6;
                QuestMotion.Run(body, null, 0, 1, 220, QuestMotion.InOut);
            }
            else
                _content.Children.Remove(old);
        }
        if (focusInside)
            _scroller.Focus(FocusState.Programmatic);
        if (quest is not null && before?.Quest is not null && before.Quest.QuestId != quest.QuestId)
        {
            // A polite word to a screen reader on a quest handoff, not on every distance (§7).
            var peer = FrameworkElementAutomationPeer.FromElement(_scroller) ?? FrameworkElementAutomationPeer.CreatePeerForElement(_scroller);
            peer?.RaiseNotificationEvent(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent,
                ViewTexts.RaidDetailsHandoff(quest: quest.Name), "raid-details-handoff");
        }
    }

    private static bool IsInside(DependencyObject element, DependencyObject root)
    {
        for (var at = element; at is not null; at = VisualTreeHelper.GetParent(at))
            if (ReferenceEquals(at, root))
                return true;
        return false;
    }

    // The mode band (§8): the mode at the left, its 15 DIP mark and word; Pin or Unpin and Close details at the right.
    // Pinned, it stands on Raised with a 3 DIP Ink bar at its left. No mode colour.
    private void ShowBand(RaidPaneModel model)
    {
        _band.Children.Clear();
        _band.ColumnDefinitions.Clear();
        _band.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _band.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _band.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _band.Background = Wiki.Brush(model.Pinned ? "RaisedBrush" : "RailBrush");
        if (model.Pinned)
        {
            var bar = new Rectangle { Width = 3, Fill = Wiki.Brush("InkBrush"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-12, -4, 0, -4) };
            _band.Children.Add(bar);
        }
        // The key hints take the room left beside the word and wrap in it (a horizontal stack gave them no width to wrap in:
        // longer key names ran under Pin).
        var mode = new Grid { ColumnSpacing = 8, VerticalAlignment = VerticalAlignment.Center, Background = Wiki.Brush(model.Pinned ? "RaisedBrush" : "RailBrush") };
        mode.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        mode.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        mode.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var mark = new FontIcon { Glyph = model.Pinned ? "" : "", FontSize = 15, Foreground = Wiki.Brush("InkBrush") };
        AutomationProperties.SetAccessibilityView(mark, AccessibilityView.Raw);
        mode.Children.Add(mark);
        var word = Wiki.Text(Caps.Of(model.Pinned ? ViewTexts.RaidDetailsPinned : ViewTexts.RaidDetailsNearest), 12, style: "StatusText");
        Grid.SetColumn(word, 1);
        mode.Children.Add(word);
        if (KeyHints is { } hints && (hints[HotkeyAction.Previous] ?? hints[HotkeyAction.Next]) is not null)
        {
            var keys = Wiki.Text(ViewTexts.RaidDetailsHotkeys(previous: hints[HotkeyAction.Previous] ?? "–", next: hints[HotkeyAction.Next] ?? "–"), 11, "MutedBrush");
            keys.VerticalAlignment = VerticalAlignment.Center;
            keys.TextWrapping = TextWrapping.Wrap;
            Grid.SetColumn(keys, 2);
            mode.Children.Add(keys);
        }
        ToolTipService.SetToolTip(mode, model.Pinned ? ViewTexts.RaidDetailsPinnedTip : ViewTexts.RaidDetailsNearestTip);
        _band.Children.Add(mode);
        _pin = Action(model.Pinned ? ViewTexts.RaidDetailsUnpin : ViewTexts.RaidDetailsPin, model.Pinned ? ViewTexts.RaidDetailsUnpinTip : ViewTexts.RaidDetailsPinTip, 1);
        _pin.IsEnabled = model.Pinned || model.CanPin;
        _pin.Click += (_, _) =>
        {
            if (_model is { Pinned: true })
                UnpinAsked?.Invoke();
            else if (_model?.Quest is { } quest)
                PinAsked?.Invoke(quest.QuestId);
        };
        _close = Action(ViewTexts.RaidDetailsClose, null, 2);
        _close.Click += (_, _) => CloseAsked?.Invoke();
        KeyHint.Show(_pin, KeyHints?[HotkeyAction.Pin]);
        KeyHint.Show(_close, KeyHints?[HotkeyAction.Details]);
    }

    private Button Action(string text, string? tip, int column)
    {
        var button = new Button
        {
            Content = Wiki.Text(text, 12.5), BorderBrush = Wiki.Brush("LineStrongBrush"), Padding = new Thickness(10, 4, 10, 4), VerticalAlignment = VerticalAlignment.Center,
        };
        if (tip is not null)
            ToolTipService.SetToolTip(button, tip);
        AutomationProperties.SetName(button, text);
        SetColumn(button, column);
        _band.Children.Add(button);
        return button;
    }

    // The quest strip (§8): each tab a 3 × 22 DIP bar in its pick colour, its name over a small label; the shown tab in Ink
    // with a 3 DIP Ink line along its foot, the others Muted. A click, Enter or Space pins its quest.
    private void ShowStrip(IReadOnlyList<RaidTabItem> tabs)
    {
        // Where each tab is drawn now, for those that stay to travel from there (§12).
        var before = new Dictionary<string, Point>(StringComparer.Ordinal);
        foreach (var old in _strip.Children.OfType<StripTab>())
        {

            var at = old.TransformToVisual(_strip).TransformPoint(new Point(0, 0));
            before[(string)old.Tag] = at;
            QuestMotion.Stop(old);
        }
        _strip.Children.Clear();
        _strip.Visibility = tabs.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        foreach (var tab in tabs)
        {
            var ink = Wiki.Brush(tab.Shown ? "InkBrush" : "MutedBrush");
            var grid = new Grid { ColumnSpacing = 7, Padding = new Thickness(0, 6, 0, 6) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.Children.Add(new Rectangle { Width = 3, Height = 22, Fill = tab.Bar, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0) });
            var words = new StackPanel { Spacing = 1 };
            var name = Wiki.Text(tab.Name, 12, tab.Shown ? "InkBrush" : "MutedBrush");
            name.MaxLines = 2;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            words.Children.Add(name);
            var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
            if (tab.Label == RaidTabLabel.Pinned)
            {
                var pin = new FontIcon { Glyph = "", FontSize = 9, Foreground = ink };
                AutomationProperties.SetAccessibilityView(pin, AccessibilityView.Raw);
                label.Children.Add(pin);
            }
            var small = Wiki.Text(LabelOf(tab.Label), 9, tab.Shown ? "InkBrush" : "MutedBrush");
            small.FontWeight = FontWeights.SemiBold;
            label.Children.Add(small);
            words.Children.Add(label);
            SetColumn(words, 1);
            grid.Children.Add(words);
            if (tab.Shown)
            {
                var foot = new Rectangle { Height = 3, Fill = Wiki.Brush("InkBrush"), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, -6) };
                SetColumnSpan(foot, 2);
                grid.Children.Add(foot);
            }
            var button = new StripTab(grid)
            {
                Content = grid, Padding = new Thickness(0), BorderThickness = new Thickness(0), Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, CornerRadius = new CornerRadius(0),
                Tag = tab.QuestId,
            };
            ToolTipService.SetToolTip(button, ViewTexts.RaidDetailsTabTip(quest: tab.Name));
            AutomationProperties.SetName(button, tab.Name);
            AutomationProperties.SetItemStatus(button, LabelOf(tab.Label));
            button.Click += (_, _) => PinAsked?.Invoke(tab.QuestId);
            StripPanel.SetLongestWord(button, name);
            _strip.Children.Add(button);
        }
        if (!Motion || before.Count == 0)
            return;
        // Tabs that stay travel to their new places over 280 ms (in-out); a long way, above the rest, with a shadow (§12).
        _strip.UpdateLayout();
        foreach (var tab in _strip.Children.OfType<StripTab>())
        {
            if (!before.TryGetValue((string)tab.Tag, out var was))
                continue;
            var now = tab.TransformToVisual(_strip).TransformPoint(new Point(0, 0));
            var (dx, dy) = (was.X - now.X, was.Y - now.Y);
            if (Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5)
                continue;
            var shift = QuestMotion.Shift(tab);
            (shift.X, shift.Y) = (dx, dy);
            var far = Math.Sqrt(dx * dx + dy * dy);
            Canvas.SetZIndex(tab, far > 8 ? 1 : 0);
            if (far > QuestMotion.ShadowBeyond)
                QuestMotion.Lift(tab);
            QuestMotion.Run(tab, 0, 0, null, 280, QuestMotion.InOut, done: () =>
            {
                Canvas.SetZIndex(tab, 0);
                QuestMotion.Drop(tab.LiftHost);
            });
        }
    }

    // A tab of the strip: lifted on its rail's ground while it travels far.
    private sealed partial class StripTab(Grid face) : Button, ILiftable
    {
        public Panel LiftHost => face;

        public Windows.UI.Color LiftGround => (Wiki.Brush("RailBrush") as SolidColorBrush)?.Color ?? Microsoft.UI.Colors.Black;
    }

    private static string LabelOf(RaidTabLabel label) => label switch
    {
        RaidTabLabel.Pinned => ViewTexts.RaidDetailsPinned,
        RaidTabLabel.Shown => ViewTexts.RaidDetailsTabShown,
        RaidTabLabel.After => ViewTexts.RaidDetailsTabAfter,
        _ => ViewTexts.RaidDetailsTabPicked,
    };

    private sealed class TabComparer : IEqualityComparer<RaidTabItem>
    {
        public static readonly TabComparer Instance = new();

        public bool Equals(RaidTabItem? a, RaidTabItem? b) =>
            a is not null && b is not null && a.QuestId == b.QuestId && a.Name == b.Name && a.Label == b.Label && a.Shown == b.Shown
            && (a.Bar as SolidColorBrush)?.Color == (b.Bar as SolidColorBrush)?.Color;

        public int GetHashCode(RaidTabItem tab) => tab.QuestId.GetHashCode(StringComparison.Ordinal);
    }

    // Waiting for the first position, or no map objectives left (§8, §11): words in the quest's place.
    private static FrameworkElement Message(RaidPaneModel model)
    {
        var stack = new StackPanel { Spacing = 4, Padding = new Thickness(14, 14, 14, 14) };
        var title = Wiki.Text(model.Message ?? "", 17, style: "TitleText");
        stack.Children.Add(title);
        if (model.MessageNote is { Length: > 0 } note)
            stack.Children.Add(Wiki.Text(note, 12.5, style: "NoteText"));
        return stack;
    }

    // The quest (§8): padding 10 × 14, groups 8 apart, the brief 10 above and below; tighter in the compact form.
    private FrameworkElement Quest(RaidQuestModel quest, bool compact)
    {
        var stack = new StackPanel { Spacing = compact ? 4 : 8, Padding = compact ? new Thickness(12, 6, 12, 12) : new Thickness(14, 10, 14, 16), Background = Wiki.Brush("RailBrush") };
        stack.Children.Add(Head(quest, compact));
        if (quest.Brief is { } brief)
            stack.Children.Add(new BriefView(brief, inRaid: true, compact) { Margin = compact ? new Thickness(0, 2, 0, 2) : new Thickness(0, 2, 0, 2) });
        if (quest.Open.Count > 0)
        {
            var group = new StackPanel { Spacing = 0 };
            var head = new Grid();
            head.Children.Add(Eyebrow(ViewTexts.RaidDetailsOpenObjectives));
            var age = Wiki.Text(quest.FixAge, 12, "MutedBrush");
            age.HorizontalAlignment = HorizontalAlignment.Right;
            age.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(age);
            _fixAge = age;
            group.Children.Add(head);
            foreach (var row in quest.Open)
                group.Children.Add(Objective(row, compact));
            stack.Children.Add(group);
        }
        stack.Children.Add(Bring(quest, compact));
        if (!compact && (quest.Landmarks.Count > 0 || quest.PicturesOffline is not null))
        {
            var group = new StackPanel { Spacing = 6 };
            group.Children.Add(Eyebrow(ViewTexts.RaidDetailsLandmarks));
            if (quest.PicturesOffline is { } offline)
                group.Children.Add(Wiki.Text(offline, 12.5, style: "NoteText"));
            var frames = quest.Landmarks.SelectMany(set => set.Frames).Select(f =>
            {
                var view = new PictureFrameView(f, inRaid: true, Motion);
                view.Opened += v => PicturesAsked?.Invoke(quest.QuestId, v.Frame.Picture, v.Thumb!);
                return view;
            }).ToList();
            if (frames.Count > 0)
                group.Children.Add(new PictureRows(frames));
            stack.Children.Add(group);
        }
        if (quest.Done.Count > 0)
            stack.Children.Add(DoneGroup(quest, compact));
        return stack;
    }

    private static TextBlock Eyebrow(string text)
    {
        var eyebrow = Wiki.Text(Caps.Of(text), 11, style: "EyebrowText");
        eyebrow.Margin = new Thickness(0, 0, 0, 2);
        eyebrow.VerticalAlignment = VerticalAlignment.Center;
        return eyebrow;
    }

    // The head: the portrait, the glyph and the name (bold while pinned), which holds the quest's card; under it the trader
    // and the log's word. The compact form keeps the eyebrow, portrait and name.
    private FrameworkElement Head(RaidQuestModel quest, bool compact)
    {
        var grid = new Grid { ColumnSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(new Picture { TraderId = quest.TraderId, Glyph = quest.Story ? "\uE736" : null, Size = 40, VerticalAlignment = VerticalAlignment.Top });
        var words = new StackPanel { Spacing = 2 };
        words.Children.Add(Eyebrow(quest.Eyebrow));
        var nameRow = new Grid { ColumnSpacing = 7 };
        nameRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        nameRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        nameRow.Children.Add(new KindGlyph { Kind = quest.Kind, Brush = Wiki.Brush("AmberBrush"), Margin = new Thickness(0, 3, 0, 0) });
        var name = Wiki.Text(quest.Name, 17, style: "TitleText");
        if (quest.Pinned)
            name.FontWeight = FontWeights.Bold;
        SetColumn(name, 1);
        nameRow.Children.Add(name);
        var button = new Button
        {
            Content = nameRow, Padding = new Thickness(0), BorderThickness = new Thickness(0), Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Left, HorizontalContentAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(0),
        };
        ToolTipService.SetToolTip(button, ViewTexts.QuestsDetailsCardTip);
        AutomationProperties.SetName(button, quest.Name);
        button.Click += (_, _) => CardAsked?.Invoke(button, quest.QuestId);
        words.Children.Add(button);
        if (!compact)
            words.Children.Add(Wiki.Text(quest.Line, 12.5, style: "NoteText"));
        SetColumn(words, 1);
        grid.Children.Add(words);
        return grid;
    }

    // An open objective: its glyph, its text and where, and at the right the distance (22, Amber) over the direction (11);
    // with no place on this map, muted, with After raid, Anywhere or the map in the distance's place. Rows 6 × 10.
    private static FrameworkElement Objective(RaidObjectiveRow row, bool compact)
    {
        var placed = row.Distance.Length > 0;
        var grid = new Grid { ColumnSpacing = 10, Padding = compact ? new Thickness(8, 4, 8, 4) : new Thickness(10, 6, 10, 6), Margin = new Thickness(compact ? -8 : -10, 0, compact ? -8 : -10, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var ink = placed ? "InkBrush" : "MutedBrush";
        grid.Children.Add(new KindGlyph { Kind = row.Kind, Brush = Wiki.Brush(placed ? "AmberBrush" : "MutedBrush"), Margin = new Thickness(0, 2, 0, 0) });
        var words = new StackPanel { Spacing = 1 };
        words.Children.Add(Wiki.Text(row.Text, 13, ink));
        if (!compact && row.Where.Length > 0)
            words.Children.Add(Wiki.Text(row.Where, 12, "MutedBrush"));
        SetColumn(words, 1);
        grid.Children.Add(words);
        FrameworkElement right;
        if (placed)
            right = Figures(row.Distance, row.Direction, Wiki.Brush("AmberBrush"));
        else
        {
            var instead = Wiki.Text(row.Instead, 12, "MutedBrush");
            instead.TextAlignment = TextAlignment.Right;
            instead.MaxWidth = 120;
            right = instead;
        }
        SetColumn(right, 2);
        grid.Children.Add(right);
        // Its Sources differ under its text and need, across the line's width, under the distance too.
        if (row.Differences.Count > 0)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var marks = new StackPanel();
            foreach (var d in row.Differences)
                marks.Children.Add(new SourcesDifferView(d));
            SetRow(marks, 1);
            SetColumn(marks, 1);
            SetColumnSpan(marks, 2);
            grid.Children.Add(marks);
        }
        Linked.SetObjective(grid, row.ObjectiveId);
        return grid;
    }

    // BRING: the raid's own rows for the quest, without the planning prices, or No special gear needed. The compact form
    // keeps the cells, names and counts.
    private static FrameworkElement Bring(RaidQuestModel quest, bool compact)
    {
        var group = new StackPanel { Spacing = 2 };
        if (!compact)
            group.Children.Add(Eyebrow(ViewTexts.QuestCardBring));
        if (quest.Bring.Count == 0)
        {
            group.Children.Add(Wiki.Text(ViewTexts.RaidDetailsNoGear, 12.5, style: "NoteText"));
            return group;
        }
        foreach (var need in quest.Bring)
        {
            var grid = new Grid { ColumnSpacing = 10, Padding = new Thickness(0, 2, 0, 2) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.Children.Add(new Picture { ItemId = need.ItemId, PictureId = need.PictureId, Size = compact ? 26 : 34, Glyph = need.Glyph });
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(Wiki.Text(need.Text, 13));
            if (!compact && need.Why.Length > 0)
                words.Children.Add(Wiki.Text(need.Why, 12, "MutedBrush"));
            SetColumn(words, 1);
            grid.Children.Add(words);
            Linked.SetItem(grid, need.ItemId);
            group.Children.Add(grid);
        }
        return group;
    }

    // Done objectives · n, folded: a 28 DIP row; unfolded, each with its done line.
    private FrameworkElement DoneGroup(RaidQuestModel quest, bool compact)
    {
        var group = new StackPanel { Spacing = 0 };
        var chevron = new FontIcon { Glyph = _doneOpen ? "" : "", FontSize = 9, Foreground = Wiki.Brush("MutedBrush") };
        AutomationProperties.SetAccessibilityView(chevron, AccessibilityView.Raw);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(chevron);
        row.Children.Add(Wiki.Text(ViewTexts.RaidDetailsDone(n: quest.Done.Count), 12.5, "MutedBrush"));
        var summary = new Button
        {
            Content = row, MinHeight = 28, Padding = new Thickness(0), BorderThickness = new Thickness(0), Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(0),
        };
        AutomationProperties.SetName(summary, ViewTexts.RaidDetailsDone(n: quest.Done.Count));
        AutomationProperties.SetItemStatus(summary, _doneOpen ? "Expanded" : "Collapsed");
        summary.Click += (_, _) =>
        {
            _doneOpen = !_doneOpen;
            if (_model is { } model)
            {
                _contentOf = null;
                var offset = _scroller.VerticalOffset;
                _content.Children.Clear();
                _content.Children.Add(Quest(quest, model.Compact));
                _contentOf = "quest:" + quest.QuestId;
                _scroller.UpdateLayout();
                _scroller.ChangeView(null, offset, null, disableAnimation: true);
            }
        };
        group.Children.Add(summary);
        if (_doneOpen)
        {
            foreach (var done in quest.Done)
            {
                var grid = new Grid { ColumnSpacing = 10, Padding = compact ? new Thickness(0, 4, 0, 4) : new Thickness(0, 6, 0, 6) };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.Children.Add(new KindGlyph { Kind = done.Kind, Brush = Wiki.Brush("MutedBrush"), Margin = new Thickness(0, 2, 0, 0) });
                var words = new StackPanel { Spacing = 1 };
                words.Children.Add(Wiki.Text(done.Text, 13, "MutedBrush"));
                var line = Wiki.Text(Caps.Of(done.DoneLine), 11, style: "StatusText");
                line.Foreground = Wiki.Brush("MutedBrush");
                line.HorizontalAlignment = HorizontalAlignment.Left;
                words.Children.Add(line);
                SetColumn(words, 1);
                grid.Children.Add(words);
                group.Children.Add(grid);
            }
        }
        return group;
    }

    // ---- the landmarks' thumbnails ----

    /// <summary>The thumbnail of a landmark where it still stands, for the focus to come back to as the pictures close.</summary>
    public Button? ThumbOf(Shturmap.Data.Wiki.QuestPicture picture) =>
        Descendants<PictureFrameView>(_content).FirstOrDefault(v => v.Frame.Picture == picture)?.Thumb;

    /// <summary>The developer script's "raid picture n": the n-th landmark clicked.</summary>
    internal bool OpenPicture(int n)
    {
        var frame = Descendants<PictureFrameView>(_content).Where(v => v.Thumb is not null).ElementAtOrDefault(n - 1);
        if (frame is null || _model?.Quest is not { } quest)
            return false;
        PicturesAsked?.Invoke(quest.QuestId, frame.Frame.Picture, frame.Thumb!);
        return true;
    }

    /// <summary>The developer script's "raid done": the done objectives unfolded or folded, as a click on their row.</summary>
    internal void ToggleDone()
    {
        if (Descendants<Button>(_content).FirstOrDefault(b => AutomationProperties.GetItemStatus(b) is "Expanded" or "Collapsed") is { } summary)
            new ButtonAutomationPeer(summary).Invoke();
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T found)
                yield return found;
            foreach (var deeper in Descendants<T>(child))
                yield return deeper;
        }
    }
}

/// <summary>
/// The quest strip's rows (§8; owner, 2026-12-18: never sideways): tabs 10 DIP apart share their row's width; a tab is never
/// narrower than its longest word allows, and tabs that don't fit wrap to the next row in the strip's order.
/// </summary>
public sealed partial class StripPanel : Panel
{
    private const double Gap = 10;

    public static readonly DependencyProperty LongestWordProperty = DependencyProperty.RegisterAttached(
        "LongestWord", typeof(double), typeof(StripPanel), new PropertyMetadata(0d));

    /// <summary>The width a tab needs at least: its longest word, plus its bar and gap.</summary>
    public static void SetLongestWord(FrameworkElement tab, TextBlock name)
    {
        var probe = new TextBlock { FontFamily = name.FontFamily, FontSize = name.FontSize, FontWeight = name.FontWeight };
        var widest = 0d;
        foreach (var word in name.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            probe.Text = word;
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            widest = Math.Max(widest, probe.DesiredSize.Width);
        }
        tab.SetValue(LongestWordProperty, Math.Ceiling(widest) + 3 + 7 + 2);
    }

    private List<List<UIElement>> Rows(double width)
    {
        var rows = new List<List<UIElement>>();
        var row = new List<UIElement>();
        double need = 0;
        foreach (var child in Children)
        {
            var least = Math.Max((double)child.GetValue(LongestWordProperty), 40);
            var with = need + (row.Count > 0 ? Gap : 0) + least;
            // Each tab of a row takes an equal share; a row wraps when that share would be narrower than a tab's least.
            var share = (width - Gap * row.Count) / (row.Count + 1);
            if (row.Count > 0 && (with > width || row.Append(child).Any(c => Math.Max((double)c.GetValue(LongestWordProperty), 40) > share)))
            {
                rows.Add(row);
                row = [];
                need = 0;
                with = least;
            }
            row.Add(child);
            need = with;
        }
        if (row.Count > 0)
            rows.Add(row);
        return rows;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 400 : availableSize.Width;
        double height = 0;
        foreach (var row in Rows(width))
        {
            var share = Math.Max(0, (width - Gap * (row.Count - 1)) / row.Count);
            double tallest = 0;
            foreach (var child in row)
            {
                child.Measure(new Size(share, double.PositiveInfinity));
                tallest = Math.Max(tallest, child.DesiredSize.Height);
            }
            height += tallest;
        }
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double y = 0;
        foreach (var row in Rows(finalSize.Width))
        {
            var share = Math.Max(0, (finalSize.Width - Gap * (row.Count - 1)) / row.Count);
            var tallest = row.Max(c => c.DesiredSize.Height);
            var x = 0d;
            foreach (var child in row)
            {
                child.Arrange(new Rect(x, y, share, tallest));
                x += share + Gap;
            }
            y += tallest;
        }
        return finalSize;
    }
}
