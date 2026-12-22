using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;
using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

// Story chapters from made-up quest templates and a made-up chapter page: every id, name and number is invented.
public sealed class QuestRunStoryTests
{
    internal const string Chapter = "bbbbbbbbbbbbbbbbbbbb0001", Step1 = "bbbbbbbbbbbbbbbbbbbb0002", Step2 = "bbbbbbbbbbbbbbbbbbbb0003",
        MissingStep = "bbbbbbbbbbbbbbbbbbbb0009", Unknown = "bbbbbbbbbbbbbbbbbbbb0010", Chapter2 = "bbbbbbbbbbbbbbbbbbbb0030",
        PlainStep = "bbbbbbbbbbbbbbbbbbbb0031", Unrelated = "bbbbbbbbbbbbbbbbbbbb0040", Trader = "bbbbbbbbbbbbbbbbbbbb00a1",
        MapA = "bbbbbbbbbbbbbbbbbbbb0101", MapB = "bbbbbbbbbbbbbbbbbbbb0102", Widget = "bbbbbbbbbbbbbbbbbbbb0201", Gadget = "bbbbbbbbbbbbbbbbbbbb0202";

    private static string C(int n) => $"cccccccccccccccccccc{n:0000}";

    internal static readonly Dictionary<string, string> MapIds = new(StringComparer.OrdinalIgnoreCase) { ["testmap_a"] = MapA, ["testmap_b"] = MapB };

    private static JsonObject Cond(int n, string type, JsonObject? fields = null)
    {
        var c = new JsonObject { ["id"] = C(n), ["conditionType"] = type, ["index"] = n, ["parentId"] = "" };
        foreach (var (k, v) in fields ?? [])
            c[k] = v?.DeepClone();
        return c;
    }

    private static JsonObject Counter(int n, int value, params JsonObject[] parts) => Cond(n, "CounterCreator", new()
    {
        ["value"] = value, ["counter"] = new JsonObject { ["conditions"] = new JsonArray([.. parts]) },
    });

    private static JsonObject Part(string type, JsonObject fields)
    {
        fields["conditionType"] = type;
        return fields;
    }

    private static JsonObject Template(string id, bool story, string? name, JsonArray start, JsonArray finish, string location = "any", string? trader = null) => new()
    {
        ["_id"] = id, ["isStoryQuest"] = story, ["location"] = location, ["traderId"] = trader ?? "",
        ["localization"] = new JsonObject { ["en"] = new JsonObject { [id + " name"] = name ?? "" } },
        ["conditions"] = new JsonObject { ["AvailableForStart"] = start, ["AvailableForFinish"] = finish, ["Fail"] = new JsonArray() },
    };

