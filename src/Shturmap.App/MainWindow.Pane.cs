using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Shturmap.App.Controls;
using Shturmap.App.Rules;
using Shturmap.Core;
using Shturmap.Session;

namespace Shturmap.App;

// The pinned quest's pane (owner, 2026-12-19; docs/QUESTVIEW.md §15): out of a raid a click on a quest (a row in Plan's
// rail, its marker on the map, a row in Quests' list, a tile) pins it into a pane at the right of Plan and of Quests; a
// click on the pinned quest unpins it, another replaces it. One pin for both, which is Quests' chosen quest
// (_questChosen). The pane's band with Unpin and ← Back, the steps opened inside it with their breadcrumb, the splitter
// and the width kept in details.width (Rules.PaneWidth); below 1100 DIP the pane stands under the middle.
public sealed partial class MainWindow
{
    /// <summary>Where a pane's details stand and what they were last made of.</summary>
    private sealed class PaneSlot(PinnedPane frame)
    {
        public PinnedPane Frame { get; } = frame;
        public FrameworkElement? Shown;
        public CardKey? ShownKey;
        public object? Of;
        public bool Widened;
    }

    private PaneSlot _questSlot = null!;
    private PaneSlot _planSlot = null!;

    // The steps opened inside the pane (§15, *Steps inside the pane*): a quest or an item each, with its name.
    private readonly List<(CardKey Key, string Name)> _paneSteps = [];

    // The width the player chose, as kept; shown clamped to the room (PaneWidth.In).
    private double _paneWidth = PaneWidth.First;

    // Quests' middle as last arranged (§15, *The middle in Quests*).
    private Session.QuestMiddle _questMiddle = Session.QuestMiddle.Empty;

    /// <summary>The details shown in the view that is up: Quests' or Plan's pane.</summary>
    private QuestDetailsPane? _questDetails => (_questsChosen ? _questSlot : _planSlot)?.Shown as QuestDetailsPane;

    private void InstallPane()
    {
        _questSlot = new PaneSlot(QuestPinPane);
        _planSlot = new PaneSlot(PlanPinPane);
        _paneWidth = PaneWidth.Parse(_session.GetSetting(PaneWidth.Setting));
        foreach (var (splitter, pane) in new[] { (QuestSplitter, QuestPinPane), (PlanSplitter, PlanPinPane) })
        {
            splitter.Measure = () => (PaneWidth.In(_paneWidth, MapPanel.ActualWidth), MapPanel.ActualWidth);
            splitter.Resized += (width, final) => SetPaneWidth(width, final);
            pane.UnpinClicked += () => Unpin("button");
            pane.BackClicked += () => StepBack("button");
            pane.CrumbClicked += at => StepBack("crumb", at);
        }
        PlanPinPane.RevealChanged += () =>
        {
            var visible = PlanPinPane.IsOpen || PlanPinPane.Reveal > 0;
            PlanPaneFrame.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            PlanPaneFrame.IsHitTestVisible = PlanPinPane.IsOpen;
            if (visible)
                ArrangePlanPane();
            else
                ClearSlot(_planSlot);
        };
        QuestPinPane.RevealChanged += () =>
        {
            ArrangeQuestPane();
            if (!QuestPinPane.IsOpen && QuestPinPane.Reveal == 0)
                ClearSlot(_questSlot);
        };
        MapPanel.SizeChanged += (_, _) => ArrangePlanPane();
        MapControls.SizeChanged += (_, _) => ArrangePlanPane();
        // A rail row or a card's row clicked: out of a raid a quest row in Plan's rail pins its quest; inside a pane a
        // quest or an item opens as a step; everything else holds its card as before (DESIGN.md, "Quest cards").
        Linked.Clicked += OnLinkedClicked;
        // The quest that is pinned opens no preview card out of a raid: the pane shows it (§15, *Hover*).
        _cards.Suppress = key => key is CardKey.Quest q && q.Id == _questChosen && !ViewModel.InRaid && (PlanPaneShown || _questsChosen);
    }

