using System.Net;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Shturmap.Cli.Wiki;
using Shturmap.Data.Http;

namespace Shturmap.Data.Tests;

// The developer CLI's wiki-check (tools\Shturmap.Cli\Wiki): reading a quest page's wikitext, comparing it with
// tarkov.dev's record, settling each claim, the global-variable table, the quest history read only, and the rule that
// only the CLI's own client asks the wiki. Every page, quest, item and id here is made up.
public class WikiCheckTests
{
    private const string QuestA = "aaaaaaaaaaaaaaaaaaaaaa01", QuestB = "aaaaaaaaaaaaaaaaaaaaaa02", QuestC = "aaaaaaaaaaaaaaaaaaaaaa03";
    private const string Trader = "bbbbbbbbbbbbbbbbbbbbbb01", MapX = "cccccccccccccccccccccc01", MapXNight = "cccccccccccccccccccccc02", MapY = "cccccccccccccccccccccc03";
    private const string Widget = "dddddddddddddddddddddd01", Gadget = "dddddddddddddddddddddd02", TestKey = "dddddddddddddddddddddd03";

    private const string Page = """
        {{Infobox quest
        |image           =Test Banner.png
        |given by        =[[Test Trader]]
        |location        =[[Test Map X|Daytime Test Map X]], [[Test Map Y]]
        |LL requirement  =2
        |LL quests       =3
        |previous        =Accept [[Test Quest B]]<br/>[[Test Quest C]]
        |leads to        =
        |reqkappa        =<font color="red">Yes</font>
        }}

        ==Requirements==
        * Must be level 15 to start this quest.

        ==Objectives==
        * Find 4 [[Test widget]]s [[Found in raid|<font color="red">in raid</font>]] on [[Test Map X]]
        ** (''Optional'') Obtain the [[Test key|key to the room]]
        * Hand over the [[Test widget|items]]

        ==Guide==
        {|class="wikitable"
        ! colspan="6" |Related Quest Items
        |-
        !Icon
        !Item name
        !Amount
        !Requirement
        !'''[[Found in raid|Find in raid]]'''
        !Notes
        |-
        ![[File:Widget icon.png|link=Test widget]]
        |[[Test widget]]
        |4
        |Handover item
        !<font color="red">Yes</font>
        |A note.
        |-
        ! colspan="4" |OR
        |-
        ![[File:Gadget icon.png|link=Test gadget]]
        |[[Test gadget]]
        |4
        |Handover item
        !<font color="red">Yes</font>
        |-
        |[[File:Key icon.png|frameless|64px|link=Test key]]
        |[[Test key]]
        |1
        |Required
        !N/A
        |Opens the room.
        |}

        ==Rewards==
        * Something
        """;

    // ---- reading the page ----

    [Fact]
    public void The_infobox_gives_prerequisites_started_or_completed_loyalty_and_kappa()
    {
        var page = WikiText.Read(Page);
        Assert.Equal([new WikiPrerequisite("Test Quest B", true), new WikiPrerequisite("Test Quest C", false)], page.Previous);
        Assert.False(page.PreviousHasAlternatives);
        Assert.Empty(page.LeadsTo);
        Assert.Equal(["Test Map X", "Test Map Y"], page.Location);
        Assert.Equal(2, page.LoyaltyLevel);
        Assert.Equal(3, page.LoyaltyQuests);
        Assert.Equal(15, page.MinLevel);
        Assert.True(page.Kappa);
        Assert.Null(page.Lightkeeper);
        Assert.False(page.Historical);
        Assert.Empty(page.Problems);
    }

    [Fact]
    public void Empty_fields_give_nothing_and_or_marks_alternatives()
    {
        var page = WikiText.Read("""
            {{Historical content}}
            {{Infobox quest
            |LL requirement  =
            |LL quests       =
            |previous        =[[Test Quest B]]<br/>or<br/>[[Test Quest C]]
            |leads to        =[[Test Quest D]]<br />[[test_Quest E]]
            }}
            ==Objectives==
            * Do something
            """);
        Assert.Null(page.LoyaltyLevel);
        Assert.Null(page.LoyaltyQuests);
        Assert.Null(page.MinLevel);
        Assert.Null(page.Kappa);
        Assert.True(page.PreviousHasAlternatives);
        Assert.Equal(["Test Quest B", "Test Quest C"], page.Previous.Select(p => p.Title));
        Assert.Equal(["Test Quest D", "Test Quest E"], page.LeadsTo); // the wiki's spelling: spaces, first letter upper case
        Assert.True(page.Historical);
        Assert.Empty(page.Items);
    }

