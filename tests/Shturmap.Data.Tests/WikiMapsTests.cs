using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenCvSharp;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;
using Shturmap.Cli.WikiMaps;
using Shturmap.Data.Http;
using static Shturmap.Data.Tests.QuestRunStoryTests;

namespace Shturmap.Data.Tests;

// The check run's wiki map pictures (tools\Shturmap.Cli\WikiMaps, QuestRun\QuestRunMaps.cs) on pictures the tests draw:
// a made-up map, its made-up interactive markers, quest, ids and zones. No wiki picture or page is used.
public sealed class WikiMapsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"wiki-maps-{Guid.NewGuid():N}");
    private const string At = "2026-01-01T00:00:00.0000000+00:00";

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }

    // The made-up map: base pixel (of the 3200 × 2000 original) = (1600 + 4x, 1000 − 4z), so 2 px a metre on the
    // 1600 px wide base the check run downloads.
    private static (double, double) OriginalPx(double x, double z) => (1600 + 4 * x, 1000 - 4 * z);

    private static readonly (string Name, double X, double Z)[] Exits =
    [
        ("Gate one", -350, 220), ("Gate two", 340, 210), ("Old tunnel", -330, -200), ("Pier (night only)", 300, -215),
        ("Radio mast", 0, 180), ("Ditch", 20, -160),
    ];

    private static ControlPoint Point(string name, double x, double z, double noise = 0)
    {
        var (px, py) = OriginalPx(x, z);
        return new ControlPoint("extract", name, px + noise, py - noise, x, z);
    }

    [Fact]
    public void A_calibration_drops_a_name_mismatch_and_its_leave_one_out_error_follows_the_points_noise()
    {
        var points = Exits.Select((e, i) => Point(e.Name, e.X, e.Z, i % 2 == 0 ? 2 : -2)).ToList();
        // A name both sides use for different places: 200 m off.
        points.Add(Point("Bunker", 100, 0) with { Px = OriginalPx(-100, 0).Item1 });
        var c = MapCalibrator.Calibrate("map-test", "Testmap", points);
        Assert.True(c.Used);
        Assert.Equal((7, 6), (c.Found, c.Kept));
        Assert.InRange(c.LooMedian!.Value, 0, 1.5);
        var (x, z) = c.Transform!.Back(OriginalPx(12, -34).Item1, OriginalPx(12, -34).Item2);
        Assert.InRange(Math.Abs(x - 12) + Math.Abs(z + 34), 0, 1.0);

        // Too few points kept, too large an error, too few points to fit.
        Assert.Equal("4 control points kept, fewer than 5", MapCalibrator.Calibrate("m", "Testmap", points.Take(4).ToList()).Skipped);
        var noisy = Exits.Select((e, i) => Point(e.Name, e.X, e.Z, i % 2 == 0 ? 45 : -45)).ToList();
        Assert.StartsWith("leave-one-out median", MapCalibrator.Calibrate("m", "Testmap", noisy).Skipped, StringComparison.Ordinal);
        Assert.StartsWith("calibration failed", MapCalibrator.Calibrate("m", "Testmap", points.Take(3).ToList()).Skipped, StringComparison.Ordinal);
    }

    [Fact]
    public void Control_points_are_markers_and_tarkov_dev_positions_of_one_name_and_ambiguous_names_are_left_out()
    {
        var (interactive, map) = Interactive();
        var mapTexts = new Dictionary<string, string> { ["tr_test_DESC"] = "Transit to Elsewhere" };
        var items = new Dictionary<string, string> { ["key-test Name"] = "Test shed key" };
        var points = MapCalibrator.Points(interactive, map, mapTexts, items);
        // Six extracts, the transit by its English name, the lock by its key's name; "Twins" spreads too far.
        Assert.Equal(8, points.Count);
        Assert.DoesNotContain(points, p => p.Name == "twins");
        var pier = Assert.Single(points, p => p.Name == "pier");
        Assert.Equal(OriginalPx(300, -215), (pier.Px, pier.Py));
        Assert.Contains(points, p => p.Kind == "lock" && p.Name == "test shed key");
        Assert.Contains(points, p => p.Name == "transit to elsewhere");
    }

    [Fact]
    public void A_hulls_distance_is_zero_inside_and_grows_outside()
    {
        var hull = MapCalibrator.Hull(Exits.Select(e => (e.X, e.Z)));
        Assert.Equal(0, MapCalibrator.Distance((0, 0), hull));
        Assert.InRange(MapCalibrator.Distance((0, 220), hull), 1, 30);
        Assert.InRange(MapCalibrator.Distance((0, 400), hull), 180, 220);
    }

    // A base with texture enough to register against, in blues, greens and greys (no red), with labels.
    private static Mat Base()
    {
        var random = new Random(7);
        var image = new Mat(1000, 1600, MatType.CV_8UC3, new Scalar(200, 210, 190));
        for (var i = 0; i < 900; i++)
        {
            var color = new Scalar(random.Next(40, 255), random.Next(40, 255), random.Next(0, 90));
            var (x, y) = (random.Next(0, 1600), random.Next(0, 1000));
            switch (i % 3)
            {
                case 0:
                    Cv2.Rectangle(image, new Rect(x, y, random.Next(8, 60), random.Next(8, 60)), color, random.Next(-1, 3) is 0 ? -1 : 2);
                    break;
                case 1:
                    Cv2.Circle(image, new OpenCvSharp.Point(x, y), random.Next(4, 30), color, random.Next(1, 4));
                    break;
                default:
                    Cv2.Line(image, new OpenCvSharp.Point(x, y), new OpenCvSharp.Point(x + random.Next(-80, 80), y + random.Next(-80, 80)), color, 2);
                    break;
            }
        }
        for (var i = 0; i < 60; i++)
            Cv2.PutText(image, $"B{i}", new OpenCvSharp.Point(random.Next(0, 1550), random.Next(20, 1000)), HersheyFonts.HersheySimplex, 0.7, new Scalar(30, 60, 20), 2);
        return image;
    }

    // A quest picture: part of the base turned 12° and at 0.9 scale (picture pixel → base pixel), with a red ring at the
    // base pixel given.
    private static readonly double[] PictureToBase = Similarity(0.9, 12, 380, 120);

    private static double[] Similarity(double scale, double degrees, double tx, double ty)
    {
        var (c, s) = (scale * Math.Cos(degrees * Math.PI / 180), scale * Math.Sin(degrees * Math.PI / 180));
        return [c, -s, tx, s, c, ty];
    }

    private static Mat Picture(Mat baseImage, (double X, double Y) ring)
    {
        var a = PictureToBase;
        using var m = new Mat(2, 3, MatType.CV_64FC1);
        for (var i = 0; i < 6; i++)
            m.Set(i / 3, i % 3, a[i]);
        var picture = new Mat();
        Cv2.WarpAffine(baseImage, picture, m, new OpenCvSharp.Size(1000, 700), InterpolationFlags.Linear | InterpolationFlags.WarpInverseMap);
        // Back from base to picture pixels.
        var det = a[0] * a[4] - a[1] * a[3];
        var (u, v) = (ring.X - a[2], ring.Y - a[5]);
        var (px, py) = ((a[4] * u - a[1] * v) / det, (-a[3] * u + a[0] * v) / det);
        Cv2.Circle(picture, new OpenCvSharp.Point((int)Math.Round(px), (int)Math.Round(py)), 14, new Scalar(0, 0, 255), 3, LineTypes.AntiAlias);
        return picture;
    }

    private static (double, double) BasePx(double x, double z) => (OriginalPx(x, z).Item1 / 2, OriginalPx(x, z).Item2 / 2);

    [Fact]
    public void A_turned_and_scaled_crop_registers_onto_its_base_and_its_red_ring_lands_at_the_game_position()
    {
        using var baseImage = Base();
        using var picture = Picture(baseImage, BasePx(41, 28));
        using var baseFeatures = MapPictures.Describe(baseImage);
        using var features = MapPictures.Describe(picture);
        var r = MapPictures.Register(features, baseFeatures);
        Assert.NotNull(r);
        Assert.True(r.Registered, $"{r.Inliers} inliers");
        Assert.InRange(r.A[0], 0.9 * Math.Cos(12 * Math.PI / 180) - 0.01, 0.9 * Math.Cos(12 * Math.PI / 180) + 0.01);
        using var art = new Mat(baseImage.Size(), MatType.CV_8UC1, Scalar.All(0));
        using var baseRed = MapPictures.BaseRed(baseImage);
        var mark = Assert.Single(MapPictures.Marks(picture, r, art, baseRed));
        var calibration = MapCalibrator.Calibrate("map-test", "Testmap", Exits.Select(e => Point(e.Name, e.X, e.Z)).ToList());
        var (x, z) = calibration.Transform!.Back(mark.BaseX * 2, mark.BaseY * 2);
        Assert.InRange(Math.Sqrt((x - 41) * (x - 41) + (z - 28) * (z - 28)), 0, 1.5);
    }

    [Fact]
    public void A_caption_is_no_mark_and_red_the_base_draws_itself_is_taken_away()
    {
        using var baseImage = Base();
        Cv2.Circle(baseImage, new OpenCvSharp.Point(700, 300), 14, new Scalar(0, 0, 255), 3);
        using var picture = Picture(baseImage, BasePx(41, 28));
        // A caption in red letters with holes (B, D, O), drawn as letters are: thick strokes.
        Cv2.PutText(picture, "BOD DOB", new OpenCvSharp.Point(60, 660), HersheyFonts.HersheySimplex, 1.4, new Scalar(0, 0, 255), 4);
        using var baseFeatures = MapPictures.Describe(baseImage);
        using var features = MapPictures.Describe(picture);
        var r = MapPictures.Register(features, baseFeatures)!;
        using var art = new Mat(baseImage.Size(), MatType.CV_8UC1, Scalar.All(0));
        using var baseRed = MapPictures.BaseRed(baseImage);
        var mark = Assert.Single(MapPictures.Marks(picture, r, art, baseRed));
        Assert.InRange(Math.Abs(mark.BaseX - BasePx(41, 28).Item1) + Math.Abs(mark.BaseY - BasePx(41, 28).Item2), 0, 3);
    }

    [Fact]
    public void A_gallerys_pictures_that_may_be_maps_are_by_caption_or_name_and_screen_sizes_are_screenshots()
    {
        var pictures = WikiGallery.Pictures("""
            ==Guide==
            <gallery>
            File:Test_place Map.png|The place
            File:Test shot.png|Marked spot
            File:Test shot two.png|Inside the shed
            Image:test outside.jpg|The roadmap of it
            </gallery>
            """.Replace("\n", "\r\n"));
        Assert.Equal(["Test place Map.png", "Test shot.png", "Test shot two.png", "Test outside.jpg"], pictures.Select(p => p.File));
        Assert.Equal([true, true, false, false], pictures.Select(WikiGallery.MayBeMap));
        Assert.True(WikiGallery.IsScreenSize(1920, 1080));
        Assert.False(WikiGallery.IsScreenSize(4000, 2091));
    }

    [Fact]
    public async Task The_wiki_client_waits_its_gap_between_requests_and_names_the_pictures_page_as_referer()
    {
        var wiki = new FakeWiki();
        using var client = WikiApi.CreateClient("Shturmap/0.0.0 (test)", wiki, TimeSpan.FromMilliseconds(300));
        var api = new WikiApi(client, Path.Combine(_root, "wiki"));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        await api.PictureAsync(new Uri(FakeWiki.Thumb("Test place Map.png")), "Test Map Quest", TestContext.Current.CancellationToken);
        await api.PictureAsync(new Uri(FakeWiki.Thumb("Test place Map.png")), "Test Map Quest", TestContext.Current.CancellationToken);
        Assert.True(watch.ElapsedMilliseconds >= 290, $"{watch.ElapsedMilliseconds} ms");
        Assert.Equal("https://escapefromtarkov.fandom.com/wiki/Test_Map_Quest", wiki.Referers[0]);
        await Assert.ThrowsAsync<ArgumentException>(() => api.PictureAsync(new Uri("https://example.com/x.png"), "Test Map Quest", TestContext.Current.CancellationToken));
        wiki.Refuse = true;
        await Assert.ThrowsAsync<WikiApi.Refused>(() => api.PictureAsync(new Uri(FakeWiki.Thumb("Test place Map.png")), "Test Map Quest", TestContext.Current.CancellationToken));
    }

    // ---- the whole step on a made-up quest: read, analyse, facts ----

    private static (JsonObject Interactive, JsonObject Map) Interactive()
    {
        var markers = new JsonArray();
        foreach (var (name, x, z) in Exits)
        {
            var (px, py) = OriginalPx(x, z);
            markers.Add(new JsonObject { ["categoryId"] = "1", ["position"] = new JsonArray(px, 2000 - py), ["popup"] = new JsonObject { ["title"] = name } });
        }
        foreach (var (x, z) in new[] { (-100.0, 50.0), (150.0, -60.0) })
        {
            var (px, py) = OriginalPx(x, z);
            markers.Add(new JsonObject { ["categoryId"] = "2", ["position"] = new JsonArray(px, 2000 - py), ["popup"] = new JsonObject { ["title"] = "Twins" } });
        }
        var (tx, ty) = OriginalPx(-200, 100);
        markers.Add(new JsonObject { ["categoryId"] = "3", ["position"] = new JsonArray(tx, 2000 - ty), ["popup"] = new JsonObject { ["title"] = "Transit to Elsewhere" } });
        var (lx, ly) = OriginalPx(120, 90);
        markers.Add(new JsonObject { ["categoryId"] = "11", ["position"] = new JsonArray(lx, 2000 - ly), ["popup"] = new JsonObject { ["description"] = "Needs the [[Test shed key]]." } });
        var interactive = new JsonObject
        {
            ["mapImage"] = "Testmap Interactive Map Base.png", ["mapBounds"] = new JsonArray(new JsonArray(0, 0), new JsonArray(3200, 2000)),
            ["categories"] = new JsonArray(new JsonObject { ["id"] = "1", ["name"] = "PMC" }, new JsonObject { ["id"] = "11", ["name"] = "Locked" }),
            ["markers"] = markers,
        };
        static JsonObject Position(double x, double z) => new() { ["x"] = x, ["y"] = 0, ["z"] = z };
        var map = new JsonObject
        {
            ["id"] = "map-test", ["wiki"] = "https://escapefromtarkov.fandom.com/wiki/Testmap", ["nameId"] = "testmap",
            ["extracts"] = new JsonArray([.. Exits.Select(e => (JsonNode)new JsonObject { ["name"] = e.Name, ["position"] = Position(e.X, e.Z) })
                .Append(new JsonObject { ["name"] = "Twins", ["position"] = Position(-100, 50) })
                .Append(new JsonObject { ["name"] = "Twins", ["position"] = Position(150, -60) })]),
            ["transits"] = new JsonArray(new JsonObject { ["description"] = "tr_test_DESC", ["position"] = Position(-200, 100) }),
            ["locks"] = new JsonArray(new JsonObject { ["key"] = "key-test", ["position"] = Position(120, 90) }),
        };
        return (interactive, map);
    }

    private sealed class FakeWiki : HttpMessageHandler
    {
        public bool Refuse { get; set; }
        public List<string> Referers { get; } = [];
        public int Pictures { get; private set; }
        public int Queries { get; private set; }
        public Dictionary<string, byte[]> Files { get; } = [];
        public string Interactive { get; set; } = "{}";

        public static string Thumb(string file) =>
            $"https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/images/a/ab/{Uri.EscapeDataString(file.Replace(' ', '_'))}/revision/latest/scale-to-width-down/1600";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Method == HttpMethod.Get)
            {
                Pictures++;
                Referers.Add(request.Headers.Referrer?.ToString() ?? "");
                if (Refuse)
                    return new HttpResponseMessage(HttpStatusCode.Forbidden);
                var name = Uri.UnescapeDataString(request.RequestUri!.AbsolutePath.Split('/')[5]).Replace('_', ' ');
                var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Files.GetValueOrDefault(name) ?? [1, 2, 3]) };
                response.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
                return response;
            }
            Queries++;
            var form = (await request.Content!.ReadAsStringAsync(ct)).Split('&').Select(p => p.Split('=', 2))
                .ToDictionary(p => Uri.UnescapeDataString(p[0]), p => Uri.UnescapeDataString(p[1].Replace('+', ' ')));
            JsonObject body;
            if (form.GetValueOrDefault("prop") == "imageinfo")
                body = new JsonObject
                {
                    ["query"] = new JsonObject
                    {
                        ["pages"] = new JsonArray([.. form["titles"].Split('|').Where(t => Files.ContainsKey(t[5..])).Select(t => (JsonNode)new JsonObject
                        {
                            ["title"] = t,
                            ["imageinfo"] = new JsonArray(new JsonObject
                            {
                                ["thumburl"] = Thumb(t[5..]), ["width"] = 3200, ["height"] = 2000, ["size"] = 1, ["mime"] = "image/png",
                                ["sha1"] = Convert.ToHexStringLower(System.Security.Cryptography.SHA1.HashData(Files[t[5..]])),
                            }),
                        })]),
                    },
                };
            else
            {
                var page = new JsonObject
                {
                    ["pageid"] = 800, ["title"] = "Map:Testmap",
                    ["revisions"] = new JsonArray(new JsonObject
                    {
                        ["revid"] = 8001, ["parentid"] = 8000, ["timestamp"] = "2026-01-01T00:00:00Z",
                        ["slots"] = new JsonObject { ["main"] = new JsonObject { ["content"] = Interactive } },
                    }),
                };
                body = new JsonObject { ["query"] = new JsonObject { ["pages"] = new JsonArray(page) } };
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body.ToJsonString()) };
        }
    }

    private QuestRunManifest Manifest(int run)
    {
        var (_, map) = Interactive();
        var data = Path.Combine(_root, "data");
        Directory.CreateDirectory(data);
        var manifest = new QuestRunManifest { Run = run, StartedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero) };
        void File_(string key, string json)
        {
            var path = Path.Combine(data, key.Replace('/', '_') + ".json");
            File.WriteAllText(path, json);
            manifest.Items.Add(new SourceItem("tarkov.dev", key, "h", "h", path, manifest.StartedAt, 1));
        }
        File_("regular/maps", new JsonObject { ["data"] = new JsonObject { ["maps"] = new JsonArray(map) } }.ToJsonString());
        File_("regular/maps_en", """{"data":{"tr_test_DESC":"Transit to Elsewhere"}}""");
        File_("regular/items_en", """{"data":{"key-test Name":"Test shed key"}}""");
        File_("regular/tasks_en", """{"data":{"quest-maps-a name":"Test Map Quest","obj-b description":"Mark the made-up pole"}}""");
        File_("regular/tasks", """
            {"data":{"tasks":{"quest-maps-a":{"id":"quest-maps-a","name":"quest-maps-a name","wikiLink":"https://escapefromtarkov.fandom.com/wiki/Test_Map_Quest",
              "objectives":[{"id":"obj-a","type":"visit","maps":["map-test"],"zones":[
                {"id":"zone-near","map":"map-test","position":{"x":58,"y":0,"z":30}},
                {"id":"zone-far","map":"map-test","position":{"x":-200,"y":0,"z":-100}}]},
                {"id":"obj-b","type":"mark","description":"obj-b description","maps":["map-test"]},
                {"id":"obj-c","type":"findQuestItem","maps":["map-test"],"possibleLocations":[{"map":"map-test","positions":[{"x":121,"y":0,"z":28}]}]}]}}}}
            """);
        var page = Path.Combine(data, "500-9001.json");
        File.WriteAllText(page, JsonSerializer.Serialize(new WikiPageSource("Test Map Quest", 500, 9001, 9000, manifest.StartedAt, manifest.StartedAt,
            "==Guide==\n<gallery>\nFile:Test place Map.png|Marked place\nFile:Test shot.png|Inside\n</gallery>\n")));
        manifest.Items.Add(new SourceItem("wiki", "page:500", "9001", "h", page, manifest.StartedAt, 1) { Title = "Test Map Quest" });
        manifest.WikiIndex = new WikiIndex([], [new WikiRevision("Test Map Quest", "Test Map Quest", 500, 9001, 9000, manifest.StartedAt)]);
        return manifest;
    }

    [Fact]
    public async Task A_mark_on_a_quests_map_picture_becomes_a_place_question_and_a_picture_is_fetched_once()
    {
        var wiki = new FakeWiki { Interactive = Interactive().Interactive.ToJsonString() };
        using var baseImage = Base();
        using var picture = Picture(baseImage, BasePx(41, 28));
        Cv2.ImEncode(".png", baseImage, out var baseBytes);
        Cv2.ImEncode(".png", picture, out var pictureBytes);
        wiki.Files["Testmap Interactive Map Base.png"] = baseBytes;
        wiki.Files["Test place Map.png"] = pictureBytes;
        using var client = WikiApi.CreateClient("Shturmap/0.0.0 (test)", wiki);
        var cache = Path.Combine(_root, "cache");
        var maps = new QuestRunMaps(new WikiApi(client, Path.Combine(cache, "wiki")), cache);
        var root = Path.Combine(_root, "quest-run");
        var runFolder = Path.Combine(root, "runs", "1");
        Directory.CreateDirectory(runFolder);

        var manifest = Manifest(1);
        SourceItem Use(SourceItem i)
        {
            manifest.Items.Add(i);
            return i;
        }
        await maps.ReadAsync(manifest, null, offline: false, Use);
        // The map's page (ids, source), one imageinfo, the base and the quest's picture ("Test shot.png" is not a map).
        Assert.Equal((3, 2), (wiki.Queries, wiki.Pictures));
        Assert.Equal(5, manifest.WikiMapRequests);
        Assert.Contains("https://escapefromtarkov.fandom.com/wiki/Test_Map_Quest", wiki.Referers);
        Assert.Contains("https://escapefromtarkov.fandom.com/wiki/Map:Testmap", wiki.Referers);
        var row = Assert.Single(manifest.WikiMaps!);
        Assert.Null(row.Skipped);
        QuestRunMaps.Analyse(root, runFolder, manifest, Use);
        Assert.Equal(1, manifest.Counts["wiki pictures registered"]);
        var mark = Assert.Single(QuestRunMaps.Marks(manifest));
        Assert.InRange(Math.Sqrt((mark.X - 41) * (mark.X - 41) + (mark.Z - 28) * (mark.Z - 28)), 0, 1.5);
        Assert.Equal(("zone-near", "zone-near"), (mark.Nearest, mark.Paired));
        Assert.True(File.Exists(Path.Combine(root, mark.Crop)));

        var facts = QuestRunMaps.Facts(manifest, new JudgementBook([])).Select(QuestRunRules.Decide).ToList();
        var fact = Assert.Single(facts);
        Assert.Equal(QuestRunMaps.Kind, fact.Kind);
        Assert.Equal("judgement pending", fact.Relation);
        Assert.Equal("none", fact.Correction);
        Assert.Equal("zone-near", fact.Values.Mark!["nearest"]!["zone"]!.GetValue<string>());
        var book = new JudgementBook([]);
        QuestRunMaps.Facts(manifest, book);
        var question = Assert.Single(book.Pending);
        Assert.Equal(QuestRunJudge.PlaceJudgement, question.Type);
        // Within the cutoff: the near zone, 17 m off, beyond the agreement distance; the quest item's place 80 m off; and
        // the objective that names neither; the far zone is 270 m off.
        Assert.Equal(["zone-near", "obj-c", "obj-b", "none", "unsure"], question.Allowed);
        Assert.Equal(("item", 80.0), (mark.Candidates[1].Kind, Math.Round(mark.Candidates[1].Distance!.Value)));
        // The objective that names neither gives its text and its order among the quest's objectives.
        Assert.Equal(("objective", "Mark the made-up pole", 2), (mark.Candidates[2].Kind, mark.Candidates[2].Text, mark.Candidates[2].Order));
        Assert.Equal("Mark the made-up pole", question.Input["candidates"]![2]!["text"]!.GetValue<string>());
        Assert.Equal("zone-near", question.Input["suggestion"]!.GetValue<string>());
        Assert.Equal(mark.Crop, question.Input["crop"]!.GetValue<string>());

        // A model's answer counts, recorded by the model; a person's, by the person.
        var byModel = QuestRunRules.Decide(QuestRunMaps.Facts(manifest,
            new JudgementBook([new(question.Key, question.InputHash, "zone-near", "made-up", "test-model", 1, At)]))[0]);
        Assert.Equal(("answered", "model"), (byModel.Values.Judgement!["state"]!.GetValue<string>(), byModel.Result.By));
        var byPerson = QuestRunRules.Decide(QuestRunMaps.Facts(manifest,
            new JudgementBook([new(question.Key, question.InputHash, "zone-near", "made-up", QuestRunJudge.Person, 1, At)]))[0]);
        Assert.Equal("person", byPerson.Result.By);
        Assert.Equal("zone-near", byPerson.Result.Value!["zone"]!.GetValue<string>());
        // The quest item's possible position lies 80 m from the mark: an answer naming it takes the item, never the
        // mark's position; the objective with no place takes the mark's.
        var stored = (string answer) => QuestRunMaps.Facts(manifest, new JudgementBook([new(question.Key, question.InputHash, answer, "made-up", "test-model", 1, At)]))[0]
            .Values.Wiki!.Value!.AsObject();
        Assert.Equal(["map", "objective"], stored("obj-c").Select(kv => kv.Key));
        Assert.Equal(["map", "objective", "x", "z"], stored("obj-b").Select(kv => kv.Key));

        // A later run asks the ids and imageinfo again, and fetches nothing it has.
        var second = Manifest(2);
        await maps.ReadAsync(second, manifest, offline: false, i =>
        {
            second.Items.Add(i);
            return i;
        });
        Assert.Equal((5, 2), (wiki.Queries, wiki.Pictures));
        Assert.Equal(2, second.Counts["wiki pictures cached"]);
    }

    [Fact]
    public void Place_questions_go_to_the_models_with_the_crops_full_path_and_their_answers_are_imported()
    {
        var root = Path.Combine(_root, "quest-run");
        var book = new JudgementBook([]);
        book.Ask(QuestRunJudge.Make(QuestRunJudge.PlaceJudgement, "500", "aaaa@1,2",
            new JsonObject { ["file"] = "Test.png", ["crop"] = "wiki-maps/crops/0123456789ab-1-2.png" }, ["zone-near"]));
        book.Ask(QuestRunJudge.Make(QuestRunJudge.NameJudgement, "500", "key", new JsonObject { ["link"] = "Test" }, ["item-a"]));
        QuestRunJudge.Write(root, book);
        var (files, _) = QuestRunJudge.Export(root, 20, null);
        var exported = JsonNode.Parse(File.ReadAllText(Path.Combine(QuestRunJudge.PromptsFolder(root), "export.json")))!["keys"]!.AsObject();
        Assert.Equal(["name|500|key", "place|500|aaaa@1,2"], exported.Select(kv => kv.Key));
        var prompt = files.Select(File.ReadAllText).Single(t => t.Contains("place questions", StringComparison.Ordinal));
        var line = JsonNode.Parse(prompt.Split('\n').Single(l => l.StartsWith("{\"key\":\"place|", StringComparison.Ordinal)))!;
        Assert.Equal(Path.GetFullPath(Path.Combine(root, "wiki-maps", "crops", "0123456789ab-1-2.png")), line["picture"]!.GetValue<string>());
        var file = Path.Combine(_root, "answers.jsonl");
        File.WriteAllText(file, """{"key":"place|500|aaaa@1,2","answer":"zone-near","why":"made-up"}""" + "\n");
        Assert.Equal(1, QuestRunJudge.Import(root, file, "test-model"));
    }

    [Fact]
    public void A_mark_the_game_files_settle_is_a_known_place_question_in_the_form_an_asked_one_has()
    {
        // Made-up marks: one inside the box of its candidate zone, one 10 m from tarkov.dev's zone that the game's files
        // hold 10 m off too, one by a quest item alone, and one 40 m from its zone.
        var zones = new Dictionary<string, List<GameZone>>(StringComparer.Ordinal)
        {
            ["zone-box"] = [new GameZone(MapB, 100, 0, 100) { Footprint = [(98, 98), (102, 98), (102, 102), (98, 102)], Bottom = -5, Top = 5 }],
            ["zone-near"] = [new GameZone(MapB, 210, 0, 200)],
        };
        MapMark Mark(double x, string? paired, params MarkCandidate[] candidates) => new(500, "Test Map Quest", 9001, false, "quest-a", "Made-up quest",
            "Test place Map.png", "0123456789abcdef", MapB, "Testmap", [MapB], 1, 2, x, x == 100 ? 100 : 200, "wiki-maps/crops/c.png", paired, null, null, paired,
            candidates);
        var inBox = Mark(100, null, new MarkCandidate("zone-box", "zone", "obj-a", "visit", 0.5));
        var near = Mark(200, "zone-near", new MarkCandidate("zone-near", "zone", "obj-b", "visit", 10));
        var item = Mark(200, "item-c", new MarkCandidate("item-c", "item", "obj-c", "findQuestItem", 3));
        var far = Mark(200, "zone-near", new MarkCandidate("zone-near", "zone", "obj-b", "visit", 40));
        Assert.Equal("zone-box", QuestRunMaps.Settled(inBox, zones)?.Id);
        Assert.Equal("zone-near", QuestRunMaps.Settled(near, zones)?.Id);
        Assert.Null(QuestRunMaps.Settled(item, zones));
        Assert.Null(QuestRunMaps.Settled(far, zones));
        Assert.Null(QuestRunMaps.Settled(near, new Dictionary<string, List<GameZone>>(StringComparer.Ordinal)));
    }

    [Fact]
    public void A_story_place_with_a_mark_near_a_candidate_is_a_place_question_instead_of_a_zone_question()
    {
        var mark = new MapMark(7001, "Test Chapter (story chapter)", 7101, true, null, null, "Test chapter Map.png", "0123456789abcdef",
            MapB, "Testmap", [MapB], 100, 200, 8, 6, "wiki-maps/crops/0123456789ab-100-200.png", null, null, null, null, []);
        var spt = new SourceItem("spt", QuestRunSpt.Key, "f00d", "beef", "unused", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), 1);
        List<QuestFact> Run(JudgementBook book) => QuestRunStory.Facts(QuestRunSpt.Parse(Templates(), MapIds), spt,
            [new StoryPage(7001, 7101, "Test Chapter (story chapter)", Page("\n"))], Cat(), Zones(), new QuestRunManifest { Run = 1 }, book,
            marks: [mark]).Select(QuestRunRules.Decide).ToList();
        var book = new JudgementBook([]);
        Run(book);
        Assert.DoesNotContain(book.Pending, j => j.Type == QuestRunJudge.ZoneJudgement);
        var place = Assert.Single(book.Pending, j => j.Type == QuestRunJudge.PlaceJudgement);
        Assert.Equal(["zone_four", "none", "unsure"], place.Allowed);
        Assert.Equal("zone_four", place.Input["suggestion"]!.GetValue<string>());
        var answered = Run(new JudgementBook([new(place.Key, place.InputHash, "zone_four", "made-up", QuestRunJudge.Person, 1, At)]));
        var fact = Assert.Single(answered, f => f.Kind == QuestRunStory.Place && f.Values.Judgement?["state"]?.GetValue<string>() == "answered");
        Assert.Equal("person", fact.Result.By);
        Assert.Equal("zone_four", fact.Result.Value!["zone"]!.GetValue<string>());
    }
}
