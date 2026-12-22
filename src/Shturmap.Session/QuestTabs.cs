namespace Shturmap.Session;

/// <summary>What a tab says under its quest's name: nothing for a marked quest, else why it has no mark.</summary>
public enum QuestTabWord
{
    None,
    NotMarked,
    Done,
}

/// <summary>One tab of the quest pane.</summary>
/// <param name="Slot">Its mark's colour (<see cref="QuestPicks.Slots"/>); null for a quest that isn't marked.</param>
/// <param name="Shown">Whether the pane shows this quest.</param>
public sealed record QuestTab(string QuestId, int? Slot, bool Shown, QuestTabWord Word = QuestTabWord.None);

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

    /// <summary>What Quest details opens while the pane is closed (§15): the quest shown last, else the first marked one
    /// on the map; null where there is nothing to show.</summary>
    public static string? ToOpen(string? last, IEnumerable<KeyValuePair<string, int>> marks) =>
        last ?? marks.Select(m => m.Key).FirstOrDefault();
}
