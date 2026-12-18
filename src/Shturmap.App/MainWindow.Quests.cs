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

// The quest view out of a raid (owner, 2026-12-11, approved 2026-12-12; docs/QUESTVIEW.md §2, §3, §4, §5, §7, §12; slices 1, 2):
// QUESTS beside PLAN and DESK at the rail's head, and a quest card's "In the quest web →". The rail holds the trader
// strip as a filter, the state chips and the goals' counts, then the list; the map's place holds the search, the web
// around the chosen quest (§5; slice 2) and its details. What it was left at is kept while the window stays in the same
// game mode. The ways (§6), the raid's details (§8), the briefs (§9) and the pictures (§10) come in later slices.
public sealed partial class MainWindow
{
    private bool _questsChosen;

    // The desk opened by a stash screenshot over the quest view: Esc on it goes back there (§11's build ruling).
    private bool _deskOverQuests;

    // The view's memory (§2): the mode it is for, the quest chosen and the filters. The scrollers keep their own offsets.
    private GameMode? _questsMode;
    private string? _questChosen;
    private QuestFilter _questFilter = QuestFilter.None;

    // What the list and the details were last made of, so a snapshot that changed none of it changes nothing.
    private (GameData? Data, ItemSources? Sources, IReadOnlyDictionary<string, QuestStatus>? Quests, QuestFilter Filter, string Language)? _questsMadeOf;
    private QuestListView? _questsList;
    private QuestDetailsPane? _questDetails;
    private object? _questDetailsOf;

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
        QuestListRows.Chosen += quest => ChooseQuest(quest, "row");
        QuestWebPane.Chosen += quest => ChooseQuest(quest, "tile");
        QuestPanel.SizeChanged += (_, _) => ArrangeQuestBody();
        QuestListRows.FocusLost += () => QuestSwitchQuests.Focus(FocusState.Keyboard);
        QuestSearch.TextCompositionStarted += (_, _) => _questsComposing = true;
        QuestSearch.PreviewKeyDown += OnQuestSearchKeyDown;
        QuestSearch.TextCompositionEnded += (_, _) =>
        {
            _questsComposing = false;
            OnQuestSearchChanged(QuestSearch, null!);
        };
        // A quest card's "In the quest web →": the view with that quest, out of a raid only.
        QuestCard.OffersView = () => !ViewModel.InRaid;
        QuestCard.ViewAsked += quest => OpenQuestsFor(quest, "card");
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
    }

    /// <summary>Shows the quest view or leaves it (to Plan, or the desk over it: SetDesk takes it from there).</summary>
    private void SetQuests(bool up, string how, bool? motion = null)
    {
        var was = _questsChosen;
        _questsChosen = up && !ViewModel.InRaid;
        if (_questsChosen == was)
            return;
        Study.Ui(_questsChosen ? "quests.open" : "quests.close", ("how", how));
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
        PlaceInsideGrid();
        PlaceQuestNotes();
        ViewModel.PlanUp = !ViewModel.InRaid && !_deskChosen && !_questsChosen;
        if (_questsChosen && _snapshot is { } s)
            UpdateQuests(s, fromPlayer: true);
        SlideQuests(_questsChosen, motion ?? QuestsMotion);
        if (QuestsSwitch.FocusToMapList(State, focusInside))
            FocusMapList(focused is Control { FocusState: FocusState.Keyboard } ? FocusState.Keyboard : FocusState.Programmatic);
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
            _questChosen = null;
            _questFilter = QuestFilter.None;
            QuestSearch.Text = "";
            QuestListRows.Scroll.ChangeView(null, 0, null, disableAnimation: true);
            _questsMadeOf = null;
            _questWebOf = null;
            _questWebChosen = null;
        }
        if (s.Data is not { } data)
            return;
        _questChosen = Session.QuestList.Reconcile(_questChosen, data);
        _questFilter = Session.QuestList.ReconcileFilter(_questFilter, data);
        if (!_questsChosen)
            return;
        ShowQuestStrip(s);
        var madeOf = (data, s.Sources, s.Quests, _questFilter, UiLanguage.Code);
        if (_questsMadeOf is not { } before || !ReferenceEquals(before.Data, data) || !ReferenceEquals(before.Sources, s.Sources)
            || !ReferenceEquals(before.Quests, s.Quests) || !before.Filter.Equals(_questFilter) || before.Language != UiLanguage.Code || _questsList is null)
        {
            _questsMadeOf = madeOf;
            _questsList = Session.QuestList.Build(data, s.Sources, s.Quests, _questFilter);
            ShowGoals(_questsList);
        }
        QuestListRows.MotionOnLeave = QuestsMotion;
        QuestListRows.Show(_questsList, _questChosen, fromPlayer, QuestsMotion);
        ShowQuestWeb(s, motion: fromPlayer && QuestsMotion);
        ShowQuestDetails(s, motion: fromPlayer && QuestsMotion);
    }

    /// <summary>
    /// Texts changed language: the list, the chips, the goals and the details are made again in the new language, where
    /// they stand (the data in the new language follows a moment later and makes them again).
    /// </summary>
    private void RetellQuests()
    {
        _questsMadeOf = null;
        _questDetailsOf = null;
        _questWebOf = null;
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
        _questChosen = questId;
        if (_snapshot is { } s)
            UpdateQuests(s, fromPlayer: true);
    }

    /// <summary>A quest card's link (§2): the view with its quest chosen, the filters that would hide it cleared, its row
    /// in view and focused.</summary>
    private void OpenQuestsFor(string questId, string how)
    {
        if (ViewModel.InRaid || _snapshot is not { Data: { } data } s || !data.Tasks.ContainsKey(questId))
            return;
        _cards.CloseAll();
        _questChosen = questId;
        var revealed = Session.QuestList.Reveal(_questFilter, questId, data, s.Sources, s.Quests);
        if (!revealed.Equals(_questFilter))
            SetQuestFilter(revealed);
        if (_questsChosen)
            UpdateQuests(s, fromPlayer: true);
        else
            SetQuests(true, how);
        var group = data.Tasks[questId].Trader is { } trader ? Session.QuestList.TraderGroup(trader) : null;
        if (QuestListRows.RowOf(questId, group) is { } row)
        {
            row.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
            row.Focus(FocusState.Keyboard);
        }
    }

    // The details of the chosen quest: made again when the quest, the data or what it says changed; another quest's come
    // in from 6 DIP below while the last one's fade where they stood (§12).
    private void ShowQuestDetails(SessionSnapshot s, bool motion)
    {
        if (s.Data is not { } data || _questChosen is not { } quest || Session.QuestList.Details(data, s.Sources, s.Quests, quest, s.Ticks) is not { } details)
        {
            QuestDetailsHost.Children.Clear();
            _questDetails = null;
            _questDetailsOf = null;
            return;
        }
        details = details with { Card = BuildCard(quest) ?? details.Card };
        var madeOf = (quest, data, s.Sources, s.Quests, s.Ticks, s.Marks, s.QuestNotes, UiLanguage.Code);
        if (_questDetails is { } shown && shown.Details.Card.QuestId == quest)
        {
            if (!Equals(_questDetailsOf, madeOf))
                shown.Show(details);
            _questDetailsOf = madeOf;
            return;
        }
        _questDetailsOf = madeOf;
        var old = _questDetails;
        var pane = new QuestDetailsPane(details);
        pane.Chosen += q => ChooseQuest(q, "details");
        pane.CardAsked += (anchor, q) => _cards.Click(anchor, new CardKey.Quest(q));
        _questDetails = pane;
        // Keyboard focus in the old details goes to the new ones' scroller; none is taken from another pane (§7).
        var focusInside = old is not null && FocusManager.GetFocusedElement(Content.XamlRoot) is DependencyObject focused && IsInside(focused, old);
        QuestDetailsHost.Children.Add(pane);
        if (old is not null)
        {
            old.IsHitTestVisible = false;
            if (motion)
                QuestMotion.Run(old, null, null, 0, 150, QuestMotion.Out, done: () => QuestDetailsHost.Children.Remove(old));
            else
                QuestDetailsHost.Children.Remove(old);
        }
        if (motion)
        {
            pane.Opacity = 0;
            QuestMotion.Shift(pane).Y = 6;
            QuestMotion.Run(pane, null, 0, 1, 180, QuestMotion.Out, delay: 60);
        }
        if (focusInside)
            pane.Scroll.Focus(FocusState.Programmatic);
    }

    // The web around the chosen quest (§5): made again when the quest, the data, its states, the search's matches or the
    // language changed. Another quest scrolls it to the middle where it must; its tiles travel as the player chose.
    private void ShowQuestWeb(SessionSnapshot s, bool motion)
    {
        if (s.Data is not { } data || _questChosen is not { } quest)
        {
            QuestWebPane.Show(null, null, motion: false, centre: false);
            _questWebOf = null;
            return;
        }
        var matching = _questsList?.SearchLine is null ? null : _questsList.Matching;
        var madeOf = (quest, data, s.Quests, matching, UiLanguage.Code);
        if (Equals(_questWebOf, madeOf))
            return;
        _questWebOf = madeOf;
        var another = _questWebChosen != quest;
        _questWebChosen = quest;
        QuestWebPane.Show(Session.QuestWeb.Build(data, s.Quests, quest), matching, motion && another, centre: another);
    }

    /// <summary>
    /// The web and the details side by side, the details a column 440 DIP wide at the right behind a 1 DIP Line rule; in
    /// a window narrower than 1100 DIP stacked, the web the upper 44 % and the details the lower 56 % (§5).
    /// </summary>
    private void ArrangeQuestBody()
    {
        var stacked = Content is FrameworkElement { ActualWidth: > 0 and < 1100 };
        if (stacked)
        {
            QuestDetailsColumn.Width = new GridLength(0);
            QuestWebRow.Height = new GridLength(44, GridUnitType.Star);
            QuestDetailsRow.Height = new GridLength(56, GridUnitType.Star);
            Grid.SetColumn(QuestDetailsFrame, 0);
            Grid.SetRow(QuestDetailsFrame, 1);
            QuestDetailsFrame.BorderThickness = new Thickness(0, 1, 0, 0);
        }
        else
        {
            QuestDetailsColumn.Width = new GridLength(441);
            QuestWebRow.Height = new GridLength(1, GridUnitType.Star);
            QuestDetailsRow.Height = new GridLength(0);
            Grid.SetColumn(QuestDetailsFrame, 1);
            Grid.SetRow(QuestDetailsFrame, 0);
            QuestDetailsFrame.BorderThickness = new Thickness(1, 0, 0, 0);
        }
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
    // trader's quests (the portrait held), another click or portrait lifts or moves it (§3).
    private void ShowQuestStrip(SessionSnapshot s)
    {
        if (s.Data is not { } data)
        {
            ViewModel.QuestTraders = [];
            return;
        }
        var strip = TraderFocus.Strip(ActiveByTrader(s), data.Traders.Keys.ToList(), _questFilter.Trader);
        var cells = TraderStrip.Layout(strip.Count, StripWidth(), TwoDigits());
        var chips = strip
            .Select((t, i) => new TraderChip(t.TraderId, t.Count.ToString(UiLanguage.Culture), t.Quests,
                ViewTexts.QuestsTraderTip(trader: data.TraderName(t.TraderId) is { Length: > 0 } name ? name : t.TraderId),
                t.TraderId == _questFilter.Trader, cells, i == strip.Count - 1))
            .ToList();
        ViewModel.QuestTraders = RowLists.Keep(ViewModel.QuestTraders, chips, TraderChip.Same);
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
        foreach (var (chip, words) in new[] { (QuestChip.Active, ViewTexts.QuestsChipActive), (QuestChip.Done, ViewTexts.QuestsChipDone), (QuestChip.Kappa, ViewTexts.QuestsChipKappa) })
        {
            var bar = new Rectangle { Width = 3, HorizontalAlignment = HorizontalAlignment.Left, Fill = Resource("AmberBrush") };
            var text = new TextBlock { Text = words, Style = (Style)Application.Current.Resources["StatusText"], Margin = new Thickness(10, 0, 10, 0) };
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
                button.Resources["ToggleButtonBorderBrushChecked" + state] = Resource("LineBrush");
                button.Resources["ToggleButtonForegroundChecked" + state] = Resource("AmberBrush");
                button.Resources["ToggleButtonBackground" + state] = Resource(state == "PointerOver" ? "LinkBrush" : "RailBrush");
                button.Resources["ToggleButtonBorderBrush" + state] = Resource("LineBrush");
            }
            button.Click += (_, _) =>
            {
                Study.Ui("quests.chip", ("chip", chip), ("on", button.IsChecked == true));
                SetQuestFilter(_questFilter.WithChip(chip));
            };
            _questChips[chip] = button;
            QuestChips.Children.Add(button);
        }
        ShowQuestChips();
    }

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
    }

    // Kappa's and Lightkeeper's counts, each on Panel, where the data marks quests for them (§3; QuestListView says why).
    private void ShowGoals(QuestListView list)
    {
        QuestGoals.Children.Clear();
        void Add(QuestGoal? goal, Func<QuestGoal, string> words)
        {
            if (goal is null)
                return;
            QuestGoals.Children.Add(new Border
            {
                Background = Resource("CardBrush"),
                Padding = new Thickness(8, 6, 8, 6),
                Child = new TextBlock { Text = words(goal), TextWrapping = TextWrapping.Wrap },
            });
        }
        Add(list.Kappa, g => SessionTexts.QuestViewGoalKappa(done: g.Done, all: g.All, left: g.Left));
        Add(list.Lightkeeper, g => SessionTexts.QuestViewGoalLightkeeper(done: g.Done, all: g.All, left: g.Left));
        QuestGoals.Visibility = QuestGoals.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The player's own filter or search: the list moves at once, even under the pointer (§3).</summary>
    private void SetQuestFilter(QuestFilter filter)
    {
        var searchChanged = filter.Query != _questFilter.Query;
        _questFilter = filter;
        if (QuestSearch.Text != filter.Search)
        {
            _questsTyping = true;
            QuestSearch.Text = filter.Search;
            _questsTyping = false;
        }
        ShowQuestChips();
        if (_snapshot is not { Data: { } data } s)
            return;
        if (searchChanged)
        {
            var list = Session.QuestList.Build(data, s.Sources, s.Quests, filter);
            _questChosen = Session.QuestList.ChooseAfterSearch(list, _questChosen);
        }
        if (_questsChosen)
            UpdateQuests(s, fromPlayer: true);
    }

    // ---- the search ----

    // Typed: the list follows at once, the caret at the end (§4); while the input method composes, nothing until it commits.
    private void OnQuestSearchChanged(object sender, TextChangedEventArgs e)
    {
        if (_questsTyping || _questsComposing)
            return;
        if (QuestSearch.SelectionStart != QuestSearch.Text.Length)
            QuestSearch.SelectionStart = QuestSearch.Text.Length;
        SetQuestFilter(_questFilter with { Search = QuestSearch.Text });
    }

    // Esc in the field clears it and is the field's, even when empty; one the input method composes with is its own.
    private void OnQuestSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Escape || _questsComposing)
            return;
        e.Handled = true;
        if (QuestSearch.Text.Length > 0)
        {
            Study.Ui("quests.search.clear", ("how", "esc"));
            QuestSearch.Text = "";
        }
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
        var scroll = _questDetails is { } details && focused is not null && IsInside(focused, details) ? details.Scroll
            : focused is not null && IsInside(focused, QuestWebPane) ? QuestWebPane.Scroll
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

    public Visibility PlanStripShown(IReadOnlyList<TraderChip>? traders, bool planRail) => planRail && traders is { Count: > 0 } ? Visibility.Visible : Visibility.Collapsed;
}
