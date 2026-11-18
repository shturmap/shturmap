#if DEVTOOLS
using System.Text.Json.Nodes;
using Shturmap.App.Dev.Review;
using Shturmap.Core;
using Shturmap.Core.Maps;
using Shturmap.Data.TarkovDev;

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
        // The browser view loads them from the replay's made-up host, which only the demo's sources allow, and keeps its
        // own data in the data folder's wiki-check\browser, not in the demo's folder written anew.
        var sources = reading.Pictures.Select(p => ReviewPictures.Read(p, place.Images)).ToList();
        Assert.All(sources, p => Assert.StartsWith(ReviewPictures.DemoImages, p.ThumbUrl, StringComparison.Ordinal));
        Assert.All(sources, p => Assert.True(ReviewPictures.Allowed(p.ThumbUrl, ReviewPictures.Sources(demo: true))));
        Assert.All(sources, p => Assert.False(ReviewPictures.Allowed(p.ThumbUrl, ReviewPictures.Sources(demo: false))));
        Assert.Equal("made up · Shturmap's replay", sources[0].Credit);
        Assert.Equal(Path.Combine(_root, "wiki-check", "browser"), place.BrowserFolder);
    }

    // ---- the pictures' page in the browser view ----

    private const string WikiThumb = "https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/images/1/11/Test_one.jpg/revision/latest/scale-to-width-down/640?cb=1&x=2";

    private static ReviewPictureSource Hostile(int n, string? thumb = WikiThumb) => new(n, "File:Test one.jpg",
        "A <script>alert(1)</script> \"quoted\" 'single' </img><img src=x onerror=alert(2)>", thumb, "CC <b>BY</b>", "\"><script>bad()</script>", null);

    [Fact]
    public void The_strip_escapes_every_caption_author_and_licence_and_runs_only_its_own_script()
    {
        var html = ReviewPictures.Strip([Hostile(1)], ReviewPictures.Sources(demo: false), "TESTNONCE");
        Assert.DoesNotContain("<script>alert", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>bad", html, StringComparison.Ordinal);
        Assert.DoesNotContain("</img><img", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>BY", html, StringComparison.Ordinal);
        Assert.Contains("A &lt;script&gt;alert(1)&lt;/script&gt; &quot;quoted&quot; &#39;single&#39; &lt;/img&gt;&lt;img src=x onerror=alert(2)&gt;", html, StringComparison.Ordinal);
        Assert.Contains("CC &lt;b&gt;BY&lt;/b&gt; &#183; &quot;&gt;&lt;script&gt;bad()&lt;/script&gt;", html, StringComparison.Ordinal);
        // The picture's address is an attribute, its & escaped; the only scripts are the page's own, with the nonce.
        Assert.Contains("src=\"https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/images/1/11/Test_one.jpg/revision/latest/scale-to-width-down/640?cb=1&amp;x=2\"", html, StringComparison.Ordinal);
        Assert.Equal(1, Count(html, "<script"));
        Assert.Contains("<script nonce=\"TESTNONCE\">", html, StringComparison.Ordinal);
        Assert.Equal(1, Count(html, "<img "));
    }

    [Fact]
    public void The_pages_policy_allows_pictures_from_the_wikis_folder_and_its_own_nonce_only()
    {
        var csp = ReviewPictures.Csp(ReviewPictures.Sources(demo: false), "N1");
        Assert.Equal("default-src 'none'; img-src https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/; style-src 'nonce-N1'; script-src 'nonce-N1'; "
                     + "base-uri 'none'; form-action 'none'; frame-src 'none'; connect-src 'none'", csp);
        Assert.Contains("img-src https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/ https://review-demo.example/;",
            ReviewPictures.Csp(ReviewPictures.Sources(demo: true), "N1"), StringComparison.Ordinal);
        var html = ReviewPictures.Strip([Hostile(1)], ReviewPictures.Sources(demo: false), "N1");
        Assert.Contains("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src &#39;none&#39;; img-src https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/;", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(WikiThumb, true)]
    [InlineData("https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/../another_wiki/x.png", false)] // ".." out of the folder
    [InlineData("https://static.wikia.nocookie.net/another_wiki/images/x.png", false)]
    [InlineData("http://static.wikia.nocookie.net/escapefromtarkov_gamepedia/images/x.png", false)]
    [InlineData("https://static.wikia.nocookie.net.example.com/escapefromtarkov_gamepedia/x.png", false)]
    [InlineData("https://user@static.wikia.nocookie.net/escapefromtarkov_gamepedia/x.png", false)]
    [InlineData("https://static.wikia.nocookie.net:8443/escapefromtarkov_gamepedia/x.png", false)]
    [InlineData("https://review-demo.example/x.png", false)] // the replay's host, outside a demo
    [InlineData("javascript:alert(1)", false)]
    [InlineData("", false)]
    public void A_picture_is_shown_only_from_the_wikis_picture_folder(string address, bool allowed) =>
        Assert.Equal(allowed, ReviewPictures.Allowed(address, ReviewPictures.Sources(demo: false)));

    [Fact]
    public void A_picture_with_its_thumbnail_on_another_host_or_no_sidecar_is_left_out_and_the_page_says_so()
    {
        var html = ReviewPictures.Strip([Hostile(1, "https://example.com/elsewhere.jpg"), Hostile(2, null), Hostile(3)],
            ReviewPictures.Sources(demo: false), "N");
        Assert.DoesNotContain("example.com", html, StringComparison.Ordinal);
        Assert.Contains("Left out: its address isn't in the wiki's picture folder.", html, StringComparison.Ordinal);
        Assert.Contains("Not listed: run the wiki-check for this trader.", html, StringComparison.Ordinal);
        Assert.Equal(1, Count(html, "<img "));
        Assert.Equal(3, Count(html, "<figure "));
    }

    [Fact]
    public void The_large_page_shows_the_one_picture_and_nothing_of_another_host()
    {
        var html = ReviewPictures.Large(Hostile(2), ReviewPictures.Sources(demo: false), "N");
        Assert.Contains("<img data-n=\"2\" src=\"https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/", html, StringComparison.Ordinal);
        Assert.Equal(1, Count(html, "<img "));
        Assert.Contains("<body class=\"big\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>alert", html, StringComparison.Ordinal);
        var other = ReviewPictures.Large(Hostile(2, "https://example.com/x.jpg"), ReviewPictures.Sources(demo: false), "N");
        Assert.Equal(0, Count(other, "<img "));
        Assert.DoesNotContain("example.com", other, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("data:text/html;charset=utf-8;base64,PGh0bWw+", true, null, false, true)] // the window's own page, while it navigates there
    [InlineData("about:blank", true, null, false, true)]
    [InlineData("data:text/html;charset=utf-8;base64,PGh0bWw+", false, null, false, false)] // not asked for by the window
    [InlineData(WikiThumb, false, null, false, false)] // a thumbnail outside a check
    [InlineData(WikiThumb, false, WikiThumb, false, true)] // the check, top level
    [InlineData("https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/images/1/11/Test_one.jpg/revision/latest/scale-to-width-down/640?__cf_chl_rt_tk=t", false, WikiThumb, false, true)]
    [InlineData("https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/images/2/22/Other.jpg", false, WikiThumb, false, false)] // another picture
    [InlineData("https://escapefromtarkov.fandom.com/wiki/Test", true, WikiThumb, false, false)] // the wiki page around it
    [InlineData("https://challenges.cloudflare.com/cdn-cgi/challenge-platform/x", false, WikiThumb, true, true)] // the check's frame
    [InlineData("https://static.wikia.nocookie.net/cdn-cgi/challenge-platform/x", false, WikiThumb, true, true)]
    [InlineData("https://challenges.cloudflare.com/cdn-cgi/challenge-platform/x", false, null, true, false)] // a frame outside a check
    [InlineData("https://challenges.cloudflare.com/x", false, WikiThumb, false, false)] // Cloudflare's host top level
    [InlineData("https://example.com/", false, WikiThumb, true, false)]
    [InlineData("data:text/html;base64,PGh0bWw+", true, null, true, false)] // a frame is never the window's own page
    [InlineData(null, true, WikiThumb, false, false)]
    public void The_navigation_guard_lets_the_windows_page_and_the_checks_picture_through_and_cancels_the_rest(string? address, bool ownPending,
        string? checking, bool frame, bool allowed) =>
        Assert.Equal(allowed, ReviewPictures.MayNavigate(address, ownPending, checking, frame));

    [Theory]
    [InlineData("""{"key":"g"}""", "key", "g", 0)]
    [InlineData("""{"key":"shift-down"}""", "key", "shift-down", 0)]
    [InlineData("""{"key":"esc"}""", "key", "esc", 0)]
    [InlineData("""{"failed":2}""", "failed", null, 2)]
    [InlineData("""{"show":1}""", "show", null, 1)]
    [InlineData("""{"key":"q"}""", null, null, 0)] // no window key
    [InlineData("""{"key":1}""", null, null, 0)] // a number, not the key's word
    [InlineData("""{"failed":4}""", null, null, 0)] // no such picture
    [InlineData("""{"failed":0}""", null, null, 0)]
    [InlineData("""{"failed":1.5}""", null, null, 0)]
    [InlineData("""{"failed":"1"}""", null, null, 0)]
    [InlineData("""{"show":1,"key":"g"}""", null, null, 0)] // two at once
    [InlineData("""{"open":"https://example.com"}""", null, null, 0)]
    [InlineData("""{"key":{"k":"g"}}""", null, null, 0)]
    [InlineData("""["key","g"]""", null, null, 0)]
    [InlineData("\"g\"", null, null, 0)]
    [InlineData("not json", null, null, 0)]
    [InlineData("{}", null, null, 0)]
    public void The_pages_messages_are_taken_only_in_the_shapes_it_sends(string json, string? kind, string? key, int number)
    {
        var m = ReviewPictures.Message(json, pictures: 3);
        Assert.Equal(kind, m?.Kind);
        Assert.Equal(key, m?.Key);
        Assert.Equal(number, m?.Number ?? 0);
    }

    // ---- the card's map: the quest's objective places, and the developer's corrections ----

    // A made-up quest on a made-up map: a mark with one zone (listed twice, once per map variant), a find with two possible
    // spots on two maps, a hand-over with no place; the map "test-map" has two ids drawn alike.
    private static ApiTask PlacesTask() => new("q1", "Test Quest A", null, null, "map-a", 10, false, false, null, null, null, false, null,
    [
        new ApiObjective("o1", "mark", "Mark the test crate", false, ["map-a"],
            [new ApiZone("z1", "Crate", "map-a", new ApiPosition(10, 2, 20), [new(9, 2, 19), new(11, 2, 19), new(11, 2, 21)], null, null),
             new ApiZone("z1", "Crate", "map-a2", new ApiPosition(10, 2, 20.2), null, null, null)], null, null, null, null, null, null, null, false),
        new ApiObjective("o2", "findQuestItem", "Find the test folder", false, [],
            [], [new ApiPossibleLocation("map-a", [new(50, 0, 60)]), new ApiPossibleLocation("map-b", [new(-5, 1, -5)])], 1, null, null, null, null, null, false),
        new ApiObjective("o3", "giveQuestItem", "Hand over the test folder", false, [], null, null, 1, null, null, null, null, null, false),
    ], null);

    private static string? MapKeyOf(string id) => id switch { "map-a" or "map-a2" => "test-map", "map-b" => "other-map", _ => null };

    [Fact]
    public void A_quests_objectives_bring_their_places_zones_first_each_counted_once_and_keyed_for_the_answers()
    {
        var objectives = ReviewPlaces.Of(PlacesTask(), MapKeyOf);
        Assert.Equal(["o1", "o2", "o3"], objectives.Select(o => o.Id));
        var crate = Assert.Single(objectives[0].Places); // the zone's second listing is the map variant's
        Assert.Equal(("o1/z1", "z1", "test-map", 1, false), (crate.Key, crate.ZoneId, crate.MapKey, crate.Number, crate.Possible));
        Assert.Equal(3, crate.Outline!.Count);
        Assert.Equal(["o2/spot:1", "o2/spot:2"], objectives[1].Places.Select(p => p.Key));
        Assert.All(objectives[1].Places, p => Assert.True(p.Possible)); // two spots: "maybe here"
        Assert.Empty(objectives[2].Places);
        Assert.Equal(["map-a"], objectives[2].MapIds); // no map of its own: the quest's
        Assert.Equal(["test-map", "other-map"], ReviewPlaces.MapKeys(objectives, MapKeyOf));
        Assert.True(ReviewPlaces.HasPlaces(objectives));
        Assert.False(ReviewPlaces.HasPlaces(ReviewPlaces.Of(PlacesTask() with { Objectives = [PlacesTask().Objectives![2]] }, MapKeyOf)));
    }

    private static ReviewAnswer PlaceAnswer(ReviewObjective o, ObjectivePlace? place, string answer, WorldPoint? to, int second, string fingerprint = "f0") =>
        ReviewPlaces.Answer("q1", "Test Quest A", answer, o, place, place?.MapId ?? "map-a", "test-map", "ground", to, place is null ? "none" : "old",
            new DateTimeOffset(2026, 1, 1, 12, 0, second, TimeSpan.Zero), fingerprint, new JsonObject { ["name"] = "pve_tasks.json" });

    [Fact]
    public void Place_answers_fold_newest_first_keep_both_positions_and_undo_like_any_other()
    {
        var written = new List<ReviewAnswer>();
        var session = Session(Run(), written);
        var objectives = ReviewPlaces.Of(PlacesTask(), MapKeyOf);
        var (crate, folder) = (objectives[0].Places[0], objectives[1].Places[0]);
        session.AnswerPlace(PlaceAnswer(objectives[0], crate, ReviewPlaces.Moved, new WorldPoint(12, 2, 25), 1));
        session.AnswerPlace(PlaceAnswer(objectives[0], crate, ReviewPlaces.Moved, new WorldPoint(13, 2, 26), 2)); // newest wins
        session.AnswerPlace(PlaceAnswer(objectives[1], folder, ReviewPlaces.Wrong, null, 3));
        session.AnswerPlace(PlaceAnswer(objectives[2], null, ReviewPlaces.Added, new WorldPoint(30, 0, 30), 4));
        var shown = ReviewPlaces.Shown(objectives, session.PlaceAnswers("q1"), "test-map", "f0");
        Assert.Equal([PlaceState.Moved, PlaceState.Wrong, PlaceState.Added], shown.Select(p => p.State));
        Assert.Equal((new WorldPoint(13, 2, 26), new WorldPoint(10, 2, 20)), (shown[0].Position, shown[0].Old!.Value));
        Assert.Equal(new WorldPoint(50, 0, 60), shown[1].Position); // wrong: drawn where it was
        Assert.Null(shown[2].Old);
        Assert.Equal("o3/added", shown[2].Key);
        Assert.All(shown, p => Assert.False(p.Changed));
        // The claims' answers are untouched: no fact is decided by a place.
        Assert.Equal(0, session.DecidedFacts);
        session.Undo(); // the added place
        session.Undo(); // the wrong one
        shown = ReviewPlaces.Shown(objectives, session.PlaceAnswers("q1"), "test-map", "f0");
        Assert.Equal([PlaceState.Moved, PlaceState.AsGiven], shown.Select(p => p.State));
        session.Undo();
        Assert.Equal(new WorldPoint(12, 2, 25), ReviewPlaces.Shown(objectives, session.PlaceAnswers("q1"), "test-map", "f0")[0].Position);
        // Each answer a line with the place, the old and the new position and where the height came from, read back as written.
        var line = written[0].ToLine();
        var node = JsonNode.Parse(line)!;
        Assert.Equal(("objective place", "moved", "o1", "Mark the test crate", "z1", "map-a", "ground", "old"),
            (node["factKind"]!.GetValue<string>(), node["answer"]!.GetValue<string>(), node["place"]!["objectiveId"]!.GetValue<string>(),
                node["place"]!["objectiveText"]!.GetValue<string>(), node["place"]!["zoneId"]!.GetValue<string>(), node["place"]!["map"]!.GetValue<string>(),
                node["place"]!["floor"]!.GetValue<string>(), node["place"]!["height"]!.GetValue<string>()));
        Assert.Equal(10, node["place"]!["old"]!["x"]!.GetValue<double>());
        Assert.Equal(25, node["place"]!["new"]!["z"]!.GetValue<double>());
        Assert.Equal("f0", node["tarkovDevQuestFingerprint"]!.GetValue<string>());
        var back = ReviewAnswer.Parse(line)!;
        Assert.Equal(written[0].Key, back.Key);
        Assert.Equal(written[0].Place, back.Place);
        Assert.Null(written[2].Place!.New);
    }

    [Fact]
    public void A_place_answer_given_against_another_quest_record_is_changed_since()
    {
        var written = new List<ReviewAnswer>();
        var session = Session(Run(), written);
        var objectives = ReviewPlaces.Of(PlacesTask(), MapKeyOf);
        session.AnswerPlace(PlaceAnswer(objectives[0], objectives[0].Places[0], ReviewPlaces.Moved, new WorldPoint(12, 2, 25), 1, fingerprint: "f0"));
        Assert.False(ReviewPlaces.Shown(objectives, session.PlaceAnswers("q1"), "test-map", "f0")[0].Changed);
        var now = ReviewPlaces.Shown(objectives, session.PlaceAnswers("q1"), "test-map", "f1");
        Assert.True(now[0].Changed);
        Assert.False(now[1].Changed); // no answer, nothing changed
    }

    [Theory]
    [InlineData(0, 1, 0, 1, 0)] // → on an unrotated map: east, +x
    [InlineData(0, 0, 1, 0, 1)] // ↑: north, +z (the map's y grows down)
    [InlineData(90, 1, 0, 0, -1)] // turned a quarter: → moves along −z
    [InlineData(90, 0, 10, 10, 0)] // Shift+↑ 10 m: along +x
    [InlineData(180, 1, 0, -1, 0)]
    public void A_nudge_moves_metres_as_the_map_is_drawn_whatever_its_rotation(double rotation, double right, double up, double dx, double dz)
    {
        var map = new MapDefinition { Key = "test-map", Transform = [0.5, 100, 0.25, 100], CoordinateRotation = rotation, Bounds = new WorldBox(-500, -500, 500, 500), SvgPath = "test.svg" };
        var at = new WorldPoint(10, 3, 20);
        var to = ReviewPlaces.Nudge(MapProjection.For(map), at, right, up);
        Assert.Equal(at.X + dx, to.X, 6);
        Assert.Equal(at.Z + dz, to.Z, 6);
        Assert.Equal(3, to.Y); // the height kept
        Assert.Equal(Math.Abs(right) + Math.Abs(up), at.HorizontalDistanceTo(to), 6); // metres in the world, though the drawing's axes differ
    }

    [Fact]
    public void A_place_moved_keeps_the_old_height_an_added_one_takes_the_floors_or_says_none()
    {
        var floor = new MapLayer("Second floor", null, null, false, [new LayerExtent(new HeightRange(4, 8), [new WorldBox(0, 0, 10, 10)])]);
        Assert.Equal((2.5, "old"), ReviewPlaces.HeightFor(new WorldPoint(1, 2.5, 1), floor, new WorldPoint(5, 0, 5)));
        Assert.Equal((5.0, "floor"), ReviewPlaces.HeightFor(null, floor, new WorldPoint(5, 0, 5)));
        Assert.Equal((0.0, "none"), ReviewPlaces.HeightFor(null, floor, new WorldPoint(50, 0, 50))); // outside the floor's boxes
        Assert.Equal((0.0, "none"), ReviewPlaces.HeightFor(null, null, new WorldPoint(5, 0, 5)));
    }

    [Fact]
    public void The_filter_quests_with_places_keeps_the_queues_quests_that_have_places_with_all_their_open_facts()
    {
        var session = new ReviewSession(Run(), [], _ => { }, hasPlaces: q => q is "q1" or "q3");
        Assert.Equal(ReviewSession.WithPlaces, session.Kinds[^1]);
        session.Filter(null, ReviewSession.WithPlaces);
        Assert.Equal(["Test Quest A", "Test Quest C"], session.Quests.Select(q => q.Name));
        Assert.Equal(2, session.Quests[0].Facts.Count); // its open facts, of every kind
        session.Filter("Prapor", ReviewSession.WithPlaces);
        Assert.Equal("Test Quest A", Assert.Single(session.Quests).Name);
        Assert.DoesNotContain(ReviewSession.WithPlaces, new ReviewSession(Run(), [], _ => { }).Kinds); // no map data: no such filter
    }

    private static int Count(string text, string part)
    {
        var n = 0;
        for (var i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + part.Length, StringComparison.Ordinal))
            n++;
        return n;
    }
}
#endif
