using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.Wiki;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Cli.QuestRun;

/// <summary>
/// Story objectives whose maps a review read in the wiki's guide (docs/QUESTVIEW.md, "Story sources"; build ruling,
/// 2026-12-22): the run reads maps only from the wiki's objective list, the game's conditions and its zones, never from
/// a guide's sentences. A reviewed objective carries <c>review</c> in the corrections file: the page and revision read,
/// who says it (<c>wiki</c>, <c>game</c>), and, where it has no map, why (<see cref="Reasons"/>).
/// </summary>
internal static class QuestRunStoryReview
{
    /// <summary>The objective types done at a place: one without a map needs a reviewed reason.</summary>
    public static readonly IReadOnlyList<string> PlaceTypes = ["findItem", "visit", "shoot", "extract", "plantItem", "useItem"];

    /// <summary>The one kind of condition done at a place: a note, tape or file to get and read. The others (a level, a
    /// loyalty, another quest) are done nowhere on a map.</summary>
    public const string PlaceKind = "CompletableItem";

    /// <summary>Why an objective has no map.</summary>
    public static readonly IReadOnlyList<string> Reasons = NoMapReason.All;

    public sealed record Moved(long Page, string? Title, long Read, long? Now, IReadOnlyList<string> Names);

    /// <summary>The place-bearing objectives with neither a map nor a reviewed reason.</summary>
    public static List<(string Name, string Objective, string Type)> Open(IEnumerable<JsonObject> quests)
    {
        var list = quests as IReadOnlyList<JsonObject> ?? quests.ToList();
        return Objectives(list).Where(x => AtPlace(x.Objective) && !HasMaps(x.Objective)
                && (x.Objective["review"] as JsonObject)?["reason"] is null)
            .Select(x => (Name(list, x.Quest), Text(x.Objective, "id")!, Text(x.Objective, "type")!)).ToList();
    }

    /// <summary>The objectives that would name an item "Unknown item": one of up to three items named in their words, which
    /// neither tarkov.dev nor the corrections file has a name for. Longer lists stand behind Show the items.</summary>
    public static List<(string Name, string Objective, string Item)> Unnamed(IEnumerable<JsonObject> quests, IReadOnlySet<string> named)
    {
        var list = quests as IReadOnlyList<JsonObject> ?? quests.ToList();
        return Objectives(list).Select(x => (x.Quest, x.Objective, Items: Ids(x.Objective["items"]).Distinct().ToList())).Where(x => x.Items.Count <= 3)
            .SelectMany(x => x.Items.Where(i => !named.Contains(i)).Select(i => (Name(list, x.Quest), Text(x.Objective, "id")!, i))).ToList();
    }

    private static bool AtPlace(JsonObject o) => PlaceTypes.Contains(Text(o, "type")) || Text(o, "kind") == PlaceKind;

