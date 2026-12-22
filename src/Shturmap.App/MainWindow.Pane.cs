using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Shturmap.App.Controls;
using Shturmap.App.Rules;
using Shturmap.Core;
using Shturmap.Core.Quests;
using Shturmap.Session;

namespace Shturmap.App;

// The quest at the right (docs/QUESTVIEW.md §15; owner, 2026-12-22): out of a raid a click on a quest (a row in Plan's
// rail, its marker on the map, a tab, a row in Quests' list, a tile) shows it in the pane at the right of Plan and of
// Quests and does nothing else; on the quest shown it does nothing. One quest for both, which is Quests' chosen quest
// (_questChosen). × closes the pane, ‹ Quest details at the map's top right opens it again. The pane's tabs, the steps
// opened inside it with their breadcrumb, the splitter and the width kept in details.width (Rules.PaneWidth); below
// 1100 DIP the pane stands under the middle. In a raid Plan's pane is the raid's (§8, MainWindow.RaidDetails).
public sealed partial class MainWindow
{
    /// <summary>Where a pane's details stand and what they were last made of.</summary>
    private sealed class PaneSlot(QuestPane frame)
    {
        public QuestPane Frame { get; } = frame;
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
        _questSlot = new PaneSlot(QuestsQuestPane);
        _planSlot = new PaneSlot(PlanQuestPane);
        _paneWidth = PaneWidth.Parse(_session.GetSetting(PaneWidth.Setting));
        foreach (var (splitter, pane) in new[] { (QuestSplitter, QuestsQuestPane), (PlanSplitter, PlanQuestPane) })
        {
            splitter.Measure = () => (PaneWidth.In(_paneWidth, MapPanel.ActualWidth), MapPanel.ActualWidth);
            splitter.Resized += (width, final) => SetPaneWidth(width, final);
            pane.CloseClicked += () => ClosePane("button");
            pane.TabClicked += quest =>
            {
                if (quest is null)
                    FollowNext("tab");
                else
                    ShowInPane(quest, "tab");
            };
            pane.BackClicked += () => StepBack("button");
            // Once the details that come with the change stand.
            pane.FocusLost += () => DispatcherQueue.TryEnqueue(() => FocusDetails());
            pane.CrumbClicked += at => StepBack("crumb", at);
        }
        PlanQuestPane.RevealChanged += () =>
        {
            var visible = PlanQuestPane.IsOpen || PlanQuestPane.Reveal > 0;
            PlanPaneFrame.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            PlanPaneFrame.IsHitTestVisible = PlanQuestPane.IsOpen;
            if (visible)
                ArrangePlanPane();
            else
                ClearSlot(_planSlot);
        };
        QuestsQuestPane.RevealChanged += () =>
        {
            ArrangeQuestPane();
            if (!QuestsQuestPane.IsOpen && QuestsQuestPane.Reveal == 0)
                ClearSlot(_questSlot);
        };
        MapPanel.SizeChanged += (_, _) => ArrangePlanPane();
        MapControls.SizeChanged += (_, _) => ArrangePlanPane();
        // A rail row or a card's row clicked: a quest row in Plan's or a raid's rail shows its quest; inside a pane a
        // quest or an item opens as a step; everything else holds its card as before (DESIGN.md, "Quest cards").
        Linked.Clicked += OnLinkedClicked;
        // The quest shown opens no card: the pane shows it (§15, *Pointing*).
        _cards.Suppress = key => key is CardKey.Quest q && q.Id == PaneQuest && (PlanPaneShown || _questsChosen);
        Rail.SizeChanged += (_, _) => FitRaidRail();
        RaidFixed.SizeChanged += (_, _) => FitRaidRail();
    }

    /// <summary>The quest in the pane; in a raid the one followed or held (§8), which leaves Plan's as it was.</summary>
    private string? PaneQuest => !ViewModel.InRaid ? _questChosen : _raidPane.Up ? _raidPane.Quest : null;

    private bool PaneOpen => ViewModel.InRaid ? _raidPane.Up : _questChosen is not null;

    private bool PlanPaneShown => PlanPaneFrame.Visibility == Visibility.Visible;

    // ---- showing a quest, closing and opening the pane ----

    // The quest the pane showed when it was closed, for Quest details to open again (§15).
    private string? _questLast;

