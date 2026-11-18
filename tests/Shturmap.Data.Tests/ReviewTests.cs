#if DEVTOOLS
using System.Text.Json.Nodes;
using Shturmap.App.Dev.Review;

namespace Shturmap.Data.Tests;

// The developer view's review of quest facts (src\Shturmap.App\Dev\Review): the queue of open claims, groups of alike
// facts, the answers file folded, and a page's sections made readable. Every quest, page, picture and id here is made up.
public sealed class ReviewTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("shturmap-review-").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    private static int _line;

    private static JsonObject Line(string quest, string name, string trader, string kind, string td, string wiki, string settledBy, long rev = 101,
        string fingerprint = "f0", string? proposal = null) => new()
    {
        ["questId"] = quest, ["questName"] = name, ["trader"] = trader, ["factKind"] = kind, ["tarkovDevValue"] = td, ["wikiValue"] = wiki,
        ["verdict"] = td == wiki ? "agree" : "differ", ["settledBy"] = settledBy, ["wikiTitle"] = name, ["wikiPageId"] = 7, ["wikiRevId"] = rev,
        ["wikiRevTimestamp"] = "2026-01-01T00:00:00.0000000+00:00", ["tarkovDevFile"] = new JsonObject { ["name"] = "pve_tasks.json" },
        ["tarkovDevQuestFingerprint"] = fingerprint, ["parseNotes"] = new JsonArray(), ["proposal"] = proposal, ["n"] = _line++,
    };

    // Two traders; the Kappa pair "no"/"yes" on three quests is one group; Quest B hands over two items, both open.
    private List<ReviewClaim> Run(long revA = 101, string fingerprintA = "f0")
    {
        Write("test-trader-two", [
            Line("q3", "Test Quest C", "Skier", "kappa", "no", "yes", "open"),
        ]);
        Write("prapor", [
            Line("q2", "Test Quest B", "Prapor", "hand-over item", "Widget", "Widget", "agree"),
            Line("q2", "Test Quest B", "Prapor", "hand-over item", "none", "Gadget", "open"),
            Line("q2", "Test Quest B", "Prapor", "hand-over item", "none", "Gizmo", "open"),
            Line("q1", "Test Quest A", "Prapor", "objective maps", "Test Map X", "Test Map Y", "open", revA, fingerprintA, proposal: "Test Map Y"),
            Line("q1", "Test Quest A", "Prapor", "kappa", "no", "yes", "open", revA, fingerprintA),
            Line("q1", "Test Quest A", "Prapor", "min level", "10", "10", "agree", revA, fingerprintA),
            Line("q2", "Test Quest B", "Prapor", "kappa", "no", "yes", "open"),
        ]);
        return ReviewClaim.ReadRuns(_root);
    }

    private void Write(string trader, JsonObject[] lines)
    {
        Directory.CreateDirectory(Path.Combine(_root, trader));
        File.WriteAllLines(Path.Combine(_root, trader, "claims.jsonl"), lines.Select(l => l.ToJsonString()));
    }

    private ReviewSession Session(List<ReviewClaim> claims, List<ReviewAnswer> written, DateTimeOffset? at = null)
    {
        var now = at ?? new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        return new ReviewSession(claims, written, a => written.AddRange(a), () => now = now.AddSeconds(1));
    }

    [Fact]
    public void The_queue_holds_quests_with_open_claims_by_trader_then_name_and_a_quests_alike_facts_by_their_place()
    {
        var claims = Run();
        Assert.Equal(8, claims.Count);
        var session = Session(claims, []);
        Assert.Equal(["Test Quest A", "Test Quest B", "Test Quest C"], session.Quests.Select(q => q.Name)); // Prapor before Skier
        var b = session.Quests[1];
        Assert.Equal(3, b.Facts.Count);
        Assert.Single(b.Settled);
        Assert.Equal([1, 2], b.Facts.Where(f => f.FactKind == "hand-over item").Select(f => f.Index)); // the agreed one is 0
        Assert.Equal(6, session.OpenFacts);
        Assert.Equal("Test Quest A", session.Current!.Name);
        Assert.Equal("objective maps", session.LitFact!.FactKind);
        Assert.Equal(["Prapor", "Skier"], session.Traders);
    }

    [Fact]
    public void Facts_alike_make_a_group_and_filters_narrow_the_queue_and_the_group()
    {
        var session = Session(Run(), []);
        var kappa = session.Quests[0].Facts.Single(f => f.FactKind == "kappa");
        Assert.Equal(3, session.GroupOf(kappa)!.Count);
        Assert.Null(session.GroupOf(session.Quests[0].Facts.Single(f => f.FactKind == "objective maps")));
        session.Filter("Prapor", null);
        Assert.Equal(2, session.Quests.Count);
        Assert.Equal(2, session.GroupOf(kappa)!.Count);
        session.Filter(null, "kappa");
        Assert.Equal(3, session.Quests.Count);
        Assert.All(session.Quests, q => Assert.Equal("kappa", Assert.Single(q.Facts).FactKind));
    }

    [Fact]
    public void An_answer_lights_the_next_fact_and_a_done_card_gives_way_to_the_next_quest()
    {
        var written = new List<ReviewAnswer>();
        var session = Session(Run(), written);
        Assert.False(session.Answer(ReviewAnswer.TarkovDev));
        Assert.Equal("kappa", session.LitFact!.FactKind);
        Assert.True(session.Skip()); // the card is done (a skip passes the fact for now)
        Assert.Equal("Test Quest B", session.Current!.Name);
        Assert.Equal("Test Map X", written[0].Value);
        Assert.Equal(ReviewAnswer.Skip, written[1].Answer);
        Assert.Equal(FactState.Skipped, session.StateOf(session.Quests[0].Facts[1]));
        Assert.Equal(1, session.DecidedFacts);
        Assert.False(session.Answer(ReviewAnswer.Fixed, " "));
        Assert.Equal(2, written.Count);
        session.Answer(ReviewAnswer.Fixed, "Gadget ");
        Assert.Equal("Gadget", written[2].Value);
    }

    [Fact]
    public void A_group_decision_answers_every_fact_alike_and_one_undo_takes_it_all_back()
    {
        var written = new List<ReviewAnswer>();
        var session = Session(Run(), written);
        session.Move(1); // the kappa row
        session.Group();
        Assert.True(session.GroupMode);
        session.Answer(ReviewAnswer.Wiki);
        Assert.Equal(3, written.Count);
        Assert.All(written, a => Assert.Equal((ReviewAnswer.Wiki, "yes", 3), (a.Answer, a.Value, a.GroupSize)));
        Assert.False(session.GroupMode);
        Assert.Equal(3, session.DecidedFacts);
        session.Undo();
        Assert.Equal(0, session.DecidedFacts);
        Assert.Equal(ReviewAnswer.Undo, written[^1].Answer);
        Assert.Empty(ReviewAnswers.Fold(written));
    }

    [Fact]
    public void The_answers_file_is_appended_to_and_folds_into_what_stands()
    {
        var file = Path.Combine(_root, "answers.jsonl");
        var claims = Run();
        var session = new ReviewSession(claims, ReviewAnswers.Read(file), a => ReviewAnswers.Append(file, a));
        session.Answer(ReviewAnswer.Wiki);  // maps: the wiki
        session.Move(-1);
        session.Answer(ReviewAnswer.TarkovDev); // maps again: tarkov.dev, the later answer stands
        session.Undo(); // back to the wiki
        var lines = ReviewAnswers.Read(file);
        Assert.Equal(3, lines.Count);
        var maps = Assert.Single(ReviewAnswers.Fold(lines));
        Assert.Equal((ReviewAnswer.Wiki, "Test Map Y", 101L, "f0", "open"), (maps.Value.Answer, maps.Value.Value, maps.Value.WikiRevId, maps.Value.Fingerprint, maps.Value.SettledBy));
        Assert.Equal("pve_tasks.json", maps.Value.TarkovDevFile!["name"]!.GetValue<string>());
        Assert.Equal(1, new ReviewSession(claims, lines, _ => { }).DecidedFacts);
    }

    [Fact]
    public void A_newer_wiki_revision_or_tarkov_dev_record_makes_an_old_answer_changed_and_waiting_again()
    {
        var written = new List<ReviewAnswer>();
        Session(Run(), written).Answer(ReviewAnswer.Wiki);
        Assert.Equal(FactState.Decided, Session(Run(), written).StateOf(Run()[3]));
        var newer = Session(Run(revA: 102), written);
        Assert.Equal(FactState.Changed, newer.StateOf(newer.Quests[0].Facts[0]));
        Assert.Equal(0, newer.Lit); // it waits again, first on the card
        var other = Session(Run(fingerprintA: "f1"), written);
        Assert.Equal(FactState.Changed, other.StateOf(other.Quests[0].Facts[0]));
    }

    [Fact]
    public void Right_takes_a_proposal_where_the_claim_has_one_and_says_so_where_not()
    {
        var written = new List<ReviewAnswer>();
        var session = Session(Run(), written);
        session.Accept();
        Assert.Equal((ReviewAnswer.Wiki, "Test Map Y"), (written[0].Answer, written[0].Value)); // the proposal is the wiki's value
        Assert.False(session.Accept());
        Assert.Contains("no proposal", session.Said, StringComparison.Ordinal);
        Assert.Single(written);
    }

    [Fact]
    public void Next_quest_moves_on_without_an_answer()
    {
        var written = new List<ReviewAnswer>();
        var session = Session(Run(), written);
        session.NextQuest();
        Assert.Equal("Test Quest B", session.Current!.Name);
        session.NextQuest();
        session.NextQuest();
        Assert.Equal("Test Quest A", session.Current!.Name);
        Assert.Empty(written);
    }

    // ---- the page's own words ----

    private const string Page = """
        {{Infobox quest
        |location        =[[Test Map X|Daytime Test Map X]], [[Test Map Y]]
        }}
        ==Requirements==
        * Must be level 15 to start this quest.

        ==Objectives==
        * Find the [[Test ledger|ledger]] on '''[[Test Map X]]'''<ref>A made-up note.</ref>
        ** (''Optional'') Hand it over [[File:Test_ledger photo.png|thumb|200px|The [[Test ledger|ledger]] on the desk]]
        <!-- [[File:Hidden by a comment.png]] -->

        ==Guide==
        {{Spoiler|[[File:Inside a template.png]]}}
        ===On the way===
        Go through the [https://example.com gate] at night.<br/>Then left.
        <li style="display: inline-block;"><gallery widths="300">
        File:Test place one.jpg|The first place
        test place two.jpg|The second [[Test place|place]]
        File:Test_ledger photo.png|Again
        </gallery>
        {|class="wikitable"
        !Spot!!Note
        |-
        |North||style="color:red" |Locked
        |}
        {|class="wikitable"
        ! colspan="3" |Related Quest Items
        |-
        !Icon!!Item name!!Amount
        |-
        |[[File:Ledger icon.png]]||[[Test ledger]]||1
        |}

        ==Rewards==
        * Something
        """;

    [Fact]
    public void The_item_tables_header_drops_the_icon_column_with_its_rows()
    {
        const string source = """
            {|class="wikitable"
            ! colspan="5" |Related Quest Items
            |-
            !Icon!!Item name!!Amount!!Requirement!!Notes
            |-
            |[[File:Test ledger icon.png]]||[[Test ledger]]||1||Handover item||Behind the desk
            |-
            |[[File:Test marker icon.png]]||[[Test marker]]||1||Required||
            |}
            """;
        Assert.Equal(
            ["Item name · Amount · Requirement · Notes", "Test ledger · 1 · Handover item · Behind the desk", "Test marker · 1 · Required"],
            WikiReadable.ItemRows(source).Select(b => b.Text));
    }

    [Fact]
    public void A_pages_sections_read_as_plain_text_with_numbered_pictures()
    {
        var r = WikiReadable.Read(Page);
        Assert.Equal(
            [(WikiBlockKind.Bullet, "Find the ledger on Test Map X", 1), (WikiBlockKind.Bullet, "(Optional) Hand it over", 2), (WikiBlockKind.Pictures, "", 0)],
            r.Objectives!.Select(b => (b.Kind, b.Text, b.Depth)));
        Assert.Equal(
            [(WikiBlockKind.Heading, "On the way"), (WikiBlockKind.Line, "Go through the gate at night. Then left."), (WikiBlockKind.Pictures, ""),
                (WikiBlockKind.Row, "Spot · Note"), (WikiBlockKind.Row, "North · Locked")],
            r.Guide!.Select(b => (b.Kind, b.Text)));
        Assert.Equal(["Item name · Amount", "Test ledger · 1"], r.Items!.Select(b => b.Text));
        Assert.Equal(
            [(1, "File:Test ledger photo.png", "The ledger on the desk"), (2, "File:Test place one.jpg", "The first place"), (3, "File:Test place two.jpg", "The second place")],
            r.Pictures.Select(p => (p.Number, p.FileTitle, p.Caption)));
        Assert.Equal([2, 3, 1], r.Guide![2].Pictures); // a picture shown twice keeps its first number
        Assert.Equal(["Daytime Test Map X", "Test Map Y"], r.Maps);
        Assert.Equal(15, r.Level);
        Assert.Equal(WikiPicturesKey("File:Test place one.jpg"), WikiReadable.KeyOf("File:Test place one.jpg"));
    }

    // The CLI keeps a picture under the same name the window looks it up by.
    private static string WikiPicturesKey(string title) => Shturmap.Cli.Wiki.WikiPictures.KeyOf(title);

    [Fact]
    public void A_page_without_the_sections_reads_as_none()
    {
        var r = WikiReadable.Read("==Rewards==\n* Something");
        Assert.Null(r.Objectives);
        Assert.Null(r.Guide);
        Assert.Null(r.Items);
        Assert.Empty(r.Pictures);
    }

    [Fact]
    public void The_cli_and_the_window_find_the_same_pictures_in_a_section()
    {
        foreach (var heading in new[] { "Objectives", "Guide" })
        {
            var pictures = new List<WikiPicture>();
            WikiReadable.Blocks(WikiReadable.Section(Page, heading)!, pictures);
            Assert.Equal(Shturmap.Cli.Wiki.WikiText.FileRefs(Shturmap.Cli.Wiki.WikiText.Section(Page, heading)).Order(), pictures.Select(p => p.FileTitle).Order());
        }
    }

    [Fact]
    public void The_made_up_run_reads_as_two_quests_with_a_group_and_its_pictures()
    {
        var place = ReviewDemo.Write(_root);
        Assert.StartsWith(Path.Combine(_root, ReviewDemo.FolderName), place.RunsFolder, StringComparison.Ordinal);
        var session = new ReviewSession(ReviewClaim.ReadRuns(place.RunsFolder), ReviewAnswers.Read(place.AnswersFile), _ => { });
        Assert.Equal(2, session.Quests.Count);
        Assert.Equal(2, session.GroupOf(session.Quests[1].Facts[0])!.Count);
        var page = JsonNode.Parse(File.ReadAllText(place.PageFile(9001, 100001)))!["Content"]!.GetValue<string>();
        var reading = WikiReadable.Read(page);
        Assert.Equal(2, reading.Pictures.Count);
        Assert.All(reading.Pictures, p => Assert.True(File.Exists(Path.Combine(place.Images, WikiReadable.KeyOf(p.FileTitle) + ".png"))));
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], File.ReadAllBytes(Path.Combine(place.Images, WikiReadable.KeyOf(reading.Pictures[0].FileTitle) + ".png"))[..4]);
    }
}
#endif
