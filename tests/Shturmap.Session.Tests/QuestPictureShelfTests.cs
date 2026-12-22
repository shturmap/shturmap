using Shturmap.Data.Wiki;

namespace Shturmap.Session.Tests;

// Which wiki pictures the quest view's details show, and how (docs/QUESTVIEW.md §10, *States*, *Rendering and
// availability*). Made-up files, places and paths.
public class QuestPictureShelfTests
{
    private static QuestPicture Picture(string name, string? place = "zone_a") => new("q1", "o1", place, "Test Alpha", "File:" + name,
        new Uri("https://escapefromtarkov.fandom.com/wiki/File:" + name), "Made-up author", "Test licence", null);

    private static readonly QuestPicture A = Picture("a.png"), B = Picture("b.png"), C = Picture("c.png", "zone_b");

    private static IReadOnlyList<QuestPictureSet> Sets() => [new("q1", "o1", "zone_a", [A, B]), new("q1", "o1", "zone_b", [C])];

    private static Func<QuestPicture, PictureLoad?> Loads(params (QuestPicture Picture, PictureLoad? Load)[] loads) =>
        p => loads.FirstOrDefault(l => l.Picture == p).Load;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void One_file_is_shown_under_each_objective_using_the_same_cached_picture(bool inRaid)
    {
        var first = A with { Place = null };
        var second = first with { Objective = "o2" };
        var sets = QuestWiki.SetsOf([first, second], "q1");
        if (inRaid)
            sets = QuestPictureShelf.Landmarks(sets, new HashSet<string> { "o1", "o2" });
        var shelf = QuestPictureShelf.Plan(sets, _ => new PictureLoad(PictureOutcome.Shown, "shared.png"), offline: false, inRaid);
        Assert.Equal(["o1", "o2"], shelf.Sets.Select(s => s.Set.Objective));
        Assert.All(shelf.Sets, s =>
        {
            var frame = Assert.Single(s.Frames);
            Assert.Equal("shared.png", frame.Path);
            Assert.Equal(s.Set.Objective, frame.Picture.Objective);
        });
    }

    // Two objectives at one place share its pictures: the details show each once, under the first open one that shows it.
    [Fact]
    public void A_picture_several_objectives_share_stands_once_under_the_first_that_shows_it()
    {
        QuestPicture On(string objective, QuestPicture picture) => picture with { Objective = objective, Place = null };
        var sets = new QuestPictureSet[] { new("q1", "o1", null, [On("o1", A), On("o1", B)]), new("q1", "o2", null, [On("o2", A), On("o2", C)]),
            new("q1", QuestWiki.Start, null, [On(QuestWiki.Start, B)]) };
        static List<string> Shown(PictureShelf shelf) => shelf.Sets.Select(s => $"{s.Set.Objective}: "
            + string.Join(' ', s.Frames.Select(f => $"{f.Picture.File["File:".Length..]} {f.Number}/{f.Of}"))).ToList();
        Assert.Equal(["o1: a.png 1/2 b.png 2/2", "o2: c.png 1/1", "start: b.png 1/1"], Shown(QuestPictureShelf.Once(Shelf(sets), ["o1", "o2"])));
        // The first is done, and folded under the other.
        Assert.Equal(["o1: b.png 1/1", "o2: a.png 1/2 c.png 2/2", "start: b.png 1/1"], Shown(QuestPictureShelf.Once(Shelf(sets), ["o2", "o1"])));
        // One without a row takes none from those that have one, and one left with none has no slot.
        Assert.Equal(["o1: a.png 1/2 b.png 2/2", "o2: a.png 1/2 c.png 2/2"], Shown(QuestPictureShelf.Once(Shelf(sets[..2]), ["o2"])));
        Assert.Equal(["o1: a.png 1/2 b.png 2/2"], Shown(QuestPictureShelf.Once(Shelf(sets[0], new("q1", "o2", null, [On("o2", A)])), ["o1", "o2"])));
        // Behind the first's fold of other maps it doesn't show at once: the next has it.
        Assert.Equal(["o1: b.png 1/1", "o2: a.png 1/1"], Shown(QuestPictureShelf.Once(Shelf(new("q1", "o1", null, [On("o1", B)]),
            new("q1", "o1", null, [On("o1", A)]) { Elsewhere = true }, new("q1", "o2", null, [On("o2", A)])), ["o1", "o2"])));
        // The same shelf gives the same frames, so the pane leaves what it shows.
        Assert.Equal(QuestPictureShelf.Once(Shelf(sets), ["o1", "o2"]).Sets.SelectMany(s => s.Frames), QuestPictureShelf.Once(Shelf(sets), ["o1", "o2"]).Sets.SelectMany(s => s.Frames));
    }

    [Fact]
    public void The_credit_names_the_uploader_and_the_licence_where_the_record_carries_one()
    {
        Assert.Equal("Picture: Made-up author, Escape from Tarkov Wiki · Test licence", QuestPictureShelf.Credit(A));
        Assert.Equal("Picture: Made-up author, Escape from Tarkov Wiki", QuestPictureShelf.Credit(A with { Licence = "" }));
    }

