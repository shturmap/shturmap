using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Cli.QuestRun;

/// <summary>
/// A story chapter's endings and forks in the corrections file (<c>storyEndings</c>; docs/QUESTVIEW.md §19, <i>The
/// endings</i>): read by hand from the wiki's pages, checked against the file's parts, watched for changed pages.
/// </summary>
internal static class QuestRunStoryEndings
{
    /// <summary>What is wrong with a chapter's endings to add, or null: every part they name is in the file, and the way is
    /// said for every part of the chapter.</summary>
    public static string? Problem(JsonObject endings, IReadOnlyList<JsonObject> quests)
    {
        var story = StoryEndings.Read(endings, null);
        if (quests.All(q => Text(q, "id") != story.Chapter || q["steps"] is null))
            return "no such chapter";
        if (endings.Any(f => f.Key is not ("chapter" or "wiki" or "sources" or "endings" or "forks" or "parts" or "kinds" or "words")))
            return "unknown field in the endings";
        var parts = Parts(quests, story.Chapter);
        if (story.Parts.Select(p => p.Part).Concat(story.Parts.SelectMany(p => p.After)).Concat(story.Endings.Select(e => e.Last)).FirstOrDefault(p => !parts.Contains(p)) is { } unknown)
            return $"{unknown} is no part of the chapter";
        if (story.Parts.GroupBy(p => p.Part).FirstOrDefault(g => g.Count() > 1) is { } twice)
            return $"part {twice.Key} is given twice";
        if (Unplaced([endings], quests) is [var first, ..])
            return $"part {first} has no endings";
        return endings["words"] is { } words ? WordsProblem(words, endings, story, quests) : null;
    }

    // What is wrong with the endings' words (docs/QUESTVIEW.md §21): the app would show the chapter without them.
    private static string? WordsProblem(JsonNode words, JsonObject endings, StoryEndings story, IReadOnlyList<JsonObject> quests)
    {
        StoryWords read;
        try
        {
            read = StoryWords.Read(words, story, null, story.Parts.Select(p => p.Part).ToHashSet(StringComparer.Ordinal));
        }
        catch (JsonException e)
        {
            return e.Message;
        }
        var known = quests.Select(q => Text(q, "id")!).ToHashSet(StringComparer.Ordinal);
        if (read.Titles.Keys.FirstOrDefault(p => !known.Contains(p)) is { } unknown)
            return $"the words name an unknown part: {unknown}";
        // Every page they were read from is a source of the record, so the check names a text whose page changed.
        var sources = (endings["sources"] as JsonArray ?? []).Append(endings["wiki"]).Select(s => (s!["page"]!.GetValue<long>(), s["rev"]!.GetValue<long>())).ToHashSet();
        return StoryWords.Pages(words).Where(p => !sources.Contains(p)).Select(p => $"page {p.Page} at revision {p.Rev} is in the words but not among the sources").FirstOrDefault();
    }

    /// <summary>The parts of a chapter with endings that no way says anything of: a patch or a run brought them in.</summary>
    public static List<string> Unplaced(IEnumerable<JsonObject> endings, IReadOnlyList<JsonObject> quests) => endings.Select(e => StoryEndings.Read(e, null))
        .SelectMany(s => Parts(quests, s.Chapter).Except(s.Parts.Select(p => p.Part)).Order(StringComparer.Ordinal)).ToList();

    /// <summary>Every mention of a wiki part becomes the game part's that took its place.</summary>
    public static void Rename(JsonNode? node, string from, string to)
    {
        if (node is JsonObject o)
            foreach (var (key, value) in o.ToList())
                if (Is(value))
                    o[key] = to;
                else
                    Rename(value, from, to);
        else if (node is JsonArray list)
            for (var i = 0; i < list.Count; i++)
                if (Is(list[i]))
                    list[i] = to;
                else
                    Rename(list[i], from, to);
        bool Is(JsonNode? value) => value is JsonValue v && v.TryGetValue<string>(out var text) && text == from;
    }

    private static HashSet<string> Parts(IReadOnlyList<JsonObject> quests, string chapter) =>
        quests.Where(q => Text(q, "chapter") == chapter).Select(q => Text(q, "id")!).ToHashSet(StringComparer.Ordinal);

    private static string? Text(JsonObject o, string field) => o[field]?.GetValue<string>();
}
