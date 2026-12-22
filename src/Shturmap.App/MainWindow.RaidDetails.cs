using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Shturmap.App.Controls;
using Shturmap.App.Rules;
using Shturmap.Core;
using Shturmap.Core.Navigation;
using Shturmap.Core.Quests;
using Shturmap.Core.Raid;
using Shturmap.Data.TarkovDev;
using Shturmap.Session;

namespace Shturmap.App;

// A raid's two sides (docs/QUESTVIEW.md §8; owner, 2026-12-22): the rail is the raid's lists, always, and the quest stands in
// the pane at the right (MainWindow.Pane), following NEXT or held on the one clicked, with distances in place of planning's
// questions. Which quest is Session.RaidDetails' choice; this gathers what it needs and draws it.
public sealed partial class MainWindow
{
    private readonly RaidDetails _raidDetails = new();

    // The raid's pane as it stands (RaidDetails.View); closed out of a raid.
    private RaidPaneView _raidPane = new(false, null, false, null, true, false);

    // The raid's lifetime as the pane saw it last: its phase and its map, for a transit.
    private RaidPhase _raidDetailsPhase = RaidPhase.Menu;
    private string? _raidDetailsMap;

    // What NEXT names now (DecideRaidNext), or null.
    private ObjectiveView? _raidNext;

    /// <summary>A PMC's raid loads or runs: then a click on a quest shows it; a Scav's has no pane (§8).</summary>
    private bool RaidShowsQuests => ViewModel is { InRaid: true, ScavRaid: false } && _snapshot is { Data: not null };

    // The quests of the raid's lists in their order: ties of the raid's first choice go by it.
    private Dictionary<string, int> RaidListOrder() =>
        ViewModel.RaidPicks.Concat(ViewModel.RaidComplete).Concat(ViewModel.RaidProgress).Select((q, i) => (q.QuestId, i))
            .ToDictionary(p => p.QuestId, p => p.i, StringComparer.Ordinal);

    private RaidPaneFacts RaidFacts(SessionSnapshot s)
    {
        var open = OpenObjectives(s);
        var here = open.Where(o => o.Kind != ObjectiveKind.Trader).Select(o => o.QuestId).ToHashSet(StringComparer.Ordinal);
        var marks = s.PickSlots.Keys.Where(q => s.Data?.Tasks.ContainsKey(q) == true).ToList();
        return new RaidPaneFacts(RaidShowsQuests, _paneState.Open, s.RaidFix is not null, marks.FirstOrDefault(here.Contains), marks.FirstOrDefault());
    }

    /// <summary>The raid's pane again: from each snapshot, and after a click changed what it shows.</summary>
    private void UpdateRaidDetails(SessionSnapshot? s)
    {
        if (s is null)
            return;
        var was = _raidPane;
        _raidPane = _raidDetails.View(RaidFacts(s));
        if (ViewModel.InRaid && _raidPane.Quest != was.Quest)
            _paneSteps.Clear();
        ShowPlanPane(s, QuestsMotion);
        CheckPictures("raid");
        // NEXT named another quest while the pane follows: noted, and a polite word to a screen reader, not at
        // every distance.
        if (was is { Up: true, Held: false, Quest: not null } && _raidPane is { Up: true, Held: false, Quest: { } now } && now != was.Quest && s.Data is { } data)
        {
            Study.Ui("pane.next", ("quest", now));
            (FrameworkElementAutomationPeer.FromElement(PlanQuestPane) ?? FrameworkElementAutomationPeer.CreatePeerForElement(PlanQuestPane))
                ?.RaiseNotificationEvent(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.MostRecent,
                    ViewTexts.RaidDetailsHandoff(quest: PaneName(data, now)), "raid-details-handoff");
        }
    }

    /// <summary>A quest clicked in a raid (§8, *A click holds*): shown, and it stays.</summary>
    private void ShowInRaid(string quest, string from)
    {
        if (!RaidShowsQuests || _snapshot is not { Data: { } data } s || !data.Tasks.ContainsKey(quest) || _raidPane is { Up: true, Held: true } && _raidPane.Quest == quest)
            return;
        Study.Ui("pane.show", ("quest", quest), ("from", from), ("view", "raid"));
        AppLog.Info($"Quest details: {quest} held in the raid ({from})");
        _cards.CloseAll();
        _raidDetails.Show(quest);
        _paneState.Reopen(data.Tasks.ContainsKey);
        UpdateRaidDetails(s);
    }