    /// <summary>The quest in Plan's pane: in a raid the one pinned there (owner, 2026-12-20; §8), else the pinned quest.</summary>
    private string? PaneQuest => ViewModel.InRaid ? _raidDetails.Pinned : _questChosen;

    private bool PlanPaneShown => PlanPaneFrame.Visibility == Visibility.Visible;

    // ---- the pin ----

    /// <summary>
    /// A click, Enter or Space on a quest out of a raid (§15, *A click pins*): pins it, or unpins it where it is pinned;
    /// the steps go, an open card from it closes.
    /// </summary>
    private void PinQuest(string quest, string how)
    {
        if (ViewModel.InRaid || _snapshot is not { Data: { } data } s || !data.Tasks.ContainsKey(quest))
            return;
        if (how == "tile" && _questChosen == quest)
            return;
        var pinned = QuestPin.Click(_questChosen, quest, graph: how == "tile");
        Study.Ui(pinned is null ? "pane.unpin" : "pane.pin", ("quest", quest), ("how", how));
        AppLog.Info(pinned is null ? $"Quest details: {quest} unpinned ({how})" : $"Quest details: {quest} pinned ({how})");
        var focusInside = pinned is null && FocusInPane();
        _cards.CloseAll();
        _questChosen = pinned;
        _paneSteps.Clear();
        if (_questsChosen)
            UpdateQuests(s, fromPlayer: true);
        else
            ShowPlanPane(s, motion: QuestsMotion);
        if (focusInside)
            FocusAfterUnpin(quest);
        CheckPictures("pin");
    }

    /// <summary>Unpin in the pane's band, or a developer script's: the pinned quest unpinned.</summary>
    private void Unpin(string how)
    {
        if (ViewModel.InRaid)
        {
            UnpinRaid(how);
            return;
        }
        if (_questChosen is { } quest)
            PinQuest(quest, how);
    }

    private bool FocusInPane() =>
        FocusManager.GetFocusedElement(Content.XamlRoot) is DependencyObject focused && (IsInside(focused, QuestPinPane) || IsInside(focused, PlanPinPane));

    // Unpinning with the focus in the pane (§15, *Accessibility*): the quest's row in Quests' list, else the list; in Plan
    // the MAP list, where Plan's keyboard starts.
    private void FocusAfterUnpin(string quest)
    {
        if (_questsChosen)
        {
            if (QuestListRows.RowOf(quest, null) is { } row)
                row.Focus(FocusState.Keyboard);
            else
                QuestListRows.Scroll.Focus(FocusState.Keyboard);
        }
        else
            FocusMapList(FocusState.Keyboard);
    }

    private void OnLinkedClicked(FrameworkElement element, CardKey? key)
    {
        if (key is not null && !_cards.Contains(element) && (IsInside(element, QuestPinPane) || IsInside(element, PlanPinPane)) && PaneQuest is not null)
        {
            Step(key, "click");
            return;
        }
        if (!ViewModel.InRaid && key is not null && !_cards.Contains(element))
        {
            if (key is CardKey.Quest quest && !_questsChosen && !_deskChosen && IsInside(element, Rail))
            {
                PinQuest(quest.Id, "row");
                return;
            }
            // A row of Quests' list pins through its own click (OnQuestRowChosen); its tap holds no card.
            if (key is CardKey.Quest && IsInside(element, QuestListRows))
                return;
        }
        CardStack.For(element.XamlRoot)?.Click(element, key);
    }

    // ---- steps inside the pane ----

    /// <summary>A quest chip, a key or an item clicked in the pane (§15, *Steps inside the pane*): its element as a step.
    /// The pin and the chosen quest stay.</summary>
    private void Step(CardKey key, string how)
    {
        if (_snapshot is not { Data: { } data } s || PaneQuest is not { } pinned)
            return;
        var at = _paneSteps.Count > 0 ? _paneSteps[^1].Key : new CardKey.Quest(pinned);
        if (at == key)
            return;
        var name = key switch
        {
            CardKey.Quest q when data.Tasks.ContainsKey(q.Id) => Session.QuestList.NameOf(data, q.Id, s.Story),
            CardKey.Item i => data.ItemNames.GetValueOrDefault(i.Id) ?? i.Id,
            _ => null,
        };
        if (name is null)
            return;
        Study.Ui("pane.step", ("key", key.ToString()), ("how", how));
        AppLog.Info($"Quest details: step {key} ({how})");
        _paneSteps.Add((key, name));
        ShowPanes(s);
    }

