using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Shturmap.App.Controls;
using Shturmap.App.Rules;
using Shturmap.Core;
using Shturmap.Core.Navigation;
using Shturmap.Core.Quests;
using Shturmap.Core.Raid;
using Shturmap.Session;

namespace Shturmap.App;

// The quest view in a raid, layout A (docs/QUESTVIEW.md §8; owner, 2026-12-12): the rail is 440 DIP for the whole raid,
// and becomes the details of the quest nearest to the player under the raid card's head, NEXT and EXIT. A pinned quest
// opens in the right-hand pane, Plan's (owner, 2026-12-20; MainWindow.Pane); the rail stays in Nearest. They open by themselves at the raid's first map objective; Close details or Esc closes them for the rest of the
// raid, the raid card's lists coming back, and Quest details on the map or a quest's book opens them again. Which quest is
// Session.RaidDetails' choice; this draws it.
public sealed partial class MainWindow
{
    /// <summary>The rail's width out of a raid, and in one (§8: open or closed, at every window size).</summary>
    private const double RailWidth = 384, RaidRailWidth = 440;

    /// <summary>Below this width of the window the raid's details take their compact form (§8, *What gives way*).</summary>
    private const double CompactBelow = 1100;

    private readonly RaidDetails _raidDetails = new();

    // The raid's lifetime as the details saw it last: its phase and its map, for a transit.
    private RaidPhase _raidDetailsPhase = RaidPhase.Menu;
    private string? _raidDetailsMap;

    // What NEXT names now (DecideRaidNext), or null.
    private ObjectiveView? _raidNext;

    // Whether the pane stands in the rail (from an opening's start to a closing's end).
    private bool _raidPaneUp;

    private bool _raidPaneInstalled;

    private void InstallRaidDetails()
    {
        if (_raidPaneInstalled)
            return;
        _raidPaneInstalled = true;
        RaidPane.PinAsked += quest => PinRaidQuest(quest, "details");
        RaidPane.UnpinAsked += () => UnpinRaid("rail");
        RaidPane.CloseAsked += () => CloseRaidDetails("button");
        RaidPane.CardAsked += (anchor, quest) => _cards.Click(anchor, new CardKey.Quest(quest));
    }

    /// <summary>A quest's book in the raid card, a strip tab or Pin: that quest opens in the right-hand pane and is held
    /// there until × or the raid's end; the rail stays in Nearest (§8, *Pinned*).</summary>
    private void PinRaidQuest(string quest, string how)
    {
        _raidDetails.Pin(quest);
        _paneSteps.Clear();
        Study.Ui("raid.details.pin", ("quest", quest), ("how", how));
        UpdateRaidDetails(_snapshot);
    }

    /// <summary>× on the pane at the right (or a developer script): the pane closes.</summary>
    private void UnpinRaid(string how)
    {
        _raidDetails.Unpin();
        _paneSteps.Clear();
        Study.Ui("raid.details.unpin", ("how", how));
        UpdateRaidDetails(_snapshot);
    }

