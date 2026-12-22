using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.App.Controls;
using Shturmap.App.Rules;
using Shturmap.Core;
using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;
using Shturmap.Session;

namespace Shturmap.App;

// The quest view out of a raid (owner, 2026-12-11, approved 2026-12-12; docs/QUESTVIEW.md §2 to §7, §12; slices 1 to 3):
// QUESTS beside PLAN and DESK at the rail's head, and a quest card's "In the quest web →". The rail holds the trader
// strip as a filter, the map menu, the state chips, the goals' counts and the questions, then the list or an answer
// (§6; MainWindow.QuestAnswers); the map's place holds the search, the web around the chosen quest or an answer's goal
// graph, and its details. What it was left at is kept while the window stays in the same game mode. The raid's details
// (§8), the briefs (§9) and the pictures (§10) come in later slices.
public sealed partial class MainWindow
{
    private bool _questsChosen;

    // The desk opened by a stash screenshot over the quest view: Esc on it goes back there (§11's build ruling).
    private bool _deskOverQuests;

    // The view's memory (§2): the mode it is for, the quest chosen and the filters. The scrollers keep their own offsets.
    private GameMode? _questsMode;
    private string? _questChosen;
    private QuestFilter _questFilter = QuestFilter.None;

    // The story chapters opened in the list; folded by default (§3's build ruling, 2026-12-19).
    private readonly HashSet<string> _questOpenChapters = new(StringComparer.Ordinal);

    // What the list and the details were last made of, so a snapshot that changed none of it changes nothing.
    private (GameData? Data, ItemSources? Sources, IReadOnlyDictionary<string, QuestStatus>? Quests, QuestFilter Filter, string Language, string Open)? _questsMadeOf;
    private QuestListView? _questsList;

    // What the web was last made of, and the quest it was centred on (another quest centres it again).
    private object? _questWebOf;
    private string? _questWebChosen;
    private bool _questsTyping;
    private bool _questsComposing;

    /// <summary>"--quests &lt;quest&gt;" (snapshots, the layout check): the quest view with that quest chosen, by its id or
    /// tarkov.dev's normalized name, once the data is there.</summary>
    public string? QuestsOnStart { get; set; }

    private bool QuestsMotion => !SnapshotMode && new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;

    private void InstallQuests()
    {
        QuestListRows.Chosen += OnQuestRowChosen;
        QuestListRows.ChapterToggled += (chapter, open) => SetChapterOpen(chapter, open, "key");
        QuestListRows.UnlockAsked += unlock => Ask(QuestAsk.For(unlock), "unlock");
        QuestListRows.LaterToggled += ToggleLater;
        QuestListRows.DoneToggled += ToggleDone;
        QuestListRows.WayChosen += OnEndingsPressed;
        // A tile clicked shows its quest (§15).
        QuestWebPane.Chosen += quest => ShowInPane(quest, "tile");
        QuestPanel.SizeChanged += (_, _) => ArrangeQuestBody();
        QuestRailFixed.SizeChanged += (_, _) => FitQuestRail();
        QuestListRows.SizeChanged += (_, _) => FitQuestRail();
        QuestListRows.FocusLost += () => QuestSwitchQuests.Focus(FocusState.Keyboard);
        QuestSearch.TextCompositionStarted += (_, _) => _questsComposing = true;
        QuestSearch.PreviewKeyDown += OnQuestSearchKeyDown;
        QuestSearch.TextCompositionEnded += (_, _) =>
        {
            _questsComposing = false;
            OnQuestSearchChanged(QuestSearch, null!);
        };
        MakeQuestChips();
        // The notices keep clear of the search and the details' head (PlaceQuestNotes).
        QuestHeader.SizeChanged += (_, _) => PlaceQuestNotes();
        MapNotes.SizeChanged += (_, _) => PlaceQuestNotes();
        // Focused, the field wears the app's focus ring colour (docs/QUESTVIEW.md §4).
        QuestSearch.Resources["TextControlBorderBrushFocused"] = Application.Current.Resources["SystemControlFocusVisualPrimaryBrush"];
        QuestSearch.Resources["TextControlBorderThemeThicknessFocused"] = new Thickness(2);
        QuestSearch.Resources["TextControlBackgroundFocused"] = Resource("CardBrush");
        QuestSearch.Resources["TextControlBackgroundPointerOver"] = Resource("CardBrush");
        QuestSearch.Resources["TextControlBorderBrushPointerOver"] = Resource("LineStrongBrush");
        // Its placeholder, and Plan's field's (§18), wraps where the field is narrow for it, the field growing, never cut
        // (§1's *Content fit*); the typed words stay on one line. Its template stands once the field is first laid out.
        static void WrapPlaceholder(TextBox field)
        {
            void Wrap(object sender, SizeChangedEventArgs e)
            {
                if (Descendants(field).OfType<TextBlock>().FirstOrDefault(t => t.Name == "PlaceholderTextContentPresenter") is not { } placeholder)
                    return;
                field.SizeChanged -= Wrap;
                placeholder.TextWrapping = TextWrapping.Wrap;
            }
            field.SizeChanged += Wrap;
        }
        WrapPlaceholder(QuestSearch);
        WrapPlaceholder(PlanSearch);
        InstallSearch();
        InstallEndings();
    }

