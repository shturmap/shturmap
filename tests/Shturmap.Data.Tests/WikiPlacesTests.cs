using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.QuestRun;

namespace Shturmap.Data.Tests;

// The check run's automatic steps for wiki map marks (QuestRun\QuestRunMaps.cs, Facts): agreement with tarkov.dev's
// zone and a pick by the game's zone boxes, on made-up marks, quests, zones and boxes. No wiki picture or page is used.
public sealed class WikiPlacesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"wiki-places-{Guid.NewGuid():N}");
    private static readonly DateTimeOffset At = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public WikiPlacesTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }

    // A box of the game's zone files: its footprint centred at (x, z), half as wide as given, from bottom to top.
    private static string Box(string id, double x, double z, double half, double bottom = 0, double top = 3)
    {
        var corners = new JsonArray();
        foreach (var dx in new[] { -half, half })
            foreach (var y in new[] { bottom, top })
                foreach (var dz in new[] { -half, half })
                    corners.Add(new JsonArray(x + dx, y, z + dz));
        return new JsonObject
        {
            ["map"] = "testmap", ["mapId"] = "map-test", ["id"] = id, ["center"] = new JsonArray(x, (bottom + top) / 2, z),
            ["size"] = new JsonArray(2 * half, top - bottom, 2 * half), ["corners"] = corners, ["top"] = top, ["bottom"] = bottom,
        }.ToJsonString();
    }

    private static int _picture;

    // A mark of a made-up quest at (x, z), its candidates the zones at the distances given, paired with the first.
    private static MapMark Mark(double x, double z, (string Id, double D)[] zones, MarkHeight? height = null, IReadOnlyList<string>? inside = null)
    {
        var n = ++_picture;
        var sha1 = $"{n:x4}{new string('0', 36)}";
        var candidates = zones.Select(c => new MarkCandidate(c.Id, "zone", "obj-a", "visit", c.D)).ToList();
        return new MapMark(500, "Test Map Quest", 9001, false, "quest-a", "Test Map Quest", $"Test {n} Map.png", sha1, "map-test", "Testmap",
            ["map-test"], 100 + n, 200, x, z, $"wiki-maps/crops/{sha1[..12]}-{100 + n}-200.png", zones.FirstOrDefault().Id,
            zones.Length > 0 ? zones[0].D : null, zones.Length > 1 ? zones[1].D : null, zones.FirstOrDefault().Id, candidates, "Testmap:0", height, Inside: inside);
    }

    private QuestRunManifest Manifest(IEnumerable<MapMark> marks, params string[] boxes)
    {
        var manifest = new QuestRunManifest { Run = 1, StartedAt = At, WikiMaps = [new WikiMapRow("Testmap", "similarity", 8, 8, 1, 2, 3, null)] };
        var marksPath = Path.Combine(_root, "wiki-maps.jsonl");
        File.WriteAllText(marksPath, string.Concat(marks.Select(m => JsonSerializer.Serialize(m, QuestRunReader.Json) + "\n")), new UTF8Encoding(false));
        manifest.Items.Add(new SourceItem(QuestRunMaps.Source, "marks", "h", "h", marksPath, At, 1));
        var zonesPath = Path.Combine(_root, "zones.jsonl");
        File.WriteAllText(zonesPath, string.Join("\r\n", boxes) + "\r\n", new UTF8Encoding(false));
        manifest.Items.Add(new SourceItem("game", "zones", "h", "h", Path.Combine(_root, "manifest.json"), At, 1) { DataPath = zonesPath });
        return manifest;
    }

    private List<QuestFact> Facts(QuestRunManifest manifest, JudgementBook book) =>
        [.. QuestRunMaps.Facts(manifest, book).Select(QuestRunRules.Decide)];

    [Fact]
    public void A_mark_within_the_agreement_distance_of_its_paired_zone_is_decided_without_a_question()
    {
        var near = Mark(14, 0, [("zone-a", 14), ("zone-b", 90)]);
        var far = Mark(16, 0, [("zone-a", 16), ("zone-b", 90)]);
        var manifest = Manifest([near, far]);
        var book = new JudgementBook([]);
        var facts = Facts(manifest, book);
        var agreed = Assert.Single(facts, f => f.Target == QuestRunMaps.Target(near));
        Assert.Equal(("R1 agree", "agree", "none"), (agreed.Rule, agreed.Result.By, agreed.Correction));
        Assert.Null(agreed.Values.Judgement);
        Assert.Equal("zone-a", agreed.Values.TarkovDev!.Value!["zone"]!.GetValue<string>());
        Assert.Equal("zone-a", agreed.Values.Wiki!.Value!["zone"]!.GetValue<string>());
        // Beyond it, with no box, a person is asked.
        var question = Assert.Single(book.Pending);
        Assert.EndsWith(QuestRunMaps.Target(far), question.Key, StringComparison.Ordinal);
        Assert.Equal("judgement pending", Assert.Single(facts, f => f.Target == QuestRunMaps.Target(far)).Relation);
        var row = Assert.Single(manifest.WikiMaps!);
        Assert.Equal((1, 0, 0, 1), (row.Agreed, row.BoxAgreed, row.BoxChanged, row.Asked));
    }

    [Fact]
    public void A_mark_inside_exactly_one_candidates_box_picks_it_and_several_boxes_or_none_ask_a_person()
    {
        var one = Mark(20, 0, [("zone-a", 20), ("zone-b", 90)]);
        var edge = Mark(26.5, 0, [("zone-a", 26.5), ("zone-b", 90)]);
        var outside = Mark(28, 40, [("zone-a", 48), ("zone-b", 90)]);
        var both = Mark(-60, 0, [("zone-c", 30), ("zone-d", 32)]);
        // zone-a's box reaches 25 m east; zone-c's and zone-d's overlap.
        var manifest = Manifest([one, edge, outside, both], Box("zone-a", 0, 0, 25), Box("zone-b", 90, 0, 5),
            Box("zone-c", -60, 30, 32), Box("zone-d", -60, -30, 32));
        var book = new JudgementBook([]);
        var facts = Facts(manifest, book);
        QuestFact Of(MapMark m) => Assert.Single(facts, f => f.Target == QuestRunMaps.Target(m));
        foreach (var m in new[] { one, edge })
        {
            var f = Of(m);
            Assert.Equal(("R1 agree", "agree", "none"), (f.Rule, f.Result.By, f.Correction));
            Assert.Equal("zone-a", f.Values.Game!.Value!["zone"]!.GetValue<string>());
        }
        Assert.Equal(2, book.Pending.Count);
        Assert.Equal("judgement pending", Of(outside).Relation);
        Assert.Equal("judgement pending", Of(both).Relation);
        Assert.Equal((0, 2, 0, 2), (manifest.WikiMaps![0].Agreed, manifest.WikiMaps[0].BoxAgreed, manifest.WikiMaps[0].BoxChanged, manifest.WikiMaps[0].Asked));
    }

    [Fact]
    public void A_marks_height_band_must_overlap_the_boxs_heights()
    {
        var high = Mark(20, 0, [("zone-a", 20)], new MarkHeight(10, 11, 10.5));
        var low = Mark(20, 1, [("zone-a", 20)], new MarkHeight(1, 2, 1.5));
        var book = new JudgementBook([]);
        var facts = Facts(Manifest([high, low], Box("zone-a", 0, 0, 25, 0, 3)), book);
        Assert.Equal("judgement pending", Assert.Single(facts, f => f.Target == QuestRunMaps.Target(high)).Relation);
        Assert.Equal("R1 agree", Assert.Single(facts, f => f.Target == QuestRunMaps.Target(low)).Rule);
        Assert.Single(book.Pending);
    }

    [Fact]
    public void A_box_pick_other_than_tarkov_devs_paired_zone_is_a_rule_decision_the_draft_names()
    {
        // Paired with zone-a's centre 30 m off, inside zone-b's box only.
        var mark = Mark(30, 0, [("zone-a", 30), ("zone-b", 40)]);
        var manifest = Manifest([mark], Box("zone-a", 0, 0, 5), Box("zone-b", 40, 30, 32));
        var book = new JudgementBook([]);
        var fact = Assert.Single(Facts(manifest, book));
        Assert.Empty(book.Pending);
        Assert.Equal(("R2 game files", "game", "set", "differ"), (fact.Rule, fact.Result.By, fact.Correction, fact.Relation));
        Assert.Equal("zone-b", fact.Result.Value!["zone"]!.GetValue<string>());
        Assert.Equal("zone-a", fact.Values.TarkovDev!.Value!["zone"]!.GetValue<string>());
        Assert.Equal(1, manifest.WikiMaps![0].BoxChanged);
        var draft = QuestRunCorrections.Build(1, [fact], new Dictionary<string, IReadOnlyDictionary<string, Shturmap.Data.TarkovDev.ApiTask>>());
        var line = Assert.Single(draft.Diff.Split('\n'), l => l.StartsWith(QuestRunMaps.Kind + ":", StringComparison.Ordinal));
        Assert.Contains("R2 game files", line, StringComparison.Ordinal);
        Assert.Contains("zone-b", line, StringComparison.Ordinal);
        Assert.Contains(QuestRunMaps.Target(mark), line, StringComparison.Ordinal);
        Assert.Contains(mark.File, line, StringComparison.Ordinal);
        Assert.Equal(0, draft.Added);
    }

    [Fact]
    public void A_marks_outline_is_its_frame_for_a_box_and_the_inscribed_ellipse_for_a_ring()
    {
        (double, double) Same(double x, double y) => (x, y);
        (string, double, double)[] places = [("a", 5, 5), ("b", 9.5, 9.5), ("c", 12, 5), ("d", 5, 9.5), ("a", 50, 50)];
        // A hole filling its frame is a box: its corners hold b; a ring's ellipse leaves b out and holds d.
        Assert.Equal(["a", "b", "d"], QuestRunMaps.Within(QuestRunMaps.Outline(0, 0, 10, 10, 100, Same), places));
        Assert.Equal(["a", "d"], QuestRunMaps.Within(QuestRunMaps.Outline(0, 0, 10, 10, 79, Same), places));
    }

    [Fact]
    public void A_set_answer_names_two_or_more_candidates_inside_the_marks_outline_and_records_the_mark_for_each()
    {
        var framed = Mark(30, 0, [("zone-a", 18), ("zone-b", 21), ("zone-c", 60)], inside: ["zone-a", "zone-b"]);
        var single = Mark(-200, 0, [("zone-a", 40), ("zone-b", 45)]);
        var manifest = Manifest([framed, single]);
        var book = new JudgementBook([]);
        Facts(manifest, book);
        var question = Assert.Single(book.Pending, q => q.Key.EndsWith(QuestRunMaps.Target(framed), StringComparison.Ordinal));
        Assert.Equal("[\"zone-a\",\"zone-b\"]", question.Input["inside"]!.ToJsonString());
        var other = Assert.Single(book.Pending, q => q.Key.EndsWith(QuestRunMaps.Target(single), StringComparison.Ordinal));
        Assert.Null(other.Input["inside"]);
        QuestRunJudge.Write(_root, book);
        string Answer(string key, params string[] ids)
        {
            var path = Path.Combine(_root, $"answers-{Guid.NewGuid():N}.jsonl");
            File.WriteAllText(path, new JsonObject { ["key"] = key, ["answer"] = new JsonArray([.. ids.Select(i => (JsonNode)i)]), ["why"] = "made-up reason" }.ToJsonString() + "\n");
            return path;
        }
        // Only a set of two or more of the ids inside the outline is taken.
        foreach (var file in new[] { Answer(question.Key, "zone-a", "zone-c"), Answer(question.Key, "zone-a"), Answer(other.Key, "zone-a", "zone-b") })
            Assert.Contains("inside the mark's drawn outline", Assert.Throws<ArgumentException>(() => QuestRunJudge.Import(_root, file, "test-model", At)).Message,
                StringComparison.Ordinal);
        Assert.Equal(1, QuestRunJudge.Import(_root, Answer(question.Key, "zone-b", "zone-a"), "test-model", At));
        var facts = Facts(Manifest([framed]), new JudgementBook(QuestRunJudge.ReadAnswers(QuestRunJudge.AnswersPath(_root))));
        Assert.Equal(2, facts.Count);
        Assert.All(facts, f => Assert.Equal(QuestRunMaps.Target(framed), f.Target));
        Assert.Equal(["zone-a", "zone-b"], facts.Select(f => f.Result.Value!["zone"]!.GetValue<string>()).Order(StringComparer.Ordinal));
        Assert.Equal(2, facts.Select(f => f.Fact).Distinct(StringComparer.Ordinal).Count());
        Assert.All(facts, f => Assert.Equal("answered", f.Values.Judgement!["state"]!.GetValue<string>()));
    }
}