    private void OnRaidBookClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string quest })
            PinRaidQuest(quest, "book");
    }

    /// <summary>Quest details on the map, in a raid: the details open again.</summary>
    private void ReopenRaidDetails()
    {
        _raidDetails.Reopen();
        Study.Ui("raid.details.reopen");
        UpdateRaidDetails(_snapshot, explicitOpen: true);
    }

    /// <summary>Close details or Esc: closed for the rest of the raid, a pin kept; the focus to Quest details on the map.</summary>
    private void CloseRaidDetails(string how)
    {
        _raidDetails.Close();
        Study.Ui("raid.details.close", ("how", how));
        var focusInside = FocusManager.GetFocusedElement(Content.XamlRoot) is DependencyObject focused && IsInside(focused, RaidPane);
        UpdateRaidDetails(_snapshot);
        if (focusInside || how == "button")
            QuestDetailsButton.Focus(FocusState.Programmatic);
    }

    /// <summary>Esc in a raid: the details closed; false when they weren't open.</summary>
    private bool EscapeRaidDetails()
    {
        if (!_raidPaneUp)
            return false;
        CloseRaidDetails("esc");
        return true;
    }

    // The quests of the raid card in its order (PICKED, COMPLETE, PROGRESS): ties of the raid's first choice go by it.
    private Dictionary<string, int> RaidCardOrder() =>
        ViewModel.RaidPicks.Concat(ViewModel.RaidComplete).Concat(ViewModel.RaidProgress).Select((q, i) => (q.QuestId, i))
            .GroupBy(p => p.QuestId).ToDictionary(g => g.Key, g => g.First().i, StringComparer.Ordinal);

    /// <summary>
    /// The details made again from the snapshot: the raid's lifetime (a new raid starts in Nearest, a transit keeps the pin
    /// and a closing, the end clears it all), the quest chosen (§8, *Which quest*), and what the rail shows.
    /// </summary>
    /// <param name="explicitOpen">Opened by the player (a book, a tab, Quest details): the focus goes to the details.</param>
    private void UpdateRaidDetails(SessionSnapshot? s, bool explicitOpen = false)
    {
        if (s is null)
            return;
        UpdateRaidRail(s, explicitOpen);
        ShowPlanPane(s, QuestsMotion);
    }

    private void UpdateRaidRail(SessionSnapshot s, bool explicitOpen)
    {
        InstallRaidDetails();
        var vm = ViewModel;
        var phase = s.Raid.Phase;
        if (phase == RaidPhase.Menu)
        {
            _raidStripQuests = [];
            RailColumn.Width = new GridLength(RailWidth);
            ShowRaidPane(false, motion: false);
            QuestDetailsButton.Visibility = Visibility.Collapsed;
            _raidShown = null;
            CheckPictures("raid");
            return;
        }
        RailColumn.Width = new GridLength(RaidRailWidth);

        // A Scav has no PMC quests: the details don't open by themselves (§8).
        var running = phase == RaidPhase.InRaid && !vm.ScavRaid;
        var data = s.Data;
        var open = OpenObjectives(s);
        var hasMapObjective = running && open.Any(o => o.HasPlace);
        var shown = _raidNext?.QuestId;
        // The strip: shown, After (NEXT's next other quest), then the picks not complete in pick order (§8); its quests and
        // the candidates kept for the global hotkeys' previous and next, also while the details are closed (§17).
        var picks = s.PickSlots.OrderBy(p => p.Value).Select(p => (p.Key, p.Value)).ToList();
        var complete = s.Quests.Where(q => q.Value.State == QuestState.Completed).Select(q => q.Key).ToHashSet(StringComparer.Ordinal);
        var placed = open.Where(o => o.HasPlace && o.Distance is not null).ToList();
        var next = placed.Where(o => s.Picks.Contains(o.QuestId)).OrderBy(o => o.Distance)
            .Concat(placed.Where(o => !s.Picks.Contains(o.QuestId)).OrderBy(o => o.Distance))
            .Select(o => o.QuestId).ToList();
        var strip = running ? RaidDetails.Strip(shown, _raidDetails.Pinned, picks, complete, next) : [];
        _raidStripQuests = strip.Select(t => t.QuestId).ToList();
        var up = running && _raidDetails.Open;
        QuestDetailsButton.Visibility = running && !up ? Visibility.Visible : Visibility.Collapsed;
        if (!up)
        {
            ShowRaidPane(false, QuestsMotion);
            _raidShown = null;
            CheckPictures("raid");
            return;
        }

        var compact = Content.XamlRoot is { } root && root.Size.Width > 0 && root.Size.Width < CompactBelow;
        RaidPane.Motion = QuestsMotion;
        RaidPane.ShowGlance(vm.RaidNext, vm.RaidExit, compact);
        var tabs = strip
            .Select(t => new RaidTabItem(t.QuestId, data is not null && data.Tasks.ContainsKey(t.QuestId) ? Session.QuestList.NameOf(data, t.QuestId, s.Story) : _raidDetails.DetailsOf<RaidQuestModel>(t.QuestId, null)?.Name ?? t.QuestId, t.Label,
                t.PickSlot is { } slot ? Linked.PickBrush(slot) : Resource("AmberBrush"), t.QuestId == shown))
            .ToList();
        var fresh = shown is not null && data is not null ? RaidQuestOf(s, data, shown, false, compact) : null;
        // A pin keeps its last details where the catalogue dropped its quest; only objectives still valid get live
        // readouts, so the kept ones have none (§8).
        var quest = shown is null ? null : _raidDetails.DetailsOf(shown, fresh) is { } kept && fresh is null
            ? kept with { Open = kept.Open.Select(o => o with { Distance = "", Direction = "", Instead = "" }).ToList(), FixAge = "" }
            : fresh;
        var message = quest is not null ? null
            : !hasMapObjective ? ViewTexts.RaidDetailsEmpty
            : ViewTexts.RaidDetailsWaiting;
        RaidPane.Show(new RaidPaneModel(false, shown is not null, tabs, quest, message,
            message == ViewTexts.RaidDetailsEmpty ? ViewTexts.RaidDetailsEmptyNote : null, compact));
        ShowRaidPane(true, QuestsMotion);
        _raidShown = shown;
        // The rail's quest changed (Nearest moved on, a pin, Unpin): pictures over the map close (§16).
        CheckPictures("raid");
        if (explicitOpen)
            RaidPane.Scroll.Focus(FocusState.Programmatic);
    }

    /// <summary>
    /// What NEXT names, decided from the snapshot (§8, *What NEXT is*; owner, 2026-12-22), for its row, the guide line on
    /// the map and the details; first the raid's lifetime: a new raid starts afresh, a transit keeps the pin and a
    /// closing, the end clears it all. The raid's lists stand by then: their order breaks a tie.
    /// </summary>
    private void DecideRaidNext(SessionSnapshot s)
    {
        var phase = s.Raid.Phase;
        if ((phase == RaidPhase.Menu) != (_raidDetailsPhase == RaidPhase.Menu))
        {
            _raidDetails.End();
            _paneSteps.Clear();
        }
        // A transit without a raid's end: NEXT is chosen afresh on the new map (§8).
        if (phase != RaidPhase.Menu && s.RaidMap?.Id is { } map && _raidDetailsMap is { } before && before != map)
            _raidDetails.Transit();
        _raidDetailsPhase = phase;
        _raidDetailsMap = phase == RaidPhase.Menu ? null : s.RaidMap?.Id ?? _raidDetailsMap;
        _raidCandidates = [];
        _raidNext = null;
        // A Scav has no PMC quests.
        if (phase != RaidPhase.InRaid || ViewModel.ScavRaid)
            return;
        var open = OpenObjectives(s);
        var order = RaidCardOrder();
        if (s.RaidFix is not null)
            _raidCandidates = open.Where(o => o.HasPlace && o.Distance is not null)
                .Select(o => new RaidCandidate(o.QuestId, o.ObjectiveId, o.Distance!.Value, order.GetValueOrDefault(o.QuestId, int.MaxValue),
                    ObjectiveOrder(s.Data, o.QuestId, o.ObjectiveId)))
                .ToList();
        if (_raidDetails.Decide(_raidCandidates, s.Picks, open.Any(o => o.HasPlace)) is { } next)
            _raidNext = open.First(o => o.QuestId == next.Quest && o.ObjectiveId == next.Objective);
    }

    private static List<ObjectiveView> OpenObjectives(SessionSnapshot s) => s.Objectives.Where(o => !o.Done && QuestActive(s, o.QuestId)).ToList();

    private static bool QuestActive(SessionSnapshot s, string quest) =>
        s.Quests.TryGetValue(quest, out var status) && status.State == QuestState.Active;

    private static int ObjectiveOrder(Shturmap.Data.TarkovDev.GameData? data, string quest, string objective) =>
        data?.Tasks.GetValueOrDefault(quest)?.Objectives?.FindIndex(o => o.Id == objective) is { } i and >= 0 ? i : int.MaxValue;

    // The shown quest (§8, *The quest*): from its card, with the raid's distances, its brief and its landmarks.
    private RaidQuestModel? RaidQuestOf(SessionSnapshot s, Shturmap.Data.TarkovDev.GameData data, string questId, bool pinned, bool compact)
    {
        if (BuildCard(questId) is not { } card)
            return null;
        var done = s.Quests.TryGetValue(questId, out var status) && status.State == QuestState.Completed;
        var trader = data.TraderName(card.TraderId);
        var line = data.Tasks.GetValueOrDefault(questId)?.Story is not null ? card.Status
            : done ? ViewTexts.RaidDetailsLineDone(trader: trader) : ViewTexts.RaidDetailsLineActive(trader: trader);
        if (card.OwnWords.Length > 0)
            line += " · " + card.OwnWords;
        var age = s.RaidFix is { } fix ? FixAge.Of(fix.At, DateTime.Now) : (TimeSpan?)null;
        var fresh = age < FreshFix;
        var rows = new List<RaidObjectiveRow>();
        // A prerequisite's mark never shows in a raid: only the objectives' (DESIGN.md, "Screen anatomy", *Raid*).
        var differences = _session.QuestSourcesOf(data, questId).Where(d => d.Objective is not null).ToList();
        var doneRows = new List<RaidObjectiveRow>();
        foreach (var o in card.Objectives)
        {
            var here = s.Objectives.FirstOrDefault(v => v.ObjectiveId == o.ObjectiveId);
            if (done || o.Done)
            {
                doneRows.Add(new RaidObjectiveRow(o.ObjectiveId, o.Kind, o.Text, o.Where, "", "", "",
                    o.Ticked.Length > 0 ? o.Ticked : SessionTexts.QuestViewDone));
                continue;
            }
            var distance = here is { HasPlace: true, Distance: { } d } ? Distance(d) : "";
            var direction = "";
            if (distance.Length > 0 && here is not null)
            {
                direction = fresh && here.Direction is { } r ? Bearing.Describe(r) : here.MapBearing is { } b ? Bearing.Compass(b) : "";
                if (here.HeightDifference is { } h)
                    direction += (direction.Length > 0 ? " · " : "") + (h > 0 ? AppTexts.HeightUp(metres: Math.Abs(h).ToString("0", UiLanguage.Culture))
                        : AppTexts.HeightDown(metres: Math.Abs(h).ToString("0", UiLanguage.Culture)));
            }
            // With no place on this map: hand-overs after the raid, this map's kills and finds anywhere, another map by
            // its name (§11, 2026-12-13).
            var maps = data.Tasks[questId].Objectives?.FirstOrDefault(t => t.Id == o.ObjectiveId)?.Maps ?? [];
            var instead = distance.Length > 0 ? ""
                : o.Kind == ObjectiveKind.Trader ? ViewTexts.RaidDetailsAfterRaid
                : maps.Count == 0 || here is not null || s.RaidMap is { } raidMap && maps.Contains(raidMap.Id) ? ViewTexts.RaidDetailsAnywhere
                : string.Join(", ", maps.Select(m => data.Maps.GetValueOrDefault(m)?.Name).OfType<string>().Distinct());
            rows.Add(new RaidObjectiveRow(o.ObjectiveId, o.Kind, o.Text, o.Where, distance, direction, instead)
            {
                Differences = differences.Where(d => d.Objective == o.ObjectiveId).ToList(),
            });
        }
        // Placed objectives first, nearest first; the rest after them in the card's order.
        rows = rows.OrderBy(r => r.Distance.Length > 0 ? 0 : 1)
            .ThenBy(r => s.Objectives.FirstOrDefault(v => v.ObjectiveId == r.ObjectiveId)?.Distance ?? double.MaxValue).ToList();
        var bring = card.Needs.Select(n => new RaidBringRow(n.ItemId, n.PictureId, QuestCard.NeedGlyph(n.Kind), n.Text, n.Where)).ToList();
        var openIds = rows.Select(r => r.ObjectiveId).ToHashSet(StringComparer.Ordinal);
        var landmarks = QuestPictureShelf.Landmarks(_session.QuestPictureSets(data, questId), openIds);
        var shelf = _session.QuestPictureShelfOf(landmarks, inRaid: true);
        return new RaidQuestModel(questId, card.Name, card.Kind, card.TraderId, line,
            age is { } old ? ViewTexts.RaidDetailsFixAge(age: FixAge.Text(old)) : "", pinned, _session.QuestBrief(data, questId), rows, doneRows, bring,
            shelf.Sets, shelf.OfflineLine) { Eyebrow = card.Eyebrow, Story = card.Story };
    }

    // The pane in or out: it slides in from the rail's left edge over the lists (300 ms in-out) and out to it (300 ms out),
    // uncovering them (§12). The head stands alone at the rail's top while it is up.
    private void ShowRaidPane(bool up, bool motion)
    {
        if (up == _raidPaneUp)
            return;
        _raidPaneUp = up;
        LayRaidHead(up);
        ViewModel.RaidDetailsUp = up;
        var shift = QuestMotion.Shift(RaidPane);
        if (up)
        {
            RaidPane.Visibility = Visibility.Visible;
            if (motion)
            {
                shift.X = -RaidRailWidth;
                QuestMotion.Run(RaidPane, 0, null, null, 300, QuestMotion.InOut, done: () =>
                {
                    if (_raidPaneUp)
                        ViewModel.RaidListsHidden = true;
                });
            }
            else
            {
                QuestMotion.Settle(RaidPane);
                ViewModel.RaidListsHidden = true;
            }
            return;
        }
        ViewModel.RaidListsHidden = false;
        if (motion)
            QuestMotion.Run(RaidPane, -RaidRailWidth, null, null, 300, QuestMotion.Out, done: () =>
            {
                if (!_raidPaneUp)
                    RaidPane.Visibility = Visibility.Collapsed;
            });
        else
        {
            QuestMotion.Settle(RaidPane);
            RaidPane.Visibility = Visibility.Collapsed;
        }
    }

    // The raid card's head while the details are open (§8): 8 DIP from the rail's top, 14 in; the map's name and side at
    // its left, the clock at its right with Min left only; no RAID heading, hint or rule.
    private void LayRaidHead(bool up)
    {
        RaidHeadOuter.Margin = up ? new Thickness(14, 8, 14, 6) : new Thickness(16, 0, 16, 0);
        RaidEyebrow.Visibility = up ? Visibility.Collapsed : Visibility.Visible;
        RaidHint.Opacity = up ? 0 : 1;
        RaidHint.MaxHeight = up ? 0 : double.PositiveInfinity;
        // A plain band on Panel, as the visual contract draws it (build ruling, 2026-12-18), the card's Raised frame back
        // with the lists.
        RaidHead.BorderThickness = up ? new Thickness(0) : new Thickness(1, 1, 1, 0);
        RaidHead.Background = Resource(up ? "CardBrush" : "RaisedBrush");
        RaidHead.Padding = up ? new Thickness(12, 4, 12, 4) : new Thickness(14, 12, 14, 6);
        Grid.SetColumnSpan(RaidTitleRow, up ? 1 : 2);
        RaidTitleRow.VerticalAlignment = up ? VerticalAlignment.Center : VerticalAlignment.Stretch;
        Grid.SetRow(RaidClockView, up ? 0 : 1);
        Grid.SetColumn(RaidClockView, up ? 1 : 0);
        Grid.SetColumnSpan(RaidClockView, up ? 1 : 2);
        RaidClockView.Margin = up ? new Thickness(0) : new Thickness(0, 6, 0, 4);
        RaidClockView.Compact = up;
    }

    /// <summary>A picture loaded, failed or the connection went: the details showing pictures again (§10).</summary>
    private void ShowQuestPictures()
    {
        if (_snapshot is not { Data: { } data } s)
            return;
        RefreshPictures();
        _cards.Refresh(UpdateCard);
        if (_questDetails is { } details)
        {
            var quest = details.Details.Card.QuestId;
            details.ShowWiki(_session.QuestBrief(data, quest), _session.QuestPictureShelfOf(_session.QuestPictureSets(data, quest), inRaid: false));
            details.ShowSources(_session.QuestSourcesOf(data, quest));
        }
        if (_raidPaneUp)
            UpdateRaidDetails(s);
    }

