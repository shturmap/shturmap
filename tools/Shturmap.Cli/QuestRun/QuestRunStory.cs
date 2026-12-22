using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.Wiki;
using Shturmap.Cli.WikiMaps;
using Shturmap.Core.Quests;

namespace Shturmap.Cli.QuestRun;

/// <summary>A story chapter's wiki page as the run read it.</summary>
internal sealed record StoryPage(long Page, long Revision, string Title, string Source);

/// <summary>A zone volume of the game's files: its map and center, and the families and size the zone judgement shows.</summary>
internal sealed record GameZone(string Map, double X, double Y, double Z, IReadOnlyList<long>? Families = null, double[]? Size = null)
{
    /// <summary>The box's footprint (x, z) and its heights, where the zone files give its corners.</summary>
    public IReadOnlyList<(double X, double Z)> Footprint { get; init; } = [];
    public double Bottom { get; init; } = double.NaN;
    public double Top { get; init; } = double.NaN;
}

/// <summary>
/// The story chapters (owner, 2026-12-18): their steps and objectives come from SPT's quest templates, cross-checked
/// against the wiki's chapter pages. The pages are free text: an objective line is matched to an SPT objective by its
/// words against SPT's English text of it, else by its verb, the items it links and its maps (DESIGN.md §3), and only
/// what both sides give is compared (counts, items, found in raid, the chapter's maps and the order of its objectives).
/// A line code leaves unmatched is a match judgement, and a place SPT does not give, whose objective the wiki
/// describes, a zone judgement (<see cref="QuestRunJudge"/>): their answers come from the judgement book, and no model
/// is asked here.
/// </summary>
internal static partial class QuestRunStory
{
    public const string Objective = "story objective", Count = "story count", Items = "story items", Fir = "story found in raid",
        Maps = "story maps", Order = "story order", Place = "story place";

    public static readonly string[] Kinds = [Objective, Count, Items, Fir, Maps, Order, Place];

    public static bool IsStory(string kind) => kind.StartsWith("story ", StringComparison.Ordinal);

    private sealed record Line(int Index, string? Type, IReadOnlyList<string> Maps, WikiObjectiveLine Text, int? Count, bool Fir);

    /// <summary>An objective's maps: its condition's own; else its place's map in the game's files; else, for an
    /// objective done on a map, its step's map; else the maps of its named zone volumes.</summary>
    public static List<string> MapsOf(SptObjective o, JsonObject? place, IReadOnlyDictionary<string, List<GameZone>>? zones = null)
    {
        if (o.Maps.Count > 0)
            return [.. o.Maps];
        if (place?["map"]?.GetValue<string>() is { } map)
            return [map];
        if (o.Location is { } location && o.Type is "visit" or "plantItem" or "shoot" or "extract")
            return [location];
        var named = o.Zones.SelectMany(z => zones?.GetValueOrDefault(z) ?? []).Select(z => z.Map).Distinct().Order(StringComparer.Ordinal).ToList();
        return o.Location is { } on && named.Contains(on) ? [on] : named;
    }

