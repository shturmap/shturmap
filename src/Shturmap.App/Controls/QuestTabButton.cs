using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.Session;

namespace Shturmap.App.Controls;

/// <summary>
/// One tab of the quest pane (docs/QUESTVIEW.md §15, *The tabs*): a bar in its mark's colour, hollow amber without a mark,
/// and the quest's name on up to two lines, under it Not marked or Done. The tab shown stands on <c>Raised</c> with a line
/// of ink at its foot. Pointing at it lights the quest's rows and places; it opens no card.
/// </summary>
internal sealed partial class QuestTabButton : Button
{
    // The tab's own ground, under the fill the linked highlight owns.
    private readonly Border _shown = new() { MinHeight = 42, MaxWidth = 190 };
    private readonly Grid _ground = new();
    private readonly Rectangle _bar = new() { Width = 3, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
    private readonly Rectangle _foot = new() { Height = 3, Fill = Res("InkBrush"), VerticalAlignment = VerticalAlignment.Bottom };
    private readonly TextBlock _name = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _word = new() { FontSize = 11, Foreground = Res("MutedBrush"), TextWrapping = TextWrapping.Wrap };
    private bool _over;

    public QuestTabButton(string quest)
    {
        QuestId = quest;
        Style = (Style)Application.Current.Resources["BareRowButton"];
        HorizontalAlignment = HorizontalAlignment.Left;
        Fit.SetMayTrim(_name, true);
        var words = new StackPanel { Margin = new Thickness(15, 5, 10, 5), VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(_name);
        words.Children.Add(_word);
        _ground.Children.Add(words);
        _ground.Children.Add(_bar);
        _ground.Children.Add(_foot);
        _shown.Child = _ground;
        Content = _shown;
        Linked.SetAlso(_ground, quest);
        PointerEntered += (_, _) => Over(true);
        PointerExited += (_, _) => Over(false);
        PointerCanceled += (_, _) => Over(false);
    }

    public string QuestId { get; }

    public bool IsShown { get; private set; }

    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];

    private void Over(bool over)
    {
        _over = over;
        _name.Foreground = Res(IsShown || _over ? "InkBrush" : "MutedBrush");
    }

    public void Show(QuestTab tab, string name)
    {
        IsShown = tab.Shown;
        _shown.Background = tab.Shown ? Res("RaisedBrush") : null;
        _foot.Visibility = tab.Shown ? Visibility.Visible : Visibility.Collapsed;
        _bar.Height = tab.Slot is null ? 20 : 22;
        _bar.Fill = tab.Slot is { } slot ? Linked.PickBrush(slot) : null;
        _bar.Stroke = tab.Slot is null ? Res("AmberBrush") : null;
        _bar.StrokeThickness = tab.Slot is null ? 1 : 0;
        _name.Text = name;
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