    [Fact]
    public void A_page_without_an_infobox_says_so()
    {
        var page = WikiText.Read("Just words.");
        Assert.Contains("no quest infobox", page.Problems);
        Assert.Contains("no Objectives section", page.Problems);
    }

    [Fact]
    public void Objectives_are_bullets_with_depth_optional_and_links()
    {
        var lines = WikiText.Read(Page).Objectives;
        Assert.Equal(3, lines.Count);
        Assert.Equal([1, 2, 1], lines.Select(l => l.Depth));
        Assert.Equal([false, true, false], lines.Select(l => l.Optional));
        Assert.Equal(["Test widget", "Found in raid", "Test Map X"], lines[0].Links.Select(l => l.Target));
        Assert.Equal("Find 4 Test widgets in raid on Test Map X", lines[0].Plain);
    }

    [Fact]
    public void The_items_table_joins_OR_rows_and_reads_amount_requirement_and_found_in_raid()
    {
        var rows = WikiText.Read(Page).Items;
        Assert.Equal(2, rows.Count);
        Assert.Equal(["Test widget", "Test gadget"], rows[0].Items.Select(l => l.Target));
        Assert.Equal(4, rows[0].Amount);
        Assert.Equal("Handover item", rows[0].Requirement);
        Assert.True(rows[0].FoundInRaid);
        Assert.Equal(["Test key"], rows[1].Items.Select(l => l.Target));
        Assert.Equal("Required", rows[1].Requirement);
        Assert.Null(rows[1].FoundInRaid); // N/A
    }

    [Fact]
    public void A_table_without_a_found_in_raid_column_leaves_it_unknown()
    {
        var rows = WikiText.ItemTables("""
            {|class="wikitable"
            ! colspan="4" |Related Quest Items
            |-
            !Icon
            !Item name
            !Amount
            !Requirement
            |-
            |[[File:x.png|link=Test widget]]
            |[[Test widget]]<br/>or<br/>[[Test gadget]]
            |2
            |Has to be handed over
            |}
            """);
        var row = Assert.Single(rows);
        Assert.Equal(["Test widget", "Test gadget"], row.Items.Select(l => l.Target));
        Assert.Equal(2, row.Amount);
        Assert.Null(row.FoundInRaid);
    }

    // ---- comparing and settling ----

    private static TdQuest Quest(string id, string name, IReadOnlyList<TdRequirement>? requires = null, int? traderLevel = null,
        IReadOnlyList<TdVariable>? variables = null, IReadOnlyList<TdObjective>? objectives = null, IReadOnlyList<string>? keys = null,
        int minLevel = 0, bool kappa = false) =>
        new(id, name, name, Trader, minLevel, kappa, false, requires ?? [], traderLevel, variables ?? [], objectives ?? [], keys ?? [], "0000000000000000");

    private static Catalogue Catalogue(params TdQuest[] quests) => new(
        quests,
        [
            new TdItem(Widget, "Test widget", "Widget", "Test widget", false),
            new TdItem(Gadget, "Test gadget", "Gadget", null, false),
            new TdItem(TestKey, "Test key", "Key", "Test key", true),
        ],
        new Dictionary<string, string> { [MapX] = "Test Map X", [MapXNight] = "Test Map X", [MapY] = "Test Map Y" });

    private static Claim Of(IEnumerable<Claim> claims, string kind) => Assert.Single(claims, c => c.FactKind == kind);