    /// <summary>The wiki's verbs for the objective types SPT's conditions map to.</summary>
    internal static string? Verb(string plain)
    {
        var text = OptionalMark().Replace(plain, "").TrimStart();
        foreach (var (pattern, type) in new[]
        {
            ("^hand over", "giveItem"), ("^(find|obtain|collect|get|retrieve)\\b", "findItem"), ("^(eliminate|kill|neutralize)\\b", "shoot"),
            ("^(stash|plant|place|leave|hide|install|repair|burn)\\b", "plantItem"), ("^(survive and extract|escape|return to the hideout)\\b", "extract"),
            ("^(locate|reach|visit|access|search|investigate|find a way|check|explore|inspect|pass|enter|board|drain|thaw|rescue"
                + "|gain access|turn on|restore power)\\b", "visit"),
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
            list.Add(new GameZone(map, c[0]!.GetValue<double>(), c[1]!.GetValue<double>(), c[2]!.GetValue<double>(),
                (z["families"] as JsonArray ?? []).Select(f => f is JsonValue v && v.TryGetValue<long>(out var n) ? n : 0).Where(n => n != 0).ToList(),
                z["size"] is JsonArray { Count: 3 } size ? [.. size.Select(x => x!.GetValue<double>())] : null)
            {
                Footprint = MapCalibrator.Hull((z["corners"] as JsonArray ?? []).OfType<JsonArray>().Where(k => k.Count == 3)
                    .Select(k => (k[0]!.GetValue<double>(), k[2]!.GetValue<double>()))),
                Bottom = z["bottom"] is JsonValue bottom ? bottom.GetValue<double>() : double.NaN,
                Top = z["top"] is JsonValue top ? top.GetValue<double>() : double.NaN,
            });
        }
        return zones;
    }

    /// <summary>The place of an objective in the game's files: when exactly one of its zone ids is found there (on its
    /// maps, where it names any) and on one map. A zone id on several maps, where the condition names none, is taken
    /// on its step's map when it is found there. The center is given when that zone is one volume.</summary>
    public static JsonObject? PlaceOf(SptObjective o, IReadOnlyDictionary<string, List<GameZone>> zones)
    {
        var found = o.Zones.Select(z => (Id: z, Volumes: (zones.GetValueOrDefault(z) ?? []).Where(v => o.Maps.Count == 0 || o.Maps.Contains(v.Map)).ToList()))
            .Where(z => z.Volumes.Count > 0).ToList();
        if (found.Count != 1 || found[0].Volumes.Select(v => v.Map).Distinct().Count() != 1)
            return o.Maps.Count == 0 && o.Location is { } location && found.Count > 0 ? PlaceOf(o with { Maps = [location], Location = null }, zones) : null;
        var (id, volumes) = found[0];
        var place = new JsonObject { ["map"] = volumes[0].Map, ["zone"] = id };
        if (volumes.Count == 1)
            place["center"] = new JsonArray(Math.Round(volumes[0].X, 2), Math.Round(volumes[0].Y, 2), Math.Round(volumes[0].Z, 2));
        return place;
    }

    // Objectives that happen at a place: those SPT gives zones for, and visits and plants.
    private static bool PlaceBound(SptObjective o) => o.Type != "condition" && (o.Zones.Count > 0 || o.Type is "visit" or "plantItem");

    /// <summary>The story facts. With a judgement book, lines code leaves unmatched and places without a zone are
    /// asked (or answered from it); <paramref name="named"/> holds the zones tarkov.dev's objectives name, as "map|id".
    /// A place whose chapter page has a wiki map mark near its candidates is a place question, with the mark's crop,
    /// instead of a zone question (owner, 2026-12-18), unless a model answered the zone question already.</summary>
    public static List<QuestFact> Facts(SptStory story, SourceItem spt, IReadOnlyList<StoryPage> pages, Catalogue cat,
        IReadOnlyDictionary<string, List<GameZone>> zones, QuestRunManifest manifest, JudgementBook? book = null, IReadOnlySet<string>? named = null,
        IReadOnlyList<MapMark>? marks = null)
    {
        var facts = new List<QuestFact>();
        var sptFrom = new JsonObject { ["file"] = "spt/" + QuestRunSpt.Key, ["commit"] = spt.Revision, ["sha"] = spt.Hash };
        int judgements = 0, unplaced = 0, untyped = 0, conditions = 0, unmatchedChapters = 0, pendingMatch = 0, byModel = 0, byText = 0, tiedByText = 0;
        named ??= new HashSet<string>();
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
                return (Step: s, O: o with { Maps = MapsOf(o, place, zones) });
            })).ToList();
            conditions += objectives.Count(x => x.O.Type == "condition");
            var typed = objectives.Where(x => x.O.Type != "condition").ToList();
            var matchOf = new Dictionary<string, Line>(StringComparer.Ordinal);
            var byItems = new HashSet<string>(StringComparer.Ordinal);
            var stepOf = objectives.GroupBy(x => x.O.Id).ToDictionary(g => g.Key, g => g.First().Step.Id, StringComparer.Ordinal);
            var objectiveOf = objectives.GroupBy(x => x.O.Id).ToDictionary(g => g.Key, g => g.First().O, StringComparer.Ordinal);
            bool Follows(string later, string earlier)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var next = new Stack<string>([later]);
                while (next.TryPop(out var step))
                    foreach (var (quest, _) in story.Steps.GetValueOrDefault(step)?.UnlockedBy ?? [])
                        if (chapter.Steps.Contains(quest) && seen.Add(quest))
                        {
                            if (quest == earlier)
                                return true;
                            next.Push(quest);
                        }
                return false;
            }
            // Objectives in parts none of which follows another along the chapter (its endings), one in each part.
            bool Alternatives(IReadOnlyList<string> ids) => ids.Count >= 2 && ids.Select(i => stepOf[i]).Distinct().Count() == ids.Count
                && ids.All(a => ids.All(b => a == b || !Follows(stepOf[a], stepOf[b])));
            // What a line's links and maps say of an objective: the items it links, or the maps it names.
            bool Fits(Line l, SptObjective o) => IsItemType(o.Type) ? l.Text.Links.Any(k => cat.Names(k.Target, o.Items))
                : o.Maps.Count == 0 && l.Maps.Count == 0 || SameMaps(o.Maps, cat).Overlaps(l.Maps);
            // First by words (DESIGN.md §3): a line whose words are an objective's goes to it, and never to another.
            var textOf = page is null ? new Dictionary<int, List<string>>()
                : TextMatches(lines.Select(l => (l.Index, l.Text.Plain)).ToList(), objectives.Select(x => (x.O.Id, x.O.Text)).ToList());
            var textBound = textOf.Values.SelectMany(v => v).ToHashSet(StringComparer.Ordinal);
            var inSet = new HashSet<string>(StringComparer.Ordinal);
            var tied = new Dictionary<int, List<string>>();
            void Take(Line l, string id)
            {
                used.Add(l.Index);
                matchOf[id] = l;
                byItems.Add(id);
            }
            foreach (var group in lines.Where(l => textOf.ContainsKey(l.Index)).GroupBy(l => string.Join(",", textOf[l.Index])))
            {
                var ls = group.ToList();
                var os = textOf[ls[0].Index];
                byText += ls.Count;
                if (os.Count == 1)
                {
                    // Lines repeating one objective's words are its words; the one with its count is compared.
                    var o = objectiveOf[os[0]];
                    var withCount = ls.Where(l => CountOf(l, o.Type) == o.Count).ToList();
                    Take(withCount.Count == 1 ? withCount[0] : ls[0], o.Id);
                    used.UnionWith(ls.Select(l => l.Index));
                    continue;
                }
                // Several objectives with the line's words: their items, maps and counts pair them where that leaves one
                // line for one objective; a single line left stands for alternatives; the rest is a model's question.
                var left = os.ToList();
                var free = ls.ToList();
                for (var paired = true; paired && free.Count > 0;)
                {
                    paired = false;
                    var fits = free.ToDictionary(l => l.Index, l => Narrow(l, left.Select(i => objectiveOf[i]).ToList()));
                    foreach (var l in free.ToList())
                        if (fits[l.Index] is [var only] && free.Count(m => fits[m.Index].Contains(only)) == 1)
                        {
                            Take(l, only);
                            left.Remove(only);
                            free.Remove(l);
                            paired = true;
                        }
                }
                if (free is [var single] && Alternatives(left))
                {
                    foreach (var i in left)
                    {
                        Take(single, i);
                        inSet.Add(i);
                    }
                    free.Clear();
                }
                // Lines left with no objective but conditions, or none (repeating the paired ones' words), are theirs.
                if (left.All(i => objectiveOf[i].Type == "condition"))
                    used.UnionWith(free.Select(l => l.Index));
                else
                {
                    foreach (var l in free)
                        tied[l.Index] = left;
                    byText -= free.Count;
                    tiedByText += free.Count;
                }
            }
            List<string> Narrow(Line l, List<SptObjective> os)
            {
                var fit = os.Where(o => Fits(l, o)).ToList();
                if (fit.Count > 0)
                    os = fit;
                var counted = os.Where(o => o.Count is not null && CountOf(l, o.Type) == o.Count).ToList();
                return (counted.Count > 0 ? counted : os).Select(o => o.Id).ToList();
            }
            // Then lines without such words, to the objectives no line's words match: by the items a line links (or its
            // maps), then item objectives by count alone (a line naming a category of items, which resolves to no id),
            // only where that leaves one line for one objective. The page's order decides nothing.
            foreach (var pass in new[] { 1, 2 })
                for (var paired = true; paired;)
                {
                    paired = false;
                    var free = typed.Select(x => x.O).Where(o => !matchOf.ContainsKey(o.Id) && !textBound.Contains(o.Id)).ToList();
                    var fits = free.ToDictionary(o => o.Id, o => lines.Where(l => !used.Contains(l.Index) && !textOf.ContainsKey(l.Index) && l.Type == o.Type
                        && (pass == 1 ? Fits(l, o) : IsItemType(o.Type) && o.Count is not null && l.Count == o.Count)).ToList());
                    foreach (var o in free)
                        if (fits[o.Id] is [var only] && !used.Contains(only.Index) && free.Count(p => fits[p.Id].Contains(only)) == 1)
                        {
                            used.Add(only.Index);
                            matchOf[o.Id] = only;
                            if (pass == 1)
                                byItems.Add(o.Id);
                            paired = true;
                        }
                }
            // Lines code left unmatched, the verbless ones too, are match judgements against the objectives code left
            // unmatched: a line tied by its words against those it is tied to, any other against those no line's words
            // match. Those stay the candidates whatever a model answers, so an answer never changes another's input.
            var unsure = new HashSet<int>();
            if (book is not null && page is not null)
            {
                var open = typed.Where(x => !matchOf.ContainsKey(x.O.Id)).ToList();
                var targets = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var l in lines.Where(l => !used.Contains(l.Index)))
                {
                    var mine = open.Where(x => tied.TryGetValue(l.Index, out var ids) ? ids.Contains(x.O.Id) : !textBound.Contains(x.O.Id)).ToList();
                    if (mine.Count == 0)
                        continue;
                    var candidates = mine.Select(x => MatchCandidate(chapter, x.Step, x.O, cat)).ToList();
                    var answer = book.Ask(MatchQuestion(chapter, page, lines, l, candidates, mine.Select(x => x.O.Id), targets));
                    if (answer is null)
                        pendingMatch++;
                    else if (answer.Word == "unsure")
                        unsure.Add(l.Index);
                    else if (answer.Word is { } id && mine.Any(x => x.O.Id == id) && !matchOf.ContainsKey(id))
                    {
                        // A matched line is compared like one code matched by its items or maps.
                        Take(l, id);
                        byModel++;
                    }
                    // A line that stands for each of a set of alternatives (a chapter's endings) matches all of them.
                    else if (QuestRunJudge.SetIds(answer.Answer) is { Count: >= 2 } set
                        && set.All(i => mine.Any(x => x.O.Id == i) && !matchOf.ContainsKey(i)))
                    {
                        foreach (var i in set)
                            Take(l, i);
                        byModel++;
                    }
                }
                // Known answers for the model check: lines code matched by their words, items or maps, each to one
                // objective. Some with their objective among the candidates, some without it (the answer is none), where
                // no candidate looks alike.
                foreach (var (step, o) in typed.Where(x => byItems.Contains(x.O.Id) && matchOf.ContainsKey(x.O.Id) && !inSet.Contains(x.O.Id)
                    && !open.Any(y => y.O.Id == x.O.Id)))
                {
                    var l = matchOf[o.Id];
                    var withIt = typed.Where(x => x.O.Id == o.Id || open.Any(y => y.O.Id == x.O.Id)).ToList();
                    var lookAlike = open.Any(x => x.O.Type == o.Type && x.O.Items.SequenceEqual(o.Items) && x.O.Count == o.Count);
                    var none = !lookAlike && QuestRunReader.Hash(o.Id)[0] < '4';
                    var list = none ? open : withIt;
                    if (list.Count == 0)
                        continue;
                    var question = MatchQuestion(chapter, page, lines, l, list.Select(x => MatchCandidate(chapter, x.Step, x.O, cat)).ToList(), list.Select(x => x.O.Id),
                        new Dictionary<string, int>(StringComparer.Ordinal));
                    book.Known.Add(new KnownJudgement(question, none ? "none" : o.Id));
                }
            }
            var index = 0;
            foreach (var (step, o) in objectives.Where(x => x.O.Type != "condition" || matchOf.ContainsKey(x.O.Id)))
            {
                matchOf.TryGetValue(o.Id, out var line);
                if (line is not null)
                    matched.Add((o, line));
                var at = Display(line);
                // A line matched by its words repeats the objective's text, so it has the objective's type, whatever its verb.
                var wikiType = line is null ? null : textOf.ContainsKey(line.Index) ? o.Type : line.Type;
                facts.Add(Make(chapter, page, step.Id, Objective, o.Id, index, JsonValue.Create(o.Type), wikiType is null ? null : JsonValue.Create(wikiType), true, at));
                // A hand-over, or what the game keeps to itself, is done with a trader: a map its line links is only spoken
                // of ("Ask [[Mechanic]] for help decoding the hard drives from the [[Icebreaker]]").
                var lineMaps = o.Type == "giveItem" || o.Kind == "GlobalVariableValue" ? [] : line?.Maps ?? [];
                if (o.Maps.Count > 0 || lineMaps.Count > 0)
                    facts.Add(Make(chapter, page, step.Id, Maps, o.Id, index, Set(o.Maps),
                        lineMaps.Count > 0 ? Set(lineMaps) : null, lineMaps.Count > 0, at,
                        equivalent: line is not null && SameMaps(o.Maps, cat).SetEquals(lineMaps)));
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
                    // A line naming the game's own quest item agrees, whatever else it links (the key of the room it is
                    // in). One linking a thing tarkov.dev has no item for says nothing certain: the game's item stands.
                    var targets = line.Text.Links.Select(k => k.Target).ToList();
                    var questItem = targets.Any(t => cat.NamesQuestItem(t, o.Items));
                    var agrees = questItem || links.All(k => cat.Names(k, o.Items));
                    var unknown = targets.Any(t => cat.ResolveItem(t).Count == 0 && !cat.Names(t, o.Items) && !cat.IsMap(t) && cat.QuestByTitle(t) is null
                        && !cat.TraderNames.Values.Contains(t) && !string.Equals(t, "Found in raid", StringComparison.OrdinalIgnoreCase));
                    var f = Make(chapter, page, step.Id, Items, o.Id, index, Set(o.Items), questItem ? Set(o.Items) : wikiItems, agrees || !unknown, at,
                        equivalent: agrees);
                    facts.Add(f);
                    // The game's item stands, but another item the line links may be a real disagreement: listed to look at.
                    if (!agrees && unknown && links.Any(k => !cat.Names(k, o.Items)))
                        manifest.Notes.Add($"story item, the game's kept: {step.Id} {o.Id}: the wiki's line links {string.Join(", ", targets)}");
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
                        var zoneMaps = QuestRunJudge.ZoneMaps(o.Maps, o.Zones, zones);
                        var zoneCandidates = QuestRunJudge.ZoneCandidates(o.Type, zoneMaps, zones, named, o.Zones, cat.MapTitles);
                        var zoneQuestion = book is null || zoneCandidates.Count == 0 ? null : ZoneQuestion(chapter, page!, lines, step, o, line, zoneCandidates, cat);
                        var placeQuestion = zoneQuestion is null || book!.Answers(zoneQuestion) ? null
                            : PlaceQuestion(chapter, page!, lines, step, o, line, zoneCandidates, zones, marks ?? [], cat);
                        var answer = placeQuestion is not null ? book!.Ask(placeQuestion) : zoneQuestion is null ? null : book!.Ask(zoneQuestion);
                        var state = book is not null && zoneCandidates.Count == 0 ? "none" : answer?.Word switch
                        {
                            null => "pending", "none" => "none", "unsure" => "unsure", _ => "answered",
                        };
                        var judgement = new JsonObject
                        {
                            ["type"] = placeQuestion is null ? QuestRunJudge.ZoneJudgement : QuestRunJudge.PlaceJudgement, ["state"] = state,
                        };
                        if (placeQuestion is not null)
                            judgement["key"] = placeQuestion.Key;
                        if (answer is not null)
                        {
                            judgement["answer"] = answer.Answer.DeepClone();
                            judgement["model"] = answer.Model;
                            judgement["run"] = answer.Run;
                        }
                        // The model's reading of the wiki's line gives the place: inferred, never confirmed.
                        if (state == "answered" && QuestRunJudge.PlaceOf(answer!.Word!, zoneMaps, zones) is { } place)
                            f.Values.Wiki = f.Values.Wiki with { Value = place, Usable = true };
                        f.Values.Judgement = judgement;
                        var asked = placeQuestion is null ? "zone" : "place";
                        f.Notes.Add(state switch
                        {
                            "pending" => asked + " judgement pending", "answered" => asked + " judgement answered",
                            _ => book is not null && zoneCandidates.Count == 0 ? "zone: no candidate on the objective's maps" : "zone judgement " + state,
                        });
                        if (state == "pending" && placeQuestion is null)
                            judgements++;
                        facts.Add(f);
                    }
                }
                index++;
            }
            foreach (var l in lines.Where(l => !used.Contains(l.Index)))
            {
                if (l.Type is null && !unsure.Contains(l.Index))
                {
                    untyped++;
                    continue;
                }
                var f = Make(chapter, page, chapter.Id, Objective, $"wiki:{page!.Page}:{l.Index}", index++, null,
                    l.Type is null ? null : JsonValue.Create(l.Type), true, Display(l));
                f.MarkOnly = true;
                // A model unsure which objective the line describes: the owner's open item.
                if (unsure.Contains(l.Index))
                {
                    f.Values.Judgement = new JsonObject { ["type"] = QuestRunJudge.MatchJudgement, ["state"] = "unsure" };
                    f.Notes.Add("match judgement unsure");
                }
                facts.Add(f);
            }
            if (page is not null)
            {
                var sptMaps = new JsonArray([.. SameMaps(objectives.SelectMany(x => x.O.Maps), cat).Order(StringComparer.Ordinal).Select(m => (JsonNode)m)]);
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
        manifest.Counts["judgements pending match"] = pendingMatch;
        manifest.Counts["story lines matched by a model"] = byModel;
        manifest.Counts["story lines matched by text"] = byText;
        manifest.Counts["story lines tied by text"] = tiedByText;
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

    /// <summary>How alike a wiki line's words and SPT's text of an objective must be, at least, for a match without a
    /// model where they are not equal (<see cref="TextMatches"/>): one less their edit distance over the longer one's
    /// length, of their <see cref="TextKey"/>s.</summary>
    public const double NearTextMin = 0.92;

    /// <summary>A text's words as the match compares them: lower case, without "(Optional)", possessive 's, punctuation,
    /// numbers (the wiki's lines give counts SPT's texts leave out), articles and "any", a plural s cut.</summary>
    internal static string TextKey(string text)
    {
        var s = OptionalMark().Replace(WikiText.StripMarkup(text), "").ToLowerInvariant().Replace('\u2019', '\'');
        s = Regex.Replace(s, @"'s\b", "");
        var words = Regex.Split(s, @"[^\p{L}\p{Nd}]+").Where(w => w.Length > 0 && !w.All(char.IsDigit) && w is not ("a" or "an" or "the" or "any"))
            .Select(w => w.Length > 3 && w.EndsWith('s') && !w.EndsWith("ss", StringComparison.Ordinal) ? w[..^1] : w);
        return string.Join(' ', words);
    }

    /// <summary>One less the edit distance of two texts over the longer one's length: 1 for equal texts.</summary>
    internal static double Alike(string a, string b)
    {
        if (a == b)
            return 1;
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var (diagonal, row0) = (row[0], i);
            row[0] = row0;
            for (var j = 1; j <= b.Length; j++)
            {
                var above = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = above;
            }
        }
        return 1 - (double)row[b.Length] / Math.Max(a.Length, b.Length);
    }

    /// <summary>
    /// The objectives each wiki line's words match, in the objectives' order: those whose text has the line's
    /// <see cref="TextKey"/>; else, for a line and an objective neither of which has an equal one, the objective whose
    /// text is at least <see cref="NearTextMin"/> alike, where it is the line's single best and the line its single best.
    /// Lines without a match are left out.
    /// </summary>
    internal static Dictionary<int, List<string>> TextMatches(IReadOnlyList<(int Line, string Text)> lines, IReadOnlyList<(string Id, string? Text)> objectives)
    {
        var keys = objectives.Where(o => o.Text is not null).Select(o => (o.Id, Key: TextKey(o.Text!))).Where(o => o.Key.Length > 0).ToList();
        var lineKeys = lines.Select(l => (l.Line, Key: TextKey(l.Text))).Where(l => l.Key.Length > 0).ToList();
        var matches = new Dictionary<int, List<string>>();
        foreach (var (line, key) in lineKeys)
            if (keys.Where(o => o.Key == key).Select(o => o.Id).ToList() is { Count: > 0 } equal)
                matches[line] = equal;
        var exact = matches.Values.SelectMany(v => v).ToHashSet(StringComparer.Ordinal);
        var restLines = lineKeys.Where(l => !matches.ContainsKey(l.Line)).ToList();
        var restObjectives = keys.Where(o => !exact.Contains(o.Id)).ToList();
        var score = restLines.ToDictionary(l => l.Line, l => restObjectives.ToDictionary(o => o.Id, o => Alike(l.Key, o.Key), StringComparer.Ordinal));
        static bool Single<T>(IEnumerable<(T, double)> scores, T best) where T : notnull =>
            scores.OrderByDescending(x => x.Item2).ToList() is [var first, ..] list && EqualityComparer<T>.Default.Equals(first.Item1, best)
            && (list.Count == 1 || list[1].Item2 < first.Item2);
        foreach (var (line, _) in restLines)
        {
            if (score[line].Count == 0 || score[line].MaxBy(x => x.Value) is not { Value: >= NearTextMin } best)
                continue;
            if (Single(score[line].Select(x => (x.Key, x.Value)), best.Key) && Single(restLines.Select(l => (l.Line, score[l.Line][best.Key])), line))
                matches[line] = [best.Key];
        }
        return matches;
    }

    // An SPT objective as a match judgement's candidate: its step and typed fields, with names for its ids.
    private static JsonObject Candidate(SptQuest step, SptObjective o, Catalogue cat)
    {
        var c = new JsonObject { ["id"] = o.Id, ["step"] = step.Id };
        if (step.Name is { } name)
            c["stepName"] = name;
        c["type"] = o.Type;
        if (o.Count is { } count)
            c["count"] = count;
        if (o.Items.Count > 0)
            c["items"] = new JsonArray([.. o.Items.Select(i => (JsonNode)QuestRunJudge.Named(i, cat.ItemName(i)))]);
        if (o.FoundInRaid)
            c["foundInRaid"] = true;
        if (o.Maps.Count > 0)
            c["maps"] = new JsonArray([.. o.Maps.Select(m => (JsonNode)QuestRunJudge.Named(m, cat.MapTitles.GetValueOrDefault(m, m)))]);
        if (o.Zones.Count > 0)
            c["zones"] = new JsonArray([.. o.Zones.Select(z => (JsonNode)z)]);
        return c;
    }

    // A match judgement's candidate also tells the steps apart that repeat objectives (a chapter's branches): the step's
    // part number in the chapter, its trader, the parts it follows, and the objective's place among the step's.
    private static JsonObject MatchCandidate(SptQuest chapter, SptQuest step, SptObjective o, Catalogue cat)
    {
        var c = Candidate(step, o, cat);
        c["part"] = chapter.Steps.ToList().IndexOf(step.Id) + 1;
        if (step.Trader is { } trader)
            c["stepTrader"] = cat.TraderNames.GetValueOrDefault(trader, trader);
        var after = step.UnlockedBy.Where(u => chapter.Steps.Contains(u.Quest)).Select(u => (JsonNode)new JsonObject
        {
            ["part"] = chapter.Steps.ToList().IndexOf(u.Quest) + 1, ["state"] = u.State,
        }).ToArray();
        if (after.Length > 0)
            c["after"] = new JsonArray(after);
        c["order"] = step.Objectives.Select(x => x.Id).ToList().IndexOf(o.Id) + 1;
        return c;
    }

    // A line's words for a judgement: its text without markup, and the line it hangs under, if any.
    private static void Describe(JsonObject input, IReadOnlyList<Line> lines, Line l)
    {
        input["line"] = l.Text.Plain;
        if (l.Text.Depth > 1 && lines.Take(l.Index).LastOrDefault(p => p.Text.Depth < l.Text.Depth) is { } parent)
            input["under"] = parent.Text.Plain;
    }

    // Keyed by the line's words (not its place on the page, which an edit above it moves), numbered where repeated.
    private static Judgement MatchQuestion(SptQuest chapter, StoryPage page, IReadOnlyList<Line> lines, Line l, List<JsonObject> candidates,
        IEnumerable<string> ids, Dictionary<string, int> targets)
    {
        var target = QuestRunReader.Hash(Catalogue.Norm(l.Text.Plain))[..12];
        var seen = targets.GetValueOrDefault(target);
        targets[target] = seen + 1;
        if (seen > 0)
            target += "#" + (seen + 1).ToString(CultureInfo.InvariantCulture);
        var input = new JsonObject { ["chapter"] = chapter.Id };
        if (chapter.Name is { } name)
            input["chapterName"] = name;
        Describe(input, lines, l);
        input["position"] = l.Index + 1;
        if (l.Text.Heading is { } heading)
            input["section"] = heading;
        input["candidates"] = new JsonArray([.. candidates.Select(c => (JsonNode)c.DeepClone())]);
        return QuestRunJudge.Make(QuestRunJudge.MatchJudgement, page.Page.ToString(CultureInfo.InvariantCulture), target, input, ids);
    }

    private static Judgement ZoneQuestion(SptQuest chapter, StoryPage page, IReadOnlyList<Line> lines, SptQuest step, SptObjective o, Line l,
        List<JsonObject> candidates, Catalogue cat)
    {
        // The quest is the chapter, as a zone question of a trader quest names its quest; the trader is the step's.
        var input = new JsonObject { ["chapter"] = chapter.Id, ["quest"] = chapter.Name, ["trader"] = step.Trader is { } trader
            ? cat.TraderNames.GetValueOrDefault(trader, trader) : null, ["objective"] = Candidate(step, o, cat) };
        Describe(input, lines, l);
        input["candidates"] = new JsonArray([.. candidates.Select(c => (JsonNode)c.DeepClone())]);
        return QuestRunJudge.Make(QuestRunJudge.ZoneJudgement, page.Page.ToString(CultureInfo.InvariantCulture), o.Id, input,
            candidates.Select(c => c["id"]!.GetValue<string>()));
    }

    // A place question for a story objective: the chapter page's mark nearest one of the zone candidates on
    // its map (within the pairing cutoff), with the candidates within the cutoff of that mark, nearest first.
    private static Judgement? PlaceQuestion(SptQuest chapter, StoryPage page, IReadOnlyList<Line> lines, SptQuest step, SptObjective o, Line l,
        List<JsonObject> candidates, IReadOnlyDictionary<string, List<GameZone>> zones, IReadOnlyList<MapMark> marks, Catalogue cat)
    {
        (MapMark Mark, List<(JsonObject Candidate, double Distance)> Near)? best = null;
        foreach (var m in marks.Where(m => m.Page == page.Page))
        {
            var near = new List<(JsonObject, double)>();
            foreach (var c in candidates)
            {
                var id = c["id"]!.GetValue<string>();
                var zone = id.LastIndexOf('@') is var at and > 0 ? id[..at] : id;
                var d = (zones.GetValueOrDefault(zone) ?? []).Where(v => m.MapIds.Contains(v.Map))
                    .Select(v => Math.Sqrt((v.X - m.X) * (v.X - m.X) + (v.Z - m.Z) * (v.Z - m.Z))).DefaultIfEmpty(double.MaxValue).Min();
                if (d <= QuestRunMaps.PairMaxM)
                    near.Add((c, Math.Round(d, 1)));
            }
            near = [.. near.OrderBy(n => n.Item2).ThenBy(n => n.Item1["id"]!.GetValue<string>(), StringComparer.Ordinal)];
            if (near.Count > 0 && (best is null || near[0].Item2 < best.Value.Near[0].Distance))
                best = (m, near);
        }
        if (best is not { } chosen)
            return null;
        var input = new JsonObject { ["chapter"] = chapter.Id, ["objective"] = Candidate(step, o, cat) };
        Describe(input, lines, l);
        input["mark"] = QuestRunMaps.Where(chosen.Mark);
        input["candidates"] = new JsonArray([.. chosen.Near.Select(n =>
        {
            var c = (JsonObject)n.Candidate.DeepClone();
            c["distance"] = n.Distance;
            return (JsonNode)c;
        })]);
        if (chosen.Near.Count == 1 || chosen.Near[1].Distance - chosen.Near[0].Distance >= QuestRunMaps.SuggestMarginM)
            input["suggestion"] = chosen.Near[0].Candidate["id"]!.GetValue<string>();
        return QuestRunJudge.Make(QuestRunJudge.PlaceJudgement, page.Page.ToString(CultureInfo.InvariantCulture), o.Id, input,
            chosen.Near.Select(n => n.Candidate["id"]!.GetValue<string>()));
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
        IReadOnlySet<string> traders, IReadOnlyList<WikiQuest>? wikiParts = null,
        IReadOnlyDictionary<string, List<GameZone>>? itemPlaces = null)
    {
        var byFact = facts.Where(f => IsStory(f.Kind)).ToDictionary(f => f.Fact, StringComparer.Ordinal);
        QuestFact? Find(string quest, string kind, string? target) => byFact.GetValueOrDefault($"{quest}|{kind}|{target}|story");
        var entries = new List<JsonObject>();
        foreach (var chapter in story.Chapters.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            var steps = StoryPartOrder.Order(chapter.Id, chapter.Steps, id => story.Steps[id].UnlockedBy.Select(u => u.Quest));
            var entry = Quest(chapter, null);
            entry["steps"] = new JsonArray([.. steps.Select(s => (JsonNode)s)]);
            var other = new JsonObject();
            foreach (var (kind, field) in new[] { (Maps, "maps"), (Order, "order") })
                if (Find(chapter.Id, kind, null) is { Differ: true, Values.Wiki: { Usable: true, Value: { } value } })
                    other[field] = value.DeepClone();
            if (other.Count > 0)
                entry["other"] = other;
            if (Find(chapter.Id, Maps, null)?.Values.Wiki?.From is { } from)
                entry["wiki"] = new JsonObject { ["page"] = from["page"]?.DeepClone(), ["rev"] = from["rev"]?.DeepClone() };
            entries.Add(entry);
            foreach (var stepId in steps)
            {
                var step = story.Steps[stepId];
                var stepEntry = Quest(step, step.Trader is { } t && traders.Contains(t) ? t : null);
                stepEntry["chapter"] = chapter.Id;
                if (entry["wiki"] is JsonObject chapterWiki)
                {
                    stepEntry["wiki"] = chapterWiki.DeepClone();
                    if (wikiParts?.FirstOrDefault(p => p.Id == stepId)?.Anchor is { } anchor)
                        stepEntry["wiki"]!["anchor"] = anchor;
                }
                stepEntry["objectives"] = new JsonArray([.. step.Objectives.Select(o => (JsonNode)ObjectiveEntry(step, o))]);
                entries.Add(stepEntry);
            }
        }
        return entries;

        JsonObject ObjectiveEntry(SptQuest step, SptObjective o)
        {
            var entry = new JsonObject
            {
                ["id"] = o.Id, ["type"] = o.Type,
                ["wordHashes"] = new JsonArray([.. StoryObjectiveFingerprint.Create(o.Text).Select(h => (JsonNode)h)]),
            };
            if (o.Type == "condition")
                entry["kind"] = o.Kind;
            // What the app words a condition from (a quest and its states, a trader, a skill or hideout area, a level).
            if (o.Target is { } target)
                entry["target"] = target;
            if (o.Value is { } value)
                entry["value"] = value;
            if (o.Above)
                entry["above"] = true;
            if (o.States is { Count: > 0 } states)
                entry["states"] = new JsonArray([.. states.Select(x => (JsonNode)x)]);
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
            var sourceMaps = MapsOf(o, place, zones);
            // A place inferred from the wiki's line keeps who supplied it.
            if (place is null && Find(step.Id, Place, o.Id) is { Result: { By: "model" or "person", Value: JsonObject inferred } } placeFact)
            {
                place = (JsonObject)inferred.DeepClone();
                place["by"] = placeFact.Result.By;
            }
            var maps = Find(step.Id, Maps, o.Id)?.Result.Value is JsonArray decidedMaps ? decidedMaps.DeepClone() : Set(MapsOf(o, place, zones));
            entry["maps"] = maps;
            if (Find(step.Id, Maps, o.Id) is { Differ: true, Rule: "R3 wiki" })
                other["maps"] = Set(sourceMaps);
            if (place?["map"]?.GetValue<string>() is { } placeMap && maps is JsonArray { Count: > 0 } mapIds
                && !mapIds.Any(m => m!.GetValue<string>() == placeMap))
            {
                other["place"] = place;
                place = null;
            }
            var positions = ItemPlaces(o, (maps as JsonArray ?? []).Select(m => m!.GetValue<string>()).ToList(), itemPlaces);
            if (positions.Count > 0)
            {
                entry["possibleLocations"] = positions;
                if (maps is JsonArray { Count: 0 })
                    entry["maps"] = Set(positions.Select(p => p!["map"]!.GetValue<string>()));
            }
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
            + $"only the wiki {Of("story only the wiki")}; judgements pending: match {Of("judgements pending match")}, zone {Of("judgements pending zone")}; "
            + $"lines matched by text {Of("story lines matched by text")} (tied {Of("story lines tied by text")}), "
            + $"by a model {Of("story lines matched by a model")}; "
            + $"parts without a map {Of("story parts without a map")}, without a place {Of("story parts without a place")}; "
            + $"brief questions {Of("story brief questions")}";
    }
}