    /// <summary>Something of the quest shown opened, a step or its pictures: it stays, so that doesn't change under the player
    /// (§8).</summary>
    private void HoldRaidQuest()
    {
        if (ViewModel.InRaid && _raidPane is { Up: true, Held: false, Quest: { } quest })
        {
            _raidDetails.Show(quest);
            UpdateRaidDetails(_snapshot);
        }
    }

    /// <summary>The <c>Next</c> tab: the pane follows NEXT again.</summary>
    private void FollowNext(string how)
    {
        if (!RaidShowsQuests)
            return;
        Study.Ui("pane.follow", ("quest", _raidPane.Follows), ("how", how));
        AppLog.Info($"Quest details: follows NEXT ({how})");
        _cards.CloseAll();
        _raidDetails.Follow();
        _paneSteps.Clear();
        UpdateRaidDetails(_snapshot);
    }

    /// <summary>
    /// What NEXT names, decided from the snapshot (§8, *What NEXT is*; owner, 2026-12-22), for its row, the guide line on
    /// the map and the pane; first the raid's lifetime: a new raid starts afresh, a transit keeps what is held, the end
    /// clears it all. The raid's lists stand by then: their order breaks a tie.
    /// </summary>
    private void DecideRaidNext(SessionSnapshot s)
    {
        var phase = s.Raid.Phase;
        if ((phase == RaidPhase.Menu) != (_raidDetailsPhase == RaidPhase.Menu))
        {
            _raidDetails.End();
            _nearestTick.End();
            _paneSteps.Clear();
        }
        // A transit without a raid's end: NEXT is chosen afresh on the new map (§8).
        if (phase != RaidPhase.Menu && s.RaidMap?.Id is { } map && _raidDetailsMap is { } before && before != map)
            _raidDetails.Transit();
        _raidDetailsPhase = phase;
        _raidDetailsMap = phase == RaidPhase.Menu ? null : s.RaidMap?.Id ?? _raidDetailsMap;
        _raidNext = null;
        ViewModel.RaidNoneLeft = false;
        // A Scav has no PMC quests.
        if (phase != RaidPhase.InRaid || ViewModel.ScavRaid)
            return;
        var open = OpenObjectives(s);
        var order = RaidListOrder();
        var candidates = s.RaidFix is null ? [] : open.GroupBy(o => o.QuestId, StringComparer.Ordinal).SelectMany(RaidRows.ToDo).Where(o => o.HasPlace && o.Distance is not null)
            .Select(o => new RaidCandidate(o.QuestId, o.ObjectiveId, o.Distance!.Value, order.GetValueOrDefault(o.QuestId, int.MaxValue),
                ObjectiveOrder(s.Data, o.QuestId, o.ObjectiveId)))
            .ToList();
        if (_raidDetails.Decide(candidates, s.Picks) is { } next)
            _raidNext = open.First(o => o.QuestId == next.Quest && o.ObjectiveId == next.Objective);
        ViewModel.RaidNoneLeft = s is { RaidFix: not null, Data: not null } && _raidNext is null;
    }

    private static List<ObjectiveView> OpenObjectives(SessionSnapshot s) => s.Objectives.Where(o => !o.Done && QuestActive(s, o.QuestId)).ToList();

    private static bool QuestActive(SessionSnapshot s, string quest) =>
        s.Quests.TryGetValue(quest, out var status) && status.CanBeWorkedOn;

    private static int ObjectiveOrder(GameData? data, string quest, string objective) =>
        data?.Tasks.GetValueOrDefault(quest)?.Objectives?.FindIndex(o => o.Id == objective) is { } i and >= 0 ? i : int.MaxValue;