    /// <summary>Shows the quest view or leaves it (to Plan, or the desk over it: SetDesk takes it from there).</summary>
    private void SetQuests(bool up, string how, bool? motion = null)
    {
        var was = _questsChosen;
        _questsChosen = up && !ViewModel.InRaid;
        if (_questsChosen == was)
            return;
        Study.Ui(_questsChosen ? "quests.open" : "quests.close", ("how", how));
        SearchSuggest.Hide();
        AppLog.Info(_questsChosen ? $"Quest view up ({how})" : $"Quest view left ({how})");
        var focused = FocusManager.GetFocusedElement(Content.XamlRoot) as DependencyObject;
        var focusInside = !_questsChosen && focused is not null && RailBodies(quests: true).Append(QuestPanel).Any(part => IsInside(focused, part));
        if (_questsChosen)
        {
            if (_deskChosen)
                SetDesk(false, "quests");
            _cards.CloseAll();
            _previewTimer?.Stop();
            EndPreview(restore: false);
            StopReplay("quests");
        }
        ViewModel.QuestsUp = _questsChosen;
        if (!_questsChosen && _snapshot is { } left)
            ShowQuestMap(left);
        PlaceInsideGrid();
        PlaceQuestNotes();
        ViewModel.PlanUp = !ViewModel.InRaid && !_deskChosen && !_questsChosen;
        if (_snapshot is { } shown)
            ShowPlanPane(shown);
        QuestsQuestPane.SetOpen(_questsChosen && _questChosen is not null, motion: false);
        QuestsQuestPane.SettleReveal();
        if (_questsChosen && _snapshot is { } s)
            UpdateQuests(s, fromPlayer: true);
        SlideQuests(_questsChosen, motion ?? QuestsMotion);
        if (QuestsSwitch.FocusToMapList(State, focusInside))
            FocusMapList(focused is Control { FocusState: FocusState.Keyboard } ? FocusState.Keyboard : FocusState.Programmatic);
        CheckPictures("view");
    }

    // The keyboard's focus onto the rail's MAP list, the map itself being no focus stop (docs/QUESTVIEW.md §2, *Leaving*).
    private void FocusMapList(FocusState how)
    {
        MapPicker.UpdateLayout();
        var moved = MapPicker.Focus(how);
        AppLog.Info($"Quest view left: focus on the MAP list ({how})" + (moved ? "" : " refused"));
    }

    // The view comes over the map from its right edge, its rail body fading in as the old one fades out; back, it slides
    // out to the right and Plan's rail body comes the same way (§12). With the effects off, in a snapshot and for a raid,
    // at once.
    private void SlideQuests(bool up, bool motion)
    {
        QuestMotion.Settle(QuestPanel);
        var old = RailBodies(!up).ToList();
        foreach (var body in old.Concat(RailBodies(up)))
            QuestMotion.Settle(body);
        ViewModel.QuestsRailUp = true;
        ViewModel.PlanRailUp = true;
        if (!motion)
        {
            QuestPanel.Visibility = up ? Visibility.Visible : Visibility.Collapsed;
            ShowRailBody(up);
            return;
        }
        // The old body fades out over 105 ms and goes; a change back in the meantime keeps it.
        var shown = up;
        foreach (var body in old)
            QuestMotion.Run(body, null, null, 0, 105, QuestMotion.Out, done: () =>
            {
                if (_questsChosen == shown)
                {
                    ShowRailBody(shown);
                    QuestMotion.Settle(body);
                }
            });
        var width = MapPanel.ActualWidth;
        if (up)
        {
            QuestPanel.Visibility = Visibility.Visible;
            QuestMotion.Shift(QuestPanel).X = width;
            QuestMotion.Run(QuestPanel, 0, null, null, 300, QuestMotion.InOut);
        }
        else
        {
            QuestMotion.Run(QuestPanel, width, null, null, 300, QuestMotion.Out, done: () =>
            {
                if (!_questsChosen)
                {
                    QuestPanel.Visibility = Visibility.Collapsed;
                    QuestMotion.Settle(QuestPanel);
                }
            });
        }
        foreach (var body in RailBodies(up))
        {
            body.Opacity = 0;
            QuestMotion.Run(body, null, null, 1, 165, QuestMotion.Out, delay: 75);
        }
    }

    // The rail's body of a view: the quest view's fixed part and list, or Plan's (and the desk's and the raid's) MAP list,
    // trader strip and what scrolls.
    private IEnumerable<UIElement> RailBodies(bool quests) =>
        quests ? [QuestRailFixed, QuestListRows] : [PlanMapPart, TraderPortraits, RailScroll];

    private void ShowRailBody(bool quests)
    {
        ViewModel.QuestsRailUp = quests;
        ViewModel.PlanRailUp = !quests;
    }

