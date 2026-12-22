using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.Session;

namespace Shturmap.App.Controls;

/// <summary>
/// One tab of the quest pane (docs/QUESTVIEW.md §15, *The tabs*): a bar in its mark's colour, hollow amber without a mark,
/// and the quest's name, on up to two lines where the tabs don't all fit beside each other, under it Not marked or Done. The tab shown stands on <c>Raised</c> with a line
/// of ink at its foot. In a raid the first tab is <c>Next</c> (§8): its glyph and word, under them the quest it leads to now,
/// whose mark its bar wears. Pointing at it lights the quest's rows and places; it opens no card. The tabs are one Tab stop,
/// the shown one; Left and Right go between them, Enter or Space shows one (§15, *Keyboard and focus*).
/// </summary>
internal sealed partial class QuestTabButton : Button
{
    // The tab's own ground, under the fill the linked highlight owns.
    private readonly Border _shown = new() { MinHeight = 42 };
    private readonly Grid _ground = new();
    private readonly Rectangle _bar = new() { Width = 3, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
    private readonly Rectangle _foot = new() { Height = 3, Fill = Res("InkBrush"), VerticalAlignment = VerticalAlignment.Bottom };
    private readonly TextBlock _name = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _word = new() { FontSize = 11, Foreground = Res("MutedBrush"), TextWrapping = TextWrapping.Wrap };
    private readonly FontIcon _glyph = new() { Glyph = "\uE81D", FontSize = 12, Foreground = Res("MutedBrush"), VerticalAlignment = VerticalAlignment.Center };
    private bool _over;

    public QuestTabButton(string quest, bool next)
    {
        QuestId = quest;
        IsNext = next;
        Style = (Style)Application.Current.Resources["BareRowButton"];
        HorizontalAlignment = HorizontalAlignment.Left;
        Fit.SetMayTrim(_name, true);
        var words = new StackPanel { Margin = new Thickness(15, 5, 10, 5), VerticalAlignment = VerticalAlignment.Center };
        if (next)
        {
            var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            head.Children.Add(_glyph);
            head.Children.Add(_name);
            words.Children.Add(head);
            _word.TextWrapping = TextWrapping.NoWrap;
            _word.TextTrimming = TextTrimming.CharacterEllipsis;
            Fit.SetMayTrim(_word, true);
            AutomationProperties.SetAccessibilityView(_glyph, AccessibilityView.Raw);
            ToolTipService.SetToolTip(this, ViewTexts.PaneTabNextTip);
        }
        else
            words.Children.Add(_name);
        words.Children.Add(_word);
        _ground.Children.Add(words);
        _ground.Children.Add(_bar);
        _ground.Children.Add(_foot);
        _shown.Child = _ground;
        Content = _shown;
        KeyDown += (_, e) => e.Handled = Press(e.Key);
        // Tab comes back to the shown one.
        LostFocus += (_, _) => IsTabStop = IsShown;
        PointerEntered += (_, _) => Over(true);
        PointerExited += (_, _) => Over(false);
        PointerCanceled += (_, _) => Over(false);
    }

    /// <summary>The tab's quest; Next's, the one it leads to now, or empty.</summary>
    public string QuestId { get; private set; }

    /// <summary>The raid's tab that follows NEXT.</summary>
    public bool IsNext { get; }

    public bool IsShown { get; private set; }

    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];

    /// <summary>Left or Right: the focus onto the tab beside it; false for any other key.</summary>
    internal bool Press(Windows.System.VirtualKey key)
    {
        if (Parent is not Panel row)
            return false;
        var tabs = row.Children.OfType<QuestTabButton>().ToList();
        if (Rules.RowKeys.Tab((int)key, tabs.IndexOf(this), tabs.Count) is not { } to)
            return false;
        if (!ReferenceEquals(tabs[to], this))
        {
            tabs[to].IsTabStop = true;
            tabs[to].Focus(FocusState.Keyboard);
        }
        return true;
    }

    private void Over(bool over)
    {
        _over = over;
        _name.Foreground = _glyph.Foreground = Res(IsShown || _over ? "InkBrush" : "MutedBrush");
    }

    public void Show(QuestTab tab, string name)
    {
        IsShown = tab.Shown;
        IsTabStop = tab.Shown || FocusState != FocusState.Unfocused;
        QuestId = tab.QuestId;
        Linked.SetAlso(_ground, tab.QuestId.Length > 0 ? tab.QuestId : null);
        _shown.Background = tab.Shown ? Res("RaisedBrush") : null;
        _foot.Visibility = tab.Shown ? Visibility.Visible : Visibility.Collapsed;
        _bar.Height = tab.Slot is null ? 20 : 22;
        _bar.Fill = tab.Slot is { } slot ? Linked.PickBrush(slot) : null;
        _bar.Stroke = tab.Slot is null ? Res("AmberBrush") : null;
        _bar.StrokeThickness = tab.Slot is null ? 1 : 0;
        if (IsNext)
        {
            _name.Text = ViewTexts.PaneTabNext;
            _word.Text = tab.Word == QuestTabWord.NoPlace ? ViewTexts.PaneTabNoPlace : name;
            _word.Visibility = _word.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetName(this, _word.Text.Length > 0 ? ViewTexts.PaneTabNextName(quest: _word.Text) : ViewTexts.PaneTabNext);
            Over(_over);
            return;
        }
        _name.Text = Rules.WordBreaks.NumberWithItsWord(name);
        ToolTipService.SetToolTip(_name, name);
        _word.Text = tab.Word switch { QuestTabWord.Done => ViewTexts.PaneTabDone, QuestTabWord.NotMarked => ViewTexts.PaneTabNotMarked, _ => "" };
        _word.Visibility = tab.Word == QuestTabWord.None ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetName(this, tab.Word switch
        {
            QuestTabWord.Done => ViewTexts.PaneTabDoneName(quest: name),
            QuestTabWord.NotMarked => ViewTexts.PaneTabNotMarkedName(quest: name),
            _ => ViewTexts.PaneTabMarkedName(quest: name),
        });
        Over(_over);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    // A tab item with its selected state, as a screen reader says tabs.
    private sealed partial class Peer(QuestTabButton owner) : ButtonAutomationPeer(owner), ISelectionItemProvider
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.TabItem;

        protected override object GetPatternCore(PatternInterface pattern) =>
            pattern == PatternInterface.SelectionItem ? this : base.GetPatternCore(pattern);

        public bool IsSelected => owner.IsShown;

        public IRawElementProviderSimple? SelectionContainer => null;

        public void AddToSelection() => Invoke();

        public void RemoveFromSelection()
        {
        }

        public void Select() => Invoke();
    }
}