    /// <summary>
    /// A quest shown in the pane (§15, *A click shows*): a click on it, Enter or Space; in a raid it is held too. The steps go, an
    /// open card closes; on the quest already shown nothing happens, so a double click never closes what it opened.
    /// </summary>
    /// <param name="from">Where the click was, for the study log: row, marker, tab, tile, card, search, hotkey, ….</param>
    private void ShowInPane(string quest, string from)
    {
        if (ViewModel.InRaid)
        {
            ShowInRaid(quest, from);
            return;
        }
        if (_snapshot is not { Data: { } data } s || !data.Tasks.ContainsKey(quest) || _questChosen == quest)
            return;
        Study.Ui("pane.show", ("quest", quest), ("from", from), ("view", _questsChosen ? "quests" : "plan"));
        AppLog.Info($"Quest details: {quest} shown ({from})");
        _cards.CloseAll();
        _questChosen = quest;
        _paneSteps.Clear();
        ShowPanes(s);
        CheckPictures("show");
    }

    /// <summary>× or the Details hotkey: the pane closed, its quest remembered for Quest details; the focus goes to that
    /// button (§15), with a ring only where the keyboard had it. In a raid it stays closed until the player opens it (§8).</summary>
    private void ClosePane(string how)
    {
        if (!PaneOpen || _snapshot is not { } s)
            return;
        var quest = PaneQuest;
        Study.Ui("pane.close", ("quest", quest), ("how", how));
        AppLog.Info($"Quest details: closed on {quest} ({how})");
        var focusInside = FocusInPane();
        var focusAs = FocusKept();
        _cards.CloseAll();
        _paneSteps.Clear();
        if (ViewModel.InRaid)
        {
            _raidDetails.Close();
            UpdateRaidDetails(s);
        }
        else
        {
            _questLast = quest;
            _questChosen = null;
            ShowPanes(s);
        }
        CheckPictures("close");
        if (!focusInside)
            return;
        // Quests has no such button: the quest's row, else the list.
        if (!_questsChosen)
            QuestDetailsButton.Focus(focusAs);
        else if (quest is not null && QuestListRows.RowOf(quest, null) is { } row)
            row.Focus(focusAs);
        else
            QuestListRows.Scroll.Focus(focusAs);
    }

    // What the focus moves on with: a ring shows only where one stood; after a click none does.
    private FocusState FocusKept() =>
        FocusManager.GetFocusedElement(Content.XamlRoot) is Control { FocusState: FocusState.Keyboard } ? FocusState.Keyboard : FocusState.Pointer;

    // What Quest details opens: the quest shown last, else the map's first marked one (§15).
    private string? QuestToOpen(SessionSnapshot s) =>
        s.Data is { } data ? QuestTabs.ToOpen(_questLast is { } last && data.Tasks.ContainsKey(last) ? last : null, s.PickSlots.Where(p => data.Tasks.ContainsKey(p.Key))) : null;

    /// <summary>Quest details clicked, or the Details hotkey with the pane closed (§15).</summary>
    private void OpenPane(string how)
    {
        if (PaneOpen || _snapshot is not { } s)
            return;
        var raid = ViewModel.InRaid;
        if (raid ? !_raidPane.Offered : _deskChosen)
            return;
        var quest = raid ? _raidPane.Quest : QuestToOpen(s);
        if (quest is null && !raid)
            return;
        Study.Ui("pane.open", ("quest", quest), ("how", how));
        AppLog.Info($"Quest details: opened on {quest} ({how})");
        var focused = FocusManager.GetFocusedElement(Content.XamlRoot) == QuestDetailsButton;
        var focusAs = FocusKept();
        _cards.CloseAll();
        if (raid)
        {
            _raidDetails.Open(RaidFacts(s));
            UpdateRaidDetails(s);
        }
        else
        {
            _questChosen = quest;
            ShowPanes(s);
        }
        if (focused)
            FocusDetails(focusAs);
    }

    // The keyboard's focus onto the details' scroller, once they stand.
    private void FocusDetails(FocusState focusAs = FocusState.Keyboard)
    {
        if (ScrollOf((_questsChosen ? _questSlot : _planSlot)?.Shown) is not { } scroll || scroll.Focus(focusAs))
            return;
        void Stood(object sender, RoutedEventArgs e)
        {
            scroll.Loaded -= Stood;
            scroll.Focus(focusAs);
        }
        scroll.Loaded += Stood;
    }

