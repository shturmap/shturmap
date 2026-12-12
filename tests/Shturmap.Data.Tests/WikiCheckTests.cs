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
        // tarkov.dev has no such hand-over: nothing of its counts, so the claim stays open.
        Assert.Equal((WikiCompare.TarkovDevSilent, WikiCompare.Open, "Test widget or Test gadget"), (extra.Verdict, extra.SettledBy, extra.WikiValue));
    }

    [Fact]
    public void Maps_tarkov_dev_doesnt_give_stay_open()
    {
        var a = Quest(QuestA, "Test Quest A", objectives: [new TdObjective("ffffffffffffffffffffff01", "shoot", false, [], [], 5, null)]);
        var maps = Of(WikiCompare.Compare(a, WikiText.Read(Page), Catalogue(a)), WikiCompare.Maps);
        Assert.Equal((WikiCompare.TarkovDevSilent, WikiCompare.Open), (maps.Verdict, maps.SettledBy));
    }

    // ---- tarkov.dev's record against itself ----

    [Fact]
    public void A_count_its_own_text_contradicts_doesnt_settle_the_claims()
    {
        var a = Quest(QuestA, "Test Quest A", objectives:
        [
            new TdObjective("ffffffffffffffffffffff01", "shoot", false, [MapX], [], 10, null, "Eliminate 20 test targets on Test Map X"),
        ]);
        var page = WikiText.Read("{{Infobox quest\n|location =[[Test Map Y]]\n}}\n==Objectives==\n* Eliminate 20 test targets on [[Test Map Y]]\n");
        var maps = Of(WikiCompare.Compare(a, page, Catalogue(a)), WikiCompare.Maps);
        Assert.Equal((WikiCompare.Differ, WikiCompare.Open), (maps.Verdict, maps.SettledBy));
        Assert.Contains("tarkov.dev contradicts itself: objective count 10, its text says 20", maps.Notes);
    }

    [Fact]
    public void A_hand_over_count_its_own_text_contradicts_stays_open()
    {
        var a = Quest(QuestA, "Test Quest A", objectives:
            [new TdObjective("ffffffffffffffffffffff02", "giveItem", false, [MapY], [Gadget], 6, true, "Hand over 4 found in raid Test gadgets")]);
        var count = Of(WikiCompare.Compare(a, WikiText.Read(Page), Catalogue(a)), WikiCompare.HandOverCount);
        Assert.Equal((WikiCompare.Differ, WikiCompare.Open), (count.Verdict, count.SettledBy));
        Assert.Contains("tarkov.dev contradicts itself: objective count 6, its text says 4", count.Notes);
    }

    [Theory]
    [InlineData("Eliminate 5 test targets on Test Map X", 5, null)]
    [InlineData("Modify a Test rifle 17 to comply with the given specifications", 1, null)]
    [InlineData("Use the transit from Test Map X to Test Map Y", 1, null)]
    [InlineData("Eliminate test targets on Test Map X, or Test Map Y (In one raid)", 1, "tarkov.dev contradicts itself: objective maps Test Map X, its text names Test Map Y")]
    [InlineData("Find out what is behind the door on Test Map Y", 1, "tarkov.dev contradicts itself: objective maps Test Map X, its text names Test Map Y")]
    public void An_objectives_text_is_checked_against_its_count_and_maps(string text, int count, string? expected) =>
        Assert.Equal(expected, WikiCompare.Contradiction(new TdObjective("ffffffffffffffffffffff01", "visit", false, [MapX], [], count, null, text), Catalogue()));

    // ---- quests that share a page, and titles ----

    private const string QuestA2 = "aaaaaaaaaaaaaaaaaaaaaa11", QuestB2 = "aaaaaaaaaaaaaaaaaaaaaa12", QuestD = "aaaaaaaaaaaaaaaaaaaaaa04", QuestD2 = "aaaaaaaaaaaaaaaaaaaaaa14";

    [Fact]
    public void A_prerequisite_tarkov_dev_keeps_as_two_quests_is_the_one_page_the_wiki_names()
    {
        // B and B2 share the page "Test Quest B"; A requires B, A2 requires B2; both share the page "Test Quest A".
        var a = Quest(QuestA, "Test Quest A", requires: [new TdRequirement(QuestB, ["complete"])]);
        var a2 = Quest(QuestA2, "Test Quest A", requires: [new TdRequirement(QuestB2, ["complete"])]);
        var cat = Catalogue(a, a2, Quest(QuestB, "Test Quest B"), Quest(QuestB2, "Test Quest B"));
        var page = WikiText.Read("{{Infobox quest\n|previous =[[Test Quest B]]\n}}\n==Objectives==\n* x\n");
        foreach (var (q, n) in new[] { (a, 1), (a2, 2) })
        {
            var claim = Of(WikiCompare.Compare(q, page, cat), WikiCompare.UnlockedBy);
            Assert.Equal((WikiCompare.Agree, "Test Quest B (completed)"), (claim.Verdict, claim.WikiValue));
            Assert.Contains($"variant {n} of 2: tarkov.dev has 2 quests for this wiki page", claim.Notes);
        }
        // B's "leads to": A once, not once per variant.
        var next = Of(WikiCompare.Compare(cat.Quests[QuestB], WikiText.Read("{{Infobox quest\n|leads to =[[Test Quest A]]\n}}\n==Objectives==\n* x\n"), cat), WikiCompare.LeadsTo);
        Assert.Equal((WikiCompare.Agree, "Test Quest A"), (next.Verdict, next.TarkovDevValue));
    }

    [Fact]
    public void Variants_that_each_hold_one_of_the_wikis_alternatives_agree()
    {
        // A requires B, A2 requires C; the wiki: B or C. D requires A and E, D2 requires A2 and E; the wiki: E only.
        var a = Quest(QuestA, "Test Quest A", requires: [new TdRequirement(QuestB, ["complete"])]);
        var a2 = Quest(QuestA2, "Test Quest A", requires: [new TdRequirement(QuestC, ["complete"])]);
        var e = Quest("aaaaaaaaaaaaaaaaaaaaaa05", "Test Quest E");
        var d = Quest(QuestD, "Test Quest D", requires: [new TdRequirement(QuestA, ["complete"]), new TdRequirement(e.Id, ["complete"])]);
        var d2 = Quest(QuestD2, "Test Quest D", requires: [new TdRequirement(QuestA2, ["complete"]), new TdRequirement(e.Id, ["complete"])]);
        var cat = Catalogue(a, a2, Quest(QuestB, "Test Quest B"), Quest(QuestC, "Test Quest C"), d, d2, e);
        var alternatives = WikiText.Read("{{Infobox quest\n|previous =[[Test Quest B]]<br/>or<br/>[[Test Quest C]]\n}}\n==Objectives==\n* x\n");
        Assert.All(new[] { a, a2 }, q => Assert.Equal(WikiCompare.Agree, Of(WikiCompare.Compare(q, alternatives, cat), WikiCompare.UnlockedBy).Verdict));

        var partOnly = WikiText.Read("{{Infobox quest\n|previous =[[Test Quest E]]\n}}\n==Objectives==\n* x\n");
        var claim = Of(WikiCompare.Compare(d2, partOnly, cat), WikiCompare.UnlockedBy);
        Assert.Equal((WikiCompare.Differ, WikiCompare.Open, "Test Quest A (completed); Test Quest E (completed)"), (claim.Verdict, claim.SettledBy, claim.TarkovDevValue));
        Assert.Contains("wiki lists a subset", claim.Notes);
    }

    [Fact]
    public void Variants_on_different_maps_of_one_page_agree_with_the_pages_maps()
    {
        var a = Quest(QuestA, "Test Quest A", objectives: [new TdObjective("ffffffffffffffffffffff01", "shoot", false, [MapX], [], 1, null)]);
        var a2 = Quest(QuestA2, "Test Quest A", objectives: [new TdObjective("ffffffffffffffffffffff03", "shoot", false, [MapY], [], 1, null)]);
        var cat = Catalogue(a, a2);
        var page = WikiText.Read("{{Infobox quest\n|location =[[Test Map X]], [[Test Map Y]]\n}}\n==Objectives==\n* x\n");
        var maps = Of(WikiCompare.Compare(a2, page, cat), WikiCompare.Maps);
        Assert.Equal((WikiCompare.Agree, "Test Map Y"), (maps.Verdict, maps.TarkovDevValue));
        Assert.Contains("variant 2 of 2: tarkov.dev has 2 quests for this wiki page", maps.Notes);
    }

    [Fact]
    public void A_link_to_the_quests_own_page_is_no_prerequisite()
    {
        var a = Quest(QuestA, "Test Quest A", requires: [new TdRequirement(QuestB, ["complete"])]);
        var page = WikiText.Read("{{Infobox quest\n|previous =[[Test Quest A#Requirements|See requirements]]\n}}\n==Objectives==\n* x\n");
        var claim = Of(WikiCompare.Compare(a, page, Catalogue(a, Quest(QuestB, "Test Quest B"))), WikiCompare.UnlockedBy);
        Assert.Equal((WikiCompare.WikiSilent, "none"), (claim.Verdict, claim.WikiValue));
        Assert.Contains("wiki: previous links to this quest's own page, which is no prerequisite", claim.Notes);
    }

    [Fact]
    public void Fail_before_a_prerequisite_means_failed_and_a_condition_in_leads_to_is_no_next_quest()
    {
        var page = WikiText.Read("{{Infobox quest\n|previous =Fail [[Test Quest B]]<br/>[[Test Quest C]]\n|leads to =[[Test Quest D]]<br/>or<br/>If failed [[Test Quest B]]:<br/>[[Test Quest E]]\n}}\n==Objectives==\n* x\n");
        Assert.Equal(["failed", "completed"], page.Previous.Select(p => p.State));
        Assert.Equal(["Test Quest D", "Test Quest E"], page.LeadsTo);
    }

    [Fact]
    public void A_map_an_objective_excludes_is_none_of_its_maps()
    {
        var a = Quest(QuestA, "Test Quest A", objectives: [new TdObjective("ffffffffffffffffffffff01", "shoot", false, [MapY], [], 5, null)]);
        var page = WikiText.Read("{{Infobox quest\n|location =\n}}\n==Objectives==\n* Eliminate 5 targets on [[Test Map Y]] (Excluding [[Test Map X]])\n");
        Assert.Equal(WikiCompare.Agree, Of(WikiCompare.Compare(a, page, Catalogue(a)), WikiCompare.Maps).Verdict);
    }

    [Fact]
    public void A_key_handed_over_is_no_needed_key_and_a_number_in_an_items_name_is_no_count()
    {
        var a = Quest(QuestA, "Test Quest A", objectives: [new TdObjective("ffffffffffffffffffffff02", "giveItem", false, [], [TestKey], 1, true)]);
        var page = WikiText.Read("{{Infobox quest\n}}\n==Objectives==\n* Find [[Test key|Test key 3]] [[Found in raid|in raid]]\n* Hand over the [[Test key|key]]\n");
        var claims = WikiCompare.Compare(a, page, Catalogue(a));
        Assert.DoesNotContain(claims, c => c.FactKind == WikiCompare.Keys);
        Assert.Equal("none", Of(claims, WikiCompare.HandOverCount).WikiValue);
    }

    [Fact]
    public void An_item_page_told_apart_by_its_quest_names_the_item_and_a_short_name_alone_doesnt_name_a_hand_over()
    {
        Assert.True(Catalogue().Names("Test widget (Test Quest A)", [Widget]));
        // "Widget" is only the test widget's short name: the line names a person, no item.
        var a = Quest(QuestA, "Test Quest A", objectives: [new TdObjective("ffffffffffffffffffffff02", "giveItem", false, [], [Gadget], 1, false)]);
        var page = WikiText.Read("{{Infobox quest\n}}\n==Objectives==\n* Hand over one of [[Widget]]'s guards' vests\n");
        Assert.Equal(WikiCompare.WikiSilent, Of(WikiCompare.Compare(a, page, Catalogue(a)), WikiCompare.HandOverItem).Verdict);
        // "Hand over the item" names the item of the line before: the wiki lists the widget only, the gadget is missing.
        var table = WikiText.Read("{{Infobox quest\n}}\n==Objectives==\n* Find a [[Test widget]]\n* Hand over the item to [[Test Trader]]\n"
                                  + "{|\n! colspan=\"3\" |Related Quest Items\n|-\n!Item name\n!Amount\n!Requirement\n|-\n|[[Test widget]]\n|1\n|Handover item\n|}\n");
        Assert.Equal(WikiCompare.Differ, Assert.Single(WikiCompare.Compare(a, table, Catalogue(a)), c => c.FactKind == WikiCompare.HandOverItem && c.TarkovDevValue == "Test gadget").Verdict);
    }

    [Fact]
    public void A_wiki_title_marked_quest_finds_the_quest_tarkov_dev_names_plainly()
    {
        var a = Quest(QuestA, "Test Quest A", requires: [new TdRequirement(QuestB, ["complete"])]);
        var page = WikiText.Read("{{Infobox quest\n|previous =[[Test Quest B (quest)]]\n}}\n==Objectives==\n* x\n");
        Assert.Equal(WikiCompare.Agree, Of(WikiCompare.Compare(a, page, Catalogue(a, Quest(QuestB, "Test Quest B"))), WikiCompare.UnlockedBy).Verdict);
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

    private const string AlternativePage = "{{Infobox quest\n|previous =[[Test Quest B]]<br/>or<br/>[[Test Quest C]]\n}}\n==Objectives==\n* x\n";

    [Theory]
    [InlineData(-1, 1, "Test Quest B")]
    [InlineData(1, -1, "Test Quest C")]
    [InlineData(-2, -1, "Test Quest B")]
    public void One_alternative_completed_before_the_start_keeps_the_wiki_and_names_the_first(int bHours, int cHours, string first)
    {
        var a = Quest(QuestA, "Test Quest A", variables: [new TdVariable("eeeeeeeeeeeeeeeeeeeeee01", ">=", 3)]);
        var history = new QuestHistory([(QuestA, "Active", Day), (QuestB, "Completed", Day.AddHours(bHours)), (QuestC, "Completed", Day.AddHours(cHours))]);
        var claim = Of(WikiCompare.Compare(a, WikiText.Read(AlternativePage), Catalogue(a, Quest(QuestB, "Test Quest B"), Quest(QuestC, "Test Quest C")), history), WikiCompare.UnlockedBy);
        Assert.Equal((WikiCompare.TarkovDevSilent, WikiCompare.ByWiki), (claim.Verdict, claim.SettledBy));
        Assert.Contains($"history: first alternative seen completed: {first} (by the time Test Quest A started)", claim.Notes);
        Assert.DoesNotContain(claim.Notes, n => n.Contains("rules out", StringComparison.Ordinal));
    }

    [Fact]
    public void Alternatives_all_completed_after_the_start_rule_out_the_wiki()
    {
        var a = Quest(QuestA, "Test Quest A");
        var history = new QuestHistory([(QuestA, "Active", Day), (QuestB, "Completed", Day.AddHours(2)), (QuestC, "Completed", Day.AddHours(1))]);
        var claim = Of(WikiCompare.Compare(a, WikiText.Read(AlternativePage), Catalogue(a, Quest(QuestB, "Test Quest B"), Quest(QuestC, "Test Quest C")), history), WikiCompare.UnlockedBy);
        Assert.Equal((WikiCompare.TarkovDevSilent, WikiCompare.ByHistory), (claim.Verdict, claim.SettledBy));
        Assert.Contains("history: first alternative seen completed: Test Quest C (after Test Quest A started)", claim.Notes);
        Assert.Contains(claim.Notes, n => n.Contains("Test Quest B completed after Test Quest A started", StringComparison.Ordinal)
            && n.Contains("Test Quest C completed after Test Quest A started", StringComparison.Ordinal)
            && n.EndsWith("(rules out the wiki)", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public void An_unknown_alternative_keeps_the_history_from_ruling_out_the_wiki(bool sawB, bool knowsC)
    {
        var a = Quest(QuestA, "Test Quest A");
        var observations = new List<(string, string, DateTime)> { (QuestA, "Active", Day) };
        if (sawB)
            observations.Add((QuestB, "Completed", Day.AddHours(1)));
        var quests = new List<TdQuest> { a, Quest(QuestB, "Test Quest B") };
        if (knowsC)
            quests.Add(Quest(QuestC, "Test Quest C"));
        var claim = Of(WikiCompare.Compare(a, WikiText.Read(AlternativePage), Catalogue(quests.ToArray()), new QuestHistory(observations)), WikiCompare.UnlockedBy);
        Assert.Equal((WikiCompare.TarkovDevSilent, WikiCompare.ByWiki), (claim.Verdict, claim.SettledBy));
        Assert.DoesNotContain(claim.Notes, n => n.Contains("rules out", StringComparison.Ordinal));
        if (!sawB)
            Assert.DoesNotContain(claim.Notes, n => n.StartsWith("history:", StringComparison.Ordinal));
    }

    [Fact]
    public void An_alternative_shared_with_tarkov_dev_still_counts_for_the_wikis_group()
    {
        var a = Quest(QuestA, "Test Quest A", requires: [new TdRequirement(QuestB, ["complete"])]);
        var history = new QuestHistory([(QuestA, "Active", Day), (QuestB, "Completed", Day.AddHours(-1)), (QuestC, "Completed", Day.AddHours(1))]);
        var claim = Of(WikiCompare.Compare(a, WikiText.Read(AlternativePage), Catalogue(a, Quest(QuestB, "Test Quest B"), Quest(QuestC, "Test Quest C")), history), WikiCompare.UnlockedBy);
        Assert.Equal((WikiCompare.Differ, WikiCompare.Open), (claim.Verdict, claim.SettledBy));
        Assert.Contains("history: first alternative seen completed: Test Quest B (by the time Test Quest A started)", claim.Notes);
        Assert.DoesNotContain(claim.Notes, n => n.Contains("rules out", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("previous", WikiCompare.UnlockedBy, "Test Quest B completed after Test Quest A started")]
    [InlineData("leads to", WikiCompare.LeadsTo, "Test Quest A completed after Test Quest B started")]
    public void A_plain_wiki_prerequisite_is_still_ruled_out_by_the_history(string field, string kind, string reason)
    {
        var a = Quest(QuestA, "Test Quest A");
        var page = WikiText.Read("{{Infobox quest\n|" + field + " =[[Test Quest B]]\n}}\n==Objectives==\n* x\n");
        var history = new QuestHistory([(QuestA, "Active", Day), (QuestB, "Active", Day),
            (QuestA, "Completed", Day.AddHours(1)), (QuestB, "Completed", Day.AddHours(1))]);
        var claim = Of(WikiCompare.Compare(a, page, Catalogue(a, Quest(QuestB, "Test Quest B")), history), kind);
        Assert.Equal((WikiCompare.TarkovDevSilent, WikiCompare.ByHistory), (claim.Verdict, claim.SettledBy));
        Assert.Equal($"history: {reason} (rules out the wiki)", Assert.Single(claim.Notes));
    }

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
        var v3 = "eeeeeeeeeeeeeeeeeeeeee03";
        var table = WikiCompare.VariableTable([
            (Quest(QuestA, "Test Quest A", variables: [new TdVariable(v1, ">=", 1)]), Ll(1, 1)),
            (Quest(QuestB, "Test Quest B", variables: [new TdVariable(v1, ">=", 3)]), Ll(1, 3)),
            (Quest(QuestC, "Test Quest C", variables: [new TdVariable(v2, ">=", 2)]), Ll(2, 2)),
            (Quest("aaaaaaaaaaaaaaaaaaaaaa04", "Test Quest D", variables: [new TdVariable(v2, ">=", 5)]), Ll(3, 4)),
            (Quest("aaaaaaaaaaaaaaaaaaaaaa05", "Test Quest E", variables: [new TdVariable(v3, ">=", 2)]), Ll(2, null)),
            (Quest("aaaaaaaaaaaaaaaaaaaaaa06", "Test Quest F", variables: [new TdVariable(v3, ">=", 4)]), Ll(2, null)),
        ]);
        Assert.Equal((1, 1, 1, 3), (table.Consistent, table.Contradicted, table.Unconfirmed, table.Variables));
        Assert.Contains($"{v1}: wiki LL 1, LL quests = value on 2 of 2 quests -> consistent", table.Text);
        Assert.Contains($"{v2}: wiki LL 2/3, LL quests = value on 1 of 2 quests -> contradicted", table.Text);
        Assert.Contains($"{v3}: wiki LL 2, LL quests = value on 0 of 2 quests, 2 pages give no LL quests -> unconfirmed", table.Text);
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
                           {"id":"ffffffffffffffffffffff02","type":"giveItem","count":3,"optional":false,"items":["{{Gadget}}"],"foundInRaid":true,"description":"ffffffffffffffffffffff02"}],
             "neededKeys":[{"map":"{{MapX}}","keys":["{{TestKey}}"]}]}
            """)!.AsObject();
        var q = TdQuest.FromJson(record, "Test Quest A", new Dictionary<string, string> { ["ffffffffffffffffffffff02"] = "Hand over 3 test gadgets" });
        Assert.Equal("Hand over 3 test gadgets", q.Objectives[2].Description);
        Assert.Null(q.Objectives[0].Description);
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

    // ---- pictures, the out folder, every trader ----

    private const string Pictured = """
        ==Objectives==
        * Find the [[Test ledger]] [[File:Test_ledger photo.png|thumb|200px|The [[Test ledger|ledger]] on the desk]]
        <!-- [[File:Hidden by a comment.png]] -->

        ==Guide==
        {{Spoiler|[[File:Inside a template.png]]}}
        <gallery>
        File:Test place one.jpg|The first place
        test place two.jpg|The second place
        </gallery>
        {|class="wikitable"
        |+Related Quest Items
        |[[File:Ledger icon.png]]||[[Test ledger]]
        |}
        """;

    [Fact]
    public void A_sections_pictures_are_its_file_links_and_gallery_entries_outside_comments_templates_and_tables()
    {
        Assert.Equal(["File:Test ledger photo.png"], WikiText.FileRefs(WikiText.Section(Pictured, "Objectives")));
        Assert.Equal(["File:Test place one.jpg", "File:Test place two.jpg"], WikiText.FileRefs(WikiText.Section(Pictured, "Guide")));
        Assert.Empty(WikiText.FileRefs(null));
    }

    [Fact]
    public void The_out_folder_defaults_to_the_data_folders_wiki_check_folder_by_trader_and_all_runs_every_trader()
    {
        var data = Path.Combine(Path.GetTempPath(), "shturmap-data-test");
        Assert.Equal(Path.Combine(data, "wiki-check", "btr-driver"), WikiCheckPlan.OutFolder(null, data, "BTR Driver", several: false));
        Assert.Equal(Path.Combine(data, "wiki-check", "prapor"), WikiCheckPlan.OutFolder(null, data, "Prapor", several: true));
        var given = Path.Combine(Path.GetTempPath(), "given");
        Assert.Equal(given, WikiCheckPlan.OutFolder(given, data, "Prapor", several: false));
        Assert.Equal(Path.Combine(given, "prapor"), WikiCheckPlan.OutFolder(given, data, "Prapor", several: true));
        Assert.Equal(11, WikiCheckPlan.Traders("all").Count);
        Assert.Equal("Prapor", WikiCheckPlan.Traders("ALL")[0]);
        Assert.Equal(["Skier"], WikiCheckPlan.Traders("Skier"));
        Assert.False(WikiCheckPlan.InsideRepository(data));
        Assert.True(WikiCheckPlan.InsideRepository(Path.Combine(RepositoryRoot(), "artifacts", "wiki-check")));
    }

    [Theory]
    [InlineData("https://escapefromtarkov.fandom.com/api.php", true, false)]
    [InlineData("https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/images/a/ab/Test.png/revision/latest/scale-to-width-down/640", false, true)]
    [InlineData("http://static.wikia.nocookie.net/escapefromtarkov_gamepedia/images/a/ab/Test.png", false, false)] // not https
    [InlineData("https://static.wikia.nocookie.net/another_wiki/images/a/ab/Test.png", false, false)] // another wiki's pictures
    [InlineData("https://static.wikia.nocookie.net.example.com/escapefromtarkov_gamepedia/x.png", false, false)] // a look-alike
    [InlineData("https://escapefromtarkov.fandom.com/wiki/Test", false, false)] // the wiki's pages themselves
    public void The_wiki_client_asks_the_wikis_API_only_a_sidecar_keeps_the_wikis_pictures_only_and_the_apps_client_neither(string address,
        bool asked, bool picture)
    {
        Assert.Equal(asked, WikiApi.Allows(new Uri(address)));
        Assert.Equal(picture, WikiApi.IsWikiPicture(new Uri(address)));
        Assert.False(CachedHttp.Allows(new Uri(address)));
    }

    private sealed class FakeWiki : HttpMessageHandler
    {
        public readonly List<Uri> Asked = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Asked.Add(request.RequestUri!);
            if (request.RequestUri!.AbsolutePath == "/api.php")
            {
                var form = await request.Content!.ReadAsStringAsync(ct);
                Assert.Contains("prop=imageinfo", form, StringComparison.Ordinal);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""
                        {"query":{"normalized":[{"from":"File:Test place two.jpg","to":"File:Test place two.jpg"}],"pages":[
                          {"title":"File:Test place one.jpg","imageinfo":[{"thumburl":"https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/images/1/11/One.jpg/scale-to-width-down/640",
                            "width":1000,"height":800,"size":5000,"mime":"image/jpeg","descriptionurl":"https://escapefromtarkov.fandom.com/wiki/File:Test_place_one.jpg",
                            "extmetadata":{"LicenseShortName":{"value":"CC BY-SA 3.0"},"Artist":{"value":"<a href=\"x\">Test Author</a>"}}}]},
                          {"title":"File:Test place two.jpg","imageinfo":[{"thumburl":"https://example.com/elsewhere.jpg","mime":"image/jpeg"}]}
                        ]}}
                        """),
                };
            }
            throw new InvalidOperationException($"Asked {request.RequestUri}: the wiki-check downloads no picture");
        }
    }

    [Fact]
    public async Task Pictures_are_listed_by_their_titles_hash_with_their_address_and_credit_never_downloaded_and_never_asked_twice()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"wiki-images-{Guid.NewGuid():N}");
        try
        {
            var fake = new FakeWiki();
            using var client = WikiApi.CreateClient("Shturmap/0.0.0 (test)", fake);
            var api = new WikiApi(client, folder);
            var pictures = new WikiPictures(api, folder);
            await pictures.ListAsync([("File:Test place one.jpg", "Test Quest A", 101), ("File:Test place two.jpg", "Test Quest A", 101)],
                TestContext.Current.CancellationToken);
            Assert.Equal(1, pictures.Listed);
            Assert.Equal(1, pictures.Missing); // its thumbnail lies outside the wiki's pictures: no sidecar
            Assert.Equal(1, pictures.Requests);
            Assert.All(fake.Asked, u => Assert.Equal("/api.php", u.AbsolutePath));
            var key = WikiPictures.KeyOf("File:Test place one.jpg");
            Assert.Equal(Convert.ToHexStringLower(SHA1.HashData("File:Test place one.jpg"u8)), key);
            Assert.Equal([key + ".json"], Directory.GetFiles(folder).Select(Path.GetFileName));
            var sidecar = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, key + ".json")))!;
            Assert.Equal("CC BY-SA 3.0", sidecar["licence"]!.GetValue<string>());
            Assert.Equal("Test Author", sidecar["artist"]!.GetValue<string>());
            Assert.Equal(101, sidecar["seenInRevId"]!.GetValue<long>());
            Assert.Equal(1000, sidecar["width"]!.GetValue<int>());
            Assert.Equal("https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/images/1/11/One.jpg/scale-to-width-down/640", sidecar["thumbUrl"]!.GetValue<string>());
            Assert.Equal("https://escapefromtarkov.fandom.com/wiki/File:Test_place_one.jpg", sidecar["filePage"]!.GetValue<string>());
            Assert.Null(sidecar["file"]);

            var asked = fake.Asked.Count;
            var again = new WikiPictures(api, folder);
            await again.ListAsync([("File:Test place one.jpg", "Test Quest A", 102)], TestContext.Current.CancellationToken);
            Assert.Equal(1, again.Known);
            Assert.Equal(0, again.Listed);
            Assert.Equal(asked, fake.Asked.Count);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void The_summary_counts_the_pictures_listed_and_says_none_is_downloaded()
    {
        var line = WikiCheckPlan.PicturesLine(referenced: 7, listed: 4, known: 2, missing: 1, requests: 1);
        Assert.StartsWith("pictures of quests with open claims: 7 referenced, 6 pictures listed (2 listed before; 1 imageinfo requests), 1 not to be had",
            line, StringComparison.Ordinal);
        Assert.Contains("none downloaded", line, StringComparison.Ordinal);
    }

    // ---- the other direction: the wiki's pages tarkov.dev lacks ----

    private static readonly string[] Traders = ["Test Trader", "Other Trader"];

    private const string QuestPage = """
        {{Infobox quest
        |given by        =[[Test Trader]]
        |location        =[[Test Map Y]]
        }}

        '''{{PAGENAME}}''' is a [[Quests|Quest]] in ''[[Escape from Tarkov]]''.

        ==Objectives==
        * Do something on [[Test Map Y]]
        """;

    // A missing quest keeps the day the check first saw it missing: the run before's "missingSince", by quest id.
    [Fact]
    public void A_missing_quest_keeps_since_when_the_check_has_seen_it_missing()
    {
        var since = WikiMissing.SinceOf([
            """{"questId":"wiki:1","factKind":"trader","missingSince":"2026-01-01T00:00:00.0000000+00:00"}""",
            """{"questId":"wiki:1","factKind":"kappa","missingSince":"2026-01-01T09:00:00.0000000+00:00"}""",
            """{"questId":"wiki:2","factKind":"trader"}""",
            "not a line of claims",
        ]);
        Assert.Equal("2026-01-01T00:00:00.0000000+00:00", Assert.Single(since, p => p.Key == "wiki:1").Value);
        Assert.False(since.ContainsKey("wiki:2"));
    }

    [Fact]
    public void A_quest_page_a_trader_gives_is_missing_in_tarkov_dev()
    {
        Assert.Equal(WikiMissing.MissingInTarkovDev, WikiMissing.Classify("Test Quest Q", QuestPage, false, Traders));
        Assert.Equal(WikiMissing.MissingInTarkovDev, WikiMissing.Classify("Test Quest Q", Page, false, Traders));
        Assert.Equal("Test Trader", WikiMissing.GivenBy(WikiText.Read(QuestPage), Traders));
    }

    [Fact]
    public void Story_chapters_historical_event_and_arena_pages_are_kept_apart()
    {
        Assert.Equal(WikiMissing.StoryChapter, WikiMissing.Classify("Test Chapter", "Words of a chapter.", true, Traders));
        Assert.Equal(WikiMissing.StoryChapter, WikiMissing.Classify("Test Chapter", QuestPage, true, Traders));
        Assert.Equal(WikiMissing.Historical, WikiMissing.Classify("Test Quest Q", "{{Historical content}}\n" + QuestPage, false, Traders));
        Assert.Equal(WikiMissing.Event, WikiMissing.Classify("Test Quest Q", "{{Event content|Test event}}\n" + QuestPage, false, Traders));
        var arena = QuestPage.Replace("[[Escape from Tarkov]]", "[[Escape from Tarkov Arena]]", StringComparison.Ordinal);
        Assert.Equal(WikiMissing.Arena, WikiMissing.Classify("Test Quest Q", arena, false, Traders));
        // The other game named further down, not in the lead, makes no Arena quest.
        Assert.Equal(WikiMissing.MissingInTarkovDev, WikiMissing.Classify("Test Quest Q", QuestPage + "\n==Guide==\nSee [[Escape from Tarkov Arena]].", false, Traders));
    }

    [Fact]
    public void Lists_overviews_and_pages_without_a_trader_are_not_quests()
    {
        // The story category's own overview page is no chapter.
        Assert.Equal(WikiMissing.NotAQuest, WikiMissing.Classify("Story chapters", "A list of chapters.", true, Traders));
        Assert.Equal(WikiMissing.NotAQuest, WikiMissing.Classify("Test list", "Just words.", false, Traders));
        Assert.Equal(WikiMissing.NotAQuest, WikiMissing.Classify("Test list", null, false, Traders));
        var nobody = QuestPage.Replace("[[Test Trader]]", "[[Test Stranger]]", StringComparison.Ordinal);
        Assert.Equal(WikiMissing.NotAQuest, WikiMissing.Classify("Test Quest Q", nobody, false, Traders));
    }

    [Fact]
    public void A_wiki_only_quest_has_an_id_no_tarkov_dev_id_can_be()
    {
        Assert.Equal("wiki:4711", WikiMissing.QuestId(4711));
        Assert.DoesNotMatch("^[0-9a-f]{24}$", WikiMissing.QuestId(4711));
    }

    [Fact]
    public void A_missing_quest_gets_a_claim_per_fact_the_wiki_gives_with_tarkov_devs_side_empty_and_open()
    {
        var claims = WikiMissing.MissingClaims(4711, "Test Quest Q", WikiText.Read(Page), Catalogue(), "Test Trader");
        Assert.All(claims, c =>
        {
            Assert.Equal("wiki:4711", c.QuestId);
            Assert.Equal("Test Quest Q", c.QuestName);
            Assert.Equal("", c.TarkovDevValue);
            Assert.Equal(WikiMissing.MissingInTarkovDev, c.Verdict);
            Assert.Equal(WikiCompare.Open, c.SettledBy);
        });
        string Value(string kind) => Assert.Single(claims, c => c.FactKind == kind).WikiValue;
        Assert.Equal("Test Trader", Value(WikiMissing.TraderKind));
        Assert.Equal("15", Value(WikiCompare.MinLevel));
        Assert.Equal("2", Value(WikiCompare.Loyalty));
        Assert.Equal("3", Value(WikiCompare.LoyaltyQuests));
        Assert.Equal("Test Quest B (started); Test Quest C (completed)", Value(WikiCompare.UnlockedBy));
        Assert.Equal("Test Map X; Test Map Y", Value(WikiCompare.Maps));
        Assert.Equal("Test key", Value(WikiCompare.Keys));
        Assert.Equal("yes", Value(WikiCompare.Kappa));
        Assert.Equal("Test widget or Test gadget", Value(WikiCompare.HandOverItem)); // a row with its OR row
        Assert.Equal("4", Value(WikiCompare.HandOverCount));
        Assert.DoesNotContain(claims, c => c.FactKind == WikiCompare.LeadsTo); // the page leads nowhere
    }

    [Fact]
    public void A_story_chapter_is_settled_as_held_back_with_its_objectives_counted()
    {
        var c = WikiMissing.StoryClaim(4712, "Test Chapter", """
            ==Objectives==
            * One
            ** One's part
            * Two
            """);
        Assert.Equal(("wiki:4712", WikiMissing.StoryKind, "", WikiMissing.MissingInTarkovDev, WikiMissing.ByStoryChapter),
            (c.QuestId, c.FactKind, c.TarkovDevValue, c.Verdict, c.SettledBy));
        Assert.EndsWith("2 objectives", c.WikiValue, StringComparison.Ordinal);
        Assert.Equal("story chapter, held back by tarkov.dev", WikiMissing.StoryClaim(4712, "Test Chapter", "No list.").WikiValue);
    }

    [Fact]
    public void Pages_tarkov_dev_points_to_by_page_id_title_or_name_are_matched_and_subcategories_left_out()
    {
        var cat = Catalogue(Quest(QuestA, "Test Quest A"), Quest(QuestB, "Test Quest B"));
        var members = new[]
        {
            new WikiMember(1, "Test Quest A", false),          // its title
            new WikiMember(2, "Test Quest B (quest)", false),  // the " (quest)" fallback
            new WikiMember(3, "Test Redirected", false),       // a wikiLink's page after a redirect, by id
            new WikiMember(4, "Test Quest Q", false),
            new WikiMember(4, "Test Quest Q", false),          // listed by two categories
            new WikiMember(5, "Category:Test subcategory", true),
        };
        Assert.Equal(["Test Quest Q"], WikiMissing.Unmatched(members, new HashSet<long> { 3 }, cat).Select(m => m.Title));
    }

    [Fact]
    public void A_tarkov_dev_quest_without_a_wiki_page_is_missing_on_the_wiki()
    {
        var none = WikiMissing.WikiGap(Quest(QuestA, "Test Quest A") with { WikiTitle = null });
        Assert.Equal((QuestA, WikiMissing.PageKind, "no wikiLink", WikiMissing.MissingOnWiki, WikiCompare.Open),
            (none.QuestId, none.FactKind, none.TarkovDevValue, none.Verdict, none.SettledBy));
        Assert.Equal("Test Quest A", WikiMissing.WikiGap(Quest(QuestA, "Test Quest A")).TarkovDevValue);
    }

    [Fact]
    public void Category_members_keep_articles_and_subcategories()
    {
        var json = JsonNode.Parse("""
            {"query":{"categorymembers":[
              {"pageid":1,"ns":0,"title":"Test Quest A"},{"pageid":2,"ns":14,"title":"Category:Test subcategory"},{"pageid":3,"ns":2,"title":"User:Test"}]}}
            """);
        Assert.Equal([new WikiMember(1, "Test Quest A", false), new WikiMember(2, "Category:Test subcategory", true)], WikiApi.Members(json));
    }

    private sealed class PagedMembers : HttpMessageHandler
    {
        public readonly List<string> Forms = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var form = await request.Content!.ReadAsStringAsync(ct);
            Forms.Add(form);
            var body = form.Contains("cmcontinue", StringComparison.Ordinal)
                ? """{"query":{"categorymembers":[{"pageid":2,"ns":0,"title":"Test Quest B"}]}}"""
                : """{"continue":{"cmcontinue":"page|x|2"},"query":{"categorymembers":[{"pageid":1,"ns":0,"title":"Test Quest A"}]}}""";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        }
    }

    [Fact]
    public async Task Category_members_are_asked_500_at_a_time_until_the_wiki_has_no_more()
    {
        var fake = new PagedMembers();
        using var client = WikiApi.CreateClient("Shturmap/0.0.0 (test)", fake);
        var api = new WikiApi(client, Path.Combine(Path.GetTempPath(), $"wiki-check-{Guid.NewGuid():N}"));
        var members = await api.CategoryMembersAsync("Category:Test", TestContext.Current.CancellationToken);
        Assert.Equal(["Test Quest A", "Test Quest B"], members.Select(m => m.Title));
        Assert.Equal(2, api.Requests);
        Assert.All(fake.Forms, f => Assert.Contains("cmlimit=500", f, StringComparison.Ordinal));
    }

    [Fact]
    public void The_summary_counts_every_class_zero_included()
    {
        var lines = WikiMissing.CountLines(new Dictionary<string, int> { [WikiMissing.MissingInTarkovDev] = 3, [WikiMissing.StoryChapter] = 1 });
        Assert.Equal(8, lines.Count);
        Assert.Contains(lines, l => l.Trim().StartsWith(WikiMissing.MissingInTarkovDev, StringComparison.Ordinal) && l.TrimEnd().EndsWith(" 3", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Trim().StartsWith(WikiMissing.MissingOnWiki, StringComparison.Ordinal) && l.TrimEnd().EndsWith(" 0", StringComparison.Ordinal));
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Shturmap.slnx")))
                return dir.FullName;
        }
        throw new InvalidOperationException("Repository root not found.");
    }
}
