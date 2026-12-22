using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.Wiki;
using Shturmap.Cli.WikiMaps;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Cli.QuestRun;

/// <summary>A trader quest or story part with its wiki source, as the briefs and pictures read it: objectives that
/// each with its type, matched wiki text where known and map names. Story sections and galleries are restricted to the matched part.</summary>
internal sealed record WikiQuest(string Id, string Name, string Trader, long Page, long Rev, string Title, string Content, List<JsonObject> Objectives)
{
    public bool Story { get; init; }
    public string? Anchor { get; init; }
    public bool OnlyObjectives { get; init; } = true;
    public List<(string Section, string Text)>? BriefSections { get; init; }
    public List<(string Section, GalleryPicture Picture)>? Pictures { get; init; }

    /// <summary>A story part's sections: those of its chapter's page that tell of it; null for a trader quest, whose page
    /// is all its own.</summary>
    public List<WikiSection>? Scope { get; init; }

    /// <summary>Those of them that say where the chapter starts, on its first part: none of its objectives' places.</summary>
    public List<WikiSection> Start { get; init; } = [];

    /// <summary>A part under an id of ours, which keeps its brief itself (<see cref="QuestRunWikiParts"/>).</summary>
    public bool Ours { get; init; }
    public Dictionary<string, List<MarkCandidate>> ZoneCandidates { get; init; } = [];

    /// <summary>Trader objective texts in tarkov.dev's order, or a story part's matched wiki lines.</summary>
    public List<string> Steps { get; init; } = [];

    /// <summary>The keys the quest needs (tarkov.dev's neededKeys) by name, and the items of the page's Related Quest
    /// Items table by name (alternatives joined with "or") with their amount: what a brief names a player must bring.</summary>
    public List<string> Keys { get; init; } = [];

    public List<(string Name, int? Count)> Items { get; init; } = [];
}

/// <summary>What a file page says of its picture: the page's address, the uploader of the current file, an author where
/// the page names one, its licensing templates and the licence they come to (null where none can be shown).</summary>
internal sealed record PictureCredit(string File, string? FilePage, string? Uploader, string? Author, string? Licence, List<string> Templates);

/// <summary>A gallery picture of a quest page that a model placed under one of the quest's objectives.</summary>
internal sealed record PlacedPicture(string Quest, string? Objective, string Page, string File, string? Caption, int Order)
{
    /// <summary>The map it was taken on, by id, and the place there (<see cref="QuestRunPictures.Where"/>).</summary>
    public string? Map { get; init; }

    public string? Place { get; init; }
}

/// <summary>
/// The wiki's pictures of the quests' places for the quest view (docs/QUESTVIEW.md §10, DESIGN.md §3). The gallery
/// pictures of the quests' pages, in every section <see cref="WikiSections"/> reads, including maps (also read by the wiki-maps
/// step), each a picture question: which objective it shows. Credits come from the file
/// pages (online: one request per <see cref="WikiApi.Batch"/> files not listed yet, kept in the shared cache's
/// wiki\credits.json; offline: that listing alone), snapshotted per run. The draft takes a picture only with a file
/// page, its uploader and a licence (owner, 2026-12-18: the wiki names no author; the credit is the uploader's); nothing
/// is completed here.
/// </summary>
internal sealed class QuestRunPictures(WikiApi wiki, string cacheRoot)
{
    public const string Source = "wiki-credits";

    public string ListingPath => Path.Combine(cacheRoot, "wiki", "credits.json");

    private string SiteInfoPath => Path.Combine(cacheRoot, "wiki", "siteinfo.json");

    internal static JsonNode? Data(QuestRunManifest manifest, string name)
    {
        var item = manifest.Items.FirstOrDefault(i => i.Source == "tarkov.dev" && i.Key == name);
        return item is null || !File.Exists(item.Path) ? null : JsonNode.Parse(QuestRunFacts.ReadSource(item));
    }

