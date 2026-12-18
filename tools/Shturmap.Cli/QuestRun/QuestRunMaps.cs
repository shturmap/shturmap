using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenCvSharp;
using Shturmap.Cli.Wiki;
using Shturmap.Cli.WikiMaps;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Cli.QuestRun;

/// <summary>A map's calibration as the manifest keeps it: the first fit (extracts, transits and locks), its panels, the
/// added control categories and why each is used or not, and the marks no validated panel supports, by reason.</summary>
internal sealed record WikiMapRow(string Title, string? Model, int Found, int Kept, double? LooMedian, double? LooP90, double? LooMax, string? Skipped)
{
    public List<WikiPanelRow> Panels { get; init; } = [];
    public List<WikiCategoryRow> Categories { get; init; } = [];
    public Dictionary<string, int> Unsupported { get; init; } = [];

    /// <summary>Trader quest marks decided by rule (agreement with tarkov.dev; a game box agreeing with its pairing or
    /// changing it) and those asked in place questions.</summary>
    public int Agreed { get; init; }
    public int BoxAgreed { get; init; }
    public int BoxChanged { get; init; }
    public int Asked { get; init; }
}

/// <summary>A panel as the manifest keeps it: its controls by category, model, leave-one-out errors, the controls'
/// height range, its height band and floor where it has them, and the marks it kept.</summary>
internal sealed record WikiPanelRow(string Id, string Source, Dictionary<string, int> Controls, string Model, double LooMedian, double LooP90,
    double LooMax, double? LowM, double? HighM, double? Height, int? Floor, string? Skipped)
{
    public int Marks { get; init; }
}

/// <summary>An added control category on a map: the main panel's controls of it, the original anchors' leave-one-out
/// median without and with them, and why it is used or not.</summary>
internal sealed record WikiCategoryRow(string Category, int Controls, double? Without, double? With, bool Used, string Why);

/// <summary>A mark's height band: the height range and median of its panel's controls.</summary>
internal sealed record MarkHeight(double Low, double High, double Median);

/// <summary>A quest's own place a mark may be: a zone tarkov.dev names (its distance to the mark), or an objective of
/// the quest on the mark's map that names no zone, with its text and its order among the quest's objectives (from 1),
/// so a question can tell alike objectives apart.</summary>
internal sealed record MarkCandidate(string Id, string Kind, string? Objective, string? Type, double? Distance, string? Text = null, int? Order = null);

/// <summary>A mark of a wiki map picture, kept inside the calibrated area, with where it is and what it is near: one
/// line of a run's wiki-maps.jsonl. Inside names the candidates whose place lies within the mark's drawn box or ring,
/// where two or more do (<see cref="QuestRunMaps.Within"/>).</summary>
internal sealed record MapMark(long Page, string PageTitle, long Rev, bool Story, string? Quest, string? QuestName,
    string File, string Sha1, string Map, string MapName, IReadOnlyList<string> MapIds, double Px, double Py, double X, double Z,
    string Crop, string? Nearest, double? NearestM, double? RunnerUpM, string? Paired, IReadOnlyList<MarkCandidate> Candidates,
    string? Panel = null, MarkHeight? Height = null, int? Floor = null, IReadOnlyList<string>? Inside = null);

/// <summary>
/// The wiki's flat drawn quest maps as a check-run source of suggested places (owner, 2026-12-18; design §10). Read:
/// the interactive maps' pages, the bases calibrated (<see cref="MapCalibrator"/>), the gallery pictures of the quest
/// and story chapter pages that may be maps on a calibrated map, listed with imageinfo and downloaded once by SHA-1
/// into the shared cache's wiki-maps folder at <see cref="MapPictures.Width"/> px. Analyse: each picture registered
/// onto its map's base, its red marks found and taken to game positions by the validated panel whose controls support
/// them (<see cref="MapPanels"/>), the others dropped as unsupported, and paired with the quest's own zones. Facts: one fact a mark,
/// and a place question where no rule decides, for models first and a person only where the strongest cannot settle
/// it (owner, 2026-12-18); no fact of this kind reaches the corrections file.
/// </summary>
internal sealed class QuestRunMaps(WikiApi wiki, string cacheRoot)
{
    public const string Source = "wiki-maps", Kind = "wiki map place";

    /// <summary>A zone with no mark this close is not marked in the picture (the study's pairing cutoff).</summary>
    public const double PairMaxM = 150.0;

    /// <summary>A mark this close to its paired own place, as tarkov.dev gives it, agrees with it (owner, 2026-12-18).</summary>
    public const double AgreeM = 15.0;

    /// <summary>A mark this close to a game zone box's footprint, or inside it, is in that box (owner, 2026-12-18).</summary>
    public const double BoxMarginM = 2.0;

    /// <summary>A mark suggests its nearest candidate zone when the runner-up is at least this much farther.</summary>
    public const double SuggestMarginM = 20.0;

    /// <summary>Raised when registration or detection changes, so cached registrations are made again.</summary>
    public const int AnalysisVersion = 1;

    private static readonly string[] Mimes = ["image/png", "image/jpeg", "image/webp"];

    public string Folder => Path.Combine(cacheRoot, "wiki-maps");

    private sealed record WikiMap(string Title, List<string> Ids, string Image, double BoundsWidth, MapCalibration Calibration, PanelCalibration Panels);
    private sealed record PagePlan(long Page, string Title, long Rev, bool Story, List<string> Quests, List<string> Maps, List<GalleryPicture> Pictures);
    private sealed record Plan(List<WikiMap> Maps, List<PagePlan> Pages);

    private static JsonNode? Data(QuestRunManifest manifest, string name)
    {
        var item = manifest.Items.FirstOrDefault(i => i.Source == "tarkov.dev" && i.Key == "regular/" + name)
            ?? manifest.Items.FirstOrDefault(i => i.Source == "tarkov.dev" && i.Key == "pve/" + name);
        return item is null || !File.Exists(item.Path) ? null : JsonNode.Parse(QuestRunFacts.ReadSource(item));
    }

    private static List<JsonObject> MapRecords(JsonNode? maps) => QuestRunFacts.Entries(maps?["data"]?["maps"])
        .Where(m => m["id"] is JsonValue).OrderBy(m => m["id"]!.GetValue<string>(), StringComparer.Ordinal).ToList();