    // One line for the quest in place of one under every thumbnail (owner, 2026-12-22): it names every author of the
    // pictures shown, so none loses its credit; the large view has each picture's own.
    [Fact]
    public void A_quests_credit_names_each_author_once_in_the_pictures_order()
    {
        var other = Picture("d.png") with { Uploader = "Another author", Objective = "o2" };
        var shelf = Shelf(new("q1", "o1", "zone_a", [A, B]), new("q1", "o2", null, [other, A with { Objective = "o2" }]));
        var credit = Assert.Single(QuestPictureShelf.Credits(shelf, ["o1", "o2"]));
        Assert.Equal("Pictures: Made-up author, Another author, Escape from Tarkov Wiki · Test\u00A0licence ↗", credit.Line);
        Assert.Equal(QuestWiki.PageUrl("Test Alpha"), credit.Page);
        // The objectives' order as shown decides, and an objective not shown (done, and folded) isn't credited.
        Assert.StartsWith("Pictures: Another author, Made-up author,", QuestPictureShelf.Credits(shelf, ["o2", "o1"])[0].Line, StringComparison.Ordinal);
        Assert.StartsWith("Pictures: Made-up author, Escape", QuestPictureShelf.Credits(shelf, ["o1"])[0].Line, StringComparison.Ordinal);
        Assert.Empty(QuestPictureShelf.Credits(shelf, []));
        Assert.Empty(QuestPictureShelf.Credits(PictureShelf.None, ["o1"]));
    }

    [Fact]
    public void Pictures_under_several_licences_get_a_line_each_and_one_without_names_the_wiki_alone()
    {
        var shelf = Shelf(new QuestPictureSet("q1", "o1", null, [A, B with { Licence = "CC BY-SA 3.0", Uploader = "Another author" }, C with { Licence = "" },
            Picture("e.png") with { Uploader = "A third" }]));
        Assert.Equal(["Pictures: Made-up author, A third, Escape from Tarkov Wiki · Test\u00A0licence ↗",
            "Pictures: Another author, Escape from Tarkov Wiki · CC\u00A0BY-\u2060SA\u00A03.0 ↗", "Pictures: Made-up author, Escape from Tarkov Wiki ↗"],
            QuestPictureShelf.Credits(shelf, ["o1"]).Select(c => c.Line));
    }

    // Every picture that can be shown, in the pane or large, has its author named: one without is on neither.
    [Fact]
    public void No_picture_without_a_named_author_is_shown()
    {
        var shelf = Shelf(new QuestPictureSet("q1", "o1", null, [A, B with { Uploader = " " }]));
        Assert.Equal([A], shelf.Sets.SelectMany(s => s.Frames).Select(f => f.Picture));
        Assert.Equal([A], QuestPictureShelf.Board(shelf, ["o1"]).Frames.Select(f => f.Picture));
        Assert.Empty(Shelf(new QuestPictureSet("q1", "o1", null, [B with { Uploader = "" }])).Sets);
        // And whatever is shown is credited, loading or failed too.
        var all = QuestPictureShelf.Plan(Sets(), Loads((A, new(PictureOutcome.Failed))), offline: false, inRaid: false);
        var line = Assert.Single(QuestPictureShelf.Credits(all, ["o1"])).Line;
        Assert.All(all.Sets.SelectMany(s => s.Frames), f => Assert.Contains(f.Picture.Uploader, line, StringComparison.Ordinal));
    }

    private static PictureShelf Shelf(params QuestPictureSet[] sets) =>
        QuestPictureShelf.Plan(sets, _ => new PictureLoad(PictureOutcome.Shown, "x.png"), offline: false, inRaid: false);

    [Fact]
    public void The_licence_in_a_credit_never_breaks_inside_its_name()
    {
        // No-break spaces, and a word joiner after the hyphen: the line breaks before "CC" or not at all.
        Assert.EndsWith(" · CC BY-⁠SA 3.0", QuestPictureShelf.Credit(A with { Licence = "CC BY-SA 3.0" }), StringComparison.Ordinal);
    }

    [Fact]
    public void Online_a_pending_picture_loads_and_a_failed_one_fails()
    {
        var shelf = QuestPictureShelf.Plan(Sets(), Loads((A, new(PictureOutcome.Shown, "a.png")), (B, new(PictureOutcome.Failed)),
            (C, new(PictureOutcome.Offline))), offline: false, inRaid: false);
        Assert.Null(shelf.OfflineLine);
        Assert.Equal([PictureFrameState.Picture, PictureFrameState.Failed], shelf.Sets[0].Frames.Select(f => f.State));
        Assert.Equal("a.png", shelf.Sets[0].Frames[0].Path);
        Assert.Equal(PictureFrameState.Failed, Assert.Single(shelf.Sets[1].Frames).State);
        Assert.Equal(PictureFrameState.Loading,
            QuestPictureShelf.Plan(Sets(), Loads(), offline: false, inRaid: false).Sets[0].Frames[0].State);
    }

