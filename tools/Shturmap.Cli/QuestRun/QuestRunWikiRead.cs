using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.Wiki;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Cli.QuestRun;

/// <summary>
/// What a person or a model read by hand on the quests' wiki pages where the rules don't decide (docs/QUESTVIEW.md §23;
/// build ruling, 2026-12-22), kept in the corrections file as <c>wikiRead</c>, which the app passes over. A record names
/// the page and the revision read, the section by its anchor and its fingerprint (<see cref="WikiSection.Hash"/>: a
/// changed section is read again), and says one of these:
/// <c>quests</c>, the story parts the section tells of; <c>reason</c> with <c>unit</c> (<c>text</c>, a picture's
/// "File:…", an items table's "item:…" a needed "key:…" or a named "map:…"), why that is not in the data (<see cref="WikiLeftOut"/>); <c>objectives</c> with a picture's <c>unit</c>, those whose place it
/// shows, over any answer; <c>objective</c> with a <c>reason</c> of
/// <see cref="ObjectiveReasons"/>, why an objective has no brief, picture or place, or with the <c>keys</c> it needs, or
/// with <c>spotsOf</c>, the objectives at the same place, whose known spots are its own too (<see cref="QuestRunSpots"/>); the
/// section is then the page's whole guide.
/// </summary>
internal sealed class QuestRunWikiRead(IReadOnlyList<JsonObject> records)
{
    public const string Section = "wikiRead", Text = "text";

