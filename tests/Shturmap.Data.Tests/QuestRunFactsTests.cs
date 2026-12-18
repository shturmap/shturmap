using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;

namespace Shturmap.Data.Tests;

// Every value, name and observation here is invented.
public sealed class QuestRunFactsTests
{
    [Theory]
    [InlineData(WikiCompare.UnlockedBy)]
    [InlineData(WikiCompare.LeadsTo)]
    [InlineData(WikiCompare.MinLevel)]
    [InlineData(WikiCompare.Loyalty)]
    [InlineData(WikiCompare.LoyaltyQuests)]
    [InlineData(WikiCompare.Maps)]
    [InlineData(WikiCompare.HandOverItem)]
    [InlineData(WikiCompare.HandOverCount)]
    [InlineData(WikiCompare.HandOverFir)]
    [InlineData(WikiCompare.Keys)]
    [InlineData(WikiCompare.Kappa)]
    [InlineData(WikiCompare.Lightkeeper)]
    [InlineData("zone shape")]
    public void Owner_then_history_or_game_then_wiki_then_tarkov_dev(string kind)
    {
        var fact = Fact(kind);
        Assert.Equal("wiki", QuestRunRules.Decide(fact).Result.By);
        fact.Values.History = new FactHistory(true, false, ["invented evidence"]);
        Assert.Equal("history", QuestRunRules.Decide(fact).Result.By);
        Assert.Equal(2, fact.Result.Value!.GetValue<int>());
        fact.Values.Owner = new FactOwner(JsonValue.Create(3), false, false);
        Assert.Equal("owner", QuestRunRules.Decide(fact).Result.By);
        Assert.Equal(3, fact.Result.Value!.GetValue<int>());
        fact.Values.Owner = null;
        fact.Values.History = null;
        fact.Values.Game = new FactSource(JsonValue.Create(4), new JsonObject());
        Assert.Equal("game", QuestRunRules.Decide(fact).Result.By);
        fact.Values.Game = null;
        fact.Values.Wiki = null;
        Assert.Equal("tarkov.dev", QuestRunRules.Decide(fact).Result.By);
    }

    [Fact]
    public void Every_dispute_is_visible_even_when_an_owner_decides()
    {
        var fact = Fact();
        fact.Values.Owner = new FactOwner(JsonValue.Create(1), true, false);
        QuestRunRules.Decide(fact);
        Assert.True(fact.Differ);
        Assert.Contains("Sources differ", fact.Notes);
        Assert.Equal(2, fact.Values.Wiki!.Value!.GetValue<int>());
    }

    [Fact]
    public void An_unappliable_dispute_keeps_the_tarkov_dev_value()
    {
        var fact = Fact(WikiCompare.Maps);
        fact.MarkOnly = true;
        QuestRunRules.Decide(fact);
        Assert.True(fact.Differ);
        Assert.Equal("mark only", fact.Correction);
        Assert.Equal(1, fact.Result.Value!.GetValue<int>());
        Assert.Equal(2, fact.Values.Wiki!.Value!.GetValue<int>());
    }

    [Fact]
    public void History_ruling_out_both_or_contradictory_pages_stays_open()
    {
        var fact = Fact();
        fact.Values.History = new FactHistory(true, true, ["invented evidence"]);
        Assert.Equal("R5 open", QuestRunRules.Decide(fact).Rule);
        fact.Values.History = null;
        fact.PagesContradict = true;
        Assert.Equal("R5 open", QuestRunRules.Decide(fact).Rule);
    }