    /// <summary>← Back, Alt+Left or Esc: one step back; a breadcrumb's part, to it (0 the pinned quest). False where no
    /// step is open.</summary>
    private bool StepBack(string how, int to = -1)
    {
        if (_paneSteps.Count == 0 || _snapshot is not { } s)
            return false;
        var keep = to < 0 ? _paneSteps.Count - 1 : Math.Clamp(to, 0, _paneSteps.Count);
        Study.Ui("pane.back", ("steps", _paneSteps.Count - keep), ("how", how));
        _paneSteps.RemoveRange(keep, _paneSteps.Count - keep);
        ShowPanes(s);
        return true;
    }

    private void ShowPanes(SessionSnapshot s)
    {
        if (_questsChosen)
            UpdateQuests(s, fromPlayer: true);
        else
            ShowPlanPane(s, motion: QuestsMotion);
    }

    // The breadcrumb's names: the pinned quest's, then each step's.
    private List<string> Crumbs(Shturmap.Data.TarkovDev.GameData data) =>
        PaneQuest is { } pinned && _paneSteps.Count > 0
            ? [Session.QuestList.NameOf(data, pinned, _snapshot?.Story), .. _paneSteps.Select(step => step.Name)]
            : [];

    // ---- Plan's pane ----

    /// <summary>Plan's pane: up out of a raid with Plan up and a quest pinned, or in a raid with a quest pinned there, the map
    /// narrowing beside it.</summary>
    private void ShowPlanPane(SessionSnapshot s, bool motion = false)
    {
        var up = (ViewModel.InRaid || !_deskChosen && !_questsChosen) && PaneQuest is not null && s.Data is not null;
        var was = PlanPinPane.IsOpen;
        PlanPinPane.SetOpen(up, motion);
        // View changes and a raid finish any running slide at once.
        if (_deskChosen || _questsChosen || !QuestsMotion)
            PlanPinPane.SettleReveal();
        if (up)
            ShowDetails(_planSlot, s, motion && was, quests: false);
    }