    // The scroller of a quest's details, or of an ending's or a decision's.
    private static ScrollViewer? ScrollOf(FrameworkElement? shown) => shown switch { QuestDetailsPane quest => quest.Scroll, EndingsDetailsView ending => ending.Scroll, _ => null };

    private void OnQuestDetailsButtonClick(object sender, RoutedEventArgs e) => OpenPane("button");

    private bool FocusInPane() =>
        FocusManager.GetFocusedElement(Content.XamlRoot) is DependencyObject focused && (IsInside(focused, QuestsQuestPane) || IsInside(focused, PlanQuestPane));

    private void OnLinkedClicked(FrameworkElement element, CardKey? key)
    {
        if (key is not null && !_cards.Contains(element) && (IsInside(element, QuestsQuestPane) || IsInside(element, PlanQuestPane)) && PaneQuest is not null)
        {
            Step(key, "click");
            return;
        }
        if ((!ViewModel.InRaid || RaidShowsQuests) && key is not null && !_cards.Contains(element))
        {
            if (key is CardKey.Quest quest && !_questsChosen && !_deskChosen && IsInside(element, Rail))
            {
                ShowInPane(quest.Id, IsInside(element, RaidGlance) ? "next" : "row");
                return;
            }
            // A row of Quests' list shows its quest through its own click (OnQuestRowChosen); its tap holds no card.
            if (key is CardKey.Quest && IsInside(element, QuestListRows))
                return;
        }
        // A quest named on an item's card is shown at the right, on the desk in Quests (§15).
        if (key is CardKey.Quest named && _cards.Contains(element))
        {
            if (_deskChosen)
                OpenQuestsFor(named.Id, "card");
            else if (!ViewModel.InRaid || RaidShowsQuests)
                ShowInPane(named.Id, "card");
            return;
        }
        CardStack.For(element.XamlRoot)?.Click(element, key);
    }

    // ---- steps inside the pane ----

    /// <summary>A quest chip, a key or an item clicked in the pane (§15, *Steps inside the pane*): its element as a step.
    /// The quest shown and its mark stay.</summary>
    private void Step(CardKey key, string how)
    {
        if (_snapshot is not { Data: { } data } s || PaneQuest is not { } shownQuest)
            return;
        var at = _paneSteps.Count > 0 ? _paneSteps[^1].Key : new CardKey.Quest(shownQuest);
        if (at == key)
            return;
        var name = key switch
        {
            CardKey.Quest q when _questsChosen && _endings?.Words.Titles.GetValueOrDefault(q.Id) is { } title => title,
            CardKey.Quest q when data.Tasks.ContainsKey(q.Id) => Session.QuestList.NameOf(data, q.Id, s.Story),
            CardKey.Item i => data.ItemNames.GetValueOrDefault(i.Id) ?? i.Id,
            _ => null,
        };
        if (name is null)
            return;
        HoldRaidQuest();
        Study.Ui("pane.step", ("key", key.ToString()), ("how", how));
        AppLog.Info($"Quest details: step {key} ({how})");
        _paneSteps.Add((key, name));
        ShowPanes(s);
    }

    /// <summary>← Back, Alt+Left or Esc: one step back; a breadcrumb's part, to it (0 the shown quest). False where no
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

    // The breadcrumb's names: the shown quest's, then each step's.
    private List<string> Crumbs(Shturmap.Data.TarkovDev.GameData data) =>
        PaneQuest is { } shown && _paneSteps.Count > 0
            ? [PaneName(data, shown), .. _paneSteps.Select(step => step.Name)]
            : [];

    // ---- Plan's pane ----

    // A quest's name; of one the catalogue dropped while a raid holds it, its last.
    private string PaneName(Shturmap.Data.TarkovDev.GameData data, string quest) =>
        data.Tasks.ContainsKey(quest) ? Session.QuestList.NameOf(data, quest, _snapshot?.Story) : _raidDetails.DetailsOf<QuestDetails>(quest, null)?.Name ?? quest;

