using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Cli.QuestRun;

/// <summary>
/// The story parts the game's data lacks and the wiki tells of (the corrections file's <c>wikiParts</c>; owner, 2026-12-22;
/// docs/QUESTVIEW.md, "Story sources"): typed facts read by hand, under ids of ours, until a run finds the game's own.
/// </summary>
internal static class QuestRunWikiParts
{
    /// <summary>What is wrong with a part to add, or null: each fact has the page and revision it was read at, and each
    /// objective done at a place a map the file knows or a reason for none.</summary>
    public static string? Problem(JsonObject part, IReadOnlyList<JsonObject> quests, IReadOnlySet<string> maps)
    {
        var id = Text(part, "id") ?? "";
        if (!Regex.IsMatch(id, "^wiki:[a-z0-9:-]{3,60}$"))
            return "a part's id is wiki: and a name";
        if (quests.All(q => Text(q, "id") != Text(part, "chapter") || q["steps"] is null))
            return "no such chapter";
        if (part["wiki"]?["page"] is null || Text((JsonObject)part["wiki"]!, "licence") is null)
            return "no wiki page, revision and licence";
        foreach (var o in (part["objectives"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if (Text(o, "id")?.StartsWith(id + ":", StringComparison.Ordinal) != true)
                return "an objective's id starts with its part's";
            if (o["review"] is not JsonObject review || review["page"] is null || review["rev"] is null)
                return "an objective has no wiki page and revision";
            if (Ids(o["maps"]).FirstOrDefault(m => !maps.Contains(m)) is { } unknown)
                return $"map {unknown} is on no story objective yet: is the id right?";
            if (Text(review, "reason") is { } reason && !NoMapReason.All.Contains(reason))
                return $"unknown reason {reason}";
        }
        return QuestRunStoryReview.Open([part]).Count > 0 ? "an objective done at a place has neither a map nor a reason" : null;
    }

    /// <summary>
    /// The published parts a new file keeps. A game part the published file didn't have takes the place of the wiki part it
    /// says the most of: its objectives go, by the game's words or by type, items and count, the part with its last one,
    /// and what needed it needs the game's, as do the chapter's <paramref name="endings"/>. One that fits several wiki parts alike replaces none and is named.
    /// </summary>
    public static List<JsonObject> Carry(IReadOnlyList<JsonObject> parts, IReadOnlyList<JsonObject>? run, IReadOnlyList<JsonObject> published, out List<string> notes,
        IReadOnlyList<JsonObject>? endings = null)
    {
        notes = [];
        var kept = parts.Select(p => p.DeepClone().AsObject()).ToList();
        var had = published.Select(q => Text(q, "id")).ToHashSet();
        foreach (var game in (run ?? []).Where(q => Text(q, "chapter") is not null && !had.Contains(Text(q, "id"))))
        {
            var id = Text(game, "id")!;
            var fits = kept.Where(p => Text(p, "chapter") == Text(game, "chapter")).Select(p => (Part: p, Same: Objectives(p).Where(o => Objectives(game).Any(g => Same(o, g))).ToList()))
                .Where(f => f.Same.Count > 0).OrderByDescending(f => f.Same.Count).ToList();
            if (fits.Count == 0)
                continue;
            var (part, same) = fits[0];
            if (fits.Count > 1 && fits[1].Same.Count == same.Count)
            {
                notes.Add($"wiki parts: game part {id} fits several alike, none replaced: {string.Join(", ", fits.Where(f => f.Same.Count == same.Count).Select(f => Text(f.Part, "id")))}");
                continue;
            }
            foreach (var o in same)
                part["objectives"]!.AsArray().Remove(o);
            var gone = !Objectives(part).Any();
            notes.Add($"wiki parts: {Text(part, "id")}: game part {id} replaces {(gone ? "it" : string.Join(", ", same.Select(o => Text(o, "id"))) + "; read the wiki again")}");
            if (!gone)
                continue;
            kept.Remove(part);
            foreach (var need in kept.SelectMany(p => p["unlockedBy"] as JsonArray ?? []).OfType<JsonArray>().Where(n => n[0]!.GetValue<string>() == Text(part, "id")))
                need[0] = id;
            foreach (var chapter in endings ?? [])
                QuestRunStoryEndings.Rename(chapter, Text(part, "id")!, id);
        }
        return kept;
    }

    private static bool Same(JsonObject wiki, JsonObject game)
    {
        if (Text(wiki, "type") != Text(game, "type"))
            return false;
        var (words, theirs) = (Ids(wiki["wordHashes"]).ToHashSet(), Ids(game["wordHashes"]).ToHashSet());
        if (words.Count > 0 && words.Intersect(theirs).Count() >= StoryObjectiveFingerprint.MinimumJaccard * words.Union(theirs).Count())
            return true;
        return Ids(wiki["items"]) is { Count: > 0 } items && items.ToHashSet().SetEquals(Ids(game["items"]))
            && (wiki["count"]?.GetValue<int>() ?? 1) == (game["count"]?.GetValue<int>() ?? 1);
    }

    private static IEnumerable<JsonObject> Objectives(JsonObject part) => (part["objectives"] as JsonArray ?? []).OfType<JsonObject>();

    private static List<string> Ids(JsonNode? list) => (list as JsonArray ?? []).Select(v => v!.GetValue<string>()).ToList();

    private static string? Text(JsonObject o, string field) => o[field]?.GetValue<string>();
}