    // Each snapshot: a raid takes the window (at once, under the RAID LOADING cue), a new mode starts the memory afresh,
    // and the list and details follow what changed.
    private void UpdateQuests(SessionSnapshot s, bool fromPlayer = false)
    {
        if (QuestsOnStart is { } wanted && s.Data is { } startData && !ViewModel.InRaid)
        {
            QuestsOnStart = null;
            _questsMode = s.Mode;
            _questChosen = startData.Tasks.ContainsKey(wanted) ? wanted
                : startData.Tasks.Values.FirstOrDefault(t => t.NormalizedName == wanted.Trim().ToLowerInvariant())?.Id;
            AppLog.Info($"Quest view on start: {_questChosen ?? "no quest " + wanted}");
            SetQuests(true, "start", motion: false);
            return;
        }
        if (ViewModel.InRaid && _questsChosen)
            SetQuests(false, "raid", motion: false);
        if (_questsMode != s.Mode)
        {
            _questsMode = s.Mode;
            _questChosen = _questLast = null;
            _paneSteps.Clear();
            _questFilter = QuestFilter.None;
            _questOpenChapters.Clear();
            QuestSearch.Text = "";
            QuestListRows.Scroll.ChangeView(null, 0, null, disableAnimation: true);
            _questsMadeOf = null;
            _questWebOf = null;
            _questWebChosen = null;
            _questAsk = null;
            _questAnswer = null;
            (_questLaterShown, _questDoneShown) = (false, false);
            ForgetEndings();
        }
        if (s.Data is not { } data)
            return;
        var chosenBefore = _questChosen;
        _questChosen = Session.QuestList.Reconcile(_questChosen, data);
        if (_questChosen != chosenBefore)
            _paneSteps.Clear();
        _questFilter = Session.QuestList.ReconcileFilter(_questFilter, data);
        // A story step chosen from anywhere opens its chapter (§3's build ruling, 2026-12-19).
        if (_questChosen is { } chosen && Session.QuestList.ChapterOf(data, chosen) is { } chapter)
            _questOpenChapters.Add(chapter);
        if (_questAsk is { } ask && !data.Tasks.ContainsKey(ask.QuestId))
            _questAsk = null;
        ShowPlanPane(s);
        if (!_questsChosen)
            return;
        ShowQuestStrip(s);
        var open = string.Join(' ', _questOpenChapters.Order(StringComparer.Ordinal));
        var madeOf = (data, s.Sources, s.Quests, _questFilter, UiLanguage.Code, open);
        if (_questsMadeOf is not { } before || !ReferenceEquals(before.Data, data) || !ReferenceEquals(before.Sources, s.Sources)
            || !ReferenceEquals(before.Quests, s.Quests) || !before.Filter.Equals(_questFilter) || before.Language != UiLanguage.Code
            || before.Open != open || _questsList is null)
        {
            _questsMadeOf = madeOf;
            _questsList = Session.QuestList.Build(data, s.Sources, s.Quests, _questFilter, _questOpenChapters, s.Story);
        }
        MakeEndings(s);
        MakeAnswer(s);
        ShowGoals(_questsList);
        ShowQuestMapMenu(data);
        ShowQuestChips();
        ShowQuestToken();
        QuestCatalogue.Text = Session.QuestList.Catalogue(data);
        QuestAskNeeds.IsEnabled = QuestAskOpens.IsEnabled = _questChosen is not null;
        QuestListRows.MotionOnLeave = QuestsMotion;
        QuestListRows.Show(_questsList, _questAnswer, _questChosen, _endings is { } ways ? EndingsShown(ways) : null, fromPlayer, QuestsMotion);
        ShowAnswerHeader(fromPlayer && QuestsMotion);
        var wasOpen = QuestsQuestPane.IsOpen;
        var middle = QuestMiddleNow(data);
        if (middle != _questMiddle || (_questChosen is not null) != wasOpen)
        {
            _questMiddle = middle;
            ArrangeQuestBody();
        }
        ShowShortcuts();
        QuestsQuestPane.SetOpen(_questChosen is not null, fromPlayer && QuestsMotion);
        if (!QuestsMotion)
            QuestsQuestPane.SettleReveal();
        ShowQuestWeb(s, motion: fromPlayer && QuestsMotion);
        ShowDetails(_questSlot, s, fromPlayer && QuestsMotion && wasOpen, quests: true);
        ShowQuestMap(s);
    }

    /// <summary>
    /// Texts changed language: the list, the chips, the goals and the details are made again in the new language, where
    /// they stand (the data in the new language follows a moment later and makes them again).
    /// </summary>
    private void RetellQuests()
    {
        _questsMadeOf = null;
        _questSlot.Of = null;
        _planSlot.Of = null;
        _questWebOf = null;
        _questAnswerOf = null;
        _questMapsOf = null;
        _endingsOf = null;
        MakeQuestChips();
        if (_questsChosen && _snapshot is { } s)
            UpdateQuests(s);
    }

    // ---- choosing ----

    /// <summary>A quest chosen (a row, a chip in the details, a search, a card's link): the details follow.</summary>
    private void ChooseQuest(string questId, string how)
    {
        if (_snapshot?.Data is not { } data || !data.Tasks.ContainsKey(questId))
            return;
        Study.Ui("quests.choose", ("quest", questId), ("how", how));
        if (_questChosen != questId)
            _paneSteps.Clear();
        _questChosen = questId;
        if (_snapshot is { } s)
            UpdateQuests(s, fromPlayer: true);
    }

    /// <summary>
    /// A row clicked, Enter or Space (§3): its quest shown at the right (§15). A story chapter's row
    /// also opens it; on the chosen chapter's open row it closes it again (build ruling, 2026-12-19).
    /// </summary>
    private void OnQuestRowChosen(string questId)
    {
        if (_snapshot?.Data?.Tasks.GetValueOrDefault(questId)?.Story is { Chapter: null })
        {
            if (!_questOpenChapters.Contains(questId))
                _questOpenChapters.Add(questId);
            else if (_questChosen == questId)
                _questOpenChapters.Remove(questId);
        }
        // On the quest shown nothing happens but a chapter's own opening and closing.
        if (_questChosen != questId)
            ShowInPane(questId, "row");
        else if (_snapshot is { Data: not null } s)
            UpdateQuests(s, fromPlayer: true);
    }

    /// <summary>
    /// A story chapter opened or closed (Right and Left on its row, Left on a step's): closing it while one of its steps
    /// is chosen chooses the chapter, its row then keeping the keyboard's focus (build ruling, 2026-12-19).
    /// </summary>
    private void SetChapterOpen(string chapter, bool open, string how)
    {
        if (_snapshot is not { Data: { } data } s || data.Tasks.GetValueOrDefault(chapter)?.Story is not { Chapter: null })
            return;
        Study.Ui(open ? "quests.chapter.open" : "quests.chapter.close", ("quest", chapter), ("how", how));
        if (open)
            _questOpenChapters.Add(chapter);
        else
        {
            _questOpenChapters.Remove(chapter);
            if (_questChosen is { } chosen && Session.QuestList.ChapterOf(data, chosen) == chapter)
                _questChosen = chapter;
        }
        if (!_questsChosen)
            return;
        UpdateQuests(s, fromPlayer: true);
        if (!open && how == "key" && QuestListRows.RowOf(chapter, Session.QuestList.StoryGroup) is { } row)
            row.Focus(FocusState.Keyboard);
    }

