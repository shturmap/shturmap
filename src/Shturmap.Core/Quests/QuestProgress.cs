using Shturmap.Core.Logs;

namespace Shturmap.Core.Quests;

public enum QuestState
{
    NotStarted,
    Active,
    Completed,
    Failed,
}

/// <summary>
/// Where an observation came from. Of the stored ones only Log is used: quest states come from the game's log alone, and
/// the story parts read as done from the player's screenshots (StoryScreenshot, never stored). TasksScan,
/// Manual and Import rows from earlier versions may still be in a database and are ignored (docs/DESIGN.md §8,
/// "Quest progress"; the owner declined editing quests by hand on 2026-10-04).
/// </summary>
public enum ObservationSource
{
    Log,
    TasksScan,
    Manual,
    Import,

    /// <summary>A story part read as done from the player's screenshot of the game's story chapter screen (docs/QUESTVIEW.md
    /// §19): never stored with the log's observations, only handed to <see cref="QuestProgress.Resolve"/> beside them, so
    /// a part counts as done once read done.</summary>
    StoryScreenshot,
}

/// <summary>Something Shturmap learned about a quest, with where and when it learned it.</summary>
/// <param name="Evidence">What it came from (a notification id, a screenshot name, …); also used to avoid storing it twice.</param>
public sealed record QuestObservation(GameMode Mode, string QuestId, QuestState State, ObservationSource Source, DateTime At, string Evidence)
{
    /// <summary>The day the running PvP season began (Season 2, game 1.4.0.0): to be moved on with every new season.</summary>
    public static readonly DateTime SeasonBegan = new(2026, 12, 26);

    /// <summary>Whether it still holds: a season starts a new character, so what a Seasonal quest did in the season
    /// before says nothing about this one.</summary>
    public bool StillHolds => Mode != GameMode.Seasonal || At >= SeasonBegan;
}

/// <param name="ImpliedBy">Set when the state was inferred: the name of a later quest that requires this one.</param>
public sealed record QuestStatus(string QuestId, QuestState State, ObservationSource? Source, DateTime? At, string? ImpliedBy = null)
{
    public bool IsImplied => ImpliedBy is not null;

    /// <summary>The number of the chapter's part this story part waits for (docs/QUESTVIEW.md §19): listed with the active
    /// quests, but no work yet. Told anew each time the states are resolved, never stored.</summary>
    public int? WaitsForPart { get; init; }

    /// <summary>Active with work to do now: what plans, counts, NEXT and Bring go by.</summary>
    public bool CanBeWorkedOn => State == QuestState.Active && WaitsForPart is null;
}

/// <summary>A quest's prerequisite: which quest, and which states of it satisfy the requirement.</summary>
public sealed record QuestRequirement(string QuestId, IReadOnlyList<string> States);

public static class QuestProgress
{
    public static QuestState FromLog(QuestLogStatus status) => status switch
    {
        QuestLogStatus.Started => QuestState.Active,
        QuestLogStatus.Completed => QuestState.Completed,
        _ => QuestState.Failed,
    };

    /// <summary>
    /// Current state per quest. The newest observation wins; and once the log has seen a quest completed or failed,
    /// only a later log event can make it active again (rows of other sources, which the session no longer passes in,
    /// could never reopen it). Quests nobody observed are marked
    /// completed when an active or completed quest strictly requires them; that is inferred, not stored.
    /// </summary>
    /// <param name="requirements">Prerequisites of a quest; only those requiring "complete" alone are used for inference.</param>
    /// <param name="name">Quest name for the "implied by" note.</param>
    public static Dictionary<string, QuestStatus> Resolve(
        IEnumerable<QuestObservation> observations,
        Func<string, IEnumerable<QuestRequirement>> requirements,
        Func<string, string> name)
    {
        var result = new Dictionary<string, QuestStatus>(StringComparer.Ordinal);
        foreach (var o in observations.OrderBy(o => o.At).ThenBy(o => o.Source))
        {
            // The game's log is the only witness of a hand-in. An import (dated by its file, not by the quest) or
            // a misread scan must not reopen a quest the log saw completed or failed; only a later log event can.
            if (o.Source is ObservationSource.Import or ObservationSource.TasksScan && o.State == QuestState.Active &&
                result.GetValueOrDefault(o.QuestId) is { Source: ObservationSource.Log, State: QuestState.Completed or QuestState.Failed })
                continue;
            result[o.QuestId] = new QuestStatus(o.QuestId, o.State, o.Source, o.At);
        }

        var queue = new Queue<string>(result.Values.Where(s => s.State is QuestState.Active or QuestState.Completed).Select(s => s.QuestId));
        while (queue.Count > 0)
        {
            var questId = queue.Dequeue();
            foreach (var requirement in requirements(questId))
            {
                var strict = requirement.States.Count > 0 &&
                             requirement.States.All(s => s.Equals("complete", StringComparison.OrdinalIgnoreCase));
                if (!strict || result.ContainsKey(requirement.QuestId))
                    continue;
                result[requirement.QuestId] = new QuestStatus(requirement.QuestId, QuestState.Completed, null, null, name(questId));
                queue.Enqueue(requirement.QuestId);
            }
        }
        return result;
    }
}