    /// <summary>
    /// Plan's pane at the map's right, as wide as kept and clamped to the room; below 1100 DIP under the map, the map the
    /// upper 44 % and the pane the lower 56 %, with a Line rule between and no splitter (§15, *A narrow window*). The map
    /// keeps the room its buttons and floors take, the pane giving way (build ruling, 2026-12-19: at 900 × 560 they stood
    /// above the map's top).
    /// </summary>
    private void ArrangePlanPane()
    {
        if (!PlanPaneShown)
            return;
        var stacked = Content is FrameworkElement { ActualWidth: > 0 and < PaneWidth.Stacked };
        var reveal = PlanPinPane.Reveal;
        var width = stacked ? MapPanel.ActualWidth : PaneWidth.In(_paneWidth, MapPanel.ActualWidth);
        if (stacked)
        {
            Grid.SetColumn(PlanPaneFrame, 0);
            Grid.SetRow(PlanPaneFrame, 1);
            var controls = MapControls.ActualHeight + MapControls.Margin.Top + MapControls.Margin.Bottom;
            PlanPaneFrame.Height = Math.Max(0, Math.Round(Math.Min(MapPanel.ActualHeight * 0.56, MapPanel.ActualHeight - controls))) * reveal;
            PlanPaneColumn.Width = new GridLength(1, GridUnitType.Star);
            PlanSplitter.Visibility = Visibility.Collapsed;
            PlanPaneFrame.BorderBrush = Resource("LineBrush");
            PlanPaneFrame.BorderThickness = new Thickness(0, 1, 0, 0);
        }
        else
        {
            Grid.SetColumn(PlanPaneFrame, 1);
            Grid.SetRow(PlanPaneFrame, 0);
            PlanPaneFrame.Height = double.NaN;
            PlanPaneColumn.Width = new GridLength(width);
            PlanSplitter.Visibility = Visibility.Visible;
            PlanPaneFrame.BorderThickness = new Thickness(0);
        }
        var room = width + (stacked ? 0 : PlanSplitter.Width);
        PlanPaneFrame.Width = stacked || reveal == 1 ? double.NaN : room * reveal;
        PlanPaneFrame.HorizontalAlignment = reveal == 1 || stacked ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
        PlanPinPane.Width = reveal == 1 ? double.NaN : width;
        PlanPinPane.HorizontalAlignment = reveal == 1 ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
        QuestMotion.Shift(PlanPaneFrame).X = stacked ? room * (1 - reveal) : 0;
        PlanPaneFrame.Clip = reveal == 1 ? null : new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, stacked ? room : room * reveal, MapPanel.ActualHeight) };
    }

    /// <summary>The splitter dragged, a key on it, or a double-click: the width applied at once; kept at the end.</summary>
    private void SetPaneWidth(double width, bool final)
    {
        _paneWidth = width;
        ArrangePlanPane();
        ArrangeQuestBody();
        if (!final)
            return;
        _session.SetSetting(PaneWidth.Setting, PaneWidth.Format(width));
        Study.Ui("pane.width", ("width", Math.Round(width)));
        AppLog.Info($"Quest details width {PaneWidth.Format(width)} DIP");
    }

    // ---- the details in a pane ----

    private static void ClearSlot(PaneSlot slot)
    {
        slot.Frame.Host.Children.Clear();
        slot.Frame.ShowCrumbs([]);
        slot.Shown = null;
        slot.ShownKey = null;
        slot.Of = null;
    }

    /// <summary>
    /// The pinned quest's details in a pane, or the last step's (a quest's details, an item's card): made again when what
    /// they show or say changed; another quest or step comes in from 6 DIP below while the last one fades where it stood
    /// (§12, §15 *Motion*). In Quests the pinned quest's needs are said in the answer's rows while it stands in them (§7).
    /// </summary>
    private void ShowDetails(PaneSlot slot, SessionSnapshot s, bool motion, bool quests)
    {
        if (PaneQuest is null && slot.Frame.Reveal > 0)
            return;
        if (s.Data is not { } data || PaneQuest is not { } pinned)
        {
            ClearSlot(slot);
            return;
        }
        var key = _paneSteps.Count > 0 ? _paneSteps[^1].Key : new CardKey.Quest(pinned);
        slot.Frame.ShowCrumbs(Crumbs(data));
        var widened = quests && _questMiddle == Session.QuestMiddle.Widened;
        FrameworkElement made;
        if (key is CardKey.Quest { Id: var quest })
        {
            if (Session.QuestList.Details(data, s.Sources, s.Quests, quest, s.Ticks, s.Story) is not { } details)
            {
                ClearSlot(slot);
                return;
            }
            details = details with { Card = BuildCard(quest) ?? details.Card };
            var inAnswer = quests && _paneSteps.Count == 0 && _questAnswer?.Quests.Contains(quest) == true;
            var chain = quests && _paneSteps.Count == 0 ? _questAnswer?.Chain ?? (IReadOnlySet<string>)new HashSet<string>() : new HashSet<string>();
            var madeOf = (quest, data, s.Sources, s.Quests, s.Ticks, s.Marks, s.QuestNotes, UiLanguage.Code, inAnswer, string.Join(' ', chain.Order()));
            // Its raid brief and the wiki's pictures of its places (§9, §10).
            var brief = _session.QuestBrief(data, quest);
            var shelf = _session.QuestPictureShelfOf(_session.QuestPictureSets(data, quest), inRaid: false);
            if (slot.Shown is QuestDetailsPane shown && slot.ShownKey == key)
            {
                if (!Equals(slot.Of, madeOf))
                    shown.Show(details, inAnswer, chain);
                shown.Widened = widened;
                shown.ShowWiki(brief, shelf);
                shown.ShowSources(_session.QuestSourcesOf(data, quest));
                slot.Of = madeOf;
                return;
            }
            slot.Of = madeOf;
            var pane = new QuestDetailsPane(details, inAnswer, chain, brief, shelf, _session.QuestSourcesOf(data, quest)) { Motion = QuestsMotion, Widened = widened, OffersWeb = !quests };
            pane.Chosen += q => Step(new CardKey.Quest(q), "chip");
            pane.CardAsked += (anchor, q) => _cards.Click(anchor, new CardKey.Quest(q));
            pane.Asked += (question, q) =>
            {
                Ask(question == QuestQuestion.Opens ? QuestAsk.Opens(q) : QuestAsk.Needs(q), "details");
                if (!_questsChosen)
                    SetQuests(true, "details");
            };
            pane.WebAsked += q => OpenQuestsFor(q, "pane");
            pane.PicturesAsked += (q, picture, thumb) => AskPictures(q, picture, thumb, "pane");
            pane.NoteAdded += (q, text) => _ = _session.AddQuestNoteAsync(q, text);
            pane.NoteDeleted += note => _ = _session.DeleteQuestNoteAsync(note);
            made = pane;
        }
        else if (key is CardKey.Item { Id: var item })
        {
            var madeOf = (item, data, s.Sources, s.Quests, s.Marks, s.Done, UiLanguage.Code);
            if (slot.ShownKey == key && slot.Shown is ScrollViewer { Content: ItemCard card })
            {
                if (!Equals(slot.Of, madeOf))
                    card.Show(BuildItemCard(s, item));
                slot.Of = madeOf;
                return;
            }
            slot.Of = madeOf;
            if (CreateCard(key) is not { } itemCard)
            {
                ClearSlot(slot);
                return;
            }
            itemCard.HorizontalAlignment = HorizontalAlignment.Left;
            itemCard.VerticalAlignment = VerticalAlignment.Top;
            made = new ScrollViewer
            {
                Content = itemCard,
                Padding = new Thickness(16, 12, 16, 24),
                HorizontalScrollMode = ScrollMode.Disabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                IsTabStop = true,
            };
        }
        else
            return;
        var old = slot.Shown;
        slot.Shown = made;
        slot.ShownKey = key;
        // Keyboard focus in the old details goes to the new ones; none is taken from another pane (§7).
        var focusInside = old is not null && FocusManager.GetFocusedElement(Content.XamlRoot) is DependencyObject focused && IsInside(focused, old);
        slot.Frame.Host.Children.Add(made);
        if (old is not null)
        {
            old.IsHitTestVisible = false;
            if (motion)
                QuestMotion.Run(old, null, null, 0, 150, QuestMotion.Out, done: () => slot.Frame.Host.Children.Remove(old));
            else
                slot.Frame.Host.Children.Remove(old);
        }
        if (motion)
        {
            made.Opacity = 0;
            QuestMotion.Shift(made).Y = 6;
            QuestMotion.Run(made, null, 0, 1, 180, QuestMotion.Out, delay: 60);
        }
        if (focusInside)
            (made is QuestDetailsPane p ? p.Scroll : made as Control)?.Focus(FocusState.Programmatic);
    }

    /// <summary>Quests' middle now (§15): pictures open, a branching answer's graph, a chosen map, the line, the web or
    /// widened details.</summary>
    private Session.QuestMiddle QuestMiddleNow(Shturmap.Data.TarkovDev.GameData data) =>
        _pictures is { Place: PicturesPlace.Quests } ? Session.QuestMiddle.Pictures : QuestMiddleUnder(data);

    /// <summary>What Quests' middle shows, or shows under the pictures (§16, *Head*: what the back button goes back to).</summary>
    private Session.QuestMiddle QuestMiddleUnder(Shturmap.Data.TarkovDev.GameData data) =>
        QuestPin.Middle(_questChosen, pictures: false, branches: _questAnswer is { Graph: { Straight: false } },
            map: _questAsk is null && _questFilter.Map is not null,
            links: _questChosen is { } quest && QuestPin.HasLinks(data, quest));
}