    [Fact]
    public void Offline_only_kept_pictures_show_numbered_within_their_set()
    {
        var shelf = QuestPictureShelf.Plan(Sets(), Loads((B, new(PictureOutcome.Shown, "b.png"))), offline: true, inRaid: false);
        var frame = Assert.Single(Assert.Single(shelf.Sets).Frames);
        Assert.Equal((B, 1, 1), (frame.Picture, frame.Number, frame.Of));
        Assert.Null(shelf.OfflineLine);
    }

    [Fact]
    public void Offline_with_nothing_kept_one_line_stands_in_place_of_the_frames()
    {
        var shelf = QuestPictureShelf.Plan(Sets(), Loads((A, new(PictureOutcome.Offline))), offline: true, inRaid: false);
        Assert.Empty(shelf.Sets);
        Assert.Equal("Pictures need the internet; everything else here works without them.", shelf.OfflineLine);
        Assert.Equal("No pictures: they were fetched before the raid only where there was a connection.",
            QuestPictureShelf.Plan(Sets(), Loads(), offline: true, inRaid: true).OfflineLine);
    }

    [Fact]
    public void A_quest_without_pictures_shows_neither_frames_nor_a_line() =>
        Assert.Equal(PictureShelf.None, QuestPictureShelf.Plan([], Loads(), offline: true, inRaid: true));

    [Fact]
    public void The_larger_views_context_leaves_out_a_place_without_a_name()
    {
        Assert.Equal("Find the thing · Grey Harbour · Pier", QuestPictureShelf.Context("Find the thing", "Grey Harbour", "Pier"));
        Assert.Equal("Find the thing · Grey Harbour", QuestPictureShelf.Context("Find the thing", "Grey Harbour", null));
    }

    [Fact]
    public void The_raid_landmarks_are_the_open_objectives_sets_one_per_place()
    {
        var d = Picture("d.png") with { Objective = "o2" };
        var e = Picture("e.png", null) with { Objective = "o3" };
        IReadOnlyList<QuestPictureSet> sets =
        [
            new("q1", "o1", "zone_a", [A, B]), new("q1", "o2", "zone_a", [d]), new("q1", "o1", "zone_b", [C]), new("q1", "o3", null, [e]),
            new("q1", "o4", "zone_c", [Picture("f.png", "zone_c")]),
        ];
        var landmarks = QuestPictureShelf.Landmarks(sets, new HashSet<string> { "o1", "o2", "o3" });
        // zone_a once (o1's set, the first), zone_b, and o3's set without a place; o4 isn't open.
        Assert.Equal([("o1", "zone_a"), ("o1", "zone_b"), ("o3", (string?)null)], landmarks.Select(s => (s.Objective, s.Place)));
        Assert.Empty(QuestPictureShelf.Landmarks(sets, new HashSet<string>()));
    }

    [Fact]
    public void The_larger_views_line_leaves_out_what_it_lacks_with_its_separator()
    {
        Assert.Equal("Find the folder · Test Map · the cellar", QuestPictureShelf.Context("Find the folder", "Test Map", "the cellar"));
        Assert.Equal("Find the folder · Test Map", QuestPictureShelf.Context("Find the folder", "Test Map", null));
        Assert.Equal("Find the folder on Test Map", QuestPictureShelf.Context("Find the folder on Test Map", "", null));
    }

    [Fact]
    public void The_middle_shows_every_picture_in_objective_order_a_file_once_numbered_across_the_quest()
    {
        // o2 comes first in the quest; o1's two sets keep their order; o3 shows a.png again, which stands once.
        var d = Picture("d.png") with { Objective = "o2" };
        var sets = new List<QuestPictureSet>
        {
            new("q1", "o1", "zone_a", [A, B]), new("q1", "o1", "zone_b", [C]), new("q1", "o2", "zone_a", [d]),
            new("q1", "o3", null, [A with { Objective = "o3" }]),
        };
        var shelf = QuestPictureShelf.Plan(sets, Loads((B, new(PictureOutcome.Failed))), offline: false, inRaid: false);

        var board = QuestPictureShelf.Board(shelf, ["o2", "o1", "o3"]);

        Assert.Equal(["d.png", "a.png", "b.png", "c.png"], board.Frames.Select(f => f.Picture.File["File:".Length..]));
        Assert.Equal([1, 2, 3, 4], board.Frames.Select(f => f.Number));
        Assert.All(board.Frames, f => Assert.Equal(4, f.Of));
        Assert.Equal(PictureFrameState.Failed, board.Frames[2].State);
        Assert.Null(board.OfflineLine);
    }

    [Fact]
    public void Offline_with_nothing_kept_the_middle_shows_the_line_once()
    {
        var shelf = QuestPictureShelf.Plan(Sets(), Loads(), offline: true, inRaid: true);

        var board = QuestPictureShelf.Board(shelf, ["o1"]);

        Assert.Empty(board.Frames);
        Assert.Equal(SessionTexts.QuestViewPicturesOfflineInRaid, board.OfflineLine);
    }

}
