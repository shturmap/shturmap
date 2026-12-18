using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.Wiki;

namespace Shturmap.Cli.QuestRun;

/// <summary>A story chapter's wiki page as the run read it.</summary>
internal sealed record StoryPage(long Page, long Revision, string Title, string Source);

/// <summary>A zone volume of the game's files: its map and center.</summary>
internal sealed record GameZone(string Map, double X, double Y, double Z);

/// <summary>
/// The story chapters (owner, 2026-12-18): their steps and objectives come from SPT's quest templates, cross-checked
/// against the wiki's chapter pages. The pages are free text: an objective line is matched to an SPT objective by its
/// verb, the items it links and its maps, and only what both sides give is compared (counts, items, found in raid, the
/// chapter's maps and the order of its objectives). A place SPT does not give, whose objective the wiki describes, is
/// left as a pending zone judgement; no model is asked here.
/// </summary>
internal static partial class QuestRunStory
{
    public const string Objective = "story objective", Count = "story count", Items = "story items", Fir = "story found in raid",
        Maps = "story maps", Order = "story order", Place = "story place";

    public static readonly string[] Kinds = [Objective, Count, Items, Fir, Maps, Order, Place];

    public static bool IsStory(string kind) => kind.StartsWith("story ", StringComparison.Ordinal);

    private sealed record Line(int Index, string? Type, IReadOnlyList<string> Maps, WikiObjectiveLine Text, int? Count, bool Fir);

    /// <summary>An objective's maps: its condition's own; else its place's map in the game's files; else, for an
    /// objective done on a map, its step's map.</summary>
    public static List<string> MapsOf(SptObjective o, JsonObject? place) =>
        o.Maps.Count > 0 ? [.. o.Maps]
        : place?["map"]?.GetValue<string>() is { } map ? [map]
        : o.Location is { } location && o.Type is "visit" or "plantItem" or "shoot" or "extract" ? [location] : [];