    internal static string Templates()
    {
        var step1 = new JsonArray(
            Cond(1, "HandoverItem", new() { ["target"] = new JsonArray(Widget), ["value"] = 5, ["onlyFoundInRaid"] = true }),
            Cond(2, "FindItem", new() { ["target"] = new JsonArray(Widget), ["value"] = 5, ["onlyFoundInRaid"] = true, ["parentId"] = C(1) }),
            Counter(3, 3, Part("Kills", new() { ["target"] = "Any" }), Part("Location", new() { ["target"] = new JsonArray("testmap_a") })),
            Counter(4, 1, Part("VisitPlace", new() { ["target"] = "zone_one", ["value"] = 1 })),
            Counter(5, 2, Part("ExitStatus", new() { ["status"] = new JsonArray("Survived") }),
                Part("Location", new() { ["target"] = new JsonArray("TestMap_B", "unknown_map") })),
            Cond(6, "LeaveItemAtLocation", new() { ["target"] = new JsonArray(Gadget), ["value"] = 1, ["zoneIds"] = new JsonArray("zone_two") }),
            Cond(7, "VisitPlace", new() { ["target"] = "zone_three", ["value"] = 1 }),
            Cond(8, "LocationTrigger", new() { ["target"] = "trigger_one", ["value"] = 1 }),
            Cond(9, "CompletableItem", new() { ["target"] = Gadget, ["isCompleted"] = true }),
            Cond(10, "HideoutArea", new() { ["areaType"] = 11, ["value"] = 3 }),
            Cond(11, "Skill", new() { ["target"] = "Strength", ["value"] = 15 }),
            Cond(12, "GlobalVariableValue", new() { ["target"] = C(99), ["value"] = 1 }),
            Cond(13, "Quest", new() { ["target"] = Step2, ["status"] = new JsonArray(4) }),
            Cond(14, "HasItem", new() { ["target"] = new JsonArray(Gadget), ["value"] = 1 }),
            Counter(15, 1, Part("LaunchFlare", new() { ["target"] = "any" })));
        var templates = new JsonObject
        {
            [Chapter] = Template(Chapter, true, "Test Chapter",
                new JsonArray(Cond(20, "Level", new() { ["value"] = 5, ["compareMethod"] = ">=" })),
                // In the file's order Step2 comes first; the index puts Step1 first.
                new JsonArray(Cond(22, "Quest", new() { ["target"] = Step2, ["status"] = new JsonArray(4), ["index"] = 1 }),
                    Cond(21, "Quest", new() { ["target"] = Step1, ["status"] = new JsonArray(4), ["index"] = 0 }),
                    Cond(23, "Quest", new() { ["target"] = MissingStep, ["status"] = new JsonArray(4), ["index"] = 2 }))),
            [Step1] = Template(Step1, true, "A sentence. And another", new JsonArray(Cond(30, "Quest", new() { ["target"] = Chapter, ["status"] = new JsonArray(2) })),
                step1, location: MapB, trader: Trader),
            [Step2] = Template(Step2, true, new string('x', 70),
                new JsonArray(Cond(31, "Quest", new() { ["target"] = Step1, ["status"] = new JsonArray(4) }),
                    Cond(32, "Quest", new() { ["target"] = Unknown, ["status"] = new JsonArray(2, 4, 5) }),
                    Cond(33, "GlobalVariableValue", new() { ["target"] = C(98), ["value"] = 1 })),
                new JsonArray(Cond(40, "HandoverItem", new() { ["target"] = new JsonArray(Gadget), ["value"] = 2, ["onlyFoundInRaid"] = false }))),
            [Chapter2] = Template(Chapter2, true, "Second Test", new JsonArray(),
                new JsonArray(Cond(50, "Quest", new() { ["target"] = PlainStep, ["status"] = new JsonArray(4) }))),
            [PlainStep] = Template(PlainStep, false, null, new JsonArray(), new JsonArray(Cond(51, "FindItem", new() { ["target"] = new JsonArray(Widget), ["value"] = 1 }))),
            [Unrelated] = Template(Unrelated, false, "Not Story", new JsonArray(), new JsonArray(Cond(60, "FindItem", new() { ["target"] = new JsonArray(Widget), ["value"] = 1 }))),
        };
        return templates.ToJsonString();
    }

    // Lines of a chapter page, joined with the line ending the test asks for: the page reader takes either.
    internal static string Page(string newline) => string.Join(newline,
        "{{Infobox quest}}",
        "==Objectives==",
        "* Hand over 4 [[Test Widget]] found [[Found in raid|in raid]] to [[Test Trader]]",
        "* Eliminate any 3 targets on [[Test Map A]]",
        "* Stash the [[Test Gadget]] at the old shed on [[Test Map B]]",
        "* Survive and extract from [[Test Map B]] 2 times",
        "* Locate the radio tower on [[Test Map A]]",
        "* Talk to [[Test Trader]]",
        "",
        "==Guide==",
        "Made-up guide.");

    internal static Catalogue Cat() => new([], [new TdItem(Widget, "Test Widget", null, null, false), new TdItem(Gadget, "Test Gadget", null, null, false)],
        new Dictionary<string, string> { [MapA] = "Test Map A", [MapB] = "Test Map B" });

    internal const string MapC = "bbbbbbbbbbbbbbbbbbbb0103";

    // zone_two is on two maps, neither its step's; zone_four is a place-family zone no objective names.
    internal static Dictionary<string, List<GameZone>> Zones() => new(StringComparer.Ordinal)
    {
        ["zone_one"] = [new GameZone(MapB, 1.234, 2, 3.456, [530], [2, 2, 2])],
        ["zone_two"] = [new GameZone(MapA, 0, 0, 0, [4563]), new GameZone(MapC, 5, 0, 5, [4563])],
        ["zone_four"] = [new GameZone(MapB, 7, 1, 7, [4563], [3, 2, 4])],
    };