    [Fact]
    public void A_leads_to_claim_uses_the_other_pages_whole_alternatives_group()
    {
        var a = Quest("a", "Test Alpha");
        var b = Quest("b", "Test Beta");
        var c = Quest("c", "Test Gamma");
        var cat = new Catalogue([a, b, c], [], new Dictionary<string, string>());
        var pages = new Dictionary<string, WikiQuestPage>(StringComparer.OrdinalIgnoreCase)
        {
            ["Test Beta"] = WikiText.Read("{{Infobox quest\n|previous = [[Test Alpha]] or [[Test Gamma]]\n}}\n==Objectives==\n* Test\n"),
        };
        var page = WikiText.Read("{{Infobox quest\n|leads to = [[Test Beta]]\n}}\n==Objectives==\n* Test\n");
        var day = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var history = new QuestHistory([("b", "Active", day), ("a", "Completed", day.AddHours(1)), ("c", "Completed", day.AddHours(-1))]);
        var claim = Assert.Single(WikiCompare.Compare(a, page, cat, history, pages), c => c.FactKind == WikiCompare.LeadsTo);
        Assert.Null(claim.WikiRuledOut);
        history = new QuestHistory([("b", "Active", day), ("a", "Completed", day.AddHours(1)), ("c", "Completed", day.AddHours(2))]);
        claim = Assert.Single(WikiCompare.Compare(a, page, cat, history, pages), c => c.FactKind == WikiCompare.LeadsTo);
        Assert.NotNull(claim.WikiRuledOut);
    }

    [Fact]
    public void Track_record_counts_both_directions_and_neither_per_kind()
    {
        var wiki = Fact();
        wiki.Values.History = new FactHistory(true, false, ["test"]);
        var td = Fact();
        td.Values.History = new FactHistory(false, true, ["test"]);
        var neither = Fact();
        neither.Values.History = new FactHistory(true, true, ["test"]);
        var record = QuestRunRules.Track([wiki, td, neither])[WikiCompare.MinLevel];
        Assert.Equal(1, record.HistoryWiki);
        Assert.Equal(1, record.HistoryTarkovDev);
        Assert.Equal(1, record.HistoryNeither);
    }

    [Fact]
    public void Track_record_flags_the_order_without_changing_it_and_counts_both_convergence_directions()
    {
        Assert.False(new FactTrack(HistoryTarkovDev: 4).AgainstWikiOrder);
        Assert.True(new FactTrack(HistoryWiki: 1, HistoryTarkovDev: 4).AgainstWikiOrder);
        var old = QuestRunRules.Decide(Revised(Fact(), "fingerprint-one", 1));
        // A new tarkov.dev record and a new wiki revision: each source moved to the other's value.
        var tdChanged = Revised(Fact(), "fingerprint-two", 1);
        tdChanged.Values.TarkovDev = tdChanged.Values.TarkovDev! with { Value = JsonValue.Create(2) };
        var wikiChanged = Revised(Fact(), "fingerprint-one", 2);
        wikiChanged.Values.Wiki = wikiChanged.Values.Wiki! with { Value = JsonValue.Create(1) };
        var before = new Dictionary<string, QuestFact> { [old.Fact] = old };
        Assert.Equal(1, QuestRunRules.Track([tdChanged], before)[old.Kind].TarkovDevConverged);
        Assert.Equal(1, QuestRunRules.Track([wikiChanged], before)[old.Kind].WikiConverged);
        Assert.Equal("wiki", QuestRunRules.Decide(Fact()).Result.By);
    }

    [Fact]
    public void A_parser_change_that_rereads_the_same_revisions_counts_no_convergence()
    {
        var old = QuestRunRules.Decide(Revised(Fact(), "fingerprint-one", 1));
        var before = new Dictionary<string, QuestFact> { [old.Fact] = old };
        // The same record and revision read again give other values: the sources did not move.
        var tdReread = Revised(Fact(), "fingerprint-one", 1);
        tdReread.Values.TarkovDev = tdReread.Values.TarkovDev! with { Value = JsonValue.Create(2) };
        var wikiReread = Revised(Fact(), "fingerprint-one", 1);
        wikiReread.Values.Wiki = wikiReread.Values.Wiki! with { Value = JsonValue.Create(1) };
        foreach (var fact in new[] { tdReread, wikiReread })
        {
            var record = QuestRunRules.Track([fact], before)[old.Kind];
            Assert.Equal(0, record.TarkovDevConverged + record.WikiConverged);
        }
        // A wiki-only line that a new parser no longer reads as a value.
        QuestFact Line(JsonNode? wiki)
        {
            var f = Revised(Fact(WikiCompare.HandOverItem), "fingerprint-one", 1);
            f.Values.TarkovDev = f.Values.TarkovDev! with { Value = null };
            f.Values.Wiki = f.Values.Wiki! with { Value = wiki, Usable = false };
            return QuestRunRules.Decide(f);
        }
        var oldLine = Line(new JsonArray("wiki:Test widget"));
        Assert.True(oldLine.Differ);
        var line = QuestRunRules.Track([Line(null)], new Dictionary<string, QuestFact> { [oldLine.Fact] = oldLine })[WikiCompare.HandOverItem];
        Assert.Equal(0, line.WikiConverged);
    }