    /// <summary>A quest card's link (§2): the view with its quest chosen, the filters that would hide it cleared, its row
    /// in view and focused.</summary>
    private void OpenQuestsFor(string questId, string how)
    {
        if (ViewModel.InRaid || _snapshot is not { Data: { } data } s || !data.Tasks.ContainsKey(questId))
            return;
        _cards.CloseAll();
        if (_questChosen != questId)
        {
            Study.Ui("pane.show", ("quest", questId), ("from", "link"), ("view", "quests"));
            _paneSteps.Clear();
        }
        _questChosen = questId;
        // A shown answer stays until cleared, the filters under it as they are (§2, *View memory*, build ruling 2026-12-19).
        var answer = _questAsk is not null;
        var revealed = answer ? _questFilter : Session.QuestList.Reveal(_questFilter, questId, data, s.Sources, s.Quests);
        if (!revealed.Equals(_questFilter))
            SetQuestFilter(revealed);
        if (_questsChosen)
            UpdateQuests(s, fromPlayer: true);
        else
            SetQuests(true, how);
        var group = Session.QuestList.GroupOf(data.Tasks[questId]);
        // Its row: the ordinary group's, or the answer's where the quest stands in it; without one, the details' scroller.
        if (QuestListRows.RowOf(questId, answer ? null : group) is { } row)
        {
            row.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
            row.Focus(FocusState.Keyboard);
            AppLog.Info($"Quest view: {questId} opened by its card's link, focus on its row{(answer ? " in the answer" : "")}");
        }
        else if (answer && _questDetails is not null)
        {
            // New details are put up in this turn: focused once they stand.
            FocusDetails();
            AppLog.Info($"Quest view: {questId} opened by its card's link, not in the answer, focus on the details");
        }
    }

    // The web around the chosen quest (§5): made again when the quest, the data, its states, the search's matches or the
    // language changed. Another quest scrolls it to the middle where it must; its tiles travel as the player chose.
    private void ShowQuestWeb(SessionSnapshot s, bool motion)
    {
        // Nothing shown: the one line at the middle's top left; a quest with no links widens its details instead (§15).
        QuestNothingShown.Visibility = _questMiddle == Session.QuestMiddle.Empty ? Visibility.Visible : Visibility.Collapsed;
        // Under the pictures the middle stands as it will when they close (§16).
        var middle = _questMiddle == Session.QuestMiddle.Pictures && s.Data is { } shown ? QuestMiddleUnder(shown) : _questMiddle;
        ShowEndings(middle == Session.QuestMiddle.Endings, motion);
        if (middle is Session.QuestMiddle.Empty or Session.QuestMiddle.Widened or Session.QuestMiddle.Endings)
        {
            QuestMiddleHead.Children.Clear();
            QuestMiddleHead.Visibility = Visibility.Collapsed;
            _questMiddleOf = null;
            QuestWebPane.Show(null, null, motion: false, centre: false);
            _questWebOf = null;
            _questWebChosen = null;
            return;
        }
        ShowMiddleHead();
        if (s.Data is not { } data || _questChosen is not { } quest)
        {
            QuestWebPane.Show(null, null, motion: false, centre: false);
            _questWebOf = null;
            return;
        }
        var matching = _questsList?.SearchLine is null ? null : _questsList.Matching;
        QuestWebPane.Motion = QuestsMotion;
        // An answer that branches or joins: its goal graph (§6); otherwise the small web around the chosen quest.
        if (_questAnswer is { Graph: { Straight: false } graph })
        {
            var graphOf = (graph, quest, matching, UiLanguage.Code);
            if (Equals(_questWebOf, graphOf))
                return;
            _questWebOf = graphOf;
            _questWebChosen = null;
            QuestWebPane.ShowGraph(graph, quest, matching, motion, top: _questGraphTop);
            _questGraphTop = false;
            return;
        }
        var madeOf = (quest, data, s.Quests, matching, UiLanguage.Code);
        if (Equals(_questWebOf, madeOf))
            return;
        _questWebOf = madeOf;
        var another = _questWebChosen != quest;
        _questWebChosen = quest;
        QuestWebPane.Show(Session.QuestWeb.Build(data, s.Quests, quest, s.Story, drawn: QuestWebPane.Graph), matching, motion && another, centre: another);
    }

    /// <summary>
    /// The middle and the shown quest's pane (§15): side by side, the splitter and the pane at the right as wide as kept
    /// and clamped to the room; in a window narrower than 1100 DIP stacked, the middle the upper 44 % and the pane the
    /// lower 56 % behind a Line rule, without the splitter; widened across the middle's room for a quest with no quest
    /// links; with nothing shown, the middle alone.
    /// </summary>
    private void ArrangeQuestBody()
    {
        if (_questAnswer is not null)
        {
            _questMiddleOf = null;
            DispatcherQueue.TryEnqueue(ShowMiddleHead);
        }
        var stacked = Content is FrameworkElement { ActualWidth: > 0 and < PaneWidth.Stacked };
        // Below 1100 DIP the header wraps: the catalogue's count takes a row of its own under the search (§4).
        Grid.SetRow(QuestCatalogue, stacked ? 1 : 0);
        Grid.SetColumn(QuestCatalogue, stacked ? 0 : 3);
        Grid.SetColumnSpan(QuestCatalogue, stacked ? 4 : 1);
        QuestCatalogue.HorizontalAlignment = stacked ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        QuestCatalogue.TextAlignment = stacked ? TextAlignment.Left : TextAlignment.Right;
        ArrangeQuestPane();
    }