    /// <summary>Takes the published file's reviewed maps over into a run's new entries, and says which it could not:
    /// a review holds while the objective is of the same type, items and zones.</summary>
    public static List<string> Carry(IReadOnlyList<JsonObject> quests, IEnumerable<JsonObject> published)
    {
        var notes = new List<string>();
        var now = Objectives(quests).ToDictionary(x => Text(x.Objective, "id")!, StringComparer.Ordinal);
        foreach (var (_, old) in Objectives(published).Where(x => x.Objective["review"] is JsonObject))
        {
            var id = Text(old, "id")!;
            if (!now.TryGetValue(id, out var x))
            {
                notes.Add($"story review dropped: objective {id} is gone");
                continue;
            }
            var o = x.Objective;
            if (Text(o, "type") != Text(old, "type") || !QuestCorrections.Same(o["items"], old["items"]) || !QuestCorrections.Same(o["zones"], old["zones"]))
            {
                notes.Add($"story review dropped: {Name(quests, x.Quest)}, objective {id}: its type, items or zones changed; read the wiki again");
                continue;
            }
            // The run found a map of its own where the review found none to give.
            var found = Ids(o["maps"]);
            var overruled = Ids((old["other"] as JsonObject)?["maps"]);
            if (!HasMaps(old) && found.Count > 0 && !found.ToHashSet().SetEquals(overruled))
            {
                notes.Add($"story review dropped: {Name(quests, x.Quest)}, objective {id}: a source gives its map now");
                continue;
            }
            // The review stands over a map of the run's, but one it didn't know of is named, not passed over.
            if (found.Count > 0 && !found.ToHashSet().SetEquals(Ids(old["maps"])) && !found.ToHashSet().SetEquals(overruled))
                notes.Add($"story review kept over another map: {Name(quests, x.Quest)}, objective {id}: the run gives {string.Join(", ", found)}; read the wiki again");
            SetMaps(o, Ids(old["maps"]));
            if (old["count"] is { } count && (o["other"] as JsonObject)?["count"] is { } game && QuestCorrections.Same(game, count))
                Game(o, "count");
            if (old["keys"] is { } keys)
                o["keys"] = keys.DeepClone();
            o["review"] = old["review"]!.DeepClone();
        }
        // The guide templates the chapters' pages take in, watched for changes.
        foreach (var chapter in published.Where(q => q["guides"] is not null))
            if (quests.FirstOrDefault(q => Text(q, "id") == Text(chapter, "id")) is { } here)
                here["guides"] = chapter["guides"]!.DeepClone();
        return notes;
    }