    private static QuestFact Revised(QuestFact f, string fingerprint, long revision)
    {
        f.Values.TarkovDev = f.Values.TarkovDev! with { From = new JsonObject { ["file"] = "pve/tasks", ["fingerprint"] = fingerprint } };
        f.Values.Wiki = f.Values.Wiki! with { From = new JsonObject { ["page"] = 1, ["rev"] = revision } };
        return f;
    }

    [Fact]
    public void Extraction_keeps_ids_objective_targets_and_unappliable_wiki_only_handovers()
    {
        using var f = new Snapshot("""
            {"data":{"tasks":{"a":{"id":"a","name":"Test Alpha","wikiLink":"https://escapefromtarkov.fandom.com/wiki/Test_Alpha","minPlayerLevel":1,
              "objectives":[{"id":"objective-one","type":"giveItem","item":"test-token","count":1,"foundInRaid":false,"maps":["test-map"]},
                            {"id":"objective-two","type":"visit","maps":["test-map"]}]}}}}
            """, """
            {{Infobox quest
            |location = [[Test Elsewhere]]
            |LL requirement = 2
            |reqkappa = yes
            }}
            ==Objectives==
            * Hand over 3 [[Test token]] found in raid
            ==Related Quest Items==
            {| class="wikitable"
            |+ Related Quest Items
            ! Item name !! Amount !! Requirement !! Find in raid
            |-
            | [[Test token]] || 3 || Handover item || Yes
            |-
            | [[Test badge]] || 4 || Handover item || Yes
            |}
            """);
        var facts = f.Process();
        var count = Assert.Single(facts, x => x.Kind == WikiCompare.HandOverCount && x.Target == "objective-one");
        Assert.Equal(3, count.Result.Value!.GetValue<int>());
        Assert.True(count.Differ);
        Assert.Equal("wiki", count.Result.By);
        var item = Assert.Single(facts, x => x.Kind == WikiCompare.HandOverItem && x.Target == "objective-one");
        Assert.Equal("test-token", item.Values.Wiki!.Value![0]!.GetValue<string>());
        var extra = Assert.Single(facts, x => x.Kind == WikiCompare.HandOverCount && x.Target is null);
        Assert.True(extra.Differ);
        Assert.Equal("mark only", extra.Correction);
        Assert.Null(extra.Result.Value);
        Assert.Equal(4, extra.Values.Wiki!.Value!.GetValue<int>());
        var maps = Assert.Single(facts, x => x.Kind == WikiCompare.Maps);
        Assert.Equal("mark only", maps.Correction);
        Assert.Equal("test-map", maps.Result.Value![0]!.GetValue<string>());
        Assert.Equal("test-elsewhere", maps.Values.Wiki!.Value![0]!.GetValue<string>());
        Assert.Equal("mark only", Assert.Single(facts, x => x.Kind == WikiCompare.Loyalty).Correction);
    }