    [Fact]
    public void Facts_both_sources_give_alike_agree()
    {
        var a = Quest(QuestA, "Test Quest A",
            requires: [new TdRequirement(QuestB, ["active", "complete"]), new TdRequirement(QuestC, ["complete"])],
            traderLevel: 2, variables: [new TdVariable("eeeeeeeeeeeeeeeeeeeeee01", ">=", 3)], minLevel: 15, kappa: true,
            objectives:
            [
                new TdObjective("ffffffffffffffffffffff01", "findItem", false, [MapXNight], [Widget, Gadget], 4, true),
                new TdObjective("ffffffffffffffffffffff02", "giveItem", false, [MapY], [Widget, Gadget], 4, true),
            ],
            keys: [TestKey]);
        var claims = WikiCompare.Compare(a, WikiText.Read(Page), Catalogue(a, Quest(QuestB, "Test Quest B"), Quest(QuestC, "Test Quest C")));
        Assert.All(claims, c => Assert.Equal((WikiCompare.Agree, WikiCompare.ByAgree), (c.Verdict, c.SettledBy)));
        Assert.Equal("Test Quest B (started); Test Quest C (completed)", Of(claims, WikiCompare.UnlockedBy).TarkovDevValue);
        Assert.Equal("Test Map X; Test Map Y", Of(claims, WikiCompare.Maps).WikiValue); // Night and day are one page
        Assert.Equal("4", Of(claims, WikiCompare.HandOverCount).WikiValue);
        Assert.Equal("yes", Of(claims, WikiCompare.HandOverFir).WikiValue);
        Assert.Equal("Test key", Of(claims, WikiCompare.Keys).WikiValue);
        Assert.Equal("yes", Of(claims, WikiCompare.Kappa).WikiValue);
    }

    [Fact]
    public void Counts_found_in_raid_and_maps_that_differ_go_to_tarkov_dev()
    {
        var a = Quest(QuestA, "Test Quest A", traderLevel: 2, variables: [new TdVariable("eeeeeeeeeeeeeeeeeeeeee01", ">=", 3)],
            objectives: [new TdObjective("ffffffffffffffffffffff02", "giveItem", false, [MapY], [Gadget], 6, false)]);
        var claims = WikiCompare.Compare(a, WikiText.Read(Page), Catalogue(a));
        Assert.Equal((WikiCompare.Differ, WikiCompare.ByTarkovDev, "6", "4"),
            (Of(claims, WikiCompare.HandOverCount) is var c ? (c.Verdict, c.SettledBy, c.TarkovDevValue, c.WikiValue) : default));
        Assert.Equal((WikiCompare.Differ, WikiCompare.ByTarkovDev), (Of(claims, WikiCompare.HandOverFir).Verdict, Of(claims, WikiCompare.HandOverFir).SettledBy));
        Assert.Equal((WikiCompare.Differ, WikiCompare.ByTarkovDev), (Of(claims, WikiCompare.Maps).Verdict, Of(claims, WikiCompare.Maps).SettledBy));
    }

    [Fact]
    public void Unlocks_and_loyalty_tarkov_dev_leaves_empty_the_wiki_fills()
    {
        // tarkov.dev gives no prerequisite, no trader level, no min level: only a global variable.
        var a = Quest(QuestA, "Test Quest A", variables: [new TdVariable("eeeeeeeeeeeeeeeeeeeeee01", ">=", 3)]);
        var claims = WikiCompare.Compare(a, WikiText.Read(Page), Catalogue(a, Quest(QuestB, "Test Quest B"), Quest(QuestC, "Test Quest C")));
        foreach (var kind in new[] { WikiCompare.UnlockedBy, WikiCompare.Loyalty, WikiCompare.MinLevel })
            Assert.Equal((WikiCompare.TarkovDevSilent, WikiCompare.ByWiki), (Of(claims, kind).Verdict, Of(claims, kind).SettledBy));
        Assert.Equal("none (global variable only)", Of(claims, WikiCompare.Loyalty).TarkovDevValue);
        Assert.Equal(WikiCompare.Agree, Of(claims, WikiCompare.LoyaltyQuests).Verdict);
    }

