using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Screenshots;

namespace Shturmap.Session;

/// <summary>What stands against closing an ending (docs/QUESTVIEW.md §21, <i>What is known of the player's way</i>).</summary>
public enum StoryConflict
{
    None,

    /// <summary>The screenshots show parts of different endings: they close none.</summary>
    Screenshots,

    /// <summary>The log shows a trader's quest done that closes the only ending the screenshots leave.</summary>
    Log,
}

/// <summary>What is known of the player's way through a story chapter with endings.</summary>
/// <param name="Open">The endings still open.</param>
/// <param name="Answers">The side of each decision known as taken.</param>
public sealed record StoryKnown(IReadOnlySet<string> Open, IReadOnlyDictionary<string, string> Answers, StoryConflict Conflict);

/// <summary>
/// Which endings of a story chapter the player's own story screenshots leave open, and the log where it names a trader's
/// quest that closes one (docs/QUESTVIEW.md §19, <i>The endings</i>, and §21). A part's state counts only where a line of
/// it was read on the screen, never one worked out from other parts.
/// </summary>
public static class StoryWays
{
    /// <summary>The endings still open, all of them without anything that proves one closed and where the readings contradict
    /// each other, and the decisions known as made.</summary>
    /// <param name="quests">The quests' states: a trader quest's come from the log alone.</param>
    public static StoryKnown Known(GameData data, StoryEndings story, IReadOnlyDictionary<string, StoryRecord> records, IReadOnlyDictionary<string, QuestStatus> quests)
    {
        var all = story.Endings.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        var open = all.ToHashSet(StringComparer.Ordinal);
        var taken = story.Forks.ToDictionary(f => f.Id, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        var ways = story.Parts.Where(p => !p.Unsure).ToDictionary(p => p.Part, p => p.Endings.ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);
        var lines = new Dictionary<string, ILookup<string, string>>(StringComparer.Ordinal);

        // The parts of the chapter that say the words of one of this part's lines read in the state, itself among them.
        IEnumerable<List<string>> Read(string part, params StoryPartState[] states)
        {
            if (QuestFacts.Of(data).ChapterOf.GetValueOrDefault(part) is not { } chapter || records.GetValueOrDefault(chapter) is not { } record
                || !record.Parts.TryGetValue(part, out var state) || !states.Contains(state))
                return [];
            if (!lines.TryGetValue(chapter, out var said))
                lines[chapter] = said = QuestFacts.Of(data).Chapters[chapter].SelectMany(p => (data.Tasks[p].Objectives ?? []).Select(o => (Part: p, Key: Key(o))))
                    .Where(x => x.Key.Length > 0).ToLookup(x => x.Key, x => x.Part, StringComparer.Ordinal);
            return (data.Tasks[part].Objectives ?? []).Where(o => Key(o).Length > 0 && record.ObjectiveWords.ContainsKey(o.Id)).Select(o => said[Key(o)].Distinct().ToList());
        }

        foreach (var (part, endings) in ways)
        {
            // Words another part says too count where that part lies on the same ways.
            if (Read(part, StoryPartState.Active, StoryPartState.Done).Any(same => same.All(p => ways.GetValueOrDefault(p)?.SetEquals(endings) == true)))
                open.IntersectWith(endings);
        }
        foreach (var fork in story.Forks)
            foreach (var side in fork.Sides.Where(s => s.When.Any(w => Read(w.Quest, w.State == "failed" ? StoryPartState.Failed : StoryPartState.Done).Any(same => same.Count == 1))))
            {
                open.IntersectWith(side.Endings);
                taken[fork.Id].Add(side.Id);
            }
        // A part that lies on one answer alone shows it given, where every part of the same words does.
        var on = story.Parts.ToDictionary(p => p.Part, p => p.On, StringComparer.Ordinal);
        foreach (var part in story.Parts)
            foreach (var (fork, side) in part.On)
                if (Read(part.Part, StoryPartState.Active, StoryPartState.Done, StoryPartState.Failed).Any(same => same.All(p => on.GetValueOrDefault(p)?.GetValueOrDefault(fork) == side)))
                    taken[fork].Add(side);
        var conflict = open.Count == 0 ? StoryConflict.Screenshots : StoryConflict.None;
        // A decision every ending left goes through one way: a later part was read then. Two trader quests can come at any
        // time, so there only the part that waits for one of them shows it, or the last raid behind that part.
        foreach (var fork in story.Forks.Where(f => conflict == StoryConflict.None && !IsPrice(f)))
        {
            var needed = open.ToList();
            if (story.Words?.Forks.GetValueOrDefault(fork.Id) is { AnyTime: true } any)
                needed = Read(any.Part, StoryPartState.Done).Any()
                    || story.Endings.Any(e => open.SetEquals([e.Id]) && story.Parts.Any(p => p.Part == any.Part && p.Endings.Contains(e.Id)) && Read(e.Last, StoryPartState.Active, StoryPartState.Done).Any())
                    ? story.Parts.Where(p => p.Part == any.Part).SelectMany(p => p.Endings).ToList() : [];
            if (needed.Count > 0 && fork.Sides.Where(s => needed.All(s.Endings.Contains)).ToList() is [var only])
                taken[fork.Id].Add(only.Id);
        }

        // Traders' quests, whose states the log gives: one done closes what its side closes (owner, 2026-12-22).
        var left = open.ToHashSet(StringComparer.Ordinal);
        foreach (var fork in story.Forks)
            foreach (var side in fork.Sides.Where(s => s.When.Any(w => !QuestFacts.Of(data).ChapterOf.ContainsKey(w.Quest)
                && quests.GetValueOrDefault(w.Quest)?.State == (w.State == "failed" ? QuestState.Failed : QuestState.Completed))))
            {
                left.IntersectWith(side.Endings);
                taken[fork.Id].Add(side.Id);
            }
        if (conflict == StoryConflict.Screenshots)
            left = all;
        else if (left.Count == 0)
            (left, conflict) = (all, StoryConflict.Log);
        // Two answers to one decision are none; with nothing closed, no answer that closes something stands.
        return new StoryKnown(left, story.Forks.Where(f => taken[f.Id].Count == 1 && (conflict == StoryConflict.None || IsPrice(f)))
            .ToDictionary(f => f.Id, f => taken[f.Id].Single(), StringComparer.Ordinal), conflict);

        // It closes no ending.
        bool IsPrice(StoryFork fork) => fork.Sides.All(s => all.IsSubsetOf(s.Endings));
    }

    /// <summary>The parts only closed endings need, each with its items an ending still open may take all the same.</summary>
    public static IReadOnlyDictionary<string, IReadOnlySet<string>> Closed(GameData data, IReadOnlyDictionary<string, StoryRecord> records,
        IReadOnlyDictionary<string, QuestStatus> quests)
    {
        var closed = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
        foreach (var story in data.QuestCorrections?.StoryEndings ?? [])
        {
            var open = Known(data, story, records, quests).Open;
            var still = story.Endings.Where(e => open.Contains(e.Id)).SelectMany(e => e.MayNeed).ToHashSet(StringComparer.Ordinal);
            foreach (var part in story.Parts.Where(p => !p.Endings.Any(open.Contains)))
                closed[part.Part] = still;
        }
        return closed;
    }

    private static string Key(ApiObjective objective) => string.Join(' ', objective.WordHashes ?? []);
}