    [Fact]
    public void Contradictory_reverse_pages_create_an_open_fact_with_both_values_retained()
    {
        using var f = new Snapshot(TwoQuests, "{{Infobox quest\n|leads to = [[Test Beta]]\n}}\n==Objectives==\n* Test\n",
            "{{Infobox quest\n|previous = [[Test Gamma]]\n}}\n==Objectives==\n* Test\n");
        var fact = Assert.Single(f.Process(), x => x.Quest == "a" && x.Kind == WikiCompare.LeadsTo);
        Assert.True(fact.PagesContradict);
        Assert.Equal("wiki:Test Gamma", Assert.Single(Assert.Single(fact.Values.WikiConflicts).Value!.AsArray())![0]!.GetValue<string>());
        Assert.Equal("R5 open", fact.Rule);
        Assert.True(fact.Differ);
        Assert.NotNull(fact.Values.TarkovDev);
        Assert.Equal("b", fact.Values.Wiki!.Value![0]!.GetValue<string>());
    }

    [Fact]
    public void Empty_reverse_fields_are_silent_and_open_nothing()
    {
        using var f = new Snapshot(TwoQuests, "{{Infobox quest\n|leads to = [[Test Beta]]\n}}\n==Objectives==\n* Test\n",
            "{{Infobox quest\n|previous =\n}}\n==Objectives==\n* Test\n");
        using var g = new Snapshot(TwoQuests, "{{Infobox quest\n|leads to =\n}}\n==Objectives==\n* Test\n",
            "{{Infobox quest\n|previous = [[Test Alpha]]\n}}\n==Objectives==\n* Test\n");
        var leads = Assert.Single(f.Process(), x => x.Quest == "a" && x.Kind == WikiCompare.LeadsTo);
        Assert.False(leads.PagesContradict);
        Assert.NotEqual("R5 open", leads.Rule);
        var unlocked = Assert.Single(g.Process(), x => x.Quest == "b" && x.Kind == WikiCompare.UnlockedBy);
        Assert.False(unlocked.PagesContradict);
        Assert.Empty(unlocked.Values.WikiConflicts);
        Assert.NotEqual("R5 open", unlocked.Rule);
    }

    [Fact]
    public void Infobox_kappa_lightkeeper_and_required_level_give_usable_wiki_values()
    {
        using var f = new Snapshot(TwoQuests, "{{Infobox quest\n|reqkappa = yes\n|lightkeeper = yes\n}}\n"
            + "==Requirements==\n* Must be level 15 to start this quest.\n==Objectives==\n* Test\n");
        var facts = f.Process();
        foreach (var (kind, expected) in new[] { (WikiCompare.Kappa, "true"), (WikiCompare.Lightkeeper, "true"), (WikiCompare.MinLevel, "15") })
        {
            var fact = Assert.Single(facts, x => x.Quest == "a" && x.Kind == kind);
            Assert.True(fact.Values.Wiki!.Usable);
            Assert.Equal(expected, fact.Values.Wiki.Value!.ToJsonString());
            Assert.Equal("wiki", fact.Result.By);
            Assert.Equal(expected, fact.Result.Value!.ToJsonString());
        }
    }

    [Fact]
    public void Wiki_only_rows_naming_no_item_keep_distinct_fact_keys()
    {
        using var f = new Snapshot(TwoQuests, """
            {{Infobox quest
            }}
            ==Objectives==
            * Hand over 5 items from the [[:Category:Test goods|Test goods]] category
            {| class="wikitable"
            |+ Related Quest Items
            ! Item name !! Amount !! Requirement !! Find in raid
            |-
            | [[:Category:Test goods|Test goods]] || 5 || Handover item || Yes
            |-
            | [[:Category:Test fuel|Test fuel]] || 5 || Handover item || Yes
            |}
            """);
        var rows = f.Process().Where(x => x.Quest == "a" && x.Kind == WikiCompare.HandOverItem && x.Target is null).ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal(2, rows.Select(x => x.Fact).Distinct().Count());
    }