    /// <summary>Plan's pane: up out of a raid with Plan up and a quest shown, or in a raid as it says (§8), the map narrowing
    /// beside it.</summary>
    private void ShowPlanPane(SessionSnapshot s, bool motion = false)
    {
        var up = (ViewModel.InRaid || !_deskChosen && !_questsChosen) && PaneOpen && s.Data is not null;
        var was = PlanQuestPane.IsOpen;
        PlanQuestPane.SetOpen(up, motion);
        // View changes and a raid finish any running slide at once.
        if (_deskChosen || _questsChosen || !QuestsMotion)
            PlanQuestPane.SettleReveal();
        if (up)
            ShowDetails(_planSlot, s, motion && was, quests: false);
        var before = Linked.ShownQuest;
        Linked.ShownQuest = up ? PaneQuest : null;
        if (before != Linked.ShownQuest)
            ShowWaitingPlaces(s, before);
        ShowOnMap();
        var offered = ViewModel.InRaid ? _raidPane.Offered : !up && !_deskChosen && !_questsChosen && QuestToOpen(s) is not null;
        // A raid takes the button away: its focus goes to the lists without a ring, or Windows puts one on the next control.
        if (!offered && ViewModel.InRaid && FocusManager.GetFocusedElement(Content.XamlRoot) == QuestDetailsButton)
            (FocusManager.FindFirstFocusableElement(Rail) as Control)?.Focus(FocusState.Pointer);
        QuestDetailsButton.Visibility = offered ? Visibility.Visible : Visibility.Collapsed;
        ShowShortcuts();
    }

    // The quest shown, on the map drawn: Plan's or the raid's, or the one Quests' middle shows (§15, *On the map*); a
    // preview of another map has none, as it has no marks.
    private void ShowOnMap()
    {
        if (Map.Scene is not { } scene)
            return;
        var quest = _questMapOf is not null ? _questChosen : _previewing is null ? Linked.ShownQuest : null;
        if (scene.ShownQuest == quest)
            return;
        scene.ShownQuest = quest;
        Map.Redraw();
    }

    // A story part that waits for another has its places on the map only while its details are open (§19).
    private void ShowWaitingPlaces(SessionSnapshot s, string? before)
    {
        bool Waits(string? quest) => quest is not null && s.Quests.GetValueOrDefault(quest)?.WaitsForPart is not null;
        if (_previewing is not null || Map.Scene is not { } scene || !_scenes.Holds(s.Definition?.Key) || !Waits(before) && !Waits(Linked.ShownQuest))
            return;
        var content = StoryProgress.OnMap(s.Content, s.Quests, Linked.ShownQuest);
        scene.Markers = content?.Markers ?? [];
        scene.Zones = content?.Zones ?? [];
        Map.Redraw();
    }

    // The pane's tabs (§15, *The tabs*): the map's marks and the quest shown, a raid's Next before them (§8); none in Quests.
    private IReadOnlyList<QuestTab> TabsNow(SessionSnapshot s, Shturmap.Data.TarkovDev.GameData data, bool quests)
    {
        var marks = s.PickSlots.Where(p => data.Tasks.ContainsKey(p.Key)).ToList();
        var done = PaneQuest is { } shown && s.Quests.GetValueOrDefault(shown)?.State == QuestState.Completed;
        return ViewModel.InRaid ? QuestTabs.InRaid(marks, _raidPane, done) : QuestTabs.Of(marks, _questChosen, done, quests);
    }

    private void ShowTabs(PaneSlot slot, SessionSnapshot s, Shturmap.Data.TarkovDev.GameData data, bool quests) =>
        slot.Frame.ShowTabs(TabsNow(s, data, quests).Select(t => (t, t.QuestId.Length > 0 ? PaneName(data, t.QuestId) : "")).ToList());

    // The facts the sources disagree on; in a raid only the objectives' (DESIGN.md, "Quest cards", *Sources differ*).
    private IReadOnlyList<SourcesDifference> PaneSources(Shturmap.Data.TarkovDev.GameData data, string quest) =>
        _session.QuestSourcesOf(data, quest).Where(d => !ViewModel.InRaid || d.Objective is not null).ToList();