    /// <summary>What a raid adds to a quest in the pane (§8, *The quest's contents in a raid*): each objective's distance and
    /// direction from the last fix, or why it has none, in the order of <see cref="RaidRows.Order"/>.</summary>
    private static PaneRaid RaidOf(SessionSnapshot s, GameData data, string quest, IReadOnlyList<CardObjective> objectives)
    {
        var age = s.RaidFix is { } fix ? FixAge.Of(fix.At, DateTime.Now) : (TimeSpan?)null;
        var fresh = age < FreshFix;
        var rows = objectives.Where(o => !o.Done).Select(o => (Card: o, Here: s.Objectives.FirstOrDefault(v => v.QuestId == quest && v.ObjectiveId == o.ObjectiveId))).ToList();
        PaneReadout Readout(CardObjective card, ObjectiveView? here)
        {
            var takes = here?.Needs ?? card.With;
            if (here is { HasPlace: true, Distance: { } d })
            {
                var direction = fresh && here.Direction is { } r ? Bearing.Describe(r) : here.MapBearing is { } b ? Bearing.Compass(b) : "";
                return new PaneReadout(Distance(d), WithHeight(direction, here.HeightDifference), "", takes, here.NeedKey) { Way = direction };
            }
            // With no place on this map: hand-overs after the raid, this map's kills anywhere, what has its spot on it, another map by its
            // name. One with a place says nothing until there is a position.
            var task = data.Tasks.GetValueOrDefault(quest);
            var objective = task?.Objectives?.FirstOrDefault(t => t.Id == card.ObjectiveId);
            var instead = task is null || here is { HasPlace: true } ? "" : Shturmap.Session.RaidDetails.Instead(task, objective, card.Kind, here is not null, s.RaidMap?.Id) switch
            {
                RaidInstead.AfterRaid => ViewTexts.RaidDetailsAfterRaid,
                RaidInstead.Anywhere => ViewTexts.RaidDetailsAnywhere,
                RaidInstead.OnThisMap => ViewTexts.RaidDetailsOnThisMap,
                RaidInstead.OtherMaps => string.Join(", ", (objective?.Maps ?? []).Select(m => data.Maps.GetValueOrDefault(m)?.Name).OfType<string>().Distinct()),
                _ => "",
            };
            return new PaneReadout("", "", instead, takes, here?.NeedKey);
        }
        return new PaneRaid(
            rows.DistinctBy(r => r.Card.ObjectiveId).ToDictionary(r => r.Card.ObjectiveId, r => Readout(r.Card, r.Here), StringComparer.Ordinal),
            rows.OrderBy(r => RaidRows.Order(r.Here)).Select(r => r.Card.ObjectiveId).ToList(),
            PositionAge(age));
    }

    // The raid's map with its variants (Factory by day and by night); empty where the data doesn't know it.
    private static IReadOnlySet<string> RaidMapIds(SessionSnapshot s, GameData data) =>
        s.RaidMap is { } map ? data.MapIdsSharing(map.NormalizedName) : new HashSet<string>();

    private static string PositionAge(TimeSpan? age) => age is { } old ? ViewTexts.RaidDetailsFixAge(age: FixAge.Text(old)) : "";

    // A direction with how much higher or lower its place is.
    private static string WithHeight(string direction, double? height) => height is not { } h ? direction
        : direction + (direction.Length > 0 ? " · " : "") + (h > 0 ? AppTexts.HeightUp(metres: Math.Abs(h).ToString("0", UiLanguage.Culture))
            : AppTexts.HeightDown(metres: Math.Abs(h).ToString("0", UiLanguage.Culture)));

    // The line under the pane's tabs in a raid (§8): whether it follows NEXT or stays; none out of one.
    private PaneLine? RaidLine()
    {
        // With nothing left to go to it says nothing: the Next tab does.
        if (!ViewModel.InRaid || _raidPane is { Held: false, Waiting: false, Follows: null })
            return null;
        var keys = HintOf(HotkeyAction.Previous) is { } previous && HintOf(HotkeyAction.Next) is { } next ? ViewTexts.RaidDetailsHotkeys(previous: previous, next: next) : null;
        return _raidPane.Held ? new PaneLine(true, ViewTexts.PaneHolds, ViewTexts.PaneHoldsNote, keys)
            : _raidPane.Waiting ? new PaneLine(false, ViewTexts.RaidDetailsWaiting, "", keys)
            : new PaneLine(false, ViewTexts.PaneFollows, _raidDetails.ByMarks ? ViewTexts.PaneFollowsMarked : ViewTexts.PaneFollowsNearest,
                keys is null ? ViewTexts.PaneFollowsTip : ViewTexts.PaneFollowsTip + "\n" + keys);
    }