    /// <summary>Why an objective done at a place, or with an item to find, has nothing that says where.</summary>
    public static readonly IReadOnlyDictionary<string, string> ObjectiveReasons = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["anywhere"] = "counts anywhere on its maps",
        ["trader"] = "handed over, bought, made or asked for outside a raid",
        ["wiki"] = "the wiki doesn't say where",
        ["other"] = "another objective of the quest has it, at the same place",
    };

    public IReadOnlyList<JsonObject> Records { get; } = records;

    public static QuestRunWikiRead None { get; } = new([]);

    /// <summary>The corrections file's parts under ids of ours (<see cref="QuestRunWikiParts"/>): sections belong to them too.</summary>
    public IReadOnlyList<JsonObject> Parts { get; init; } = [];

    public static QuestRunWikiRead Of(string? corrections)
    {
        if (corrections is null || JsonNode.Parse(corrections) is not JsonObject root)
            return None;
        List<JsonObject> All(string section) => [.. (root[section] as JsonArray ?? []).Select(n => (JsonObject)n!.DeepClone())];
        return new(All(Section)) { Parts = All("wikiParts") };
    }

    /// <summary>The published file's records; none outside a checkout.</summary>
    public static QuestRunWikiRead Published() => QuestRunCorrections.RepositoryRoot() is { } root
        && Path.Combine(root, "data", "quest-corrections.json") is var path && File.Exists(path) ? Of(File.ReadAllText(path)) : None;

    // The fingerprint holds the heading: the same section under another of a guide's tabs is the same review.
    private static bool Is(JsonObject r, long page, WikiSection s) => r["page"]!.GetValue<long>() == page && r["hash"]!.GetValue<string>() == s.Hash;

    /// <summary>The story parts a review gave the section, or null without one.</summary>
    public IReadOnlyList<string>? PartsOf(long page, WikiSection section) => Records.Where(r => r["quests"] is not null && Is(r, page, section))
        .Select(r => r["quests"]!.AsArray().Select(q => q!.GetValue<string>()).ToList()).FirstOrDefault();

    /// <summary>The reviewed reason a unit of the section is left out for.</summary>
    public string? ReasonOf(long page, WikiSection section, string unit) => Records.Where(r => r["unit"]?.GetValue<string>() == unit && Is(r, page, section))
        .Select(r => r["reason"]?.GetValue<string>()).FirstOrDefault(r => r is not null);

    /// <summary>The pictures of these sections a review gave their objectives by hand, by file ("File:…").</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> PicturesOf(long page, IReadOnlyList<WikiSection> sections) => Records
        .Where(r => r["objectives"] is not null && sections.Any(s => Is(r, page, s))).GroupBy(r => r["unit"]!.GetValue<string>(), StringComparer.Ordinal)
        .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)[.. g.First()["objectives"]!.AsArray().Select(o => o!.GetValue<string>())], StringComparer.Ordinal);

    /// <summary>The reviewed reason an objective has nothing that says where, while the page's guide stays (<see cref="GuideHash"/>).</summary>
    public string? ReasonOf(string objective, string guide) => Records.Where(r => r["objective"]?.GetValue<string>() == objective && r["hash"]!.GetValue<string>() == guide)
        .Select(r => r["reason"]?.GetValue<string>()).FirstOrDefault(r => r is not null);

    /// <summary>The keys a review read an objective needs, while the page's guide stays.</summary>
    public List<List<string>>? KeysOf(string objective, string guide) => Records.Where(r => r["keys"] is not null && r["objective"]?.GetValue<string>() == objective && r["hash"]!.GetValue<string>() == guide)
        .Select(r => r["keys"]!.AsArray().Select(set => set!.AsArray().Select(k => k!.GetValue<string>()).ToList()).ToList()).FirstOrDefault();

    /// <summary>The objectives a review read are at the same place as this one; of the records given, so of those that hold.</summary>
    public IReadOnlyList<string> SpotsOf(string objective) => Records.Where(r => r["spotsOf"] is not null && r["objective"]?.GetValue<string>() == objective)
        .SelectMany(r => r["spotsOf"]!.AsArray().Select(s => s!.GetValue<string>())).ToList();

    /// <summary>The fingerprint of all a page's sections that are read.</summary>
    public static string GuideHash(IEnumerable<WikiSection> sections) => QuestRunReader.Hash(string.Concat(sections
        .Where(s => s.LeftOut is null && !WikiSections.IsObjectives(s.Root)).Select(s => s.Hash)))[..12];

    /// <summary>The records that still hold for these pages (by id, their sections), and a line for each that doesn't.</summary>
    public (List<JsonObject> Holding, List<string> Dropped) Against(IReadOnlyDictionary<long, List<WikiSection>> pages)
    {
        var (holding, dropped) = (new List<JsonObject>(), new List<string>());
        foreach (var r in Records)
        {
            var page = r["page"]!.GetValue<long>();
            var here = pages.GetValueOrDefault(page);
            if (here is not null && (r["objective"] is null ? here.Any(s => Is(r, page, s)) : r["hash"]!.GetValue<string>() == GuideHash(here)))
                holding.Add(r);
            else
                dropped.Add($"wiki review dropped: page {page.ToString(CultureInfo.InvariantCulture)}, {r["objective"]?.GetValue<string>() ?? r["section"]!.GetValue<string>()}: "
                    + (here is null ? "the page is gone" : "the section changed; read it again"));
        }
        return (holding, dropped);
    }

    /// <summary>
    /// Applies a file of reviews, one JSON object a line, to a corrections file and gives it the next run number. A line has
    /// <c>page</c>; <c>section</c> with <c>quests</c>, or with <c>reason</c> and, for a picture, <c>file</c> (several:
    /// <c>files</c>), for a row of an items table <c>item</c>, for a key its words require <c>key</c>, or for a map it names <c>map</c>; <c>section</c> with <c>file</c> or <c>files</c> and <c>objectives</c>, whose place they show; or <c>objective</c>
    /// with <c>reason</c>, with the <c>keys</c> it needs (sets, one key of each), or with <c>spotsOf</c>, the objectives at the
    /// same place. The revision and the fingerprint come from the page as the run
    /// read it. The same target again replaces its record; a line with <c>"reason": null</c> takes it away. Any bad line
    /// refuses the whole file.
    /// </summary>
    public static (string Json, int Changed) Apply(string corrections, IEnumerable<string> reviews, IReadOnlyDictionary<long, (long Rev, List<WikiSection> Sections)> pages)
    {
        var known = QuestCorrections.Parse(corrections);
        var parts = known.Quests.Concat(known.WikiParts).Select(q => q["id"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        var objectivesOf = known.Quests.Concat(known.WikiParts).SelectMany(q => (q["objectives"] as JsonArray ?? []).Select(o => o!["id"]!.GetValue<string>())).ToHashSet(StringComparer.Ordinal);
        var records = Of(corrections).Records.ToDictionary(Key, StringComparer.Ordinal);
        var (number, changed) = (0, 0);
        foreach (var line in reviews)
        {
            number++;
            if (string.IsNullOrWhiteSpace(line))
                continue;
            JsonException Bad(string why) => new($"Line {number.ToString(CultureInfo.InvariantCulture)}: {why}");
            try
            {
                var review = JsonNode.Parse(line) as JsonObject ?? throw Bad("not an object");
                if (review.Select(kv => kv.Key).FirstOrDefault(k => k is not ("page" or "section" or "quests" or "reason" or "file" or "files" or "item" or "key" or "map" or "keys" or "spotsOf" or "objective" or "objectives")) is { } odd)
                    throw Bad($"unknown field {odd}");
                if (review["page"]?.GetValue<long>() is not { } id || !pages.TryGetValue(id, out var page))
                    throw Bad("no such page in the newest run");
                var reason = review["reason"]?.GetValue<string>();
                var made = new List<JsonObject>();
                JsonObject Head(string section, string hash) => new() { ["page"] = id, ["rev"] = page.Rev, ["section"] = section, ["hash"] = hash };
                if (review["objective"]?.GetValue<string>() is { } objective)
                {
                    if (reason is not null && !ObjectiveReasons.ContainsKey(reason))
                        throw Bad($"unknown reason {reason}");
                    var record = Head("", GuideHash(page.Sections));
                    record["objective"] = objective;
                    if (review["keys"] is JsonArray keys)
                    {
                        if (reason is not null || keys.Any(set => set is not JsonArray { Count: > 0 } any || any.Any(k => !Regex.IsMatch(k!.GetValue<string>(), "^[0-9a-f]{24}$"))))
                            throw Bad("keys are lists of item ids, without a reason");
                        record["keys"] = keys.DeepClone();
                    }
                    if (review["spotsOf"] is JsonArray same)
                    {
                        if (reason is not null || record["keys"] is not null || same.Count == 0 || same.Any(s => !Regex.IsMatch(s!.GetValue<string>(), "^[0-9a-f]{24}$") || s!.GetValue<string>() == objective))
                            throw Bad("spotsOf are ids of other objectives, without a reason");
                        record["spotsOf"] = same.DeepClone();
                    }
                    made.Add(record);
                }
                else
                {
                    var anchor = review["section"]?.GetValue<string>() ?? throw Bad("no section");
                    var section = page.Sections.FirstOrDefault(s => s.Anchor == anchor) ?? throw Bad($"the page has no section {anchor}");
                    if (review["quests"] is JsonArray quests)
                    {
                        if (reason is not null || quests.Count == 0 || quests.Any(q => !parts.Contains(q!.GetValue<string>())))
                            throw Bad("quests are ids of story parts, without a reason");
                        var record = Head(anchor, section.Hash);
                        record["quests"] = quests.DeepClone();
                        made.Add(record);
                    }
                    else
                    {
                        if (reason is not null && !WikiLeftOut.All.ContainsKey(reason))
                            throw Bad($"unknown reason {reason}");
                        var files = review["file"] is { } one ? [one.GetValue<string>()] : review["files"]?.AsArray().Select(f => f!.GetValue<string>()).ToList();
                        var shown = WikiSections.Pictures(section).Select(p => "File:" + p.File).ToHashSet(StringComparer.Ordinal);
                        if (files?.FirstOrDefault(f => !shown.Contains(f)) is { } missing)
                            throw Bad($"the section shows no {missing}");
                        if (review["item"]?.GetValue<string>() is { } item)
                            files = WikiText.ItemTables(section.Body, equipment: true).Any(r => r.Items.Count > 0 && r.Items[0].Target == item) ? ["item:" + item] : throw Bad($"the section's table has no {item}");
                        if (review["key"]?.GetValue<string>() is { } key)
                            files = QuestRunKeys.Needed(section).Contains(key) ? ["key:" + key] : throw Bad($"the section needs no {key}");
                        if (review["map"]?.GetValue<string>() is { } map)
                            files = section.Body.Contains(map, StringComparison.Ordinal) ? ["map:" + map] : throw Bad($"the section names no {map}");
                        var places = review["objectives"] as JsonArray;
                        if (places is not null && (reason is not null || files is null || files.Any(f => !f.StartsWith("File:", StringComparison.Ordinal)) || places.Count == 0
                            || places.Any(o => !objectivesOf.Contains(o!.GetValue<string>()))))
                            throw Bad("objectives are ids of story objectives, for pictures, without a reason");
                        foreach (var unit in files ?? [Text])
                        {
                            var record = Head(anchor, section.Hash);
                            record["unit"] = unit;
                            if (places is not null)
                                record["objectives"] = places.DeepClone();
                            made.Add(record);
                        }
                    }
                }
                foreach (var record in made)
                {
                    if (reason is not null)
                        record["reason"] = reason;
                    if (reason is null && record["quests"] is null && record["keys"] is null && record["spotsOf"] is null && record["objectives"] is null)
                        records.Remove(Key(record));
                    else
                        records[Key(record)] = record;
                    changed++;
                }
            }
            catch (Exception e) when (e is InvalidOperationException or FormatException)
            {
                throw Bad("a value has the wrong shape");
            }
        }
        if (changed == 0)
            throw new JsonException("No reviews.");
        var text = QuestRunStoryReview.WithRun(Into(corrections, records.Values), known.Run + 1);
        QuestCorrections.Parse(text);
        return (text, changed);
    }

    private static string Key(JsonObject r) => string.Join('|', r["page"]!.ToJsonString(), r["section"]!.GetValue<string>(),
        r["quests"] is not null ? "quests" : r["objective"]?.GetValue<string>() is { } o ? o + (r["keys"] is not null ? ":keys" : r["spotsOf"] is not null ? ":spots" : "") : r["unit"]!.GetValue<string>());

    /// <summary>The records in the order the file keeps them.</summary>
    public static IEnumerable<JsonObject> Sorted(IEnumerable<JsonObject> records) => records.OrderBy(r => r["page"]!.GetValue<long>()).ThenBy(Key, StringComparer.Ordinal);

    /// <summary>The corrections file with these records as its last section, one a line.</summary>
    public static string Into(string corrections, IEnumerable<JsonObject> records)
    {
        var line = corrections.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var end = corrections.IndexOf($"],\"{Section}\":[", StringComparison.Ordinal) is var at and >= 0 ? at : corrections.LastIndexOf("]}", StringComparison.Ordinal);
        var list = Sorted(records).ToList();
        return corrections[..end] + (list.Count == 0 ? "" : $"],\"{Section}\":[" + line + string.Join("," + line, list.Select(r => "  " + r.ToJsonString())) + line) + "]}" + line;
    }
}