    [Fact]
    public void Prerequisites_that_differ_stay_open_without_history_and_keys_have_no_rule()
    {
        var a = Quest(QuestA, "Test Quest A", requires: [new TdRequirement(QuestC, ["complete"])], keys: []);
        var claims = WikiCompare.Compare(a, WikiText.Read(Page), Catalogue(a, Quest(QuestB, "Test Quest B"), Quest(QuestC, "Test Quest C")));
        Assert.Equal((WikiCompare.Differ, WikiCompare.Open), (Of(claims, WikiCompare.UnlockedBy).Verdict, Of(claims, WikiCompare.UnlockedBy).SettledBy));
        Assert.Equal((WikiCompare.TarkovDevSilent, WikiCompare.Open), (Of(claims, WikiCompare.Keys).Verdict, Of(claims, WikiCompare.Keys).SettledBy));
        Assert.Equal((WikiCompare.Differ, WikiCompare.Open), (Of(claims, WikiCompare.Kappa).Verdict, Of(claims, WikiCompare.Kappa).SettledBy));
    }

    [Fact]
    public void A_hand_over_the_wiki_doesnt_list_is_uncontested_and_one_tarkov_dev_lacks_goes_to_tarkov_dev()
    {
        var a = Quest(QuestA, "Test Quest A", objectives: [new TdObjective("ffffffffffffffffffffff02", "giveItem", false, [], [TestKey], 1, false)]);
        var none = WikiText.Read("{{Infobox quest\n|previous =\n}}\n==Objectives==\n* Eliminate 5 targets\n");
        Assert.Equal((WikiCompare.WikiSilent, WikiCompare.Uncontested),
            (Of(WikiCompare.Compare(a, none, Catalogue(a)), WikiCompare.HandOverItem) is var c ? (c.Verdict, c.SettledBy) : default));

        var b = Quest(QuestA, "Test Quest A");
        var extra = Assert.Single(WikiCompare.Compare(b, WikiText.Read(Page), Catalogue(b)), c => c.FactKind == WikiCompare.HandOverItem);
        Assert.Equal((WikiCompare.TarkovDevSilent, WikiCompare.ByTarkovDev, "Test widget or Test gadget"), (extra.Verdict, extra.SettledBy, extra.WikiValue));
    }

    [Fact]
    public void A_wiki_title_tarkov_dev_spells_otherwise_still_names_the_item()
    {
        var cat = new Catalogue([], [new TdItem(Widget, "Makarov PM 9x18PM pistol", "PM", null, false)], new Dictionary<string, string>());
        Assert.True(cat.Names("PM pistol", [Widget]));
        Assert.True(cat.Names("PM", [Widget]));
        Assert.False(cat.Names("PM (t) pistol", [Widget]));
    }

    [Fact]
    public void A_map_title_is_no_items_short_name_and_a_number_sign_is_no_difference()
    {
        var cat = new Catalogue([], [new TdItem(TestKey, "Test Map X emergency key", "Test Map X", null, true), new TdItem(Widget, "Test documents #1", null, null, false)],
            new Dictionary<string, string> { [MapX] = "Test Map X" });
        Assert.Empty(cat.ResolveItem("Test Map X"));
        Assert.Equal([Widget], cat.ResolveItem("Test documents 1"));
    }

    [Fact]
    public void An_objective_on_nearly_every_map_counts_as_any_map()
    {
        var everywhere = Enumerable.Range(1, WikiCompare.AnyMap).Select(i => $"cccccccccccccccccccccc{i + 10}").ToList();
        var cat = new Catalogue([], [], everywhere.ToDictionary(m => m, m => "Test Map " + m[^2..]).Append(new(MapY, "Test Map Y")).ToDictionary());
        var a = Quest(QuestA, "Test Quest A", objectives:
        [
            new TdObjective("ffffffffffffffffffffff01", "shoot", false, everywhere, [], 5, null),
            new TdObjective("ffffffffffffffffffffff02", "shoot", false, [MapY], [], 5, null),
        ]);
        var page = WikiText.Read("{{Infobox quest\n|location =[[Test Map Y]]\n}}\n==Objectives==\n* Eliminate 5 targets\n");
        var maps = Of(WikiCompare.Compare(a, page, cat), WikiCompare.Maps);
        Assert.Equal((WikiCompare.Agree, "Test Map Y"), (maps.Verdict, maps.TarkovDevValue));
    }