    /// <summary>The wiki's verbs for the objective types SPT's conditions map to.</summary>
    internal static string? Verb(string plain)
    {
        var text = OptionalMark().Replace(plain, "").TrimStart();
        foreach (var (pattern, type) in new[]
        {
            ("^hand over", "giveItem"), ("^(find|obtain|collect|get)\\b", "findItem"), ("^(eliminate|kill|neutralize)\\b", "shoot"),
            ("^(stash|plant|place|leave|hide|install)\\b", "plantItem"), ("^(survive and extract|escape)\\b", "extract"),
            ("^(locate|reach|visit|access|search|investigate|find a way|check|explore|inspect)\\b", "visit"),
            ("^(use|launch|fire)\\b", "useItem"),
        })
            if (Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return type;
        return null;
    }

    [GeneratedRegex(@"^\(?\s*optional\s*\)\s*", RegexOptions.IgnoreCase)]
    private static partial Regex OptionalMark();

    [GeneratedRegex(@"\s*\(story chapter\)$", RegexOptions.IgnoreCase)]
    private static partial Regex ChapterSuffix();

    public static Dictionary<string, List<GameZone>> ReadZones(string? path)
    {
        var zones = new Dictionary<string, List<GameZone>>(StringComparer.Ordinal);
        if (path is null || !File.Exists(path))
            return zones;
        foreach (var line in File.ReadLines(path).Where(l => l.Length > 0))
        {
            var z = JsonNode.Parse(line);
            if (z?["id"]?.GetValue<string>() is not { } id || z["mapId"]?.GetValue<string>() is not { } map || z["center"] is not JsonArray { Count: 3 } c)
                continue;
            if (!zones.TryGetValue(id, out var list))
                zones[id] = list = [];
            list.Add(new GameZone(map, c[0]!.GetValue<double>(), c[1]!.GetValue<double>(), c[2]!.GetValue<double>()));
        }
        return zones;
    }

    /// <summary>The place of an objective in the game's files: when exactly one of its zone ids is found there (on its
    /// maps, where it names any) and on one map. The center is given when that zone is one volume.</summary>
    public static JsonObject? PlaceOf(SptObjective o, IReadOnlyDictionary<string, List<GameZone>> zones)
    {
        var found = o.Zones.Select(z => (Id: z, Volumes: (zones.GetValueOrDefault(z) ?? []).Where(v => o.Maps.Count == 0 || o.Maps.Contains(v.Map)).ToList()))
            .Where(z => z.Volumes.Count > 0).ToList();
        if (found.Count != 1 || found[0].Volumes.Select(v => v.Map).Distinct().Count() != 1)
            return null;
        var (id, volumes) = found[0];
        var place = new JsonObject { ["map"] = volumes[0].Map, ["zone"] = id };
        if (volumes.Count == 1)
            place["center"] = new JsonArray(Math.Round(volumes[0].X, 2), Math.Round(volumes[0].Y, 2), Math.Round(volumes[0].Z, 2));
        return place;
    }

    // Objectives that happen at a place: those SPT gives zones for, and visits and plants.
    private static bool PlaceBound(SptObjective o) => o.Type != "condition" && (o.Zones.Count > 0 || o.Type is "visit" or "plantItem");

    public static List<QuestFact> Facts(SptStory story, SourceItem spt, IReadOnlyList<StoryPage> pages, Catalogue cat,
        IReadOnlyDictionary<string, List<GameZone>> zones, QuestRunManifest manifest)
    {
        var facts = new List<QuestFact>();
        var sptFrom = new JsonObject { ["file"] = "spt/" + QuestRunSpt.Key, ["commit"] = spt.Revision, ["sha"] = spt.Hash };
        int judgements = 0, unplaced = 0, untyped = 0, conditions = 0, unmatchedChapters = 0;
        foreach (var chapter in story.Chapters)
        {
            var page = chapter.Name is null ? null : pages.FirstOrDefault(p =>
                Catalogue.Norm(ChapterSuffix().Replace(p.Title, "")) == Catalogue.Norm(chapter.Name));
            if (page is null)
                unmatchedChapters++;
            var lines = page is null ? [] : (WikiText.Section(page.Source, "Objectives") is { } section ? WikiText.ObjectiveLines(section) : [])
                .Select((l, i) => new Line(i, Verb(l.Plain), MapIds(l.Links.Select(k => k.Target).Where(cat.IsMap), cat), l,
                    WikiCompare.NumberOutsideLinks(l), l.Plain.Contains("found in raid", StringComparison.OrdinalIgnoreCase))).ToList();
            var used = new HashSet<int>();
            var matched = new List<(SptObjective O, Line L)>();
            // The place from the condition's own maps; the maps compared are its maps as the draft gives them.
            var places = new Dictionary<string, JsonObject?>(StringComparer.Ordinal);
            var objectives = chapter.Steps.Select(s => story.Steps[s]).SelectMany(s => s.Objectives.Select(o =>
            {
                var place = places[o.Id] = PlaceOf(o, zones);
                return (Step: s, O: o with { Maps = MapsOf(o, place) });
            })).ToList();
            conditions += objectives.Count(x => x.O.Type == "condition");
            var typed = objectives.Where(x => x.O.Type != "condition").ToList();
            var matchOf = new Dictionary<string, Line>(StringComparer.Ordinal);
            var byItems = new HashSet<string>(StringComparer.Ordinal);
            // Two passes: by the items a line links (or its maps), then item objectives by count alone (a line naming a
            // category of items, which resolves to no id). A match after the last one keeps the order where it can.
            foreach (var pass in new[] { 1, 2 })
            {
                var last = -1;
                foreach (var (_, o) in typed)
                {
                    if (matchOf.ContainsKey(o.Id))
                    {
                        last = matchOf[o.Id].Index;
                        continue;
                    }
                    var candidates = lines.Where(l => !used.Contains(l.Index) && l.Type == o.Type && (pass == 1
                        ? IsItemType(o.Type) ? l.Text.Links.Any(k => cat.Names(k.Target, o.Items))
                            : o.Maps.Count == 0 && l.Maps.Count == 0 || SameMaps(o.Maps, cat).Overlaps(l.Maps)
                        : IsItemType(o.Type) && o.Count is not null && l.Count == o.Count))
                        .OrderBy(l => l.Count == o.Count ? 0 : 1).ToList();
                    var pick = candidates.FirstOrDefault(l => l.Index > last) ?? candidates.FirstOrDefault();
                    if (pick is null)
                        continue;
                    used.Add(pick.Index);
                    matchOf[o.Id] = pick;
                    if (pass == 1)
                        byItems.Add(o.Id);
                    last = pick.Index;
                }
            }
            var index = 0;
            foreach (var (step, o) in typed)
            {
                matchOf.TryGetValue(o.Id, out var line);
                if (line is not null)
                    matched.Add((o, line));
                var at = Display(line);
                facts.Add(Make(chapter, page, step.Id, Objective, o.Id, index, JsonValue.Create(o.Type), line is null ? null : JsonValue.Create(line.Type), true, at));
                // Only a line matched by its items or maps is compared: one matched by its count alone says nothing more.
                var compared = line is not null && byItems.Contains(o.Id);
                if (compared && o.Count is { } count)
                {
                    var wikiCount = CountOf(line!, o.Type);
                    facts.Add(Make(chapter, page, step.Id, Count, o.Id, index, JsonValue.Create(count), wikiCount is { } n ? JsonValue.Create(n) : null,
                        wikiCount is not null, at));
                }
                if (compared && IsItemType(o.Type))
                {
                    // Links that name an item by its page (a trader's or a category's page names none).
                    var links = line!.Text.Links.Select(k => k.Target).Where(t => cat.Names(t, o.Items) || cat.ResolveItem(t, shortNames: false).Count > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    var wikiItems = Set(links.SelectMany(k => cat.Names(k, o.Items) ? o.Items.Where(i => cat.Names(k, [i])) : cat.ResolveItem(k, shortNames: false)));
                    var f = Make(chapter, page, step.Id, Items, o.Id, index, Set(o.Items), wikiItems, true, at,
                        equivalent: links.All(k => cat.Names(k, o.Items)));
                    facts.Add(f);
                    facts.Add(Make(chapter, page, step.Id, Fir, o.Id, index, JsonValue.Create(o.FoundInRaid), line!.Fir ? JsonValue.Create(true) : null, line.Fir, at));
                }
                if (PlaceBound(o) && places[o.Id] is null)
                {
                    if (line is null)
                        unplaced++;
                    else
                    {
                        var f = Make(chapter, page, step.Id, Place, o.Id, index, null, null, false, at);
                        f.Values.Spt = f.Values.Spt! with { Display = string.Join(", ", o.Zones) };
                        f.Values.Wiki!.Notes.Add("wiki: free text only");
                        f.Values.Judgement = new JsonObject { ["type"] = "zone", ["state"] = "pending" };
                        f.Notes.Add("zone judgement pending");
                        judgements++;
                        facts.Add(f);
                    }
                }
                index++;
            }
            foreach (var l in lines.Where(l => !used.Contains(l.Index)))
            {
                if (l.Type is null)
                {
                    untyped++;
                    continue;
                }
                var f = Make(chapter, page, chapter.Id, Objective, $"wiki:{page!.Page}:{l.Index}", index++, null, JsonValue.Create(l.Type), true, Display(l));
                f.MarkOnly = true;
                facts.Add(f);
            }
            if (page is not null)
            {
                var sptMaps = new JsonArray([.. SameMaps(typed.SelectMany(x => x.O.Maps), cat).Order(StringComparer.Ordinal).Select(m => (JsonNode)m)]);
                var wikiMaps = new JsonArray([.. lines.SelectMany(l => l.Maps).Distinct().Order(StringComparer.Ordinal).Select(m => (JsonNode)m)]);
                var maps = Make(chapter, page, chapter.Id, Maps, null, 0, sptMaps, wikiMaps.Count > 0 ? wikiMaps : null, wikiMaps.Count > 0, null);
                maps.MarkOnly = true;
                facts.Add(maps);
                if (matched.Count >= 2)
                {
                    var order = Make(chapter, page, chapter.Id, Order, null, 0, new JsonArray([.. matched.Select(m => (JsonNode)m.O.Id)]),
                        new JsonArray([.. matched.OrderBy(m => m.L.Index).Select(m => (JsonNode)m.O.Id)]), true, null);
                    order.MarkOnly = true;
                    facts.Add(order);
                }
            }
        }
        manifest.Counts["story chapters"] = story.Chapters.Count;
        manifest.Counts["story steps"] = story.Chapters.Sum(c => c.Steps.Count);
        manifest.Counts["story steps without a template"] = story.MissingSteps;
        manifest.Counts["story objectives"] = story.Chapters.SelectMany(c => c.Steps).Sum(s => story.Steps[s].Objectives.Count);
        manifest.Counts["story objectives of type condition"] = conditions;
        manifest.Counts["story chapters without a wiki page"] = unmatchedChapters;
        manifest.Counts["story wiki lines without a verb"] = untyped;
        manifest.Counts["story places without a zone or wiki line"] = unplaced;
        manifest.Counts["judgements pending zone"] = judgements;
        if (story.UnknownLocations.Count > 0)
            manifest.Notes.Add("spt: location names without a tarkov.dev map: " + string.Join(", ", story.UnknownLocations));
        return facts;

        QuestFact Make(SptQuest chapter, StoryPage? wiki, string quest, string kind, string? target, int factIndex, JsonNode? sptValue,
            JsonNode? wikiValue, bool usable, string? display, bool equivalent = false)
        {
            return new QuestFact
            {
                Fact = $"{quest}|{kind}|{target}|story", Quest = quest, QuestName = chapter.Name ?? chapter.Id, Trader = "",
                Modes = ["pve", "regular"], Kind = kind, Target = target, FactIndex = factIndex, Equivalent = equivalent,
                Values = new FactValues
                {
                    Spt = new FactSource(sptValue?.DeepClone(), (JsonObject)sptFrom.DeepClone()),
                    Wiki = wiki is null ? null : new FactSource(wikiValue?.DeepClone(), new JsonObject { ["page"] = wiki.Page, ["rev"] = wiki.Revision })
                        { Usable = usable && wikiValue is not null, Display = display },
                },
            };
        }
    }

    // A line's count: for items, its first number outside links ("Hand over 5 [[…]]"); for other objectives only a number
    // of times or targets ("visit [[Customs]] 3 times", "Eliminate any 3 targets"), not a number in a name ("Item 1156").
    private static int? CountOf(Line l, string type) => IsItemType(type) ? l.Count
        : Regex.Match(WikiText.StripMarkup(l.Text.Plain), @"\b(\d[\d,]*)\s+(times|targets|PMCs?|Scavs?|enemies|kills)\b", RegexOptions.IgnoreCase)
            is { Success: true } m && int.TryParse(m.Groups[1].Value.Replace(",", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;

    // A wiki line's place on its page, without its words: "line 4".
    private static string? Display(Line? l) => l is null ? null : "line " + (l.Index + 1).ToString(CultureInfo.InvariantCulture);

    private static bool IsItemType(string type) => type is "giveItem" or "findItem" or "plantItem";

    // Map ids folded onto their wiki page: Night Factory is Factory, as the wiki names it.
    private static HashSet<string> SameMaps(IEnumerable<string> ids, Catalogue cat) =>
        MapIds(ids.Select(id => cat.MapTitles.GetValueOrDefault(id)).OfType<string>(), cat).ToHashSet(StringComparer.Ordinal);

    private static List<string> MapIds(IEnumerable<string> titles, Catalogue cat)
    {
        var wanted = titles.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return cat.MapTitles.Where(m => wanted.Contains(m.Value)).Select(m => m.Key).Distinct().Order(StringComparer.Ordinal).ToList();
    }

    private static JsonArray Set(IEnumerable<string> ids) =>
        new([.. ids.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(i => (JsonNode)i)]);

    /// <summary>
    /// The corrections file's added quests: each chapter, then its steps in order. Ids are the game's (SPT's template
    /// and condition ids); a chapter has no trader. A count, item list or found in raid the wiki gives and SPT differs on
    /// takes the wiki's value (R3), with SPT's as <c>other</c>; the chapter's maps and order differing are marks only,
    /// with the wiki's as <c>other</c>.
    /// </summary>
    public static List<JsonObject> Entries(SptStory story, IReadOnlyList<QuestFact> facts, IReadOnlyDictionary<string, List<GameZone>> zones,
        IReadOnlySet<string> traders)
    {
        var byFact = facts.Where(f => IsStory(f.Kind)).ToDictionary(f => f.Fact, StringComparer.Ordinal);
        QuestFact? Find(string quest, string kind, string? target) => byFact.GetValueOrDefault($"{quest}|{kind}|{target}|story");
        var entries = new List<JsonObject>();
        foreach (var chapter in story.Chapters.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            var entry = Quest(chapter, null);
            entry["steps"] = new JsonArray([.. chapter.Steps.Select(s => (JsonNode)s)]);
            var other = new JsonObject();
            foreach (var (kind, field) in new[] { (Maps, "maps"), (Order, "order") })
                if (Find(chapter.Id, kind, null) is { Differ: true, Values.Wiki: { Usable: true, Value: { } value } })
                    other[field] = value.DeepClone();
            if (other.Count > 0)
                entry["other"] = other;
            if (Find(chapter.Id, Maps, null)?.Values.Wiki?.From is { } from)
                entry["wiki"] = new JsonObject { ["page"] = from["page"]?.DeepClone(), ["rev"] = from["rev"]?.DeepClone() };
            entries.Add(entry);
            foreach (var stepId in chapter.Steps)
            {
                var step = story.Steps[stepId];
                var stepEntry = Quest(step, step.Trader is { } t && traders.Contains(t) ? t : null);
                stepEntry["chapter"] = chapter.Id;
                stepEntry["objectives"] = new JsonArray([.. step.Objectives.Select(o => (JsonNode)ObjectiveEntry(step, o))]);
                entries.Add(stepEntry);
            }
        }
        return entries;

        JsonObject ObjectiveEntry(SptQuest step, SptObjective o)
        {
            var entry = new JsonObject { ["id"] = o.Id, ["type"] = o.Type };
            if (o.Type == "condition")
                entry["kind"] = o.Kind;
            var other = new JsonObject();
            JsonNode? Decided(string kind, string field, JsonNode? spt)
            {
                if (Find(step.Id, kind, o.Id) is not { } f || f.Rule != "R3 wiki" || !f.Differ)
                    return spt;
                other[field] = spt?.DeepClone();
                return f.Result.Value?.DeepClone();
            }
            entry["count"] = Decided(Count, "count", o.Count is { } n ? JsonValue.Create(n) : null);
            entry["items"] = Decided(Items, "items", Set(o.Items));
            entry["foundInRaid"] = Decided(Fir, "foundInRaid", JsonValue.Create(o.FoundInRaid));
            var place = PlaceOf(o, zones);
            entry["maps"] = Set(MapsOf(o, place));
            entry["zones"] = new JsonArray([.. o.Zones.Select(z => (JsonNode)z)]);
            entry["place"] = place;
            entry["optional"] = false;
            if (o.Parent is { } parent)
                entry["parent"] = parent;
            if (other.Count > 0)
                entry["other"] = other;
            return entry;
        }

        static JsonObject Quest(SptQuest q, string? trader) => new()
        {
            ["id"] = q.Id, ["gameId"] = q.Id, ["name"] = q.Name, ["trader"] = trader, ["minLevel"] = q.MinLevel,
            ["kappa"] = false, ["story"] = true,
            ["unlockedBy"] = new JsonArray([.. q.UnlockedBy.OrderBy(p => p.Quest, StringComparer.Ordinal).ThenBy(p => p.State, StringComparer.Ordinal)
                .Select(p => (JsonNode)new JsonArray(p.Quest, p.State))]),
            ["objectives"] = new JsonArray(),
        };
    }

    /// <summary>The story facts' cross-check tally by relation (agree, differ, only SPT, only the wiki), kept in the
    /// manifest's counts; places waiting for a judgement are counted apart.</summary>
    public static void Tally(IReadOnlyList<QuestFact> facts, QuestRunManifest manifest)
    {
        foreach (var relation in new[] { "agree", "differ", "only SPT", "only the wiki" })
            manifest.Counts["story " + relation] = facts.Count(f => f.Kind != Place && f.Relation == relation);
    }

    public static string Summary(QuestRunManifest manifest)
    {
        int Of(string key) => manifest.Counts.GetValueOrDefault(key);
        return $"story: {Of("story chapters")} chapters, {Of("story steps")} steps ({Of("story steps without a template")} without a template), "
            + $"{Of("story objectives")} objectives ({Of("story objectives of type condition")} of type condition); "
            + $"wiki cross-check agree {Of("story agree")}, differ {Of("story differ")}, only SPT {Of("story only SPT")}, "
            + $"only the wiki {Of("story only the wiki")}; zone judgements pending {Of("judgements pending zone")}";
    }
}