    // ---- the raid's rail ----

    // Below this room for the lists, about three rows, NEXT and EXIT scroll with them (docs/QUESTVIEW.md §1, *Content fit*).
    private const double RaidListLeast = 150;

    /// <summary>The rail for a raid or for the menus: in a raid the MAP list stands at the foot of what scrolls (§8).</summary>
    private void LayRail()
    {
        var raid = ViewModel.InRaid;
        Move(PlanMapPart, raid ? RailTop : RaidMapHost, raid ? RaidMapHost : RailTop);
        RailTop.Margin = raid ? new Thickness(0) : new Thickness(16, 4, 16, 0);
        FitRaidRail();
    }

    private void FitRaidRail()
    {
        if (!ViewModel.InRaid || Rail.ActualHeight < 1)
            return;
        var scrolls = Rail.ActualHeight - RaidHeadOuter.ActualHeight - RaidGlance.ActualHeight < RaidListLeast;
        Move(RaidGlance, scrolls ? RaidFixed : RaidGlanceHost, scrolls ? RaidGlanceHost : RaidFixed);
    }

    // By the panels' own children: before the window is first laid out a part's Parent is null.
    private static void Move(FrameworkElement part, Panel from, Panel to)
    {
        if (to.Children.Contains(part))
            return;
        from.Children.Remove(part);
        to.Children.Add(part);
    }

    /// <summary>A picture loaded, failed or the connection went: the details showing pictures again (§10).</summary>
    private void ShowQuestPictures()
    {
        if (_snapshot is not { Data: { } data })
            return;
        RefreshPictures();
        _cards.Refresh(UpdateCard);
        if (_questDetails is { } details)
        {
            var quest = details.Details.Card.QuestId;
            details.ShowWiki(_session.QuestBrief(data, quest), _session.QuestPictureShelfOf(_session.QuestPictureSets(data, quest), ViewModel.InRaid));
            details.ShowSources(PaneSources(data, quest));
        }
    }

#if DEVTOOLS
    // How far the raid's clock is moved for a still ("raid left").
    private TimeSpan _devClock;

    /// <summary>The developer script's "raid" (docs/QUESTVIEW.md §8): the raid's pane as the player's clicks drive it.</summary>
    internal string DevRaidDetails(string act, string arg, string? quest)
    {
        switch (act)
        {
            case "show":
                if (quest is null)
                    return $"raid show {arg}: no such quest";
                ShowInRaid(quest, "dev");
                break;
            case "next":
                FollowNext("dev");
                break;
            case "close":
                ClosePane("dev");
                break;
            case "open":
                OpenPane("dev");
                break;
            case "done":
                _questDetails?.ToggleDone();
                break;
            case "more":
                _questDetails?.ToggleMore();
                break;
            case "maps":
                _questDetails?.ToggleOtherMaps();
                break;
            case "picture":
                if (arg == "close")
                    ClosePictures("dev", focus: true);
                else if (!int.TryParse(arg, out var k) || _questDetails?.OpenPicture(k) != true)
                    return $"raid picture {arg}: no such picture";
                break;
            case "rail":
                RailScroll.UpdateLayout();
                RailScroll.ChangeView(null, arg == "end" ? RailScroll.ScrollableHeight : 0, null, disableAnimation: true);
                break;
            case "left":
                if (_snapshot is { Raid.RaidStartedAt: { } began, RaidInfo.RaidMinutes: > 0 } s)
                {
                    _devClock = began.AddMinutes(s.RaidInfo.RaidMinutes - int.Parse(arg, System.Globalization.CultureInfo.InvariantCulture)).AddSeconds(30) - DateTime.Now;
                    UpdateClockTexts();
                }
                break;
            default:
                return $"raid {act}: not known";
        }
        return $"raid {act} {arg}".TrimEnd() + $": {(_raidPane.Up ? "open" : "closed")}, {(_raidPane.Held ? "held on" : "follows NEXT,")} {_raidPane.Quest ?? "no quest"}";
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