    /// <summary>Trader quests of both modes (each id once, PvE's first) with a wiki page, and, with the cross-check's
    /// facts, story parts whose objective lines matched that page.</summary>
    public static List<WikiQuest> Quests(QuestRunManifest manifest, IReadOnlyList<QuestFact>? facts = null, QuestRunWikiRead? read = null)
    {
        var pages = manifest.Items.Where(i => i.Source == "wiki" && i.Key.StartsWith("page:", StringComparison.Ordinal))
            .ToDictionary(i => long.Parse(i.Key[5..], CultureInfo.InvariantCulture));
        var found = new Dictionary<string, WikiQuest>(StringComparer.Ordinal);
        var corrected = CorrectedKeys();
        foreach (var mode in new[] { "pve", "regular" })
        {
            var raw = Data(manifest, mode + "/tasks");
            var texts = QuestRunFacts.Texts(Data(manifest, mode + "/tasks_en"));
            var mapTexts = QuestRunFacts.Texts(Data(manifest, mode + "/maps_en"));
            var traderTexts = QuestRunFacts.Texts(Data(manifest, mode + "/traders_en"));
            var itemTexts = QuestRunFacts.Texts(Data(manifest, mode + "/items_en"));
            var maps = QuestRunFacts.Entries(Data(manifest, mode + "/maps")?["data"]?["maps"]).Where(m => m["id"] is not null)
                .ToDictionary(m => m["id"]!.GetValue<string>(), m => JsonTranslator.Text(m["name"]?.GetValue<string>() ?? "", mapTexts));
            var traders = QuestRunFacts.Traders(Data(manifest, mode + "/traders")).ToDictionary(t => t["id"]!.GetValue<string>(),
                t => JsonTranslator.Text(t["name"]?.GetValue<string>() ?? "", traderTexts));
            foreach (var task in QuestRunFacts.Entries(raw?["data"]?["tasks"]))
            {
                var id = task["id"]?.GetValue<string>();
                var title = TdQuest.WikiTitleOf(task["wikiLink"]?.GetValue<string>());
                if (id is null || title is null || found.ContainsKey(id))
                    continue;
                var revision = manifest.WikiIndex?.Revisions.FirstOrDefault(r =>
                    string.Equals(r.Asked, title, StringComparison.OrdinalIgnoreCase) || string.Equals(r.Title, title, StringComparison.OrdinalIgnoreCase));
                if (revision is null || !pages.TryGetValue(revision.PageId, out var item) || !File.Exists(item.Path))
                    continue;
                var source = JsonSerializer.Deserialize<WikiPageSource>(QuestRunFacts.ReadSource(item))!;
                var taskObjectives = (task["objectives"] as JsonArray ?? []).OfType<JsonObject>().Where(o => o["id"] is not null).ToList();
                var lines = WikiText.ObjectiveLines(WikiText.Section(source.Content, "Objectives") ?? "");
                var matched = QuestRunStory.TextMatches(lines.Select((l, i) => (i, l.Plain)).ToList(), taskObjectives
                    .Select(o => (o["id"]!.GetValue<string>(), (string?)JsonTranslator.Text(o["description"]?.GetValue<string>() ?? "", texts))).ToList());
                string TextOf(JsonObject o)
                {
                    var mine = matched.Where(m => m.Value.Contains(o["id"]!.GetValue<string>())).Select(m => m.Key).ToList();
                    return mine.Count == 1 ? lines[mine[0]].Plain : JsonTranslator.Text(o["description"]?.GetValue<string>() ?? "", texts);
                }
                var objectives = taskObjectives
                    .Select(o => new JsonObject
                    {
                        ["id"] = o["id"]!.GetValue<string>(),
                        ["type"] = o["type"]?.GetValue<string>() ?? "",
                        ["text"] = TextOf(o),
                        ["maps"] = new JsonArray([.. (o["maps"] as JsonArray ?? []).Select(m => (JsonNode)(maps.GetValueOrDefault(MapId(m)) ?? MapId(m)))]),
                    }).ToList();
                // The page's keys where the corrections name them: tarkov.dev's may be ones the page does not know.
                var keys = (corrected.TryGetValue(id, out var own) ? own : (task["neededKeys"] as JsonArray ?? []).OfType<JsonObject>().SelectMany(k => k["keys"] as JsonArray ?? [])
                        .Select(k => k is JsonValue v ? v.GetValue<string>() : k?["id"]?.GetValue<string>()).OfType<string>())
                    .Select(k => itemTexts.GetValueOrDefault(k + " Name") ?? k).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var items = WikiText.ItemTables(source.Content).Select(Named)
                    .Where(r => r.Name.Length > 0 && !keys.Contains(r.Name, StringComparer.OrdinalIgnoreCase)).Distinct().ToList();
                found[id] = new WikiQuest(id, JsonTranslator.Text(task["name"]?.GetValue<string>() ?? id, texts),
                    traders.GetValueOrDefault(task["trader"] is JsonValue trader ? trader.GetValue<string>() : task["trader"]?["id"]?.GetValue<string>() ?? "") ?? "",
                    source.PageId, source.RevId, source.Title, source.Content, objectives)
                {
                    Steps = [.. (task["objectives"] as JsonArray ?? []).OfType<JsonObject>()
                        .Select(o => JsonTranslator.Text(o["description"]?.GetValue<string>() ?? "", texts)).Where(t => t.Length > 0)],
                    Keys = keys, Items = items,
                };
            }
        }
        if (facts is not null && QuestRunFacts.StorySource(manifest) is { } spt)
        {
            var mode = manifest.Items.Any(i => i.Source == "tarkov.dev" && i.Key == "pve/tasks") ? "pve" : "regular";
            var mapTexts = QuestRunFacts.Texts(Data(manifest, mode + "/maps_en"));
            var traderTexts = QuestRunFacts.Texts(Data(manifest, mode + "/traders_en"));
            var maps = QuestRunFacts.Entries(Data(manifest, mode + "/maps")?["data"]?["maps"])
                .ToDictionary(m => m["id"]!.GetValue<string>(), m => TdQuest.WikiTitleOf(m["wiki"]?.GetValue<string>())
                    ?? JsonTranslator.Text(m["name"]?.GetValue<string>() ?? m["id"]!.GetValue<string>(), mapTexts));
            var traders = QuestRunFacts.Traders(Data(manifest, mode + "/traders")).ToDictionary(t => t["id"]!.GetValue<string>(),
                t => JsonTranslator.Text(t["name"]?.GetValue<string>() ?? t["id"]!.GetValue<string>(), traderTexts));
            var story = QuestRunSpt.Read(spt.Path, spt.Hash, QuestRunFacts.MapIds(manifest));
            var zones = QuestRunStory.ReadZones(manifest.Items.FirstOrDefault(i => i.Source == "game" && i.Key == "zones")?.DataPath);
            foreach (var part in QuestRunStoryBriefs.Parts(story, QuestRunStoryBriefs.Pages(manifest), facts, maps, traders, zones, ItemNames(manifest), read))
                found[part.Id] = part;
        }
        return found.Values.OrderBy(q => q.Id, StringComparer.Ordinal).ToList();
        static string MapId(JsonNode? m) => m is JsonValue v ? v.GetValue<string>() : m?["id"]?.GetValue<string>() ?? "";
    }

