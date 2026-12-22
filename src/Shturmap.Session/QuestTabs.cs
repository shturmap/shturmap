namespace Shturmap.Session;

/// <summary>What a tab says under its quest's name: nothing for a marked quest, else why it has no mark; <c>Next</c>
/// with nothing left to go to says so.</summary>
public enum QuestTabWord
{
    None,
    NotMarked,
    Done,
    NoPlace,
}

/// <summary>One tab of the quest pane.</summary>
/// <param name="Slot">Its mark's colour (<see cref="QuestPicks.Slots"/>); null for a quest that isn't marked.</param>
/// <param name="Shown">Whether the pane shows this quest.</param>
/// <param name="Next">In a raid, the tab that follows NEXT: <paramref name="QuestId"/> is the quest it leads to now, empty
/// where there is none.</param>
public sealed record QuestTab(string QuestId, int? Slot, bool Shown, QuestTabWord Word = QuestTabWord.None, bool Next = false);

/// <summary>
/// The tabs at the top of the quest pane (docs/QUESTVIEW.md §15, *The tabs*; owner, 2026-12-22): one per marked quest of
/// the map, in the order they were marked; last, the quest shown where it isn't marked, which goes as another is shown.
/// </summary>
public static class QuestTabs
{
    /// <param name="marks">The map's marks in marking order, each with its colour.</param>
    /// <param name="shown">The quest the pane shows, or null.</param>
    /// <param name="done">Whether the shown quest is done.</param>
    /// <param name="quests">In the quest view: marks belong to a map and that view has none, so it has no tabs.</param>
    public static IReadOnlyList<QuestTab> Of(IEnumerable<KeyValuePair<string, int>> marks, string? shown, bool done, bool quests = false)
    {
        if (quests)
            return [];
        var tabs = marks.Select(m => new QuestTab(m.Key, m.Value, m.Key == shown)).ToList();
        if (shown is not null && !tabs.Any(t => t.Shown))
            tabs.Add(new QuestTab(shown, null, true, done ? QuestTabWord.Done : QuestTabWord.NotMarked));
        return tabs;
    }

    /// <summary>A raid's tabs (§8): <c>Next</c> first, shown while the pane follows; then as in Plan, the held quest's tab
    /// shown.</summary>
    /// <param name="done">Whether the held quest is done.</param>
    public static IReadOnlyList<QuestTab> InRaid(IReadOnlyList<KeyValuePair<string, int>> marks, RaidPaneView pane, bool done) =>
    [
        new QuestTab(pane.Follows ?? "", pane.Follows is { } quest ? marks.Where(m => m.Key == quest).Select(m => (int?)m.Value).FirstOrDefault() : null,
            !pane.Held, pane is { Follows: null, Waiting: false } ? QuestTabWord.NoPlace : QuestTabWord.None, Next: true),
        .. Of(marks, pane.Held ? pane.Quest : null, done),
    ];

    /// <summary>The tab before or after the one shown, round at the ends; null where there is no other.</summary>
    public static QuestTab? Step(IReadOnlyList<QuestTab> tabs, bool forward)
    {
        var at = tabs.ToList().FindIndex(t => t.Shown);
        if (tabs.Count == 0 || at >= 0 && tabs.Count == 1)
            return null;
        return at < 0 ? (forward ? tabs[0] : tabs[^1]) : tabs[(at + (forward ? 1 : -1) + tabs.Count) % tabs.Count];
    }

    /// <summary>What Quest details opens while the pane is closed (§15): the quest shown last, else the first marked one
    /// on the map; null where there is nothing to show.</summary>
    public static string? ToOpen(string? last, IEnumerable<KeyValuePair<string, int>> marks) =>
        last ?? marks.Select(m => m.Key).FirstOrDefault();
}