    [Fact]
    public void A_hand_over_line_that_names_a_kind_of_item_in_words_cant_be_compared()
    {
        var a = Quest(QuestA, "Test Quest A", objectives: [new TdObjective("ffffffffffffffffffffff02", "giveItem", false, [], [Widget, Gadget], 5, true)]);
        var page = WikiText.Read("{{Infobox quest\n}}\n==Objectives==\n* Hand over 5 found [[Found in raid|in raid]] test parts\n");
        var claim = Of(WikiCompare.Compare(a, page, Catalogue(a)), WikiCompare.HandOverItem);
        Assert.Equal((WikiCompare.WikiSilent, WikiCompare.Uncontested), (claim.Verdict, claim.SettledBy));
        Assert.Contains("wiki: a hand-over line names no item by link", claim.Notes);
    }

    // ---- the history ----

    private static readonly DateTime Day = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void The_history_rules_out_a_prerequisite_completed_after_the_quest_started()
    {
        var history = new QuestHistory([
            (QuestC, "Active", Day), (QuestA, "Active", Day.AddHours(1)), (QuestC, "Completed", Day.AddHours(2)),
            (QuestB, "Completed", Day),
        ]);
        string Name(string id) => id == QuestA ? "Test Quest A" : id == QuestB ? "Test Quest B" : "Test Quest C";
        Assert.Equal("history: Test Quest C completed after Test Quest A started", history.Disproves(QuestA, QuestC, "completed", Name));
        Assert.Null(history.Disproves(QuestA, QuestB, "completed", Name)); // B was done before
        Assert.Null(history.Disproves(QuestA, "aaaaaaaaaaaaaaaaaaaaaa09", "completed", Name)); // never seen: may predate the history
        Assert.Null(history.Disproves(QuestB, QuestC, "completed", Name)); // B never seen started
    }

    [Fact]
    public void The_history_rules_out_a_prerequisite_seen_active_and_never_completed_or_started_later()
    {
        var history = new QuestHistory([(QuestB, "Active", Day), (QuestA, "Active", Day.AddHours(1)), (QuestC, "Active", Day.AddHours(2))]);
        string Name(string id) => id[^2..];
        Assert.Equal("history: 01 started while 02 was active, and 02 never completed", history.Disproves(QuestA, QuestB, "completed", Name));
        Assert.Equal("history: 03 started after 01 started", history.Disproves(QuestA, QuestC, "completed", Name));
        Assert.Equal("history: 03 started after 01 started", history.Disproves(QuestA, QuestC, "started", Name));
        Assert.Null(history.Disproves(QuestA, QuestB, "started", Name));
    }

    [Fact]
    public void The_history_settles_a_claim_it_rules_out_and_says_so_without_times()
    {
        var a = Quest(QuestA, "Test Quest A", requires: [new TdRequirement(QuestC, ["complete"]), new TdRequirement(QuestB, ["active"])]);
        // tarkov.dev: C completed and B started; the wiki: D completed. The history has C completed after A started.
        var page = WikiText.Read("{{Infobox quest\n|previous =[[Test Quest D]]\n}}\n==Objectives==\n* x\n");
        var d = Quest("aaaaaaaaaaaaaaaaaaaaaa04", "Test Quest D");
        var history = new QuestHistory([(QuestA, "Active", Day), (QuestC, "Completed", Day.AddHours(1)), ("aaaaaaaaaaaaaaaaaaaaaa04", "Completed", Day.AddHours(-1))]);
        var claim = Of(WikiCompare.Compare(a, page, Catalogue(a, Quest(QuestB, "Test Quest B"), Quest(QuestC, "Test Quest C"), d), history), WikiCompare.UnlockedBy);
        Assert.Equal((WikiCompare.Differ, WikiCompare.ByHistory), (claim.Verdict, claim.SettledBy));
        var note = Assert.Single(claim.Notes, n => n.StartsWith("history:", StringComparison.Ordinal));
        Assert.Equal("history: Test Quest C completed after Test Quest A started (rules out tarkov.dev)", note);
        Assert.DoesNotContain("2026", note);
    }