    /// <summary>The keys the published corrections give quests by their wiki pages, by quest.</summary>
    private static Dictionary<string, List<string>> CorrectedKeys() =>
        QuestRunCorrections.RepositoryRoot() is { } root && Path.Combine(root, "data", "quest-corrections.json") is var path && File.Exists(path)
            ? (JsonNode.Parse(File.ReadAllText(path))?["facts"] as JsonArray ?? []).OfType<JsonObject>()
                .Where(f => f["kind"]?.GetValue<string>() == "neededKeys" && f["value"] is JsonArray)
                .GroupBy(f => f["quest"]!.GetValue<string>(), StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First()["value"]!.AsArray().Select(k => k!.GetValue<string>()).ToList(), StringComparer.Ordinal)
            : [];

    /// <summary>Item names by id: tarkov.dev's English ones, and the corrections file's for quest items it has none for.</summary>
    internal static IReadOnlyDictionary<string, string> ItemNames(QuestRunManifest manifest)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var mode in new[] { "pve", "regular" })
            // Quest items' names stand with the tasks.
            foreach (var (key, name) in QuestRunFacts.Texts(Data(manifest, mode + "/items_en")).Concat(QuestRunFacts.Texts(Data(manifest, mode + "/tasks_en"))))
                if (key.EndsWith(" Name", StringComparison.Ordinal))
                    names.TryAdd(key[..^5], name);
        if (QuestRunCorrections.RepositoryRoot() is { } root && Path.Combine(root, "data", "quest-corrections.json") is var path && File.Exists(path))
            foreach (var item in QuestCorrections.Parse(File.ReadAllText(path)).ItemNames)
                names[item["item"]!.GetValue<string>()] = item["name"]!.GetValue<string>();
        return names;
    }

    /// <summary>The run's maps by id, with their wiki titles.</summary>
    internal static WikiMapNames MapNames(QuestRunManifest manifest)
    {
        var mode = manifest.Items.Any(i => i.Source == "tarkov.dev" && i.Key == "pve/maps") ? "pve" : "regular";
        return new(QuestRunFacts.Entries(Data(manifest, mode + "/maps")?["data"]?["maps"])
            .Select(m => (Id: m["id"]?.GetValue<string>(), Title: TdQuest.WikiTitleOf(m["wiki"]?.GetValue<string>())))
            .Where(m => m.Id is not null && m.Title is not null).ToDictionary(m => m.Id!, m => m.Title!, StringComparer.Ordinal));
    }

    /// <summary>A row of an item table by its items' names (alternatives joined with "or") and its amount.</summary>
    internal static (string Name, int? Count) Named(WikiItemRow row) => (string.Join(" or ", row.Items.Select(l => l.Shown).Distinct(StringComparer.OrdinalIgnoreCase)), row.Amount);

    /// <summary>The page's pictures in page order, each with the heading above it, including map pictures: those of every
    /// section that is read (<see cref="WikiSection.LeftOut"/>), one file once with all its captions.</summary>
    public static List<(string Section, GalleryPicture Picture)> Gallery(string content)
    {
        return OnceEach(WikiSections.Parse(content).Where(s => s.LeftOut is null).SelectMany(s => WikiSections.Pictures(s).Select(p => (s.Heading, p))));
    }

    /// <summary>Each file once, in its first section, with the captions of all.</summary>
    internal static List<(string Section, GalleryPicture Picture)> OnceEach(IEnumerable<(string Section, GalleryPicture Picture)> pictures) =>
        pictures.GroupBy(p => p.Picture.File).Select(g =>
        {
            var captions = g.Select(p => WikiText.StripMarkup(p.Picture.Caption)).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return captions.Count > 1 ? (g.First().Section, g.First().Picture with { Caption = string.Join("; ", captions) }) : g.First();
        }).ToList();

    /// <summary>
    /// Where each of a quest's pictures was taken, by file: the map's id (<see cref="WikiSections.Pictures"/>, else the one of
    /// its quest's maps its file name names, else the one of the picture before it in the section; the app knows an
    /// objective's only map) and the place: the heading over it where that names one, neither a map nor the objective itself
    /// ("RB-BK", "Second spawn"). A file shown for places on several maps has none.
    /// </summary>
    internal static Dictionary<string, (string? Map, string? Place)> Where(WikiQuest quest, WikiMapNames maps)
    {
        var lines = quest.Steps.Concat(quest.Objectives.Select(o => o["text"]?.GetValue<string>() ?? "")).ToList();
        var mine = quest.Objectives.SelectMany(o => (o["maps"] as JsonArray ?? []).Select(m => m!.GetValue<string>())).ToHashSet(StringComparer.Ordinal);
        return (quest.Scope ?? WikiSections.Parse(quest.Content).Where(s => s.LeftOut is null).ToList())
            .SelectMany(s =>
            {
                string? before = null;
                return WikiSections.Pictures(s, maps).Select(p => (p.File, Map: before = p.Map is { } m ? maps.IdOf(m) : InName(p.File) ?? before, Place: PlaceOf(s))).ToList();
            })
            .GroupBy(p => "File:" + p.File, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (g.Select(p => p.Map).Distinct().Count() == 1 ? g.First().Map : null,
                g.Select(p => p.Place).Distinct().Count() == 1 ? g.First().Place : null), StringComparer.Ordinal);

        // "ShorelineTransitToIcebreaker.png", "Batya_Woods_1.png": words, where the name runs them together.
        string? InName(string file) => maps.In(Regex.Replace(file, @"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Za-z])(?=\d)|_", " ")).Select(maps.IdOf).Where(mine.Contains).ToList() is [var only]
            ? only : null;

        string? PlaceOf(WikiSection s) => s.Level < 3 || Regex.IsMatch(s.Heading, "^locations?$", RegexOptions.IgnoreCase) || s.Heading.Length > 40 || maps.In(s.Heading).Count > 0
            || s.Heading.Split('/').Any(part => lines.Any(l => QuestRunStoryBriefs.Covers(part, l))) ? null : s.Heading;
    }

    /// <summary>The picture questions of a quest: which of all its objectives the picture shows.</summary>
    public static List<(Judgement Question, string File, string? Caption, int Order)> Questions(WikiQuest quest)
    {
        if (quest.Objectives.Count == 0)
            return [];
        return (quest.Pictures ?? Gallery(quest.Content)).Select((g, i) =>
        {
            var (question, caption) = Question(quest, g.Section, g.Picture);
            return (question, (string)question.Input["file"]!, caption, i);
        }).ToList();
    }

    private static (Judgement Question, string? Caption) Question(WikiQuest quest, string section, GalleryPicture picture)
    {
        var caption = WikiText.StripMarkup(picture.Caption) is { Length: > 0 } c ? c : null;
        var file = "File:" + picture.File;
        var input = new JsonObject
        {
            ["quest"] = quest.Name, ["trader"] = quest.Trader, ["page"] = quest.Title, ["section"] = section, ["file"] = file,
            ["caption"] = caption, ["candidates"] = new JsonArray([.. quest.Objectives.Select(o => (JsonNode)o.DeepClone())]),
        };
        if (quest.Story)
            input["rev"] = quest.Rev;
        return (QuestRunJudge.Make(QuestRunJudge.PictureJudgement, quest.Id, file, input, quest.Objectives.Select(o => o["id"]!.GetValue<string>())), caption);
    }

    /// <summary>Known picture questions for the models' check: a gallery picture of a quest or story part that may be a
    /// map, whose every mark the game's files settle (<see cref="QuestRunMaps.Settled"/>)
    /// to a zone of the same one of the quest's objectives. The answer is that objective.</summary>
    public static IEnumerable<KnownJudgement> Known(IEnumerable<WikiQuest> quests, IReadOnlyList<MapMark> marks, IReadOnlyDictionary<string, List<GameZone>> zones)
    {
        static string Name(string file) => file.Replace('_', ' ').Trim();
        foreach (var quest in quests.Where(q => q.Objectives.Count > 0))
        {
            var ids = quest.Objectives.Select(o => o["id"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
            foreach (var (section, picture) in (quest.Pictures ?? Gallery(quest.Content)).Where(g => WikiGallery.MayBeMap(g.Picture)))
            {
                var settled = marks.Where(m => m.Story == quest.Story && (quest.Story ? m.Page == quest.Page && m.Rev == quest.Rev : m.Quest == quest.Id)
                        && string.Equals(Name(m.File), Name(picture.File), StringComparison.OrdinalIgnoreCase))
                    .Select(m =>
                    {
                        var candidates = m.MapIds.SelectMany(id => quest.ZoneCandidates.GetValueOrDefault(id) ?? []).Distinct().ToList();
                        var mark = quest.Story ? m with { Candidates = candidates, Paired = null } : m;
                        var picked = QuestRunMaps.Settled(mark, zones);
                        return picked is null || quest.Story && candidates.Where(c => c.Id == picked.Id).Select(c => c.Objective).Distinct().Count() != 1
                            ? null : picked.Objective;
                    }).ToList();
                if (settled.Count == 0 || settled.Any(o => o is null) || settled.Distinct().Count() != 1 || !ids.Contains(settled[0]!))
                    continue;
                yield return new KnownJudgement(Question(quest, section, picture).Question, settled[0]!);
            }
        }
    }

    /// <summary>Asks the picture questions; the pictures whose answer names an objective. A review's objectives stand over
    /// the answer (<see cref="QuestRunWikiRead.PicturesOf"/>). What is done at a place of an objective's one map was taken
    /// there, whatever map its page names: a transit's other side, "the lighthouse".</summary>
    /// <param name="settled">The story parts with the maps their reviews gave them, which the questions don't know.</param>
    public static List<PlacedPicture> Place(IEnumerable<WikiQuest> quests, JudgementBook book, WikiMapNames? maps = null, QuestRunWikiRead? read = null, IReadOnlyList<JsonObject>? settled = null)
    {
        var placed = new List<PlacedPicture>();
        var mapsOf = (settled ?? []).SelectMany(q => (q["objectives"] as JsonArray ?? []).OfType<JsonObject>()).Where(o => o["maps"] is JsonArray { Count: > 0 })
            .GroupBy(o => o["id"]!.GetValue<string>(), StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First()["maps"]!.AsArray().Select(m => m!.GetValue<string>()).ToList(), StringComparer.Ordinal);
        foreach (var quest in quests)
        {
            var where = maps is null ? [] : Where(quest, maps);
            var reviewed = read?.PicturesOf(quest.Page, quest.Scope ?? WikiSections.Parse(quest.Content)) ?? new Dictionary<string, IReadOnlyList<string>>();
            string? OnlyMap(string objective) => quest.Objectives.First(o => o["id"]!.GetValue<string>() == objective) is var done && done["type"]?.GetValue<string>() != "shoot"
                && (mapsOf.TryGetValue(objective, out var ids) ? ids.Select(id => maps!.Ids.FirstOrDefault(t => t.Value.Contains(id)).Key ?? id)
                    : (done["maps"] as JsonArray ?? []).SelectMany(m => maps!.In(m!.GetValue<string>()))).Distinct(StringComparer.Ordinal).ToList() is [var only]
                && maps!.Ids.ContainsKey(only) ? maps.IdOf(only) : null;
            foreach (var (question, file, caption, order) in Questions(quest))
            {
                List<string> ids;
                if (reviewed.TryGetValue(file, out var given))
                    ids = [.. given.Where(id => quest.Objectives.Any(o => o["id"]!.GetValue<string>() == id))];
                else
                {
                    var answer = book.Ask(question);
                    ids = answer?.Word is { } word ? [word] : QuestRunJudge.SetIds(answer?.Answer) ?? [];
                }
                if (ids.Count == 0 || ids.Any(id => !quest.Objectives.Any(o => o["id"]!.GetValue<string>() == id)))
                    continue;
                var (map, place) = where.GetValueOrDefault(file);
                foreach (var id in ids)
                    placed.Add(new PlacedPicture(quest.Id, id, quest.Title, file, caption, order) { Map = map is null ? null : OnlyMap(id) ?? map, Place = place });
            }
        }
        return placed;
    }

    /// <summary>The pictures of where the chapters start, on their first parts, without a question: their section says it. Where
    /// a picture's own words leave the map open, it is the one the section has something on ("the transit to X on Y").</summary>
    public static List<PlacedPicture> Starts(IEnumerable<WikiQuest> quests, WikiMapNames maps) => [.. quests.Where(q => q.Start.Count > 0).SelectMany(quest =>
    {
        var where = Where(quest with { Scope = quest.Start }, maps);
        var on = quest.Start.SelectMany(s => Regex.Matches(WikiSections.Prose(s.Body), @"\bon (?:the )?\[\[[^\]]+\]\]")).SelectMany(m => maps.In(m.Value))
            .Distinct(StringComparer.Ordinal).ToList() is [var only] ? maps.IdOf(only) : null;
        return OnceEach(quest.Start.SelectMany(s => WikiSections.Pictures(s).Select(p => (s.Anchor, p)))).Select((g, i) =>
        {
            var file = "File:" + g.Picture.File;
            var (map, place) = where.GetValueOrDefault(file);
            return new PlacedPicture(quest.Id, null, quest.Title, file, WikiText.StripMarkup(g.Picture.Caption) is { Length: > 0 } c ? c : null, i) { Map = map ?? on, Place = place };
        });
    })];

    /// <summary>S3 for the credits: the file pages of the gallery pictures not listed yet (online), then the listing of
    /// this run's files and the site's licence, kept as one source item.</summary>
    public async Task ReadAsync(QuestRunManifest manifest, string root, bool offline, Func<SourceItem, SourceItem> use)
    {
        var start = wiki.Requests;
        var wanted = Quests(manifest).Where(q => q.Objectives.Count > 0).SelectMany(q => Gallery(q.Content))
            .Concat(QuestRunStoryBriefs.Pages(manifest).SelectMany(p => QuestRunStoryBriefs.Gallery(p.Source)))
            .Select(g => "File:" + g.Picture.File)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        var listing = ReadListing(ListingPath);
        var missing = wanted.Where(w => !listing.ContainsKey(w)).ToList();
        if (!offline && missing.Count > 0)
        {
            try
            {
                foreach (var page in await wiki.FilePagesAsync(missing))
                    listing[page.Asked] = Credit(page.Asked, page.Content, page.Uploader, page.Url);
            }
            catch (HttpRequestException e)
            {
                manifest.Notes.Add("wiki picture credits: not read further: " + e.Message);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(ListingPath)!);
            var temp = ListingPath + $".{Environment.ProcessId}.tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(new SortedDictionary<string, PictureCredit>(listing, StringComparer.Ordinal), QuestRunReader.Json),
                new UTF8Encoding(false));
            File.Move(temp, ListingPath, overwrite: true);
        }
        var site = File.Exists(SiteInfoPath) ? JsonNode.Parse(File.ReadAllText(SiteInfoPath))?["licence"]?.GetValue<string>() : null;
        var snapshot = new JsonObject
        {
            ["site"] = site,
            ["files"] = JsonSerializer.SerializeToNode(wanted.Where(listing.ContainsKey).ToDictionary(w => w, w => listing[w]), QuestRunReader.Json),
        }.ToJsonString();
        var hash = QuestRunReader.Hash(snapshot);
        var path = Path.Combine(root, Source, $"credits.{hash[..16]}.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!File.Exists(path))
            File.WriteAllText(path, snapshot, new UTF8Encoding(false));
        use(new SourceItem(Source, "credits", hash[..16], hash, path, manifest.StartedAt, manifest.Run) { Count = wanted.Count });
        manifest.WikiCreditRequests = wiki.Requests - start;
        manifest.Counts["wiki gallery pictures"] = wanted.Count;
        manifest.Counts["wiki gallery pictures without credits listed"] = wanted.Count(w => !listing.ContainsKey(w));
        manifest.Counts["wiki gallery pictures with an uploader"] = wanted.Count(w => listing.GetValueOrDefault(w)?.Uploader is not null);
        if (offline && missing.Count > 0)
            manifest.Notes.Add($"wiki picture credits: {missing.Count} files not listed: offline");
        if (site is null)
            manifest.Notes.Add("wiki picture credits: no site licence cached (wiki\\siteinfo.json); no brief or picture is drafted");
    }

    /// <summary>The run's credits snapshot: the site's licence and each file's credit; empty without one.</summary>
    public static (string? Site, Dictionary<string, PictureCredit> Files) Credits(QuestRunManifest manifest)
    {
        var item = manifest.Items.FirstOrDefault(i => i.Source == Source && i.Key == "credits");
        if (item is null || !File.Exists(item.Path))
            return (null, []);
        var json = JsonNode.Parse(File.ReadAllText(item.Path));
        return (json?["site"]?.GetValue<string>(),
            // The licence as this build reads the templates: the listing keeps what an earlier one made of them.
            (json?["files"]?.Deserialize<Dictionary<string, PictureCredit>>(QuestRunReader.Json) ?? []).ToDictionary(f => f.Key, f => f.Value with { Licence = LicenceOf(f.Value.Templates) }, StringComparer.Ordinal));
    }

    private static Dictionary<string, PictureCredit> ReadListing(string path)
    {
        try
        {
            return File.Exists(path)
                ? new(JsonSerializer.Deserialize<Dictionary<string, PictureCredit>>(File.ReadAllText(path), QuestRunReader.Json) ?? [], StringComparer.Ordinal)
                : new(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new(StringComparer.Ordinal);
        }
    }

    /// <summary>A file page's credit. The author only where the page names one (an author field); the licence from a
    /// licensing template the page carries (a Creative Commons licence or the public domain), the site's where it carries
    /// none (docs/QUESTVIEW.md §10: the wiki's CC BY-NC-SA or the file's own), and none where it claims fair use or
    /// another template this does not know.</summary>
    internal static PictureCredit Credit(string file, string content, string? uploader, string? url)
    {
        var templates = Regex.Matches(content, @"\{\{\s*([^|}\n]+?)\s*[|}]").Select(m => m.Groups[1].Value.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var author = Regex.Match(content, @"\|\s*(?:author|artist)\s*=\s*((?:\[\[[^\]]*\]\]|[^|\n}])+)", RegexOptions.IgnoreCase) is { Success: true } a
            && WikiText.StripMarkup(Regex.Replace(a.Groups[1].Value, @"\[\[(?:[^|\]]*\|)?([^\]]*)\]\]", "$1")) is { Length: > 0 } name ? name : null;
        return new PictureCredit(file, url, uploader, author, LicenceOf(templates), templates);
    }

    private static string? LicenceOf(IEnumerable<string> templates)
    {
        string? licence = "site";
        foreach (var t in templates)
        {
            // "CC-BY-SA-4.0", and "Copyright CC-BY-NC-SA 4.0".
            if (Regex.IsMatch(t, @"^(copyright )?cc[- ]?(by|zero|0)", RegexOptions.IgnoreCase))
                licence = Regex.Replace(Regex.Replace(t.ToUpperInvariant(), @"^(COPYRIGHT )?CC[- ]?", "CC "), @"-(?=[\d.]+$)", " ").Replace("CC BY SA", "CC BY-SA").Trim();
            else if (Regex.IsMatch(t, @"^(pd|public ?domain)", RegexOptions.IgnoreCase))
                licence = "Public domain";
            else if (Regex.IsMatch(t, @"fair ?use|copyright|nonfree|non-free|license|licence", RegexOptions.IgnoreCase))
            {
                licence = null;
                break;
            }
        }
        return licence;
    }

    /// <summary>The draft's picture records: placed pictures with a file page, its uploader and a licence (none for fair
    /// use or another non-free or unknown licence), by quest and page order.</summary>
    public static List<JsonObject> Records(IEnumerable<PlacedPicture> placed, string? site, IReadOnlyDictionary<string, PictureCredit> credits)
    {
        var records = new List<JsonObject>();
        foreach (var p in placed.OrderBy(p => p.Quest, StringComparer.Ordinal).ThenBy(p => p.Order))
        {
            if (credits.GetValueOrDefault(p.File) is not { FilePage: { } filePage, Uploader: { } uploader, Licence: { } licence })
                continue;
            var shown = licence == "site" ? site : licence;
            if (shown is null)
                continue;
            var record = new JsonObject { ["quest"] = p.Quest };
            if (p.Objective is not null)
                record["objective"] = p.Objective;
            foreach (var (name, value) in new[] { ("page", p.Page), ("file", p.File), ("filePage", filePage), ("uploader", uploader), ("licence", shown), ("caption", p.Caption) })
                record[name] = value;
            if (p.Map is not null)
                record["map"] = p.Map;
            if (p.Place is not null)
                record["place"] = p.Place;
            records.Add(record);
        }
        return records;
    }
}
