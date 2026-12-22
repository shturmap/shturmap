using Shturmap.Data.TarkovDev;
using Shturmap.Game.Screenshots;

namespace Shturmap.Session;

/// <summary>
/// Which endings of a story chapter the player's own story screenshots leave open (docs/QUESTVIEW.md §19, <i>The
/// endings</i>). A state counts only where a line of the part was read on the screen, never one worked out from other parts.
/// </summary>
public static class StoryWays
{
    /// <summary>The ids of the endings still open: all of them without a reading that proves one closed, and where the
    /// readings contradict each other.</summary>
    public static IReadOnlySet<string> Open(GameData data, StoryEndings story, IReadOnlyDictionary<string, StoryRecord> records)
    {
        var all = story.Endings.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        var open = all.ToHashSet(StringComparer.Ordinal);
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
        foreach (var side in story.Forks.SelectMany(f => f.Sides))
        {
            if (side.When.Any(w => Read(w.Quest, w.State == "failed" ? StoryPartState.Failed : StoryPartState.Done).Any(same => same.Count == 1)))
                open.IntersectWith(side.Endings);
        }
        return open.Count == 0 ? all : open;
    }

    /// <summary>The parts only closed endings need, each with its items an ending still open may take all the same.</summary>
    public static IReadOnlyDictionary<string, IReadOnlySet<string>> Closed(GameData data, IReadOnlyDictionary<string, StoryRecord> records)
    {
        var closed = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
        foreach (var story in data.QuestCorrections?.StoryEndings ?? [])
        {
            var open = Open(data, story, records);
            var still = story.Endings.Where(e => open.Contains(e.Id)).SelectMany(e => e.MayNeed).ToHashSet(StringComparer.Ordinal);
            foreach (var part in story.Parts.Where(p => !p.Endings.Any(open.Contains)))
                closed[part.Part] = still;
        }
        return closed;
    }

    private static string Key(ApiObjective objective) => string.Join(' ', objective.WordHashes ?? []);
}