    [Fact]
    public void The_database_is_read_read_only_and_left_as_it_was()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wiki-check-{Guid.NewGuid():N}.db");
        try
        {
            using (var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
            {
                db.Open();
                using var cmd = db.CreateCommand();
                cmd.CommandText = """
                    CREATE TABLE observations (id INTEGER PRIMARY KEY, mode TEXT NOT NULL, quest_id TEXT NOT NULL, state TEXT NOT NULL,
                        source TEXT NOT NULL, observed_at TEXT NOT NULL, evidence TEXT NOT NULL);
                    INSERT INTO observations (mode, quest_id, state, source, observed_at, evidence) VALUES
                        ('Pve', 'aaaaaaaaaaaaaaaaaaaaaa01', 'Active', 'Log', '2026-01-01T12:00:00.0000000Z', 'n1'),
                        ('Pve', 'aaaaaaaaaaaaaaaaaaaaaa03', 'Completed', 'Log', '2026-01-01T13:00:00.0000000Z', 'n2'),
                        ('Pve', 'aaaaaaaaaaaaaaaaaaaaaa02', 'Completed', 'Manual', '2026-01-01T11:00:00.0000000Z', 'n3'),
                        ('Pvp', 'aaaaaaaaaaaaaaaaaaaaaa02', 'Active', 'Log', '2026-01-01T11:00:00.0000000Z', 'n4');
                    """;
                cmd.ExecuteNonQuery();
            }
            var before = SHA256.HashData(File.ReadAllBytes(path));
            var history = QuestHistory.Open(path, "Pve")!;
            Assert.Equal(2, history.Quests); // the log's, of this mode
            Assert.NotNull(history.Disproves(QuestA, QuestC, "completed", id => id));
            Assert.Equal(before, SHA256.HashData(File.ReadAllBytes(path)));
            Assert.Equal([path], Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + "*"));
            Assert.Null(QuestHistory.Open(path + ".missing", "Pve"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    // ---- the global variables ----

    [Fact]
    public void The_variable_table_says_which_variables_map_to_one_loyalty_level_and_LL_quests()
    {
        WikiQuestPage Ll(int? level, int? quests) => WikiText.Read($"{{{{Infobox quest\n|LL requirement ={level}\n|LL quests ={quests}\n}}}}\n==Objectives==\n* x\n");
        var v1 = "eeeeeeeeeeeeeeeeeeeeee01";
        var v2 = "eeeeeeeeeeeeeeeeeeeeee02";
        var table = WikiCompare.VariableTable([
            (Quest(QuestA, "Test Quest A", variables: [new TdVariable(v1, ">=", 1)]), Ll(1, 1)),
            (Quest(QuestB, "Test Quest B", variables: [new TdVariable(v1, ">=", 3)]), Ll(1, 3)),
            (Quest(QuestC, "Test Quest C", variables: [new TdVariable(v2, ">=", 2)]), Ll(2, 2)),
            (Quest("aaaaaaaaaaaaaaaaaaaaaa04", "Test Quest D", variables: [new TdVariable(v2, ">=", 5)]), Ll(3, 4)),
        ]);
        Assert.Equal((1, 2), (table.Consistent, table.Variables));
        Assert.Contains($"{v1}: wiki LL 1, LL quests = value on 2 of 2 quests -> consistent", table.Text);
        Assert.Contains($"{v2}: wiki LL 2/3, LL quests = value on 1 of 2 quests -> NOT consistent", table.Text);
    }

    // ---- tarkov.dev's record ----

    [Fact]
    public void A_task_record_reads_its_requirements_own_trader_level_variables_and_objectives()
    {
        var record = JsonNode.Parse($$"""
            {"id":"{{QuestA}}","name":"x","trader":"{{Trader}}","wikiLink":"https://escapefromtarkov.fandom.com/wiki/Test_Quest_A%27s",
             "minPlayerLevel":12,"kappaRequired":true,"lightkeeperRequired":false,
             "taskRequirements":[{"task":"{{QuestB}}","status":["complete","active"]}],
             "traderRequirements":[{"requirementType":"level","value":2,"trader":"bbbbbbbbbbbbbbbbbbbbbb99"},{"requirementType":"level","value":3,"trader":"{{Trader}}"}],
             "otherRequirements":[{"type":"globalVariable","variableId":"eeeeeeeeeeeeeeeeeeeeee01","compareMethod":">=","value":5}],
             "objectives":[{"id":"ffffffffffffffffffffff01","type":"giveQuestItem","count":1,"optional":false,"maps":["{{MapX}}"],"questItem":"{{Widget}}"},
                           {"id":"ffffffffffffffffffffff03","type":"buildWeapon","count":1,"optional":false,"item":"{{TestKey}}"},
                           {"id":"ffffffffffffffffffffff02","type":"giveItem","count":3,"optional":false,"items":["{{Gadget}}"],"foundInRaid":true}],
             "neededKeys":[{"map":"{{MapX}}","keys":["{{TestKey}}"]}]}
            """)!.AsObject();
        var q = TdQuest.FromJson(record, "Test Quest A");
        Assert.Equal("Test Quest A's", q.WikiTitle);
        Assert.Equal((12, true, 3), (q.MinLevel, q.Kappa, q.TraderLevel));
        Assert.Equal("started", Assert.Single(q.Requires).State);
        Assert.Equal(5, Assert.Single(q.Variables).Value);
        Assert.Equal([Widget], q.Objectives[0].ItemIds);
        Assert.Null(q.Objectives[0].FoundInRaid);
        Assert.Equal([TestKey], q.Objectives[1].ItemIds); // the weapon a buildWeapon objective hands over
        Assert.True(q.Objectives[2].FoundInRaid);
        Assert.Equal([TestKey], q.NeededKeys);
        Assert.Equal(16, q.Fingerprint.Length);
        Assert.Equal(q.Fingerprint, TdQuest.FromJson(JsonNode.Parse(record.ToJsonString())!.AsObject(), "other").Fingerprint);
    }

    // ---- the wiki's API ----

    [Fact]
    public void The_revision_ids_answer_follows_normalisation_and_redirects()
    {
        var json = JsonNode.Parse("""
            {"query":{"normalized":[{"from":"test_Quest_A","to":"Test Quest A"}],
              "redirects":[{"from":"Test Quest A","to":"Test Quest A (quest)"}],
              "pages":[{"pageid":7,"title":"Test Quest A (quest)","revisions":[{"revid":101,"parentid":100,"timestamp":"2026-01-01T00:00:00Z"}]},
                       {"title":"Test Quest Z","missing":true}]}}
            """);
        var rev = Assert.Single(WikiApi.Revisions(json, ["test_Quest_A", "Test Quest Z"]));
        Assert.Equal(new WikiRevision("test_Quest_A", "Test Quest A (quest)", 7, 101, 100, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), rev);
    }

    private sealed class Counting : HttpMessageHandler
    {
        public int Requests;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"query":{"pages":[]}}""") });
        }
    }

    [Fact]
    public async Task The_wiki_client_asks_only_the_wikis_API_and_the_apps_client_never_asks_the_wiki()
    {
        var transport = new Counting();
        using var client = WikiApi.CreateClient("Shturmap/0.0.0 (test)", transport);
        var api = new WikiApi(client, Path.Combine(Path.GetTempPath(), $"wiki-check-{Guid.NewGuid():N}"));
        Assert.Empty(await api.RevisionIdsAsync(["Test Quest A"], TestContext.Current.CancellationToken));
        Assert.Equal(1, transport.Requests);
        foreach (var other in new[] { "https://json.tarkov.dev/pve/tasks", "https://escapefromtarkov.fandom.com/wiki/Test", "http://escapefromtarkov.fandom.com/api.php" })
        {
            Assert.False(WikiApi.Allows(new Uri(other)));
            await Assert.ThrowsAnyAsync<HttpRequestException>(() => client.GetStringAsync(other, TestContext.Current.CancellationToken));
        }
        Assert.Equal(1, transport.Requests);
        Assert.False(CachedHttp.Allows(WikiApi.Endpoint));
    }
}