    [Fact]
    public void A_wiki_only_hand_over_whose_item_does_not_resolve_is_silent_with_its_reason()
    {
        using var f = new Snapshot("""
            {"data":{"tasks":{"a":{"id":"a","name":"Test Alpha","wikiLink":"https://escapefromtarkov.fandom.com/wiki/Test_Alpha","minPlayerLevel":1,
              "objectives":[{"id":"objective-one","type":"giveItem","item":"test-token","count":1,"foundInRaid":true}]}}}}
            """, """
            {{Infobox quest
            }}
            ==Objectives==
            * Test
            ==Related Quest Items==
            {| class="wikitable"
            |+ Related Quest Items
            ! Item name !! Amount !! Requirement !! Find in raid
            |-
            | [[Test widget]] || 2 || Handover item || Yes
            |-
            | Test plain goods || 2 || Handover item || Yes
            |}
            """);
        // Neither line names an item tarkov.dev has: no count or found in raid facts, and no dispute.
        var lines = f.Process().Where(x => x.Quest == "a" && x.Kind.StartsWith("hand-over", StringComparison.Ordinal) && x.Target is null).ToList();
        Assert.Equal(2, lines.Count);
        Assert.Equal(2, lines.Select(x => x.Fact).Distinct().Count());
        Assert.All(lines, x =>
        {
            Assert.Equal(WikiCompare.HandOverItem, x.Kind);
            Assert.False(x.Differ);
            Assert.DoesNotContain("Sources differ", x.Notes);
            Assert.Equal("R4 tarkov.dev", x.Rule);
            Assert.Equal("none", x.Correction);
            Assert.False(x.Values.Wiki!.Usable);
            Assert.Null(x.Values.Wiki.Value);
            Assert.Contains("wiki: a hand-over line names no item by link", x.Values.Wiki.Notes);
        });
    }

    [Fact]
    public void Unusable_wiki_values_remain_in_the_record_and_do_not_win()
    {
        using var f = new Snapshot(TwoQuests, "{{Historical content}}\n{{Infobox quest\n|reqkappa = yes\n}}\n==Objectives==\n* Test\n");
        var fact = Assert.Single(f.Process(), x => x.Quest == "a" && x.Kind == WikiCompare.Kappa);
        Assert.True(fact.Differ);
        Assert.False(fact.Values.Wiki!.Usable);
        Assert.True(fact.Values.Wiki.Value!.GetValue<bool>());
        Assert.False(fact.Result.Value!.GetValue<bool>());
    }

    [Fact]
    public void Game_shapes_win_and_keep_each_volume_of_an_id_in_one_fact()
    {
        using var f = new Snapshot("""
            {"data":{"tasks":{"a":{"id":"a","name":"Test Alpha","objectives":[{"id":"place","type":"visit","zones":[
              {"id":"test-zone","map":"test-map","position":{"x":0,"y":0,"z":0},"outline":[{"x":0,"z":0},{"x":1,"z":1}],"top":1,"bottom":0}]}]}}}}
            """, "{{Infobox quest\n}}\n==Objectives==\n* Test\n");
        f.Game("""
            {"id":"test-zone","mapId":"test-map","center":[0,0,0],"corners":[[0,0,0],[2,2,2]],"top":2,"bottom":0}
            {"id":"test-zone","mapId":"test-map","center":[0,0,0],"corners":[[0,0,0],[3,3,3]],"top":3,"bottom":0}
            """);
        var fact = Assert.Single(f.Process(), x => x.Kind == "zone shape");
        Assert.True(fact.Differ);
        Assert.Equal("game", fact.Result.By);
        Assert.Equal(2, fact.Result.Value!.AsArray().Count);
        Assert.Equal(1, f.Manifest.TrackRecord["zone shape"].GameDiffer);
    }