#if DEVTOOLS
    /// <summary>The developer script's "raid" (docs/QUESTVIEW.md §8): the raid's quest details as the player's clicks
    /// drive them, through the code they call.</summary>
    internal string DevRaidDetails(string act, string arg, string? quest)
    {
        switch (act)
        {
            case "pin":
                if (quest is null)
                    return $"raid pin {arg}: no such quest";
                PinRaidQuest(quest, "dev");
                break;
            case "book":
                if (quest is null)
                    return $"raid book {arg}: no such quest";
                PinRaidQuest(quest, "book");
                break;
            case "tab":
                if (!int.TryParse(arg, out var n) || RaidPaneTab(n) is not { } tab)
                    return $"raid tab {arg}: no such tab";
                PinRaidQuest(tab, "tab");
                break;
            case "unpin":
                UnpinRaid("dev");
                break;
            case "close":
                CloseRaidDetails("button");
                break;
            case "esc":
                if (!EscapeRaidDetails())
                    return "raid esc: the details weren't open";
                break;
            case "open":
                ReopenRaidDetails();
                break;
            case "done":
                RaidPane.ToggleDone();
                break;
            case "picture":
                if (arg == "close")
                    ClosePictures("dev", focus: true);
                else if (!int.TryParse(arg, out var k) || !RaidPane.OpenPicture(k))
                    return $"raid picture {arg}: no such picture";
                break;
            default:
                return $"raid {act}: not known";
        }
        return $"raid {act} {arg}".TrimEnd() + $": {(_raidDetails.Open ? "open" : "closed")}, {(_raidDetails.Pinned is { } p ? "pinned " + p : "nearest")}";
    }

    private string? RaidPaneTab(int n)
    {
        if (_snapshot is not { } s)
            return null;
        var buttons = new List<string>();
        foreach (var tag in Descendants(RaidPane).OfType<Button>().Select(b => b.Tag).OfType<string>())
            buttons.Add(tag);
        return buttons.ElementAtOrDefault(n - 1);
    }
#endif

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var deeper in Descendants(child))
                yield return deeper;
        }
    }
}