    private static readonly SourceItem Spt = new("spt", QuestRunSpt.Key, "f00d", "beef", "unused", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), 1);

    private static (SptStory Story, List<QuestFact> Facts, QuestRunManifest Manifest) Run(string newline = "\n")
    {
        var story = QuestRunSpt.Parse(Templates(), MapIds);
        var manifest = new QuestRunManifest { Run = 1 };
        var facts = QuestRunStory.Facts(story, Spt, [new StoryPage(7001, 7101, "Test Chapter (story chapter)", Page(newline))], Cat(), Zones(), manifest)
            .Select(QuestRunRules.Decide).ToList();
        QuestRunStory.Tally(facts, manifest);
        return (story, facts, manifest);
    }

    private static QuestFact Fact(List<QuestFact> facts, string quest, string kind, string? target) =>
        Assert.Single(facts, f => f.Fact == $"{quest}|{kind}|{target}|story");

    [Fact]
    public void Import_numbers_and_delivers_the_main_chain_before_an_external_root()
    {
        var templates = JsonNode.Parse(Templates())!.AsObject();
        templates[Chapter]!["conditions"]!["AvailableForFinish"]!.AsArray().Add(
            Cond(24, "Quest", new() { ["target"] = PlainStep, ["status"] = new JsonArray(4), ["index"] = -1 }));
        templates[Chapter2]!["isStoryQuest"] = false;
        templates[PlainStep]!["conditions"]!["AvailableForStart"] = new JsonArray(
            Cond(52, "Quest", new() { ["target"] = Unrelated, ["status"] = new JsonArray(4) }));
        var story = QuestRunSpt.Parse(templates.ToJsonString(), MapIds);
        Assert.Equal([Step1, Step2, PlainStep], Assert.Single(story.Chapters).Steps);
        var entries = QuestRunStory.Entries(story, [], Zones(), new HashSet<string>());
        Assert.Equal([Step1, Step2, PlainStep], entries[0]["steps"]!.AsArray().Select(s => s!.GetValue<string>()));
        var plain = QuestRunSpt.Parse(Templates(), MapIds);
        Assert.Equal([Step1, Step2], plain.Chapters.Single(c => c.Id == Chapter).Steps);
    }

    [Fact]
    public void Named_zones_supply_maps_even_when_their_volumes_do_not_identify_one_place()
    {
        var objective = new SptObjective(C(99), "VisitPlace", "visit", 1, [], false, [], ["zone_two"], null);
        Assert.Null(QuestRunStory.PlaceOf(objective, Zones()));
        Assert.Equal([MapA, MapC], QuestRunStory.MapsOf(objective, null, Zones()));
    }

    [Fact]
    public void Each_condition_type_becomes_a_typed_objective_or_a_condition_of_its_kind()
    {
        var story = QuestRunSpt.Parse(Templates(), MapIds);
        var step = story.Steps[Step1];
        Assert.Equal(Enumerable.Range(1, 15).Select(C), step.Objectives.Select(o => o.Id));
        Assert.Equal(["giveItem", "findItem", "shoot", "visit", "extract", "plantItem", "visit", "visit", "condition", "condition", "condition",
            "condition", "condition", "findItem", "useItem"], step.Objectives.Select(o => o.Type));
        Assert.Equal(["CompletableItem", "HideoutArea", "Skill", "GlobalVariableValue", "Quest"], step.Objectives.Where(o => o.Type == "condition").Select(o => o.Kind));
        var handOver = step.Objectives[0];
        Assert.Equal(5, handOver.Count);
        Assert.True(handOver.FoundInRaid);
        Assert.Equal([Widget], handOver.Items);
        Assert.Equal(C(1), step.Objectives[1].Parent);
        Assert.Null(handOver.Parent);
        Assert.Equal([MapA], step.Objectives[2].Maps);
        Assert.Equal(3, step.Objectives[2].Count);
        Assert.Equal(["zone_one"], step.Objectives[3].Zones);
        Assert.Empty(step.Objectives[3].Maps);
        Assert.Equal(MapB, step.Objectives[3].Location);
        Assert.Equal([MapB], step.Objectives[4].Maps);
        Assert.Equal(["unknown_map"], story.UnknownLocations);
        Assert.Equal(["zone_two"], step.Objectives[5].Zones);
        Assert.Equal([Gadget], step.Objectives[5].Items);
        Assert.Equal(["zone_three"], step.Objectives[6].Zones);
        Assert.Equal(["trigger_one"], step.Objectives[7].Zones);
        Assert.Equal([Gadget], step.Objectives[8].Items);
        Assert.All(step.Objectives.Where(o => o.Type == "condition"), o => Assert.Null(o.Count));
        Assert.Equal(Trader, step.Trader);
    }

    [Fact]
    public void Chapters_are_the_story_templates_no_template_finishes_on_and_their_steps_follow_the_index()
    {
        var story = QuestRunSpt.Parse(Templates(), MapIds);
        Assert.Equal([Chapter, Chapter2], story.Chapters.Select(c => c.Id));
        var chapter = story.Chapters[0];
        Assert.Equal([Step1, Step2], chapter.Steps);
        Assert.Equal(1, story.MissingSteps);
        Assert.Equal(5, chapter.MinLevel);
        Assert.Equal("Test Chapter", chapter.Name);
        Assert.Null(chapter.Chapter);
        Assert.Empty(chapter.Objectives);
        // A template without isStoryQuest is a step when a chapter finishes on it; others are left out.
        Assert.Equal([PlainStep], story.Chapters[1].Steps);
        Assert.DoesNotContain(Unrelated, story.Steps.Keys);
        Assert.Equal([(Chapter, "started")], story.Steps[Step1].UnlockedBy);
        Assert.Equal([(Step1, "completed"), (Unknown, "started"), (Unknown, "failed")], story.Steps[Step2].UnlockedBy);
        Assert.Equal(Chapter, story.Steps[Step2].Chapter);
        Assert.Equal(1, story.StartConditionsLeftOut);
        // Names: a short title only.
        Assert.Null(story.Steps[Step1].Name);
        Assert.Null(story.Steps[Step2].Name);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void The_wiki_cross_check_compares_only_what_both_sides_give(string newline)
    {
        var (_, facts, manifest) = Run(newline);
        // Matched by items, maps and verb; the rest of SPT's typed objectives are SPT's alone.
        Assert.Equal([C(1), C(3), C(5), C(6)], facts.Where(f => f.Kind == QuestRunStory.Objective && f.Relation == "agree").Select(f => f.Target));
        // Seven in the chapter with a page, one in the chapter without.
        Assert.Equal(8, facts.Count(f => f.Kind == QuestRunStory.Objective && f.Relation == "only SPT"));
        var wikiOnly = Assert.Single(facts, f => f.Kind == QuestRunStory.Objective && f.Relation == "only the wiki");
        Assert.Equal(("wiki:7001:4", "mark only", "R3 wiki"), (wikiOnly.Target, wikiOnly.Correction, wikiOnly.Rule));
        // Counts: the wiki's differing value wins (R3) and is marked; the same value agrees; a silent wiki leaves SPT's.
        var count = Fact(facts, Step1, QuestRunStory.Count, C(1));
        Assert.Equal(("differ", "R3 wiki", 4, true), (count.Relation, count.Rule, count.Result.Value!.GetValue<int>(), count.Differ));
        Assert.Contains("Sources differ", count.Notes);
        Assert.Equal("agree", Fact(facts, Step1, QuestRunStory.Count, C(3)).Relation);
        Assert.Equal("agree", Fact(facts, Step1, QuestRunStory.Count, C(5)).Relation);
        var silent = Fact(facts, Step1, QuestRunStory.Count, C(6));
        Assert.Equal(("only SPT", "R4 SPT"), (silent.Relation, silent.Rule));
        Assert.Equal("agree", Fact(facts, Step1, QuestRunStory.Items, C(1)).Relation);
        Assert.Equal("agree", Fact(facts, Step1, QuestRunStory.Fir, C(1)).Relation);
        Assert.Equal("only SPT", Fact(facts, Step1, QuestRunStory.Fir, C(6)).Relation);
        Assert.Equal("agree", Fact(facts, Chapter, QuestRunStory.Maps, null).Relation);
        var order = Fact(facts, Chapter, QuestRunStory.Order, null);
        Assert.Equal(("differ", "mark only"), (order.Relation, order.Correction));
        // A plant SPT gives no single zone for, which the wiki describes: a pending zone judgement, no model asked.
        var place = Assert.Single(facts, f => f.Kind == QuestRunStory.Place);
        Assert.Equal((C(6), "judgement pending"), (place.Target, place.Relation));
        Assert.Equal("zone", place.Values.Judgement!["type"]!.GetValue<string>());
        Assert.Equal(1, manifest.Counts["judgements pending zone"]);
        Assert.Equal(2, manifest.Counts["story places without a zone or wiki line"]);
        Assert.Equal((13, 2, 13, 1), (manifest.Counts["story agree"], manifest.Counts["story differ"], manifest.Counts["story only SPT"], manifest.Counts["story only the wiki"]));
        Assert.Equal(1, manifest.Counts["story wiki lines without a verb"]);
        Assert.Equal(1, manifest.Counts["story chapters without a wiki page"]);
        // Conditions Shturmap shows without progress are not cross-checked.
        Assert.DoesNotContain(facts, f => f.Target is "cccccccccccccccccccc0009" or "cccccccccccccccccccc0010");
    }

    // The game's objective needs a quest item, which tarkov.dev lists apart from its items. The wiki's line names it and
    // the key of its room, or a thing tarkov.dev has no item for, or an item the game doesn't ask for.
    [Theory]
    [InlineData("* Obtain the [[Test Drive (2)|drive]] behind the [[Test Widget]] on [[Test Map A]]", "agree", true)]
    [InlineData("* Obtain the [[Test Charm]] behind the [[Test Widget]] on [[Test Map A]]", "only SPT", true)]
    [InlineData("* Obtain the [[Test Widget]] found [[Found in raid|in raid]] on [[Test Map A]]", "differ", false)]
    public void A_wiki_line_naming_the_games_quest_item_or_an_unknown_thing_leaves_the_games_item(string line, string relation, bool games)
    {
        const string drive = "bbbbbbbbbbbbbbbbbbbb0203";
        var templates = new JsonObject
        {
            [Chapter] = Template(Chapter, true, "Test Chapter", new JsonArray(),
                new JsonArray(Cond(21, "Quest", new() { ["target"] = Step1, ["status"] = new JsonArray(4) }))),
            [Step1] = Template(Step1, true, null, new JsonArray(),
                new JsonArray(Cond(1, "FindItem", new() { ["target"] = new JsonArray(drive), ["value"] = 1 }))),
        };
        var manifest = new QuestRunManifest { Run = 1 };
        // The game's words are the line's, so the two are matched whatever items they name.
        templates[Step1]!["localization"]!["en"]![C(1)] = Regex.Replace(line[2..], @"\[\[(?:[^|\]]*\|)?([^\]]*)\]\]", "$1");
        var cat = new Catalogue([], Cat().Items.Values, Cat().MapTitles, questItemNames: new Dictionary<string, string> { [drive] = "Test Drive" });
        var facts = QuestRunStory.Facts(QuestRunSpt.Parse(templates.ToJsonString(), MapIds), Spt,
            [new StoryPage(7001, 7101, "Test Chapter", "==Objectives==\n" + line)], cat, Zones(), manifest).Select(QuestRunRules.Decide).ToList();
        var items = Fact(facts, Step1, QuestRunStory.Items, C(1));
        Assert.Equal((relation, $"[\"{(games ? drive : Widget)}\"]"), (items.Relation, items.Result.Value!.ToJsonString()));
        // The line that links another item beside a thing without one is listed: the disagreement may be real.
        Assert.Equal(relation == "only SPT", manifest.Notes.Any(n => n.Contains(C(1), StringComparison.Ordinal) && n.Contains("Test Charm", StringComparison.Ordinal)));
    }

    // A hand-over's line speaks of a map it isn't done on; a find's says where it is. A class is no count.
    [Fact]
    public void A_hand_overs_line_gives_no_map_and_a_class_or_level_is_no_count()
    {
        var templates = new JsonObject
        {
            [Chapter] = Template(Chapter, true, "Test Chapter", new JsonArray(),
                new JsonArray(Cond(21, "Quest", new() { ["target"] = Step1, ["status"] = new JsonArray(4) }))),
            [Step1] = Template(Step1, true, null, new JsonArray(), new JsonArray(
                Cond(1, "HandoverItem", new() { ["target"] = new JsonArray(Widget), ["value"] = 3 }),
                Cond(2, "FindItem", new() { ["target"] = new JsonArray(Gadget), ["value"] = 2 }))),
        };
        templates[Step1]!["localization"]!["en"]![C(1)] = "Ask for help with the widgets from Test Map A";
        templates[Step1]!["localization"]!["en"]![C(2)] = "Obtain class 5+ Test Gadget on Test Map B";
        var facts = QuestRunStory.Facts(QuestRunSpt.Parse(templates.ToJsonString(), MapIds), Spt,
            [new StoryPage(7001, 7101, "Test Chapter", "==Objectives==\n* Ask for help with the widgets from [[Test Map A]]\n* Obtain class 5+ [[Test Gadget]] on [[Test Map B]]")],
            Cat(), Zones(), new QuestRunManifest { Run = 1 }).Select(QuestRunRules.Decide).ToList();
        Assert.DoesNotContain(facts, f => f.Kind == QuestRunStory.Maps && f.Target == C(1));
        Assert.Equal($"[\"{MapB}\"]", Fact(facts, Step1, QuestRunStory.Maps, C(2)).Result.Value!.ToJsonString());
        Assert.Equal("2", Fact(facts, Step1, QuestRunStory.Count, C(2)).Result.Value!.ToJsonString());
    }

    [Theory]
    [InlineData("* Obtain class 5+ ballistic plates for the [[Test Trader]]", null)]
    [InlineData("* Hand over 2 class 5 or higher ballistic plates to the [[Test Trader]]", 2)]
    [InlineData("* Reach Loyalty Level 4 with [[Test Trader]]", null)]
    [InlineData("* Hand over 200 7.62x54mm rounds", 200)]
    public void A_line_s_count_is_how_many_never_which_class_or_level(string line, int? count) =>
        Assert.Equal(count, WikiCompare.NumberOutsideLinks(Assert.Single(WikiText.ObjectiveLines(line))));

    [Theory]
    [InlineData("Retrieve the made-up drive", "findItem")]
    [InlineData("(Optional) Pass the made-up checkpoint", "visit")]
    [InlineData("Enter the made-up bunker", "visit")]
    [InlineData("Board the made-up boat", "visit")]
    [InlineData("Drain the water in the made-up tunnel", "visit")]
    [InlineData("Thaw the made-up hatch", "visit")]
    [InlineData("Rescue the made-up ship", "visit")]
    [InlineData("Gain access to the made-up lab", "visit")]
    [InlineData("Turn on the made-up pump", "visit")]
    [InlineData("Restore power at the made-up station", "visit")]
    [InlineData("Repair the made-up antenna", "plantItem")]
    [InlineData("Burn the made-up papers", "plantItem")]
    [InlineData("Return to the Hideout", "extract")]
    // Verbs the story pages use for more than one objective type tell none.
    [InlineData("Unlock the made-up door", null)]
    [InlineData("Bring the made-up drive", null)]
    [InlineData("Restore the made-up card", null)]
    [InlineData("Figure out how to open the made-up door", null)]
    public void A_line_s_verb_gives_the_objective_type_the_story_pages_use_it_for(string line, string? type) =>
        Assert.Equal(type, QuestRunStory.Verb(line));

    [Fact]
    public void A_line_matches_the_objectives_whose_words_it_repeats_or_the_one_it_is_near_alike_to_on_both_sides()
    {
        // Made-up texts: counts, "(Optional)", articles, punctuation and a plural s are not words that tell apart.
        Assert.Equal("hand over made up widget to test trader", QuestRunStory.TextKey("(Optional) Hand over 4 made-up Widgets to the Test Trader's"));
        Assert.Equal(1, QuestRunStory.Alike("same", "same"));
        IReadOnlyList<(int, string)> lines =
        [
            (0, "Eliminate any 3 targets on [[Test Map A]]"), (1, "Locate the made-up shed"), (2, "Reach the made-up roof at the depot"),
            (3, "Locate the made-up shed"), (4, "Inspect the made-up crate"), (5, "Inspect the made-up crane"),
        ];
        IReadOnlyList<(string, string?)> objectives =
        [
            ("o1", "Eliminate any target on Test Map A"), ("o2", "Locate the made-up shed"), ("o3", "Locate the made-up shed"),
            ("o4", "Reach the made-up roof of the depot"), ("o5", "Inspect the made-up crates"), ("o6", null), ("o7", "Inspect the made-up crafts"),
        ];
        var matches = QuestRunStory.TextMatches(lines, objectives);
        Assert.Equal(["o1"], matches[0]);
        // Equal words tie: both lines name both objectives.
        Assert.Equal(["o2", "o3"], matches[1]);
        Assert.Equal(["o2", "o3"], matches[3]);
        // "at" for "of": near enough, and each the other's best.
        Assert.True(QuestRunStory.Alike(QuestRunStory.TextKey("Reach the made-up roof at the depot"), QuestRunStory.TextKey("Reach the made-up roof of the depot"))
            >= QuestRunStory.NearTextMin);
        Assert.Equal(["o4"], matches[2]);
        // "crate" equals o5's words; "crane" is near o5 and o7 alike, which is no single best, and o5 is taken.
        Assert.Equal(["o5"], matches[4]);
        Assert.False(matches.ContainsKey(5));
    }

    [Fact]
    public void Story_objective_fingerprints_are_exported_and_loaded_without_text()
    {
        var root = JsonNode.Parse(Templates())!.AsObject();
        const string text = "Locate the copper antenna on Test Coast";
        root[Step1]!["localization"]!["en"]![C(1)] = text;
        var story = QuestRunSpt.Parse(root.ToJsonString(), MapIds);
        var entries = QuestRunStory.Entries(story, [], Zones(), new HashSet<string> { Trader });
        var draft = QuestRunCorrections.Build(1, [], new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), quests: entries);
        var loaded = QuestCorrections.Apply(new Dictionary<string, ApiTask>(), draft.Json, GameMode.Pve);
        var objective = loaded.Tasks[Step1].Objectives![0];
        Assert.Equal(StoryObjectiveFingerprint.Create(text), objective.WordHashes);
        Assert.Null(objective.Description);
        Assert.DoesNotContain(text, draft.Json);
        Assert.All(objective.WordHashes!, hash => Assert.Matches("^[0-9a-f]{8}$", hash));
        var bad = JsonNode.Parse(draft.Json)!;
        bad["quests"]!.AsArray().First(q => q!["id"]!.GetValue<string>() == Step1)!["objectives"]![0]!["wordHashes"] = new JsonArray("readable text");
        Assert.Throws<System.Text.Json.JsonException>(() => QuestCorrections.Parse(bad.ToJsonString()));
    }

    [Fact]
    public void The_draft_adds_each_chapter_and_its_steps_as_story_quests_with_ids_numbers_and_short_names_only()
    {
        var (story, facts, _) = Run();
        var entries = QuestRunStory.Entries(story, facts, Zones(), new HashSet<string> { Trader });
        Assert.Equal([Chapter, Step1, Step2, Chapter2, PlainStep], entries.Select(e => e["id"]!.GetValue<string>()));
        var chapter = entries[0];
        Assert.True(chapter["story"]!.GetValue<bool>());
        Assert.Null(chapter["trader"]);
        Assert.Equal(Chapter, chapter["gameId"]!.GetValue<string>());
        Assert.Equal("Test Chapter", chapter["name"]!.GetValue<string>());
        Assert.Equal(5, chapter["minLevel"]!.GetValue<int>());
        Assert.Equal($"[\"{Step1}\",\"{Step2}\"]", chapter["steps"]!.ToJsonString());
        Assert.Equal("{\"page\":7001,\"rev\":7101}", chapter["wiki"]!.ToJsonString());
        Assert.Equal($"[\"{C(1)}\",\"{C(3)}\",\"{C(6)}\",\"{C(5)}\"]", chapter["other"]!["order"]!.ToJsonString());
        var step = entries[1];
        Assert.Equal((Chapter, Trader), (step["chapter"]!.GetValue<string>(), step["trader"]!.GetValue<string>()));
        Assert.Equal($"[[\"{Chapter}\",\"started\"]]", step["unlockedBy"]!.ToJsonString());
        var objectives = step["objectives"]!.AsArray().Select(o => o!.AsObject()).ToList();
        Assert.Equal(Enumerable.Range(1, 15).Select(C), objectives.Select(o => o["id"]!.GetValue<string>()));
        // R3: the wiki's count, SPT's beside it.
        Assert.Equal((4, 5), (objectives[0]["count"]!.GetValue<int>(), objectives[0]["other"]!["count"]!.GetValue<int>()));
        Assert.Equal(C(1), objectives[1]["parent"]!.GetValue<string>());
        Assert.Equal($"{{\"map\":\"{MapB}\",\"zone\":\"zone_one\",\"center\":[1.23,2,3.46]}}", objectives[3]["place"]!.ToJsonString());
        Assert.Equal($"[\"{MapB}\"]", objectives[3]["maps"]!.ToJsonString());
        Assert.Null(objectives[5]["place"]);
        Assert.Equal(("condition", "CompletableItem", $"[\"{Gadget}\"]"),
            (objectives[8]["type"]!.GetValue<string>(), objectives[8]["kind"]!.GetValue<string>(), objectives[8]["items"]!.ToJsonString()));
        Assert.Null(objectives[0]["kind"]);
        Assert.Null(entries[2]["trader"]);
        Assert.Equal($"[[\"{Step1}\",\"completed\"],[\"{Unknown}\",\"failed\"],[\"{Unknown}\",\"started\"]]", entries[2]["unlockedBy"]!.ToJsonString());

        var draft = QuestRunCorrections.Build(1, facts, new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), quests: entries);
        var parsed = QuestCorrections.Parse(draft.Json);
        Assert.Equal(5, parsed.Quests.Count);
        Assert.Equal(5, draft.Summary.Quests);
        // One entry a line, so a commit's diff is the list of changes.
        Assert.Equal(5, draft.Json.Split('\n').Count(l => l.StartsWith("  {\"id\":", StringComparison.Ordinal)));
        Assert.Contains($"added: quest {Step1}", draft.Diff);
        foreach (var value in Strings(JsonNode.Parse(draft.Json)!))
        {
            Assert.True(value.Length <= 60, value);
            Assert.DoesNotMatch(new Regex(@"[.!?](\s|$)|\s\S+\s\S+\s"), value);
        }
        // tarkov.dev's tasks carrying a story id: the draft leaves that one out.
        var loaded = new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>
        {
            ["pve"] = new Dictionary<string, ApiTask> { [Step2] = QuestCorrectionsTests.Tasks()[QuestCorrectionsTests.Quest] with { Id = Step2 } },
        };
        var later = QuestRunCorrections.Build(2, facts, loaded, draft.Json, entries);
        Assert.Equal(4, QuestCorrections.Parse(later.Json).Quests.Count);
        Assert.Contains($"left out: quest {Step2}: tarkov.dev has it", later.Diff);
        Assert.DoesNotContain($"added: quest {Step1}", later.Diff);
    }

    private static IEnumerable<string> Strings(JsonNode node) => node switch
    {
        JsonObject o => o.SelectMany(kv => (kv.Value is null ? [] : Strings(kv.Value)).Prepend(kv.Key)),
        JsonArray a => a.Where(n => n is not null).SelectMany(n => Strings(n!)),
        JsonValue v when v.TryGetValue<string>(out var s) => [s],
        _ => [],
    };

    [Fact]
    public void The_loader_adds_story_quests_and_drops_one_tarkov_dev_has()
    {
        var (story, facts, _) = Run();
        var file = QuestRunCorrections.Build(1, facts, new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(),
            quests: QuestRunStory.Entries(story, facts, Zones(), new HashSet<string>())).Json;
        var tasks = QuestCorrectionsTests.Tasks();
        var result = QuestCorrections.Apply(tasks, file, GameMode.Pve);
        Assert.Null(result.Problem);
        var chapter = result.Tasks[Chapter];
        Assert.Equal("Test Chapter", chapter.Name);
        Assert.Null(chapter.Trader);
        Assert.Equal([Step1, Step2], chapter.Story!.Steps!);
        Assert.Null(chapter.Story.Chapter);
        var step = result.Tasks[Step1];
        Assert.Equal(Chapter, step.Story!.Chapter);
        Assert.Equal("", step.Name);
        Assert.Equal(["active", "complete"], Assert.Single(step.TaskRequirements!).Status);
        Assert.Equal(15, step.Objectives!.Count);
        Assert.Equal(("giveItem", (int?)4, true), (step.Objectives[0].Type, step.Objectives[0].Count, step.Objectives[0].FoundInRaid));
        Assert.Equal(("condition", "HideoutArea"), (step.Objectives[9].Type, step.Objectives[9].Condition));
        var zone = Assert.Single(step.Objectives[3].Zones!);
        Assert.Equal(("zone_one", MapB, 1.23), (zone.Id, zone.Map, zone.Position!.X));
        Assert.Null(step.Objectives[5].Zones);
        Assert.Equal(5, result.Done.Count(d => d.Status == "added"));
        Assert.DoesNotContain(Chapter, tasks.Keys);

        // Once tarkov.dev's tasks carry a story id, its own record stands.
        var own = tasks[QuestCorrectionsTests.Quest] with { Id = Step1 };
        var withStep = new Dictionary<string, ApiTask>(tasks) { [Step1] = own };
        var later = QuestCorrections.Apply(withStep, file, GameMode.Pvp);
        Assert.Same(own, later.Tasks[Step1]);
        Assert.Equal(Step1, Assert.Single(later.Done, d => d.Status == "no longer needed").Entry["id"]!.GetValue<string>());
        Assert.Equal(4, later.Done.Count(d => d.Status == "added"));
    }

    [Fact]
    public void An_added_quest_that_is_not_a_story_quest_is_refused()
    {
        var file = "{\"format\":1,\"run\":1,\"facts\":[],\"quests\":[{\"id\":\"" + Chapter + "\",\"story\":false}],\"retired\":[]}";
        var result = QuestCorrections.Apply(QuestCorrectionsTests.Tasks(), file, GameMode.Pve);
        Assert.NotNull(result.Problem);
        Assert.DoesNotContain(Chapter, result.Tasks.Keys);
    }

    [Fact]
    public async Task The_templates_are_fetched_once_per_commit_and_only_with_the_pinned_hash()
    {
        var root = Path.Combine(Path.GetTempPath(), $"spt-{Guid.NewGuid():N}");
        try
        {
            var body = Encoding.UTF8.GetBytes(Templates());
            var sha = QuestRunSpt.Hash(body);
            var pointer = Encoding.UTF8.GetBytes("version https://git-lfs.github.com/spec/v1\noid sha256:0\nsize 1\n");
            var hosts = new FakeHosts(new() { ["raw.githubusercontent.com"] = pointer, ["media.githubusercontent.com"] = body });
            using var client = new HttpClient(hosts);
            var offline = await QuestRunSpt.FetchAsync(client, root, offline: true, "0123456789abcdef", sha);
            Assert.Null(offline.Path);
            Assert.Empty(hosts.Asked);
            // The raw host answers with an LFS pointer: the media host's file has the pinned hash.
            var first = await QuestRunSpt.FetchAsync(client, root, offline: false, "0123456789abcdef", sha);
            Assert.Equal((2, sha), (first.Requests, first.Hash));
            Assert.Equal(body, File.ReadAllBytes(first.Path!));
            Assert.Equal(["raw.githubusercontent.com", "media.githubusercontent.com"], hosts.Asked);
            var second = await QuestRunSpt.FetchAsync(client, root, offline: false, "0123456789abcdef", sha);
            Assert.Equal((0, first.Path), (second.Requests, second.Path));
            Assert.Equal(2, hosts.Asked.Count);
            var other = await QuestRunSpt.FetchAsync(client, root, offline: false, "fedcba9876543210", new string('0', 64));
            Assert.Null(other.Path);
            Assert.Contains("another SHA-256", other.Note);
            Assert.False(File.Exists(QuestRunSpt.PathIn(root, "fedcba9876543210")));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    private sealed class FakeHosts(Dictionary<string, byte[]> bodies) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Asked.Add(request.RequestUri!.Host);
            return Task.FromResult(bodies.TryGetValue(request.RequestUri.Host, out var body)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