    [Theory]
    [InlineData("""{"data":{"test-trader":{"id":"test-trader","name":"test-trader Nickname"}}}""")]
    [InlineData("""{"data":{"traders":[{"id":"test-trader","name":"test-trader Nickname"}]}}""")]
    public void Trader_names_are_read_from_traders_kept_by_id_under_data_or_listed_under_data_traders(string traders)
    {
        using var f = new Snapshot("""
            {"data":{"tasks":{"a":{"id":"a","name":"Test Alpha","trader":"test-trader","wikiLink":"https://escapefromtarkov.fandom.com/wiki/Test_Alpha","minPlayerLevel":1}}}}
            """, "{{Infobox quest\n|previous = \n}}\n==Objectives==\n* Test\n");
        f.Add("tarkov.dev", "pve/traders", traders);
        f.Add("tarkov.dev", "pve/traders_en", """{"data":{"test-trader Nickname":"Test Trader"}}""");
        var facts = f.Process();
        Assert.NotEmpty(facts);
        Assert.All(facts, x => Assert.Equal("Test Trader", x.Trader));
        Assert.All(QuestRunSync.Inventory(f.Manifest, facts).Quests, q => Assert.Equal("Test Trader", q.Trader));
        Assert.Equal(["test-trader"], QuestRunFacts.TraderIds(f.Manifest));
    }

    private const string TwoQuests = """
        {"data":{"tasks":{"a":{"id":"a","name":"Test Alpha","wikiLink":"https://escapefromtarkov.fandom.com/wiki/Test_Alpha","minPlayerLevel":1},
                          "b":{"id":"b","name":"Test Beta","wikiLink":"https://escapefromtarkov.fandom.com/wiki/Test_Beta","minPlayerLevel":2}}}}
        """;

    private sealed class Snapshot : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), $"quest-facts-{Guid.NewGuid():N}");
        public QuestRunManifest Manifest { get; }

        public Snapshot(string tasks, string alpha, string? beta = null)
        {
            Directory.CreateDirectory(_root);
            Manifest = new QuestRunManifest { Run = 1, FactsPath = Path.Combine(_root, "saved-facts.jsonl") };
            Add("tarkov.dev", "pve/tasks", tasks);
            Add("tarkov.dev", "pve/items_en", """{"data":{"test-token Name":"Test token","test-badge Name":"Test badge"}}""");
            Add("tarkov.dev", "pve/maps", """{"data":{"maps":{"test-map":{"id":"test-map","name":"Test Place"},"test-elsewhere":{"id":"test-elsewhere","name":"Test Elsewhere"}}}}""");
            var revisions = new List<WikiRevision>();
            Page(1, "Test Alpha", alpha);
            if (beta is not null)
                Page(2, "Test Beta", beta);
            Manifest.WikiIndex = new WikiIndex([], revisions);
            void Page(long id, string title, string content)
            {
                var day = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
                Add("wiki", "page:" + id, JsonSerializer.Serialize(new WikiPageSource(title, id, id, 0, day, day, content)));
                revisions.Add(new WikiRevision(title, title, id, id, 0, day));
            }
        }

        public void Add(string source, string key, string text)
        {
            var path = Path.Combine(_root, $"source-{Manifest.Items.Count}.json");
            File.WriteAllText(path, text);
            Manifest.Items.Add(new SourceItem(source, key, key.StartsWith("page:", StringComparison.Ordinal) ? key[5..] : "invented",
                QuestRunReader.Hash(text), path, DateTimeOffset.MinValue, 1));
        }

        public void Game(string lines)
        {
            var path = Path.Combine(_root, "zones.jsonl");
            File.WriteAllText(path, lines);
            Manifest.Items.Add(new SourceItem("game", "zones", "invented", QuestRunReader.Hash(lines), path, DateTimeOffset.MinValue, 1) { DataPath = path });
        }

        public List<QuestFact> Process() => QuestRunFacts.Process(_root, Manifest, null);
        public void Dispose() => Directory.Delete(_root, true);
    }

    private static QuestFact Fact(string kind = WikiCompare.MinLevel) => new()
    {
        Fact = "test|" + kind, Quest = "test", Kind = kind, Modes = ["pve"],
        Values = new FactValues
        {
            TarkovDev = new FactSource(JsonValue.Create(1), new JsonObject()),
            Wiki = new FactSource(JsonValue.Create(2), new JsonObject()),
        },
    };

    private static TdQuest Quest(string id, string name) => new(id, name, name, "trader", 1, false, false, [], null, [], [], [], "invented");
}