    /// <summary>
    /// Plan's pane at the map's right, as wide as kept and clamped to the room; below 1100 DIP under the map, the map the
    /// upper 44 % and the pane the lower 56 %, with a Line rule between and no splitter (§15, *A narrow window*). The map
    /// keeps the room its buttons and floors take, the pane giving way (build ruling, 2026-12-19: at 900 × 560 they stood
    /// above the map's top).
    /// </summary>
    private void ArrangePlanPane()
    {
        var stacked = Content is FrameworkElement { ActualWidth: > 0 and < PaneWidth.Stacked };
        // In a narrow window the floors stand beside the buttons, not above them: six floors left the pane under the map no
        // room for its tabs, and stood over the button that opens it.
        var lie = stacked ? Orientation.Horizontal : Orientation.Vertical;
        if (MapControls.Orientation != lie)
        {
            MapControls.Orientation = lie;
            FloorList.VerticalAlignment = lie == Orientation.Horizontal ? VerticalAlignment.Bottom : VerticalAlignment.Top;
            FloorList.Margin = lie == Orientation.Horizontal ? new Thickness(0, 0, 4, 0) : new Thickness(0, 0, 0, 12);
            PlaceInsideGrid();
        }
        if (!PlanPaneShown)
            return;
        var reveal = PlanQuestPane.Reveal;
        var width = stacked ? MapPanel.ActualWidth : PaneWidth.In(_paneWidth, MapPanel.ActualWidth);
        if (stacked)
        {
            Grid.SetColumn(PlanPaneFrame, 0);
            Grid.SetRow(PlanPaneFrame, 1);
            var controls = Math.Max(Tall(MapButtons), FloorList.ItemsPanelRoot is Panel floors ? Tall(floors) : 0) + MapControls.Margin.Top + MapControls.Margin.Bottom;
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
        PlanQuestPane.Width = reveal == 1 ? double.NaN : width;
        PlanQuestPane.HorizontalAlignment = reveal == 1 ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
        QuestMotion.Shift(PlanPaneFrame).X = stacked ? room * (1 - reveal) : 0;
        PlanPaneFrame.Clip = reveal == 1 ? null : new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, stacked ? room : room * reveal, MapPanel.ActualHeight) };
    }

    // How tall a column's parts are, also where it has less room than they take.
    private static double Tall(Panel column) => column.Children.OfType<FrameworkElement>().Sum(c => c.DesiredSize.Height + ((column as StackPanel)?.Spacing ?? 0));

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
    /// The shown quest's details in a pane, or the last step's (a quest's details, an item's card): made again when what
    /// they show or say changed; another quest or step comes in from 6 DIP below while the last one fades where it stood
    /// (§12, §15 *Motion*). In Quests the shown quest's needs are said in the answer's rows while it stands in them (§7).
    /// </summary>
    private void ShowDetails(PaneSlot slot, SessionSnapshot s, bool motion, bool quests)
    {
        var inRaid = ViewModel.InRaid;
        if (PaneQuest is null && slot.Frame.Reveal > 0 && !(inRaid && _raidPane.Up))
            return;
        // A raid that waits for its first position with nothing marked: the tabs and that line alone (§8).
        if (inRaid && PaneQuest is null && s.Data is { } known)
        {
            ClearSlot(slot);
            ShowTabs(slot, s, known, quests);
            slot.Frame.ShowLine(RaidLine());
            return;
        }
        if (s.Data is not { } data || PaneQuest is not { } shownQuest)
        {
            ClearSlot(slot);
            return;
        }
        var key = _paneSteps.Count > 0 ? _paneSteps[^1].Key : new CardKey.Quest(shownQuest);
        ShowTabs(slot, s, data, quests);
        slot.Frame.ShowLine(RaidLine());
        slot.Frame.ShowCrumbs(Crumbs(data));
        var widened = quests && _questMiddle == Session.QuestMiddle.Widened;
        FrameworkElement made;
        if (key is CardKey.Quest { Id: var quest })
        {
            var fresh = Session.QuestList.Details(data, s.Sources, s.Quests, quest, s.Ticks, s.Story);
            if (fresh is not null)
                fresh = fresh with { Card = BuildCard(quest) ?? fresh.Card };
            if ((inRaid ? _raidDetails.DetailsOf(quest, fresh) : fresh) is not { } details)
            {
                ClearSlot(slot);
                return;
            }
            // Of a quest the catalogue dropped the last details stay, without distances (§8).
            var raid = !inRaid ? null : fresh is null ? new PaneRaid(new Dictionary<string, PaneReadout>(), [], "") : RaidOf(s, data, quest, details.Card.Objectives);
            if (inRaid)
                details = details with { Card = details.Card with { Needs = Shturmap.Session.RaidDetails.Keep(details, data, RaidMapIds(s, data)) } };
            var inAnswer = quests && _paneSteps.Count == 0 && _questAnswer?.Quests.Contains(quest) == true;
            var chain = quests && _paneSteps.Count == 0 ? _questAnswer?.Chain ?? (IReadOnlySet<string>)new HashSet<string>() : new HashSet<string>();
            // In Quests a chapter with endings, and each of its parts, says what is on the way to them (§21).
            var ways = quests ? _endings : null;
            if (ways is not null)
                details = EndingsDetails.With(ways, details);
            var madeOf = (quest, data, s.Sources, s.Quests, s.Ticks, s.Marks, s.QuestNotes, UiLanguage.Code, inAnswer, string.Join(' ', chain.Order()), ways, inRaid ? s.RaidMap?.Id : null);
            // Its raid brief and the wiki's pictures of its places (§9, §10).
            var brief = _session.QuestBrief(data, quest);
            var shelf = _session.QuestPictureShelfOf(_session.QuestPictureSets(data, quest), inRaid);
            var canMark = !quests && s.CanMark(quest);
            if (slot.Shown is QuestDetailsPane shown && slot.ShownKey == key && shown.InRaid == inRaid)
            {
                if (raid is not null)
                    shown.ShowRaid(raid);
                if (!Equals(slot.Of, madeOf))
                    shown.Show(details, inAnswer, chain);
                shown.Widened = widened;
                shown.CanMark = canMark;
                shown.ShowWiki(brief, shelf);
                shown.ShowSources(PaneSources(data, quest));
                slot.Of = madeOf;
                return;
            }
            slot.Of = madeOf;
            var pane = new QuestDetailsPane(details, inAnswer, chain, brief, shelf, PaneSources(data, quest), raid)
                { Motion = QuestsMotion, Widened = widened, OffersWeb = !quests && !inRaid, CanMark = canMark };
            pane.Chosen += q => Step(new CardKey.Quest(q), "chip");
            pane.WayPressed += OnEndingsDetailPressed;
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
        else if (key is CardKey.Ending { Key: var at })
        {
            MakeEndings(s);
            var madeOf = (at, _endings, UiLanguage.Code);
            if (slot.ShownKey == key && slot.Shown is EndingsDetailsView && Equals(slot.Of, madeOf))
                return;
            if (_endings is not { } path || EndingsDetails.Of(path, at) is not { } step)
            {
                ClearSlot(slot);
                return;
            }
            slot.Of = madeOf;
            if (slot.ShownKey == key && slot.Shown is EndingsDetailsView standing)
            {
                standing.Show(step);
                return;
            }
            var view = new EndingsDetailsView(step);
            view.Pressed += OnEndingsDetailPressed;
            made = view;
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
                Padding = new Thickness(14, 12, 14, 20),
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
            if (motion && !inRaid)
                QuestMotion.Run(old, null, null, 0, 150, QuestMotion.Out, done: () => slot.Frame.Host.Children.Remove(old));
            else
                slot.Frame.Host.Children.Remove(old);
        }
        // In a raid the new quest fades in where it stands: nothing travels (§12).
        if (motion && inRaid)
        {
            made.Opacity = 0.15;
            QuestMotion.Run(made, null, null, 1, 180, QuestMotion.Out);
        }
        else if (motion)
        {
            made.Opacity = 0;
            QuestMotion.Shift(made).Y = 6;
            QuestMotion.Run(made, null, 0, 1, 180, QuestMotion.Out, delay: 60);
        }
        if (focusInside)
            (ScrollOf(made) ?? made as Control)?.Focus(FocusState.Programmatic);
    }

    /// <summary>Quests' middle now (§15): pictures open, a branching answer's graph, a chosen map, the line, the web or
    /// widened details.</summary>
    private Session.QuestMiddle QuestMiddleNow(Shturmap.Data.TarkovDev.GameData data) =>
        _pictures is { Place: PicturesPlace.Quests } ? Session.QuestMiddle.Pictures : QuestMiddleUnder(data);

    /// <summary>What Quests' middle shows, or shows under the pictures (§16, *Head*: what the back button goes back to).</summary>
    private Session.QuestMiddle QuestMiddleUnder(Shturmap.Data.TarkovDev.GameData data) =>
        QuestShown.Middle(_questChosen, pictures: false, branches: _questAnswer is { Graph: { Straight: false } },
            map: _questAsk is null && _questFilter.Map is not null,
            links: _questChosen is { } quest && QuestShown.HasLinks(data, quest), endings: _endings is not null);
}