    // Only the pane's geometry changes on each reveal frame; answer contents keep their existing motion.
    private void ArrangeQuestPane()
    {
        if (_questMapOf is not null)
            DispatcherQueue.TryEnqueue(() => QuestMapRoom(_questMapOf is not null));
        var stacked = Content is FrameworkElement { ActualWidth: > 0 and < PaneWidth.Stacked };
        var reveal = QuestsQuestPane.Reveal;
        var up = _questChosen is not null || reveal > 0;
        if (_questChosen is not null)
            _questSlot.Widened = _questMiddle == Session.QuestMiddle.Widened;
        var widened = up && _questSlot.Widened;
        QuestDetailsFrame.Visibility = up ? Visibility.Visible : Visibility.Collapsed;
        QuestDetailsFrame.IsHitTestVisible = QuestsQuestPane.IsOpen;
        QuestMiddle.Visibility = widened ? Visibility.Collapsed : Visibility.Visible;
        // Under the pictures the middle stands as it was, its scroll kept, out of sight (§16).
        QuestMiddle.Opacity = _questMiddle == Session.QuestMiddle.Pictures ? 0 : 1;
        QuestSplitter.Visibility = up && !widened && !stacked ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumnSpan(QuestDetailsFrame, widened ? 2 : 1);
        Grid.SetRowSpan(QuestDetailsFrame, widened ? 2 : 1);
        if (widened)
        {
            QuestDetailsColumn.Width = new GridLength(0);
            QuestWebRow.Height = new GridLength(1, GridUnitType.Star);
            QuestDetailsRow.Height = new GridLength(0);
            Grid.SetColumn(QuestDetailsFrame, 0);
            Grid.SetRow(QuestDetailsFrame, 0);
            QuestDetailsFrame.BorderThickness = new Thickness(0);
        }
        else if (!up)
        {
            QuestDetailsColumn.Width = new GridLength(0);
            QuestWebRow.Height = new GridLength(1, GridUnitType.Star);
            QuestDetailsRow.Height = new GridLength(0);
        }
        else if (stacked)
        {
            QuestDetailsColumn.Width = new GridLength(0);
            QuestWebRow.Height = new GridLength(1, GridUnitType.Star);
            QuestDetailsRow.Height = new GridLength(QuestBody.ActualHeight * 0.56 * reveal);
            Grid.SetColumn(QuestDetailsFrame, 0);
            Grid.SetRow(QuestDetailsFrame, 1);
            QuestDetailsFrame.BorderBrush = Resource("LineBrush");
            QuestDetailsFrame.BorderThickness = new Thickness(0, 1, 0, 0);
        }
        else
        {
            QuestDetailsColumn.Width = new GridLength((PaneWidth.In(_paneWidth, MapPanel.ActualWidth) + QuestSplitter.Width) * reveal);
            QuestWebRow.Height = new GridLength(1, GridUnitType.Star);
            QuestDetailsRow.Height = new GridLength(0);
            Grid.SetColumn(QuestDetailsFrame, 1);
            Grid.SetRow(QuestDetailsFrame, 0);
            QuestDetailsFrame.BorderThickness = new Thickness(0);
        }
        var width = widened || stacked ? QuestBody.ActualWidth : PaneWidth.In(_paneWidth, MapPanel.ActualWidth) + QuestSplitter.Width;
        QuestDetailsFrame.Width = reveal == 1 || stacked ? double.NaN : width * reveal;
        QuestDetailsFrame.HorizontalAlignment = reveal == 1 || stacked ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
        QuestsQuestPane.Width = reveal == 1 ? double.NaN : Math.Max(0, width - (QuestSplitter.Visibility == Visibility.Visible ? QuestSplitter.Width : 0));
        QuestsQuestPane.HorizontalAlignment = reveal == 1 ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
        QuestMotion.Shift(QuestDetailsFrame).X = stacked ? width * (1 - reveal) : 0;
        QuestDetailsFrame.Clip = reveal == 1 ? null : new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, stacked ? width : width * reveal, QuestBody.ActualHeight) };
    }

    /// <summary>The list's least room under the rail's fixed part (build ruling, 2026-12-18): about three rows.</summary>
    private const double QuestListLeast = 160;

    /// <summary>
    /// The overflow fallback (docs/QUESTVIEW.md §1, *Content fit*; §6): the rail's fixed part stands whole while it leaves the
    /// list at least <see cref="QuestListLeast"/> DIP; where it would leave less (a short window, a large text size), it
    /// scrolls in its own bounds, which leave the list that room, but stand down to the two questions' foot while the list
    /// keeps half of it. Its controls stay reachable by Tab.
    /// </summary>
    private void FitQuestRail()
    {
        var room = QuestRailFixedScroll.ActualHeight + QuestListRows.ActualHeight;
        if (room < 1)
            return;
        var questions = QuestQuestions.ActualHeight > 0
            ? QuestQuestions.TransformToVisual(QuestRailFixed).TransformPoint(new Windows.Foundation.Point(0, 0)).Y + QuestQuestions.ActualHeight + QuestRailFixed.Margin.Top
            : 0;
        var most = Math.Max(QuestListLeast / 2, Math.Max(room - QuestListLeast, Math.Min(questions, room - QuestListLeast / 2)));
        if (Math.Abs(QuestRailFixedScroll.MaxHeight - most) >= 0.5)
            QuestRailFixedScroll.MaxHeight = most;
    }

    private static bool IsInside(DependencyObject element, DependencyObject container)
    {
        for (var at = element; at is not null; at = VisualTreeHelper.GetParent(at))
        {
            if (ReferenceEquals(at, container))
                return true;
        }
        return false;
    }

    // ---- the notices ----

    // While the quest view shows, the notices stand 8 DIP under its search header, at the top centre of its place.
    private Thickness QuestNotesMargin() => new(16, QuestHeader.ActualHeight + 8, 16, 16);

    /// <summary>
    /// The notices over the quest view (docs/QUESTVIEW.md §4's build ruling): they stand under the search header, and while
    /// one shows the web and the details start 8 DIP under it, so a notice covers neither the search, the web's heads nor
    /// the details' head.
    /// </summary>
    private void PlaceQuestNotes()
    {
        if (!_questsChosen)
        {
            QuestBody.Margin = new Thickness(0);
            return;
        }
        var margin = QuestNotesMargin();
        if (MapNotes.Margin != margin)
            MapNotes.Margin = margin;
        var notes = MapNotes.ActualHeight >= 1 && MapNotes.Visibility == Visibility.Visible ? MapNotes.ActualHeight + 16 : 0;
        if (QuestBody.Margin.Top != notes)
            QuestBody.Margin = new Thickness(0, notes, 0, 0);
    }

    // ---- the fixed part: the trader strip as a filter, the chips, the goals ----

    // The strip as Plan's: a portrait per trader with active quests and their count; here a click shows only that
    // trader's quests (the portrait held), another click or portrait lifts or moves it (§3). Story chapters and steps
    // count for no trader, and after the portraits the Story button, where the data holds them, shows only the Story group
    // in the same slot: a cell as wide as a portrait's, its book glyph as large, held as a portrait is.
    private void ShowQuestStrip(SessionSnapshot s)
    {
        if (s.Data is not { } data)
        {
            ViewModel.QuestTraders = [];
            QuestStoryButton.Visibility = Visibility.Collapsed;
            QuestChapterChips.Visibility = Visibility.Collapsed;
            QuestStrip.Visibility = Visibility.Collapsed;
            return;
        }
        var story = Session.QuestList.HasStory(data);
        ShowChapterChips(s);
        var storyHeld = _questFilter.Trader == QuestFilter.Story;
        var strip = TraderFocus.Strip(ActiveByTrader(s), data.Traders.Keys.ToList(), storyHeld ? null : _questFilter.Trader);
        var cells = TraderStrip.Layout(strip.Count + (story ? 1 : 0), StripWidth(), TwoDigits());
        var chips = strip
            .Select((t, i) => new TraderChip(t.TraderId, t.Count.ToString(UiLanguage.Culture), t.Quests,
                ViewTexts.QuestsTraderTip(trader: data.TraderName(t.TraderId) is { Length: > 0 } name ? name : t.TraderId),
                t.TraderId == _questFilter.Trader, cells, !story && i == strip.Count - 1))
            .ToList();
        ViewModel.QuestTraders = RowLists.Keep(ViewModel.QuestTraders, chips, TraderChip.Same);
        QuestStoryButton.Visibility = story ? Visibility.Visible : Visibility.Collapsed;
        QuestStrip.Visibility = story || chips.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!story)
            return;
        QuestStoryButton.Width = cells.Width;
        QuestStoryGlyph.Size = cells.Portrait;
        QuestStoryGlyph.Held = storyHeld;
        ToolTipService.SetToolTip(QuestStoryButton, ViewTexts.QuestsStoryTip);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(QuestStoryButton, SessionTexts.QuestViewStory);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(QuestStoryButton, HeldStatus(storyHeld));
    }

    private readonly Dictionary<string, ToggleButton> _storyChapterChips = [];

    private void ShowChapterChips(SessionSnapshot snapshot)
    {
        var chips = snapshot.Story.Chips(snapshot.Data!, snapshot.Quests);
        var ids = chips.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var id in _storyChapterChips.Keys.Where(id => !ids.Contains(id)).ToList())
        {
            QuestChapterChips.Children.Remove(_storyChapterChips[id]);
            _storyChapterChips.Remove(id);
        }
        foreach (var chip in chips)
        {
            if (!_storyChapterChips.TryGetValue(chip.Id, out var button))
            {
                button = new ToggleButton
                {
                    Padding = new Thickness(8, 7, 8, 7), MinHeight = 28,
                    BorderThickness = new Thickness(1), BorderBrush = Resource("LineStrongBrush"),
                    Content = new TextBlock { TextWrapping = TextWrapping.Wrap, TextLineBounds = TextLineBounds.Tight, FontSize = 12 },
                };
                foreach (var state in new[] { "", "PointerOver", "Pressed" })
                {
                    button.Resources["ToggleButtonBackgroundChecked" + state] = Resource(state == "PointerOver" ? "LinkBrush" : "RaisedBrush");
                    button.Resources["ToggleButtonBorderBrushChecked" + state] = Resource("AmberBrush");
                    button.Resources["ToggleButtonBackground" + state] = Resource(state == "PointerOver" ? "LinkBrush" : "RailBrush");
                    button.Resources["ToggleButtonBorderBrush" + state] = Resource(state == "PointerOver" ? "MutedBrush" : "LineStrongBrush");
                }
                var id = chip.Id;
                button.Click += (_, _) => SelectStoryChapter(id);
                _storyChapterChips[id] = button;
                QuestChapterChips.Children.Add(button);
            }
            var mark = chip.Active ? "■" : chip.Freshness == StoryFreshness.Fresh ? "✓" : chip.Freshness == StoryFreshness.Stale ? "◇" : "○";
            ((TextBlock)button.Content).Text = mark + " " + chip.Name;
            ((TextBlock)button.Content).Foreground = Resource(chip.Active || chip.Freshness == StoryFreshness.Stale ? "AmberBrush" : "MutedBrush");
            button.IsChecked = _questFilter.Chapter == chip.Id;
            ToolTipService.SetToolTip(button, chip.State);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, chip.Name + " · " + chip.State);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetItemStatus(button, HeldStatus(button.IsChecked == true));
        }
        QuestChapterChips.Visibility = chips.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SelectStoryChapter(string chapter)
    {
        Study.Ui("quests.chapter", ("chapter", chapter));
        SetQuestFilter(_questFilter.WithChapter(chapter));
    }

    // The Story button: only the Story group, in the trader's slot; another click shows all again (§3).
    private void OnQuestStoryClick(object sender, RoutedEventArgs e)
    {
        Study.Ui("quests.story");
        SetQuestFilter(_questFilter.WithTrader(QuestFilter.Story));
    }

    private void OnQuestTraderClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string trader })
        {
            Study.Ui("quests.trader", ("trader", trader));
            SetQuestFilter(_questFilter.WithTrader(trader));
        }
    }

    // The chips Active, Done and Kappa (Available and Locked: QuestChip says why not), any number at once: a 1 DIP Line
    // frame, the status words' style, muted; chosen, Raised with amber words and the switch's 3 DIP amber bar (§3).
    private readonly Dictionary<QuestChip, ToggleButton> _questChips = [];

    private void MakeQuestChips()
    {
        QuestChips.Children.Clear();
        _questChips.Clear();
        foreach (var (chip, words) in new[]
                 {
                     (QuestChip.Active, ViewTexts.QuestsChipActive), (QuestChip.CouldStart, ViewTexts.QuestsChipCouldStart),
                     (QuestChip.Done, ViewTexts.QuestsChipDone), (QuestChip.Kappa, ViewTexts.QuestsChipKappa),
                 })
        {
            var bar = new Rectangle { Width = 3, HorizontalAlignment = HorizontalAlignment.Left, Fill = Resource("AmberBrush") };
            var text = new TextBlock { Text = words, Style = (Style)Application.Current.Resources["StatusText"], TextLineBounds = TextLineBounds.Tight, Margin = new Thickness(10, 0, 10, 0) };
            var face = new Grid { MinHeight = 22 };
            face.Children.Add(bar);
            face.Children.Add(text);
            var button = new ToggleButton
            {
                Content = face,
                MinHeight = 24,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(1),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Tag = chip,
            };
            // The chosen look is the switch's, not WinUI's accent fill.
            foreach (var state in new[] { "", "PointerOver", "Pressed" })
            {
                button.Resources["ToggleButtonBackgroundChecked" + state] = Resource(state == "PointerOver" ? "LinkBrush" : "RaisedBrush");
                button.Resources["ToggleButtonBorderBrushChecked" + state] = Resource(state == "PointerOver" ? "MutedBrush" : "LineStrongBrush");
                button.Resources["ToggleButtonForegroundChecked" + state] = Resource("AmberBrush");
                button.Resources["ToggleButtonBackground" + state] = Resource(state == "PointerOver" ? "LinkBrush" : "RailBrush");
                button.Resources["ToggleButtonBorderBrush" + state] = Resource(state == "PointerOver" ? "MutedBrush" : "LineStrongBrush");
            }
            button.Click += (_, _) =>
            {
                Study.Ui("quests.chip", ("chip", chip), ("on", button.IsChecked == true));
                SetQuestFilter(_questFilter.WithChip(chip));
            };
            _questChips[chip] = button;
            QuestChips.Children.Add(button);
        }
        // Clear filters beside the chips lifts trader, map and chips together, while one is set (§3).
        _questClearFilters = new HyperlinkButton
        {
            Padding = new Thickness(2, 3, 2, 3),
            VerticalAlignment = VerticalAlignment.Center,
            Content = new TextBlock { Text = ViewTexts.QuestsClearFilters, FontSize = 12.5, Foreground = Resource("AmberBrush"), TextWrapping = TextWrapping.Wrap },
        };
        _questClearFilters.Click += (_, _) =>
        {
            Study.Ui("quests.filters.clear");
            SetQuestFilter(_questFilter.Cleared());
        };
        QuestChips.Children.Add(_questClearFilters);
        ShowQuestChips();
    }

    private HyperlinkButton? _questClearFilters;

    private void ShowQuestChips()
    {
        foreach (var (chip, button) in _questChips)
        {
            var on = _questFilter.Chips.Contains(chip);
            button.IsChecked = on;
            var face = (Grid)button.Content;
            face.Children[0].Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            ((TextBlock)face.Children[1]).Foreground = Resource(on ? "AmberBrush" : "MutedBrush");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, ((TextBlock)face.Children[1]).Text);
        }
        if (_questClearFilters is not null)
            _questClearFilters.Visibility = _questFilter.Filtered ? Visibility.Visible : Visibility.Collapsed;
    }

    // Kappa's and Lightkeeper's counts, each on Panel, where the data has quests for them (§3; QuestListView says why);
    // Kappa's with What's left? at its right, and a 3 DIP Amber bar at its left while that answer shows.
    private void ShowGoals(QuestListView list)
    {
        QuestGoals.Children.Clear();
        void Add(QuestGoal? goal, Func<QuestGoal, string> words, string? goalQuest)
        {
            if (goal is null)
                return;
            var row = new Grid { Background = Resource("CardBrush"), Padding = new Thickness(8, 6, 8, 6), ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var shown = goalQuest is not null && _questAsk is { Question: QuestQuestion.Kappa };
            row.Children.Add(new Rectangle { Width = 3, Margin = new Thickness(-8, -6, 0, -6), HorizontalAlignment = HorizontalAlignment.Left, Fill = Resource("AmberBrush"), Visibility = shown ? Visibility.Visible : Visibility.Collapsed });
            row.Children.Add(new TextBlock { Text = words(goal), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            if (goalQuest is not null)
            {
                var ask = new HyperlinkButton
                {
                    Padding = new Thickness(0, 2, 0, 2),
                    VerticalAlignment = VerticalAlignment.Center,
                    Content = new TextBlock { Text = ViewTexts.QuestsWhatsLeft, FontSize = 12.5, Foreground = Resource("AmberBrush"), TextWrapping = TextWrapping.Wrap },
                };
                ask.Click += (_, _) => Ask(QuestAsk.Kappa(goalQuest), "goal");
                Grid.SetColumn(ask, 1);
                row.Children.Add(ask);
            }
            QuestGoals.Children.Add(row);
        }
        Add(list.Kappa, g => SessionTexts.QuestViewGoalKappa(done: g.Done, all: g.All, left: g.Left), list.KappaGoal);
        Add(list.Lightkeeper, g => SessionTexts.QuestViewGoalLightkeeper(done: g.Done, all: g.All, left: g.Left), null);
        QuestGoals.Visibility = QuestGoals.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The player's own filter or search: the list moves at once, even under the pointer (§3).</summary>
    private void SetQuestFilter(QuestFilter filter)
    {
        _questFilter = filter;
        if (QuestSearch.Text != filter.Search)
        {
            _questsTyping = true;
            QuestSearch.Text = filter.Search;
            _questsTyping = false;
        }
        ShowQuestChips();
        ShowQuestToken();
        // Typing changes neither the pin nor the answer: the pin moves only on a click, or Enter on a row or a
        // suggestion (§4's build ruling, 2026-12-19).
        if (_snapshot is not { } s)
            return;
        if (_questsChosen)
            UpdateQuests(s, fromPlayer: true);
    }

    // ---- the search ----

    // Typed: the list follows at once, the caret at the end (§4); while the input method composes, nothing until it commits.
    private void OnQuestSearchChanged(object sender, TextChangedEventArgs e)
    {
        QuestClearSearch.Visibility = QuestSearch.Text.Length > 0 || _questFilter.Item is not null ? Visibility.Visible : Visibility.Collapsed;
        if (_questsTyping || _questsComposing)
            return;
        if (QuestSearch.SelectionStart != QuestSearch.Text.Length)
            QuestSearch.SelectionStart = QuestSearch.Text.Length;
        SetQuestFilter(_questFilter with { Search = QuestSearch.Text });
        // The suggestions follow the words typed (§18).
        Suggest(QuestSearch);
    }

    // Clear search: the field emptied, the focus left in it (§4).
    private void OnQuestClearSearch(object sender, RoutedEventArgs e)
    {
        Study.Ui("quests.search.clear", ("how", "button"));
        ClearQuestSearch();
        QuestSearch.Focus(FocusState.Programmatic);
    }

    // The text, the token and the suggestions gone (§4, §18).
    private void ClearQuestSearch()
    {
        SearchSuggest.Hide();
        if (_questFilter.Item is not null)
            SetQuestFilter(_questFilter with { Item = null });
        QuestSearch.Text = "";
    }

    // Esc in the field clears it and its token and is the field's, even when empty; one the input method composes with is
    // its own. Backspace at the field's start takes the token away; the suggestions' keys are theirs (§18).
    private void OnQuestSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (_questsComposing)
            return;
        if (e.Key == Windows.System.VirtualKey.Back && _questFilter.Item is not null && QuestSearch.SelectionStart == 0 && QuestSearch.SelectionLength == 0)
        {
            e.Handled = true;
            RemoveQuestToken("backspace");
            return;
        }
        if (e.Key != Windows.System.VirtualKey.Escape)
        {
            e.Handled = SuggestionKey(QuestSearch, e);
            return;
        }
        e.Handled = true;
        if (QuestSearch.Text.Length > 0 || _questFilter.Item is not null)
            Study.Ui("quests.search.clear", ("how", "esc"));
        ClearQuestSearch();
    }

    // ---- the switch ----

    private void OnQuestSwitchClick(object sender, RoutedEventArgs e) => SetQuests(true, "switch");

    /// <summary>The view a switch's half or an arrow picked: Plan, Desk or Quests.</summary>
    private void PickView(WindowState view, string how)
    {
        switch (view)
        {
            case WindowState.Quests:
                SetQuests(true, how);
                break;
            case WindowState.Desk:
                SetDesk(true, how);
                break;
            default:
                if (_questsChosen)
                    SetQuests(false, how);
                SetDesk(false, how);
                break;
        }
    }

    // PgUp and PgDn while the quest view is up: the details' or the web's scroller where the focus is in it, else the list's.
    private void QuestsPageBy(int pages)
    {
        var focused = FocusManager.GetFocusedElement(Content.XamlRoot) as DependencyObject;
        var scroll = _questSlot.Shown is { } details && focused is not null && IsInside(focused, details) && ScrollOf(details) is { } inside ? inside
            : focused is not null && IsInside(focused, QuestWebPane) ? QuestWebPane.Scroll
            : focused is not null && IsInside(focused, EndingsPane) ? EndingsPane.Scroll
            : QuestListRows.Scroll;
        scroll.ChangeView(null, Math.Max(0, scroll.VerticalOffset + pages * scroll.ViewportHeight * 0.9), null);
    }

    // ---- x:Bind helpers ----

    /// <summary>A trader filter's portrait, held, says so to a screen reader.</summary>
    public static string HeldStatus(bool held) => held ? ViewTexts.QuestsChosen : "";

    public Brush SwitchInk(bool chosen) => Resource(chosen ? "AmberBrush" : "MutedBrush");

    public Brush SwitchGround(bool chosen) => chosen ? Resource("RaisedBrush") : new SolidColorBrush(Microsoft.UI.Colors.Transparent);

    public Visibility SwitchBar(bool chosen) => chosen ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ShownIfNeither(bool a, bool b) => a || b ? Visibility.Collapsed : Visibility.Visible;

    public Visibility PlanStripShown(IReadOnlyList<TraderChip>? traders, bool planRail) =>
        planRail && traders is { Count: > 0 } ? Visibility.Visible : Visibility.Collapsed;
}
