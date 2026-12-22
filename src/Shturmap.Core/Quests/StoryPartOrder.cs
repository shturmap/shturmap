namespace Shturmap.Core.Quests;

/// <summary>Story parts in play order: the chapter's unlock chain first, roots reached from outside it last.
/// Equally available parts keep their supplied order (owner, 2026-12-20).</summary>
public static class StoryPartOrder
{
    /// <summary>The same with the parts only the wiki tells of after all of the game's, which so keep their numbers.</summary>
    public static IReadOnlyList<string> Order(string chapter, IReadOnlyList<string> parts, Func<string, IEnumerable<string>> needs, Func<string, bool> fromWiki) =>
        [.. Order(chapter, parts.Where(p => !fromWiki(p)), needs), .. Order(chapter, parts.Where(fromWiki), needs)];

    public static IReadOnlyList<string> Order(string chapter, IEnumerable<string> parts, Func<string, IEnumerable<string>> needs)
    {
        var remaining = parts.Distinct(StringComparer.Ordinal).ToList();
        var ids = remaining.ToHashSet(StringComparer.Ordinal);
        var before = remaining.ToDictionary(id => id, id => needs(id).Where(n => n != chapter).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);
        var main = remaining.Where(id => before[id].Count == 0).ToHashSet(StringComparer.Ordinal);
        // Parts following a main root belong to that line even if they also need an outside quest.
        while (true)
        {
            var next = remaining.Where(id => !main.Contains(id) && before[id].Any(main.Contains)).ToList();
            if (next.Count == 0)
                break;
            main.UnionWith(next);
        }
        var ordered = new List<string>();
        while (remaining.Count > 0)
        {
            var ready = remaining.Where(id => !before[id].Any(ids.Contains)).ToList();
            // A malformed cycle keeps the data's order instead of losing parts.
            var take = ready.FirstOrDefault(main.Contains) ?? ready.FirstOrDefault() ?? remaining[0];
            ordered.Add(take);
            remaining.Remove(take);
            ids.Remove(take);
        }
        return ordered;
    }
}