    private static string? WikiTitle(JsonObject map) => TdQuest.WikiTitleOf(map["wiki"]?.GetValue<string>());

    /// <summary>The interactive maps' page titles: "Map:" and each tarkov.dev map's wiki title.</summary>
    private static List<string> MapPages(QuestRunManifest manifest) => MapRecords(Data(manifest, "maps")).Select(WikiTitle)
        .OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(t => "Map:" + t).ToList();

    private static Plan MakePlan(QuestRunManifest manifest)
    {
        var mapsData = Data(manifest, "maps");
        var records = MapRecords(mapsData);
        var definitions = mapsData?["data"];
        var mapTexts = QuestRunFacts.Texts(Data(manifest, "maps_en"));
        var itemTexts = QuestRunFacts.Texts(Data(manifest, "items_en"));
        var maps = new List<WikiMap>();
        foreach (var item in manifest.Items.Where(i => i.Source == Source && i.Key.StartsWith("map:Map:", StringComparison.Ordinal))
            .OrderBy(i => i.Key, StringComparer.Ordinal))
        {
            var title = item.Key["map:Map:".Length..];
            var group = records.Where(m => WikiTitle(m) == title).ToList();
            if (group.Count == 0 || !File.Exists(item.Path))
                continue;
            var interactive = JsonNode.Parse(JsonSerializer.Deserialize<WikiPageSource>(File.ReadAllText(item.Path))!.Content)!;
            if (interactive["mapImage"]?.GetValue<string>() is not { } image || interactive["mapBounds"]?[1]?[0] is not JsonValue width)
                continue;
            var points = MapCalibrator.Points(interactive, group[0], mapTexts, itemTexts);
            var first = MapCalibrator.Calibrate(group[0]["id"]!.GetValue<string>(), title, points);
            var (wikiControls, gameControls, markers) = MapPanels.Records(interactive, group[0], definitions, mapTexts, itemTexts);
            var panels = MapPanels.Calibrate(title, wikiControls, gameControls, markers, MapCalibrator.Num(width),
                MapCalibrator.Num(interactive["mapBounds"]![1]![1]), first.Transform, points);
            maps.Add(new WikiMap(title, [.. group.Select(m => m["id"]!.GetValue<string>())], WikiGallery.Normalise(image), MapCalibrator.Num(width), first, panels));
        }
        var used = maps.Where(m => m.Panels.Used).ToList();
        var mapOf = used.SelectMany(m => m.Ids.Select(id => (id, m.Title))).ToDictionary(x => x.id, x => x.Title, StringComparer.Ordinal);
        var pageOf = new Dictionary<string, WikiRevision>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in manifest.WikiIndex?.Revisions ?? [])
        {
            pageOf.TryAdd(r.Asked, r);
            pageOf.TryAdd(r.Title, r);
        }
        var tasks = QuestRunFacts.Entries(Data(manifest, "tasks")?["data"]?["tasks"]).ToDictionary(t => t["id"]!.GetValue<string>(), StringComparer.Ordinal);
        var quests = new Dictionary<long, List<string>>();
        foreach (var t in tasks.Values)
            if (TdQuest.WikiTitleOf(t["wikiLink"]?.GetValue<string>()) is { } wikiTitle && pageOf.TryGetValue(wikiTitle, out var r))
                (quests.TryGetValue(r.PageId, out var list) ? list : quests[r.PageId] = []).Add(t["id"]!.GetValue<string>());
        var story = manifest.WikiIndex?.Categories.FirstOrDefault(c => c.Title == WikiMissing.StoryCategory)?.Members
            .Where(m => !m.Subcategory).Select(m => m.PageId).ToHashSet() ?? [];
        var pages = new List<PagePlan>();
        foreach (var item in manifest.Items.Where(i => i.Source == "wiki" && i.Key.StartsWith("page:", StringComparison.Ordinal)))
        {
            var id = long.Parse(item.Key[5..], CultureInfo.InvariantCulture);
            var isStory = story.Contains(id);
            if (!quests.TryGetValue(id, out var ids) && !isStory || !File.Exists(item.Path))
                continue;
            ids = ids is null ? [] : [.. ids.Order(StringComparer.Ordinal)];
            var onMaps = isStory ? used.Select(m => m.Title).ToList()
                : ids.SelectMany(q => (tasks[q]["objectives"] as JsonArray ?? []).OfType<JsonObject>())
                    .SelectMany(o => (o["maps"] as JsonArray ?? []).OfType<JsonValue>().Select(v => v.GetValue<string>())
                        .Concat((o["zones"] as JsonArray ?? []).OfType<JsonObject>().Select(z => z["map"]?.GetValue<string>()).OfType<string>()))
                    .Select(m => mapOf.GetValueOrDefault(m)).OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
            if (onMaps.Count == 0)
                continue;
            var source = JsonSerializer.Deserialize<WikiPageSource>(QuestRunFacts.ReadSource(item))!;
            var pictures = WikiGallery.Pictures(source.Content).Where(WikiGallery.MayBeMap).DistinctBy(p => p.File).ToList();
            if (pictures.Count > 0)
                pages.Add(new PagePlan(id, source.Title, source.RevId, isStory, ids, onMaps, pictures));
        }
        pages.Sort((a, b) => a.Page.CompareTo(b.Page));
        return new Plan(maps, pages);
    }

    // ---- read: pages, listing, downloads ----

    private sealed record Listed(string Title, string? Sha1, string? Thumb, int Width, int Height, string Mime, string? Licence, string? Artist, string? FilePage);

    private string ListingPath => Path.Combine(Folder, "listing.json");

    private Dictionary<string, Listed> ReadListing() => File.Exists(ListingPath)
        ? JsonSerializer.Deserialize<Dictionary<string, Listed>>(File.ReadAllText(ListingPath), QuestRunReader.Json) ?? [] : [];

    /// <summary>The picture of a file at <see cref="MapPictures.Width"/> px in the cache, by its original's SHA-1.</summary>
    private string? Kept(string sha1) => Directory.Exists(Folder)
        ? Directory.EnumerateFiles(Folder, $"{sha1}-{MapPictures.Width}.*").Order(StringComparer.Ordinal).FirstOrDefault() : null;

    /// <summary>S3 for the maps: the interactive maps' pages, then the pictures (online: imageinfo and the downloads a
    /// file's SHA-1 does not find in the cache; offline: the cache alone). Each page and picture is a source item.</summary>
    public async Task ReadAsync(QuestRunManifest manifest, QuestRunManifest? previous, bool offline, Func<SourceItem, SourceItem> use)
    {
        var start = wiki.Requests;
        if (offline)
        {
            foreach (var old in (previous?.Items ?? []).Where(i => i.Source == Source && i.Key.StartsWith("map:", StringComparison.Ordinal) && File.Exists(i.Path)))
                use(old);
        }
        else
        {
            var revisions = await wiki.RevisionIdsAsync(MapPages(manifest));
            foreach (var page in await wiki.SourcesAsync(revisions))
                use(new SourceItem(Source, "map:" + page.Title, page.RevId.ToString(CultureInfo.InvariantCulture), QuestRunReader.Hash(page.Content),
                    wiki.PathOf(page.PageId, page.RevId), page.ReadAt, manifest.Run) { Title = page.Title });
        }
        var plan = MakePlan(manifest);
        manifest.WikiMaps = plan.Maps.Select(Row).ToList();
        // Each file with the page it is asked for (the Referer): the first page that shows it; a base, its map's page.
        var wanted = new Dictionary<string, (string Page, bool Base)>(StringComparer.Ordinal);
        foreach (var m in plan.Maps.Where(m => m.Panels.Used))
            wanted.TryAdd(m.Image, ("Map:" + m.Title, true));
        foreach (var p in plan.Pages)
            foreach (var picture in p.Pictures)
                wanted.TryAdd(picture.File, (p.Title, false));
        Directory.CreateDirectory(Folder);
        var listing = ReadListing();
        if (!offline && wanted.Count > 0)
        {
            foreach (var info in await wiki.ImageInfoAsync([.. wanted.Keys.Order(StringComparer.Ordinal).Select(t => "File:" + t)], width: MapPictures.Width))
            {
                var title = info.Asked[5..];
                listing[title] = new Listed(title, info.Sha1, info.ThumbUrl?.ToString(), info.Width, info.Height, info.Mime, info.Licence, info.Artist, info.FilePage);
            }
            var temp = ListingPath + $".{Environment.ProcessId}.tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(new SortedDictionary<string, Listed>(listing, StringComparer.Ordinal), QuestRunReader.Json), new UTF8Encoding(false));
            File.Move(temp, ListingPath, overwrite: true);
        }
        int downloaded = 0, cached = 0, notMaps = 0, missing = 0;
        long bytes = 0;
        var refused = false;
        foreach (var (title, (page, isBase)) in wanted.OrderBy(w => w.Key, StringComparer.Ordinal))
        {
            if (!listing.TryGetValue(title, out var info) || info.Sha1 is null || info.Thumb is null)
            {
                missing++;
                continue;
            }
            if (!Mimes.Contains(info.Mime) || !isBase && WikiGallery.IsScreenSize(info.Width, info.Height))
            {
                notMaps++;
                continue;
            }
            var path = Kept(info.Sha1);
            if (path is not null)
                cached++;
            else if (!offline && !refused)
            {
                try
                {
                    var (body, mime) = await wiki.PictureAsync(new Uri(info.Thumb), page);
                    path = Path.Combine(Folder, $"{info.Sha1}-{MapPictures.Width}{mime switch { "image/png" => ".png", "image/jpeg" => ".jpg", _ => ".webp" }}");
                    var temp = path + $".{Environment.ProcessId}.tmp";
                    await File.WriteAllBytesAsync(temp, body);
                    File.Move(temp, path, overwrite: true);
                    downloaded++;
                    bytes += body.Length;
                }
                catch (WikiApi.Refused e)
                {
                    refused = true;
                    manifest.Notes.Add("wiki maps: pictures not downloaded further: " + e.Message);
                }
            }
            if (path is null)
            {
                missing++;
                continue;
            }
            use(new SourceItem(Source, "file:" + title, info.Sha1, info.Sha1, path, manifest.StartedAt, manifest.Run) { Title = title });
        }
        manifest.WikiMapRequests = wiki.Requests - start;
        manifest.Counts["wiki maps calibrated"] = plan.Maps.Count(m => m.Panels.Used);
        manifest.Counts["wiki maps skipped"] = plan.Maps.Count(m => !m.Panels.Used);
        manifest.Counts["wiki pictures listed"] = wanted.Count;
        manifest.Counts["wiki pictures downloaded"] = downloaded;
        manifest.Counts["wiki pictures cached"] = cached;
        manifest.Counts["wiki pictures not maps"] = notMaps;
        manifest.Counts["wiki pictures missing"] = missing;
        manifest.Counts["wiki picture kilobytes downloaded"] = (int)(bytes / 1024);
        if (offline)
            manifest.Notes.Add("wiki maps: not listed again: offline; cached pictures only");
    }

    private static double? Round(double? v) => v is { } d ? Math.Round(d, 2) : null;

    private static WikiMapRow Row(WikiMap m)
    {
        var c = m.Calibration;
        var panels = m.Panels.Panels;
        var skipped = m.Panels.Used ? null : panels.FirstOrDefault()?.Skipped ?? c.Skipped ?? "no panel validated";
        return new WikiMapRow(m.Title, c.Model, c.Found, c.Kept, Round(c.LooMedian), Round(c.LooP90), Round(c.LooMax), skipped)
        {
            Panels = [.. panels.Select(p => new WikiPanelRow(p.Id, p.Source,
                p.Points.GroupBy(x => x.Category).OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal),
                p.Fit.Model, Math.Round(p.Fit.Median, 2), Math.Round(p.Fit.P90, 2), Math.Round(p.Fit.Max, 2),
                double.IsFinite(p.YLow) ? Math.Round(p.YLow, 2) : null, double.IsFinite(p.YHigh) ? Math.Round(p.YHigh, 2) : null,
                p.Height?.Median, p.Floor, p.Skipped))],
            Categories = [.. m.Panels.Categories.Select(k => new WikiCategoryRow(k.Category, k.Controls, k.Without, k.With, k.Used,
                k.Used ? "lowers the original controls' leave-one-out median"
                : k.Without is null ? "too few original controls to check it"
                : k.With is null ? "no control of it in the main panel"
                : "does not lower the original controls' leave-one-out median"))],
        };
    }

    // ---- analyse: registration, marks, places ----

    private sealed record Cached(int Version, double[] A, int Inliers, int Good, double RmsPx);

    /// <summary>Registers, finds marks and writes them to the run's wiki-maps.jsonl, a source item of the run; crops go to
    /// quest-run\wiki-maps\crops under a name that stays from run to run, so an answer is replayed.</summary>
    public static void Analyse(string root, string runFolder, QuestRunManifest manifest, Func<SourceItem, SourceItem> use)
    {
        var plan = MakePlan(manifest);
        var files = manifest.Items.Where(i => i.Source == Source && i.Key.StartsWith("file:", StringComparison.Ordinal) && File.Exists(i.Path))
            .ToDictionary(i => i.Key[5..], StringComparer.Ordinal);
        var maps = plan.Maps.Where(m => m.Panels.Used && files.ContainsKey(m.Image)).ToDictionary(m => m.Title, StringComparer.Ordinal);
        var registrations = Path.Combine(root, Source, "registration");
        var crops = Path.Combine(root, Source, "crops");
        Directory.CreateDirectory(registrations);
        Directory.CreateDirectory(crops);
        // Which maps each picture may show: those of the pages that show it.
        var mapsOf = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var p in plan.Pages)
            foreach (var picture in p.Pictures.Where(x => files.ContainsKey(x.File) && !maps.Values.Any(m => m.Image == x.File)))
            {
                if (!mapsOf.TryGetValue(picture.File, out var set))
                    mapsOf[picture.File] = set = new SortedSet<string>(StringComparer.Ordinal);
                set.UnionWith(p.Maps.Where(maps.ContainsKey));
            }
        var bases = maps.Values.ToDictionary(m => m.Title, m => MapPictures.Decode(File.ReadAllBytes(files[m.Image].Path)), StringComparer.Ordinal);
        var baseFeatures = new Dictionary<string, Lazy<Features>>(StringComparer.Ordinal);
        foreach (var (title, image) in bases)
            baseFeatures[title] = new Lazy<Features>(() => MapPictures.Describe(image), LazyThreadSafetyMode.ExecutionAndPublication);
        string CachePath(string file, string map) => Path.Combine(registrations, $"{files[file].Hash}-{files[maps[map].Image].Hash[..12]}.json");
        // The registrations not cached yet, in parallel (SIFT and matching take seconds a picture).
        var todo = mapsOf.Where(kv => kv.Value.Any(m => !File.Exists(CachePath(kv.Key, m)))).Select(kv => kv.Key).Order(StringComparer.Ordinal).ToList();
        Parallel.ForEach(todo, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, file =>
        {
            try
            {
                using var image = MapPictures.Decode(File.ReadAllBytes(files[file].Path));
                using var features = MapPictures.Describe(image);
                foreach (var map in mapsOf[file].Where(m => !File.Exists(CachePath(file, m))))
                {
                    var r = MapPictures.Register(features, baseFeatures[map].Value) ?? new Registration([1, 0, 0, 0, 1, 0], 0, 0, 0);
                    File.WriteAllText(CachePath(file, map), JsonSerializer.Serialize(new Cached(AnalysisVersion, r.A, r.Inliers, r.Good, r.RmsPx), QuestRunReader.Json));
                }
            }
            catch (InvalidDataException)
            {
                foreach (var map in mapsOf[file])
                    File.WriteAllText(CachePath(file, map), JsonSerializer.Serialize(new Cached(AnalysisVersion, [1, 0, 0, 0, 1, 0], 0, 0, 0), QuestRunReader.Json));
            }
        });
        foreach (var f in baseFeatures.Values.Where(f => f.IsValueCreated))
            f.Value.Dispose();
        // Each picture's best registration among its maps.
        var registered = new Dictionary<string, (string Map, Registration R)>(StringComparer.Ordinal);
        foreach (var (file, set) in mapsOf.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            (string, Registration)? best = null;
            foreach (var map in set)
            {
                var c = JsonSerializer.Deserialize<Cached>(File.ReadAllText(CachePath(file, map)), QuestRunReader.Json)!;
                var r = new Registration(c.A, c.Inliers, c.Good, c.RmsPx);
                if (best is null || r.Inliers > best.Value.Item2.Inliers)
                    best = (map, r);
            }
            if (best is { } b && b.Item2.Registered)
                registered[file] = b;
        }
        // The art's own red per map, over all its registered pictures; then each picture's marks.
        var pictures = registered.Keys.ToDictionary(f => f, f => MapPictures.Decode(File.ReadAllBytes(files[f].Path)), StringComparer.Ordinal);
        var marks = new Dictionary<string, List<Mark>>(StringComparer.Ordinal);
        foreach (var (title, baseImage) in bases)
        {
            using var consensus = new MapPictures.Consensus(baseImage.Size());
            foreach (var (file, (map, r)) in registered.Where(kv => kv.Value.Map == title))
                consensus.Add(pictures[file], r);
            using var art = consensus.Art();
            using var baseRed = MapPictures.BaseRed(baseImage);
            foreach (var (file, (map, r)) in registered.Where(kv => kv.Value.Map == title))
                marks[file] = MapPictures.Marks(pictures[file], r, art, baseRed);
        }
        var tasks = QuestRunFacts.Entries(Data(manifest, "tasks")?["data"]?["tasks"]).ToDictionary(t => t["id"]!.GetValue<string>(), StringComparer.Ordinal);
        var taskTexts = QuestRunFacts.Texts(Data(manifest, "tasks_en"));
        var lines = new List<MapMark>();
        var kept = new Dictionary<(string, int), string>();
        var unsupported = new Dictionary<(string, int), (string Map, string Reason)>();
        foreach (var p in plan.Pages)
        {
            var questId = p.Quests.FirstOrDefault();
            var questName = questId is null ? null : JsonTranslator.Text(tasks[questId]["name"]?.GetValue<string>() ?? questId, taskTexts);
            foreach (var picture in p.Pictures)
            {
                if (!registered.TryGetValue(picture.File, out var reg) || !p.Maps.Contains(reg.Map))
                    continue;
                var map = maps[reg.Map];
                var scale = map.BoundsWidth / bases[reg.Map].Cols;
                // Kept: marks a validated panel's controls support, taken to the game by that panel's fit; the others
                // (outside every panel, near controls no panel validated, on a panel that is not used) are dropped.
                var onMap = new List<(Mark Mark, double X, double Z, MapPanel Panel)>();
                foreach (var (mark, index) in marks[picture.File].Select((m, i) => (m, i)))
                {
                    var (bx, by) = (mark.BaseX * scale, mark.BaseY * scale);
                    var (panel, reason) = MapPanels.Assign(bx, by, map.Panels);
                    reason ??= panel!.Skipped;
                    if (reason is not null)
                    {
                        unsupported[(picture.File, index)] = (map.Title, reason);
                        continue;
                    }
                    var (x, z) = panel!.Fit.Transform.Back(bx, by);
                    onMap.Add((mark, x, z, panel));
                    kept[(picture.File, index)] = panel.Id;
                }
                // The quest's own places on the map tarkov.dev gives: its zones, one per zone id and position, and the
                // possible positions of the quest items its objectives without zones look for (by the objective's id);
                // then its objectives there with neither.
                var objectives = p.Quests.SelectMany(q => (tasks[q]["objectives"] as JsonArray ?? []).OfType<JsonObject>()).ToList();
                var zones = objectives.SelectMany(o => (o["zones"] as JsonArray ?? []).OfType<JsonObject>()
                        .Where(z => map.Ids.Contains(z["map"]?.GetValue<string>() ?? "") && z["position"] is JsonObject)
                        .Select(z => (Id: z["id"]!.GetValue<string>(), Kind: "zone", Objective: o["id"]?.GetValue<string>(), Type: o["type"]?.GetValue<string>(),
                            X: MapCalibrator.Num(z["position"]!["x"]), Z: MapCalibrator.Num(z["position"]!["z"]))))
                    .Concat(objectives.Where(o => o["zones"] is not JsonArray { Count: > 0 } && o["id"] is JsonValue)
                        .SelectMany(o => (o["possibleLocations"] as JsonArray ?? []).OfType<JsonObject>()
                            .Where(l => map.Ids.Contains(l["map"]?.GetValue<string>() ?? ""))
                            .SelectMany(l => (l["positions"] as JsonArray ?? []).OfType<JsonObject>().Where(q => q["x"] is JsonValue && q["z"] is JsonValue))
                            .Select(q => (Id: o["id"]!.GetValue<string>(), Kind: "item", Objective: o["id"]?.GetValue<string>(), Type: o["type"]?.GetValue<string>(),
                                X: MapCalibrator.Num(q["x"]), Z: MapCalibrator.Num(q["z"])))))
                    .DistinctBy(z => (z.Id, Math.Round(z.X), Math.Round(z.Z))).ToList();
                var order = p.Quests.SelectMany(q => (tasks[q]["objectives"] as JsonArray ?? []).OfType<JsonObject>().Select((o, i) => (Id: o["id"]?.GetValue<string>(), Order: i + 1)))
                    .Where(o => o.Id is not null).DistinctBy(o => o.Id).ToDictionary(o => o.Id!, o => o.Order, StringComparer.Ordinal);
                var unzoned = objectives
                    .Where(o => o["zones"] is not JsonArray { Count: > 0 } && (o["maps"] as JsonArray ?? []).OfType<JsonValue>().Any(v => map.Ids.Contains(v.GetValue<string>())))
                    .Select(o => new MarkCandidate(o["id"]!.GetValue<string>(), "objective", o["id"]!.GetValue<string>(), o["type"]?.GetValue<string>(), null,
                        JsonTranslator.Text(o["description"]?.GetValue<string>() ?? "", taskTexts) is { Length: > 0 } text ? text : null,
                        order.GetValueOrDefault(o["id"]!.GetValue<string>())))
                    .DistinctBy(c => c.Id).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
                // The study's pairing: greedy by distance, each zone and mark once, within the cutoff.
                var pairs = zones.SelectMany((z, zi) => onMap.Select((m, mi) => (D: Math.Sqrt(Math.Pow(m.X - z.X, 2) + Math.Pow(m.Z - z.Z, 2)), zi, mi)))
                    .OrderBy(x => x.D).ThenBy(x => x.zi).ThenBy(x => x.mi).ToList();
                var paired = new Dictionary<int, string>();
                var usedZones = new HashSet<int>();
                foreach (var (d, zi, mi) in pairs)
                {
                    if (d > PairMaxM || usedZones.Contains(zi) || paired.ContainsKey(mi))
                        continue;
                    usedZones.Add(zi);
                    paired[mi] = zones[zi].Id;
                }
                for (var mi = 0; mi < onMap.Count; mi++)
                {
                    var (mark, x, z, panel) = onMap[mi];
                    var near = zones.GroupBy(zone => zone.Id).Select(g => (Id: g.Key, g.First().Kind, g.First().Objective, g.First().Type,
                        D: g.Min(zone => Math.Sqrt(Math.Pow(x - zone.X, 2) + Math.Pow(z - zone.Z, 2))))).OrderBy(n => n.D).ThenBy(n => n.Id, StringComparer.Ordinal).ToList();
                    var crop = $"{files[picture.File].Hash[..12]}-{(int)mark.Px}-{(int)mark.Py}.png";
                    var cropPath = Path.Combine(crops, crop);
                    if (!File.Exists(cropPath))
                        File.WriteAllBytes(cropPath, MapPictures.Crop(pictures[picture.File], mark.Px, mark.Py));
                    var placed = near.Where(n => n.D <= PairMaxM).Select(n => new MarkCandidate(n.Id, n.Kind, n.Objective, n.Type, Math.Round(n.D, 1))).ToList();
                    var candidates = p.Story ? [] : placed.Concat(unzoned.Where(u => placed.All(c => c.Id != u.Id))).ToList();
                    var outline = Outline(mark.Box.X, mark.Box.Y, mark.Box.Width, mark.Box.Height, mark.Enclosed,
                        (px, py) => reg.R.Apply(px, py) is var (ox, oy) ? panel.Fit.Transform.Back(ox * scale, oy * scale) : default);
                    var inside = Within(outline, zones.Where(zone => placed.Any(c => c.Id == zone.Id)).Select(zone => (zone.Id, zone.X, zone.Z)));
                    lines.Add(new MapMark(p.Page, p.Title, p.Rev, p.Story, questId, questName, picture.File, files[picture.File].Hash, map.Ids[0], map.Title,
                        map.Ids, Math.Round(mark.Px, 1), Math.Round(mark.Py, 1), Math.Round(x, 2), Math.Round(z, 2), Path.Combine(Source, "crops", crop).Replace('\\', '/'),
                        near.FirstOrDefault().Id, near.Count > 0 ? Math.Round(near[0].D, 1) : null, near.Count > 1 ? Math.Round(near[1].D, 1) : null,
                        paired.GetValueOrDefault(mi), candidates, panel.Id,
                        panel.Height is { } h ? new MarkHeight(Math.Round(h.Low, 2), Math.Round(h.High, 2), h.Median) : null, panel.Floor,
                        p.Story || inside.Count < 2 ? null : inside));
                }
            }
        }
        foreach (var image in pictures.Values.Concat(bases.Values))
            image.Dispose();
        lines = lines.OrderBy(l => l.Page).ThenBy(l => l.File, StringComparer.Ordinal).ThenBy(l => l.Py).ThenBy(l => l.Px).ToList();
        var path = Path.Combine(runFolder, "wiki-maps.jsonl");
        var text = string.Concat(lines.Select(l => JsonSerializer.Serialize(l, QuestRunReader.Json) + "\n"));
        File.WriteAllText(path, text, new UTF8Encoding(false));
        var hash = QuestRunReader.Hash(text);
        use(new SourceItem(Source, "marks", hash, hash, path, manifest.StartedAt, manifest.Run) { Count = lines.Count });
        manifest.Counts["wiki pictures registered"] = registered.Count;
        manifest.Counts["wiki pictures not registered"] = mapsOf.Count - registered.Count;
        manifest.Counts["wiki marks found"] = marks.Values.Sum(m => m.Count);
        manifest.Counts["wiki marks kept"] = kept.Count;
        manifest.Counts["wiki marks unsupported"] = unsupported.Count;
        manifest.WikiMaps = (manifest.WikiMaps ?? []).Select(row => row with
        {
            Panels = [.. row.Panels.Select(p => p with { Marks = kept.Values.Count(id => id == p.Id) })],
            Unsupported = unsupported.Values.Where(u => u.Map == row.Title).GroupBy(u => u.Reason).OrderBy(g => g.Key, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal),
        }).ToList();
        manifest.Counts["wiki marks paired"] = lines.Count(l => l.Paired is not null);
    }

    // ---- facts ----

    /// <summary>The marks the manifest names.</summary>
    public static List<MapMark> Marks(QuestRunManifest manifest) =>
        manifest.Items.FirstOrDefault(i => i.Source == Source && i.Key == "marks") is { } item && File.Exists(item.Path)
            ? File.ReadLines(item.Path).Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<MapMark>(l, QuestRunReader.Json)!).ToList() : [];

    /// <summary>A mark's place in its question's key: its picture and its pixel.</summary>
    public static string Target(MapMark m) => $"{m.Sha1[..12]}@{(int)m.Px},{(int)m.Py}";

    /// <summary>The note on every height band.</summary>
    public const string HeightNote = "the height of the panel's control points; not proof of the objective's floor";

    public static JsonObject Where(MapMark m)
    {
        var where = new JsonObject
        {
            ["map"] = QuestRunJudge.Named(m.Map, m.MapName), ["file"] = m.File, ["px"] = new JsonArray(m.Px, m.Py),
            ["position"] = new JsonObject { ["x"] = m.X, ["z"] = m.Z }, ["crop"] = m.Crop,
        };
        if (m.Panel is not null)
            where["panel"] = m.Panel;
        if (m.Height is { } h)
            where["height"] = new JsonObject { ["low"] = h.Low, ["high"] = h.High, ["median"] = h.Median, ["note"] = HeightNote };
        if (m.Floor is { } floor)
            where["floor"] = floor;
        return where;
    }

    /// <summary>One fact a trader quest's mark. Decided by rule where it can be (owner, 2026-12-18): a mark within
    /// <see cref="AgreeM"/> of its paired own place as tarkov.dev gives it agrees with it; else a mark inside the game's
    /// box (within <see cref="BoxMarginM"/>, and overlapping its height band where it has one) of exactly one of its
    /// candidate zones picks that zone, agreeing with tarkov.dev's pairing or not. Every other mark waits for the answer
    /// to its place question. A mark the game's files settle (<see cref="Settled"/>) is a known place question for the
    /// models' check, in the form an asked one has.</summary>
    public static List<QuestFact> Facts(QuestRunManifest manifest, JudgementBook book)
    {
        var facts = new List<QuestFact>();
        var zones = QuestRunStory.ReadZones(manifest.Items.FirstOrDefault(i => i.Source == "game" && i.Key == "zones")?.DataPath);
        var tally = new Dictionary<string, int[]>(StringComparer.Ordinal);
        foreach (var m in Marks(manifest).Where(m => !m.Story && m.Quest is not null))
        {
            var target = Target(m);
            var mark = Where(m);
            mark["nearest"] = m.Nearest is null ? null : new JsonObject { ["zone"] = m.Nearest, ["distance"] = m.NearestM };
            mark["runnerUp"] = m.RunnerUpM;
            mark["paired"] = m.Paired;
            var wikiFrom = new JsonObject { ["page"] = m.Page, ["rev"] = m.Rev, ["file"] = m.File, ["sha1"] = m.Sha1 };
            var display = $"{m.File} at {m.Px:0},{m.Py:0}";
            var counts = tally.TryGetValue(m.MapName, out var got) ? got : tally[m.MapName] = new int[4];
            QuestFact Fact(FactValues values, string note, bool gameEquivalent = false, string? place = null) => new()
            {
                Fact = $"{m.Quest}|{Kind}|{target}|map" + (place is null ? "" : "|" + place), Quest = m.Quest!, QuestName = m.QuestName ?? m.Quest!, Modes = ["pve", "regular"],
                Kind = Kind, Target = target, Values = values, Notes = [note], GameEquivalent = gameEquivalent,
            };
            FactSource TarkovDev(MarkCandidate place) => new(Value(m, place), new JsonObject
            {
                ["quest"] = m.Quest, ["objective"] = place.Objective, [place.Kind == "zone" ? "zone" : "item"] = place.Id, ["distance"] = place.Distance,
            }) { Display = $"{place.Kind} {place.Id}, {place.Distance:0.0} m from the mark" };

            if (Settled(m, zones) is { } settled)
                book.Known.Add(new KnownJudgement(PlaceQuestion(m), settled.Id));
            var paired = m.Candidates.FirstOrDefault(p => p.Id == m.Paired && p.Distance is not null);
            if (paired is { Distance: <= AgreeM })
            {
                facts.Add(Fact(new FactValues
                {
                    TarkovDev = TarkovDev(paired), Wiki = new FactSource(Value(m, paired), wikiFrom) { Display = display }, Mark = mark,
                }, $"the wiki agrees: the mark is within {AgreeM:0} m of tarkov.dev's {paired.Kind}"));
                counts[0]++;
                continue;
            }
            if (BoxOf(m, zones) is { } box)
            {
                var said = paired ?? m.Candidates.FirstOrDefault(p => p.Kind == "zone");
                var pick = new JsonObject { ["map"] = m.Map, ["zone"] = box.Zone };
                var same = said is { Kind: "zone" } && said.Id == box.Zone;
                facts.Add(Fact(new FactValues
                {
                    TarkovDev = said is null ? null : TarkovDev(said),
                    Wiki = new FactSource(pick.DeepClone(), wikiFrom) { Display = display },
                    Game = new FactSource(pick, new JsonObject
                    {
                        ["zone"] = box.Zone, ["box"] = new JsonArray(Math.Round(box.Box.X, 2), Math.Round(box.Box.Y, 2), Math.Round(box.Box.Z, 2)),
                    }) { Display = $"the game's box of zone {box.Zone}" },
                    Mark = mark,
                }, same ? $"the game's box of zone {box.Zone} holds the mark: it agrees with tarkov.dev's pairing"
                    : $"the game's box of zone {box.Zone} holds the mark; tarkov.dev's nearest place is {said?.Kind} {said?.Id}", same));
                counts[same ? 1 : 2]++;
                continue;
            }
            var question = PlaceQuestion(m);
            var answer = book.Ask(question);
            var state = answer is null ? "pending" : answer.Word switch { "unsure" => "unsure", "none" => "rejected", _ => "answered" };
            var judgement = new JsonObject { ["type"] = QuestRunJudge.PlaceJudgement, ["state"] = state, ["key"] = question.Key };
            if (answer is not null)
            {
                judgement["answer"] = answer.Answer.DeepClone();
                judgement["by"] = answer.Model;
                judgement["run"] = answer.Run;
            }
            // A quest item takes the mark's position only where the mark lies within AgreeM of one of the item's
            // possible positions: a mark farther off is lettering or a pointer beside the place (a label, a number), so
            // the answer names the item and its place stays tarkov.dev's.
            JsonObject? ValueOf(MarkCandidate? chosen) => chosen is null ? null
                : chosen.Kind == "zone" || chosen is { Kind: "item", Distance: > AgreeM } ? Value(m, chosen)
                : new JsonObject { ["map"] = m.Map, ["objective"] = chosen.Id, ["x"] = m.X, ["z"] = m.Z };
            QuestFact Asked(JsonObject? value, string? place = null) => Fact(new FactValues
            {
                Wiki = new FactSource(value, wikiFrom) { Usable = value is not null, Display = display },
                Judgement = judgement.DeepClone().AsObject(), Mark = mark.DeepClone().AsObject(),
            }, "place judgement " + state, place: place);
            // A set answer, of candidates that all lie within the mark's drawn outline, records the mark for each.
            if (state == "answered" && QuestRunJudge.SetIds(answer!.Answer) is { Count: >= 2 } set)
                facts.AddRange(set.Select(id => Asked(ValueOf(m.Candidates.FirstOrDefault(c => c.Id == id)), id)));
            else
                facts.Add(Asked(state == "answered" ? ValueOf(m.Candidates.FirstOrDefault(c => c.Id == answer!.Word)) : null));
            counts[3]++;
        }
        manifest.Counts["wiki map places"] = facts.Count;
        manifest.Counts["wiki map places agreed"] = tally.Values.Sum(t => t[0]);
        manifest.Counts["wiki map places by box, agreeing"] = tally.Values.Sum(t => t[1]);
        manifest.Counts["wiki map places by box, changed"] = tally.Values.Sum(t => t[2]);
        manifest.Counts["wiki map places asked"] = tally.Values.Sum(t => t[3]);
        manifest.WikiMaps = manifest.WikiMaps?.Select(row => tally.TryGetValue(row.Title, out var t)
            ? row with { Agreed = t[0], BoxAgreed = t[1], BoxChanged = t[2], Asked = t[3] } : row).ToList();
        return facts;
    }

    /// <summary>A trader quest mark's place question: the mark with its crop and the quest's own places near it.</summary>
    private static Judgement PlaceQuestion(MapMark m)
    {
        var input = Where(m);
        input["quest"] = QuestRunJudge.Named(m.Quest!, m.QuestName ?? m.Quest!);
        input["candidates"] = new JsonArray([.. m.Candidates.Select(c => (JsonNode)JsonSerializer.SerializeToNode(c, QuestRunReader.Json)!)]);
        var places = m.Candidates.Where(c => c.Distance is not null).ToList();
        if (places.Count > 0 && (places.Count == 1 || places[1].Distance - places[0].Distance >= SuggestMarginM))
            input["suggestion"] = places[0].Id;
        if (m.Inside is { Count: >= 2 } inside)
            input["inside"] = new JsonArray([.. inside.Select(id => (JsonNode)id)]);
        return QuestRunJudge.Make(QuestRunJudge.PlaceJudgement, m.Page.ToString(CultureInfo.InvariantCulture), Target(m), input,
            m.Candidates.Select(c => c.Id));
    }

    /// <summary>The candidate zone the game's files settle a mark to, or null: the one candidate zone whose game box holds
    /// the mark (<see cref="BoxOf"/>), else tarkov.dev's paired zone within <see cref="AgreeM"/> of the mark that the
    /// game's files also hold within <see cref="AgreeM"/> of it. A quest item's place, which the game's zone files do
    /// not give, settles nothing here.</summary>
    public static MarkCandidate? Settled(MapMark m, IReadOnlyDictionary<string, List<GameZone>> zones)
    {
        if (BoxOf(m, zones) is { } box)
            return m.Candidates.First(c => c.Kind == "zone" && c.Id == box.Zone);
        var paired = m.Candidates.FirstOrDefault(p => p.Id == m.Paired && p.Kind == "zone" && p.Distance is <= AgreeM);
        return paired is not null && (zones.GetValueOrDefault(paired.Id) ?? []).Any(b => m.MapIds.Contains(b.Map)
            && (b.Footprint.Count > 0 ? MapCalibrator.Distance((m.X, m.Z), b.Footprint) : Math.Sqrt((b.X - m.X) * (b.X - m.X) + (b.Z - m.Z) * (b.Z - m.Z))) <= AgreeM)
            ? paired : null;
    }

    /// <summary>A mark's drawn outline in game positions: the frame of the hole its red encloses, a box where the hole
    /// fills nearly all of its frame, else a ring (the ellipse inscribed in the frame), its corners or 32 points of the
    /// ring each taken to the game by <paramref name="toGame"/> from picture pixels.</summary>
    public static List<(double X, double Z)> Outline(double x, double y, double width, double height, int enclosed,
        Func<double, double, (double X, double Z)> toGame)
    {
        if (enclosed >= 0.9 * width * height)
            return [toGame(x, y), toGame(x + width, y), toGame(x + width, y + height), toGame(x, y + height)];
        var (cx, cy, rx, ry) = (x + width / 2, y + height / 2, width / 2, height / 2);
        return [.. Enumerable.Range(0, 32).Select(i => toGame(cx + rx * Math.Cos(i * Math.PI / 16), cy + ry * Math.Sin(i * Math.PI / 16)))];
    }

    /// <summary>The places that lie within an outline, by id in order, each once: a place with several positions (a
    /// zone or a quest item's possible positions) where any of them does.</summary>
    public static List<string> Within(IReadOnlyList<(double X, double Z)> outline, IEnumerable<(string Id, double X, double Z)> places) =>
        [.. places.Where(p => MapCalibrator.Inside((p.X, p.Z), outline)).Select(p => p.Id).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>A place as a fact's value: a zone, or an objective (a quest item's place).</summary>
    private static JsonObject Value(MapMark m, MarkCandidate place) => place.Kind == "zone"
        ? new JsonObject { ["map"] = m.Map, ["zone"] = place.Id }
        : new JsonObject { ["map"] = m.Map, ["objective"] = place.Id };

    /// <summary>The one candidate zone whose game box holds the mark, and that box; none where no box or several
    /// candidates' boxes do.</summary>
    private static (string Zone, GameZone Box)? BoxOf(MapMark m, IReadOnlyDictionary<string, List<GameZone>> zones)
    {
        var inside = m.Candidates.Where(c => c.Kind == "zone").Select(c => c.Id).Distinct(StringComparer.Ordinal)
            .SelectMany(id => (zones.GetValueOrDefault(id) ?? []).Where(b => m.MapIds.Contains(b.Map) && b.Footprint.Count > 0
                && MapCalibrator.Distance((m.X, m.Z), b.Footprint) <= BoxMarginM
                && (m.Height is not { } h || b.Bottom <= h.High && h.Low <= b.Top)).Select(b => (Zone: id, Box: b)))
            .ToList();
        return inside.Select(i => i.Zone).Distinct(StringComparer.Ordinal).Count() == 1 ? inside[0] : null;
    }

    public static string Summary(QuestRunManifest manifest)
    {
        var text = new StringBuilder();
        int Count(string key) => manifest.Counts.GetValueOrDefault(key);
        text.Append(CultureInfo.InvariantCulture, $"wiki maps: {Count("wiki maps calibrated")} calibrated, {Count("wiki maps skipped")} skipped; ")
            .Append(CultureInfo.InvariantCulture, $"pictures {Count("wiki pictures listed")} listed, {Count("wiki pictures downloaded")} downloaded ({Count("wiki picture kilobytes downloaded")} KB), ")
            .Append(CultureInfo.InvariantCulture, $"{Count("wiki pictures cached")} cached, {Count("wiki pictures registered")} registered; ")
            .Append(CultureInfo.InvariantCulture, $"marks {Count("wiki marks found")} found, {Count("wiki marks kept")} kept, {Count("wiki marks paired")} paired; ")
            .Append(CultureInfo.InvariantCulture, $"{manifest.WikiMapRequests} requests");
        text.Append(CultureInfo.InvariantCulture, $"; {Count("wiki marks unsupported")} unsupported");
        foreach (var m in manifest.WikiMaps ?? [])
        {
            text.AppendLine().Append(m.Skipped is null ? $"wiki map {m.Title}:" : $"wiki map {m.Title}: skipped, {m.Skipped};");
            if (m.Skipped is null)
                text.Append(CultureInfo.InvariantCulture, $" marks {m.Agreed} agree with tarkov.dev, {m.BoxAgreed + m.BoxChanged} by the game's boxes ({m.BoxChanged} changing tarkov.dev's pairing), {m.Asked} asked, {m.Unsupported.Values.Sum()} unsupported;");
            foreach (var p in m.Panels)
                text.Append(CultureInfo.InvariantCulture, $" {p.Id} {p.Model} {p.Controls.Values.Sum()} points, leave-one-out median {p.LooMedian:0.0} m")
                    .Append(p.Height is { } h ? string.Create(CultureInfo.InvariantCulture, $", height {h:0.0} m") : "")
                    .Append(p.Floor is { } f ? string.Create(CultureInfo.InvariantCulture, $", floor {f}") : "")
                    .Append(p.Skipped is { } why ? $", not used: {why}" : "").Append(';');
        }
        return text.ToString();
    }
}