    /// <summary>Applies a file of reviewed objectives, one JSON object a line, to a corrections file and gives it the next
    /// run number, so an app with this build's copy prefers it to an older download. A line has <c>objective</c>; either
    /// <c>maps</c> or <c>reason</c>, with <c>page</c>, <c>rev</c> and <c>by</c>; and, where the wiki's line named another
    /// item than the game does, <c>"items": "game"</c>, or another count, <c>"count": "game"</c>. Empty <c>maps</c> take
    /// away a map a hand-over's or an out-of-sight condition's line only speaks of. A line with <c>chapter</c> and
    /// <c>guides</c> names the guide templates of a chapter's page, with the revisions read. <c>keys</c> beside maps are
    /// the keys needed, each inner list alternatives. A line with <c>item</c>, <c>name</c>, <c>page</c> and <c>rev</c>
    /// names a quest item tarkov.dev has no name for. A line with <c>part</c> is a whole story part the game's data lacks and
    /// the wiki tells of, under an id of ours (<see cref="QuestRunWikiParts"/>); the same id again replaces it. A line with <c>endings</c>
    /// is a chapter's whole <see cref="QuestRunStoryEndings"/>. Any bad line refuses the whole file.</summary>
    public static (string Json, int Changed) Apply(string corrections, IEnumerable<string> reviews)
    {
        var document = QuestCorrections.Parse(corrections);
        var objectives = Objectives(document.Quests).ToDictionary(x => Text(x.Objective, "id")!, StringComparer.Ordinal);
        var known = objectives.Values.SelectMany(x => Ids(x.Objective["maps"])).ToHashSet(StringComparer.Ordinal);
        var changed = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var names = document.ItemNames.ToDictionary(i => Text(i, "item")!, StringComparer.Ordinal);
        var parts = document.WikiParts.ToList();
        var endings = document.StoryEndings.ToList();
        var number = 0;
        foreach (var line in reviews)
        {
            number++;
            if (string.IsNullOrWhiteSpace(line))
                continue;
            JsonException Bad(string why) => new($"Line {number.ToString(CultureInfo.InvariantCulture)}: {why}");
            try
            {
                var review = JsonNode.Parse(line) as JsonObject ?? throw Bad("not an object");
                if (review.Select(kv => kv.Key).FirstOrDefault(k => k is not ("objective" or "maps" or "reason" or "items" or "count" or "page" or "rev" or "by"
                    or "keys" or "chapter" or "guides" or "item" or "name" or "part" or "endings")) is { } odd)
                    throw Bad($"unknown field {odd}");
                if (Text(review, "item") is { } item)
                {
                    if (review.Count != 4 || !Regex.IsMatch(item, "^[0-9a-f]{24}$") || Text(review, "name") is not { Length: > 0 and <= 80 }
                        || review["page"]?.GetValue<long>() is not > 0 || review["rev"]?.GetValue<long>() is not > 0)
                        throw Bad("an item has a name, a page and a revision");
                    if (!seen.Add(item))
                        throw Bad("the item is given twice");
                    names[item] = review;
                    continue;
                }
                if (review["part"] is JsonObject part)
                {
                    if (review.Count != 1)
                        throw Bad("a part stands alone on its line");
                    if (QuestRunWikiParts.Problem(part, document.Quests, known) is { } wrong)
                        throw Bad(wrong);
                    if (!seen.Add(Text(part, "id")!))
                        throw Bad("the part is given twice");
                    var at = parts.FindIndex(p => Text(p, "id") == Text(part, "id"));
                    if (at < 0)
                        parts.Add(part);
                    else
                        parts[at] = part;
                    continue;
                }
                if (review["endings"] is JsonObject story)
                {
                    if (review.Count != 1)
                        throw Bad("endings stand alone on their line");
                    if (QuestRunStoryEndings.Problem(story, [.. document.Quests, .. parts]) is { } wrong)
                        throw Bad(wrong);
                    if (!seen.Add("endings " + Text(story, "chapter")))
                        throw Bad("the chapter's endings are given twice");
                    endings.RemoveAll(e => Text(e, "chapter") == Text(story, "chapter"));
                    endings.Add(story);
                    continue;
                }
                if (Text(review, "chapter") is { } chapterId)
                {
                    if (document.Quests.FirstOrDefault(q => Text(q, "id") == chapterId && q["steps"] is not null) is not { } chapter)
                        throw Bad("no such chapter");
                    if (review.Count != 2 || review["guides"] is not JsonArray { Count: > 0 } guides
                        || guides.Any(g => g?["page"]?.GetValue<long>() is not > 0 || g["rev"]?.GetValue<long>() is not > 0))
                        throw Bad("guides are pages and revisions");
                    if (!seen.Add(chapterId))
                        throw Bad("the chapter is given twice");
                    chapter["guides"] = guides.DeepClone();
                    changed[chapterId] = chapter;
                    continue;
                }
                var id = Text(review, "objective");
                if (id is null || !objectives.TryGetValue(id, out var x))
                    throw Bad("no such story objective");
                if (!seen.Add(id))
                    throw Bad("the objective is given twice");
                if (review["items"] is { } items)
                {
                    if (items.GetValue<string>() != "game" || x.Objective["other"] is not JsonObject other || other["items"] is not JsonArray game)
                        throw Bad("the file keeps no other items of the game's for it");
                    Game(x.Objective, "items");
                }
                if (review["count"] is { } count)
                {
                    if (count.GetValue<string>() != "game" || (x.Objective["other"] as JsonObject)?["count"] is null)
                        throw Bad("the file keeps no other count of the game's for it");
                    Game(x.Objective, "count");
                }
                var maps = Ids(review["maps"]);
                var reason = Text(review, "reason");
                var onlySpokenOf = review["maps"] is JsonArray { Count: 0 };
                if (maps.Count > 0 || reason is not null || onlySpokenOf)
                {
                    if (review["maps"] is not null == reason is not null)
                        throw Bad("give maps or a reason, not both");
                    if (onlySpokenOf && !(HasMaps(x.Objective) && (Text(x.Objective, "type") == "giveItem" || Text(x.Objective, "kind") == "GlobalVariableValue")))
                        throw Bad("only a hand-over's or an out-of-sight condition's map can be taken away");
                    if (maps.FirstOrDefault(m => !known.Contains(m)) is { } map)
                        throw Bad($"no story objective is on map {map}; is the id right?");
                    if (reason is not null && !Reasons.Contains(reason))
                        throw Bad($"unknown reason {reason}");
                    // A map the wiki's line only speaks of, which the game doesn't give, gives way to how the thing is got.
                    if (reason is not null && HasMaps(x.Objective) && (x.Objective["other"] as JsonObject)?["maps"] is not JsonArray { Count: 0 })
                        throw Bad("it has a map");
                    if (review["page"]?.GetValue<long>() is not > 0 || review["rev"]?.GetValue<long>() is not > 0)
                        throw Bad("no wiki page and revision");
                    if (Ids(review["by"]) is not { Count: > 0 } by || by.Any(b => b is not ("wiki" or "game")))
                        throw Bad("by is a list of wiki and game");
                    SetMaps(x.Objective, maps);
                    var kept = new JsonObject { ["page"] = review["page"]!.DeepClone(), ["rev"] = review["rev"]!.DeepClone(), ["by"] = review["by"]!.DeepClone() };
                    if (reason is not null)
                        kept["reason"] = reason;
                    x.Objective["review"] = kept;
                    if (review["keys"] is { } keys)
                    {
                        if (keys is not JsonArray { Count: > 0 } sets || sets.Any(set => Ids(set) is not { Count: > 0 } any || any.Any(k => !Regex.IsMatch(k, "^[0-9a-f]{24}$"))))
                            throw Bad("keys are lists of item ids");
                        x.Objective["keys"] = keys.DeepClone();
                    }
                }
                else if (review["keys"] is not null || review["items"] is null && review["count"] is null)
                    throw Bad("nothing to change");
                changed[Text(x.Quest, "id")!] = x.Quest;
            }
            catch (Exception e) when (e is InvalidOperationException or FormatException)
            {
                throw Bad("a value has the wrong shape");
            }
        }
        if (seen.Count == 0)
            throw new JsonException("No reviewed objectives.");
        // Each quest is one line: only the changed ones are written again, so the commit shows just those.
        var lines = corrections.Split('\n');
        var written = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            var body = lines[i].TrimEnd('\r');
            if (!body.StartsWith("  {\"id\":\"", StringComparison.Ordinal) || !changed.TryGetValue(body[9..body.IndexOf('"', 9)], out var quest))
                continue;
            lines[i] = "  " + quest.ToJsonString() + (body.EndsWith(',') ? "," : "") + lines[i][body.Length..];
            written++;
        }
        if (written != changed.Count)
            throw new JsonException("The corrections file isn't one quest a line.");
        var text = WithRun(WithTail(string.Join('\n', lines), names.Values, parts, endings), document.Run + 1);
        QuestCorrections.Parse(text);
        return (text, seen.Count);
    }

    // The names, the wiki's parts and the endings are the file's last sections, one a line.
    private static string WithTail(string corrections, IReadOnlyCollection<JsonObject> names, IReadOnlyCollection<JsonObject> parts, IReadOnlyCollection<JsonObject> endings)
    {
        if (names.Count + parts.Count + endings.Count == 0)
            return corrections;
        var line = corrections.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var end = new[] { "],\"itemNames\":[", "],\"wikiParts\":[", "],\"storyEndings\":[", $"],\"{QuestRunWikiRead.Section}\":[" }.Select(s => corrections.IndexOf(s, StringComparison.Ordinal)).Where(i => i >= 0)
            .DefaultIfEmpty(corrections.LastIndexOf("]}", StringComparison.Ordinal)).Min();
        string Section(string name, IEnumerable<JsonObject> records) => string.Join("," + line, records.Select(n => "  " + n.ToJsonString())) is { Length: > 0 } text
            ? $"],\"{name}\":[" + line + text + line : "";
        return corrections[..end] + Section("itemNames", names.OrderBy(n => Text(n, "item"), StringComparer.Ordinal)) + Section("wikiParts", parts) + Section("storyEndings", endings)
            + Section(QuestRunWikiRead.Section, QuestRunWikiRead.Of(corrections).Records) + "]}" + line;
    }

    /// <summary>The file with another run number in its first line.</summary>
    public static string WithRun(string corrections, int run)
    {
        var head = $"\"run\":{QuestCorrections.Parse(corrections).Run.ToString(CultureInfo.InvariantCulture)},";
        var at = corrections.IndexOf(head, StringComparison.Ordinal);
        return at < 0 ? throw new JsonException("The corrections file's run number isn't where it is written.")
            : corrections[..at] + $"\"run\":{run.ToString(CultureInfo.InvariantCulture)}," + corrections[(at + head.Length)..];
    }

    /// <summary>The wiki pages the story facts were read from (each chapter's, its guide templates, and the pages its
    /// reviews and item names name) whose current revision is another than the one read, or which are gone. One revision of a page read
    /// earlier than another counts as moved.</summary>
    public static async Task<List<Moved>> MovedAsync(QuestCorrections.Document document, WikiApi wiki, CancellationToken ct = default)
    {
        var quests = document.Quests.Concat(document.WikiParts).ToList();
        var read = quests.Where(q => q["wiki"] is JsonObject).Select(q => (Name: Name(quests, q), From: (JsonObject)q["wiki"]!))
            .Concat(Objectives(quests).Where(x => x.Objective["review"] is JsonObject).Select(x => (Name: Name(quests, x.Quest), From: (JsonObject)x.Objective["review"]!)))
            .Concat(quests.SelectMany(q => (q["guides"] as JsonArray ?? []).OfType<JsonObject>().Select(g => (Name: Name(quests, q), From: g))))
            .Concat(document.ItemNames.Select(i => (Name: Text(i, "name")!, From: i)))
            .Concat(document.StoryEndings.SelectMany(e => (e["sources"] as JsonArray ?? []).OfType<JsonObject>().Append((JsonObject)e["wiki"]!)
                .Select(s => (Name: Name(quests, quests.First(q => Text(q, "id") == Text(e, "chapter"))) + ", its endings", From: s))))
            .GroupBy(x => x.From["page"]!.GetValue<long>()).OrderBy(g => g.Key)
            .Select(g => (Page: g.Key, Rev: g.Min(x => x.From["rev"]!.GetValue<long>()), Names: g.Select(x => x.Name).Distinct().ToList())).ToList();
        var now = await wiki.PageRevisionsAsync(read.Select(r => r.Page).ToList(), ct);
        return read.Where(r => now.GetValueOrDefault(r.Page)?.RevId != r.Rev)
            .Select(r => new Moved(r.Page, now.GetValueOrDefault(r.Page)?.Title, r.Rev, now.GetValueOrDefault(r.Page)?.RevId, r.Names)).ToList();
    }

    /// <summary>What story-check prints.</summary>
    public static string Report(IReadOnlyList<(string Name, string Objective, string Type)> open, IReadOnlyList<(string Name, string Objective, string Item)> unnamed,
        IReadOnlyList<Moved> moved, IReadOnlyList<string> unplaced)
    {
        var text = new StringBuilder();
        text.AppendLine($"Story objectives without a map or a reviewed reason: {open.Count.ToString(CultureInfo.InvariantCulture)}");
        foreach (var (name, objective, type) in open)
            text.AppendLine($"  {name}: {type} {objective}");
        text.AppendLine($"Story objectives with an item no source here names: {unnamed.Count.ToString(CultureInfo.InvariantCulture)}");
        foreach (var (name, objective, item) in unnamed)
            text.AppendLine($"  {name}: {objective}, item {item}");
        text.AppendLine($"Story parts on no ending's way: {unplaced.Count.ToString(CultureInfo.InvariantCulture)}");
        foreach (var part in unplaced)
            text.AppendLine($"  {part}");
        text.AppendLine($"Story wiki pages changed since they were read: {moved.Count.ToString(CultureInfo.InvariantCulture)}");
        foreach (var m in moved)
            text.AppendLine($"  {m.Title ?? "page"} ({m.Page.ToString(CultureInfo.InvariantCulture)}): read {m.Read.ToString(CultureInfo.InvariantCulture)}, "
                + $"{(m.Now is { } now ? "now " + now.ToString(CultureInfo.InvariantCulture) : "gone")}; {string.Join(", ", m.Names)}");
        return text.ToString();
    }

    // The maps, and what no longer goes with them: the value that gave way stands under "other"; a place on another map
    // gives way too (a model's guess of one is dropped), and one kept there earlier comes back.
    private static void SetMaps(JsonObject o, IReadOnlyList<string> maps)
    {
        var before = o["maps"]?.DeepClone();
        var next = new JsonArray([.. maps.Order(StringComparer.Ordinal).Select(m => (JsonNode)m)]);
        if (before is JsonArray { Count: > 0 } && !QuestCorrections.Same(before, next))
            Other(o)["maps"] = before;
        else if ((o["other"] as JsonObject)?["maps"] is { } same && QuestCorrections.Same(same, next))
            Drop(o, "maps");
        o["maps"] = next;
        bool Fits(JsonNode? place) => place is JsonObject p && maps.Contains(Text(p, "map")!);
        if (o["place"] is JsonObject place && !Fits(place))
        {
            o["place"] = null;
            if (Text(place, "by") != "model")
                Other(o)["place"] = place;
        }
        if (o["place"] is null && (o["other"] as JsonObject)?["place"] is JsonObject kept && Fits(kept))
        {
            o["place"] = kept.DeepClone();
            Drop(o, "place");
        }
        if (o["possibleLocations"] is JsonArray spots)
        {
            var fitting = spots.Where(Fits).Select(s => s!.DeepClone()).ToArray();
            if (fitting.Length == 0)
                o.Remove("possibleLocations");
            else
                o["possibleLocations"] = new JsonArray(fitting);
        }
    }

    private static JsonObject Other(JsonObject o)
    {
        if (o["other"] is not JsonObject other)
            o["other"] = other = new JsonObject();
        return other;
    }

    // The game's value back from under "other", where the wiki's line had taken its place.
    private static void Game(JsonObject o, string field)
    {
        o[field] = o["other"]![field]!.DeepClone();
        Drop(o, field);
    }

    private static void Drop(JsonObject o, string field)
    {
        if (o["other"] is not JsonObject other)
            return;
        other.Remove(field);
        if (other.Count == 0)
            o.Remove("other");
    }

    private static IEnumerable<(JsonObject Quest, JsonObject Objective)> Objectives(IEnumerable<JsonObject> quests) =>
        quests.SelectMany(q => (q["objectives"] as JsonArray ?? []).OfType<JsonObject>().Select(o => (q, o)));

    // "Long Road · part 2", as the app names a part.
    private static string Name(IReadOnlyList<JsonObject> quests, JsonObject quest)
    {
        if (Text(quest, "chapter") is not { } id || quests.FirstOrDefault(q => Text(q, "id") == id) is not { } chapter)
            return Text(quest, "name") ?? Text(quest, "id")!;
        // One of ours by its own id: its place among the parts is the app's.
        if (Text(quest, "id")!.StartsWith(QuestCorrections.WikiIdHead, StringComparison.Ordinal))
            return $"{Text(chapter, "name")} · {Text(quest, "id")}";
        return $"{Text(chapter, "name")} · part {(Ids(chapter["steps"]).IndexOf(Text(quest, "id")!) + 1).ToString(CultureInfo.InvariantCulture)}";
    }

    private static bool HasMaps(JsonObject o) => o["maps"] is JsonArray { Count: > 0 };

    private static List<string> Ids(JsonNode? list) => list is null ? [] : list.AsArray().Select(v => v!.GetValue<string>()).ToList();

    private static string? Text(JsonObject o, string field) => o[field]?.GetValue<string>();
}
