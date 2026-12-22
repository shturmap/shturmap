using System.Text.Json;
using Shturmap.Core.Quests;
using Shturmap.Game.Screenshots;
using SkiaSharp;

namespace Shturmap.Game.Tests;

public sealed class StoryChapterReaderTests
{
    private static readonly DateTimeOffset At = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    internal static PictureOcrLine Line(string text, double x, double y, double w = 500, double h = 24) => new(text, x, y, w, h);
    internal static List<PictureOcrLine> Lines(string state = "ACTIVE") =>
    [
        Line("TASKS", 1510, 24, 90), Line("STORY", 80, 80, 100), Line("CHAPTER", 230, 194, 110),
        Line("Test Journey", 230, 226, 300, 40), Line(state, 1560, 220, 95), Line("Main objectives", 210, 495, 180),
        Line("Locate the copper antenna on Test Coast", 297, 535),
    ];

    private static StoryChapterCandidate Chapter(params StoryPartCandidate[] parts) => new("test-chapter", "Test Journey", parts);
    private static StoryPartCandidate Part(string id, string text, params string[] needs) =>
        new(id, [new StoryObjectiveCandidate("test-objective-" + id, "visit", text, [], [], false)], needs);
    private static StoryChapterReading Read(List<PictureOcrLine> lines, params StoryPartCandidate[] parts) =>
        StoryChapterReader.Read(new PictureOcr(2560, 1440, lines), [Chapter(parts)], _ => false, At)!;

    [Fact]
    public void The_boxes_stand_by_the_heading_word_when_a_mark_before_it_is_read_as_a_letter()
    {
        // The game's green triangle before "Main objectives", read by Windows as "a": the line starts 26 px further left,
        // the boxes don't move.
        var lines = Lines();
        lines[5] = Line("a Main objectives", 184, 495, 206) with
        {
            Words = [new PictureOcrWord("a", 184, 497, 14, 18), new PictureOcrWord("Main", 210, 495, 55, 23), new PictureOcrWord("objectives", 271, 495, 119, 23)],
        };
        var read = StoryChapterReader.Read(new PictureOcr(2560, 1440, lines), [Chapter(Part("one", "Locate the copper antenna on Test Coast"))],
            box => Math.Abs(box.Left - (210 + 47)) <= 6 ? false : null, At)!;
        Assert.Null(read.Failure);
        Assert.Equal([1], read.CurrentParts);
    }

    [Fact]
    public void Matching_uses_ids_and_unlocks_despite_old_numbers_and_an_external_root()
    {
        var side = Part("side", "Locate the iron mast", "hidden-tour");
        var one = Part("one", "Locate the brass receiver");
        var two = Part("two", "Locate the copper antenna on Test Coast", "one");
        var read = Read(Lines(), side, two, one);
        Assert.Null(read.Failure);
        Assert.Equal([2], read.CurrentParts);
        Assert.Equal(StoryPartState.Active, read.PartStates["two"]);
        Assert.Equal(StoryPartState.Done, read.PartStates["one"]);
        Assert.Equal(StoryPartState.NotStarted, read.PartStates["side"]);
        var sideLines = Lines();
        sideLines[^1] = sideLines[^1] with { Text = "Locate the iron mast" };
        var sideRead = Read(sideLines, side, two, one);
        Assert.Equal([3], sideRead.CurrentParts);
        Assert.Equal(StoryPartState.NotStarted, sideRead.PartStates["one"]);
        Assert.Equal(StoryPartState.NotStarted, sideRead.PartStates["two"]);
        Assert.Equal(StoryPartState.Active, sideRead.PartStates["side"]);
    }

    [Fact]
    public void Unlinked_current_parts_keep_the_main_chains_earlier_ids_done_after_numbering_changes()
    {
        var read = Read(Lines(), Part("side", "Locate the iron mast", "hidden-tour"),
            Part("one", "Locate the brass receiver"), Part("two", "Locate the silver dish", "one"),
            Part("current", "Locate the copper antenna on Test Coast"));
        Assert.Equal([3], read.CurrentParts);
        Assert.Equal(StoryPartState.Done, read.PartStates["one"]);
        Assert.Equal(StoryPartState.Done, read.PartStates["two"]);
        Assert.Equal(StoryPartState.Active, read.PartStates["current"]);
        Assert.Equal(StoryPartState.NotStarted, read.PartStates["side"]);
    }

    [Fact]
    public void Started_or_completed_links_infer_predecessors_by_id_and_preserve_visible_states()
    {
        var one = Part("one", "Locate the brass receiver");
        var two = Part("two", "Locate the silver dish") with { Needs = ["one"] };
        var three = Part("three", "Locate the copper antenna on Test Coast") with { Needs = ["two"] };
        var read = Read(Lines(), three, two, one);
        Assert.Equal([3], read.CurrentParts);
        Assert.Equal(StoryPartState.Done, read.PartStates["one"]);
        Assert.Equal(StoryPartState.Done, read.PartStates["two"]);
        Assert.Equal(StoryPartState.Active, read.PartStates["three"]);
    }

    [Theory]
    [InlineData(true, true, StoryPartState.Done)]
    [InlineData(false, true, StoryPartState.Active)]
    [InlineData(true, false, StoryPartState.Active)]
    public void A_ticked_part_with_an_unseen_condition_is_done_only_where_a_visible_part_needs_it_completed(bool ticked, bool needed, StoryPartState expected)
    {
        var one = Part("one", "Locate the brass receiver");
        one = one with { Objectives = [.. one.Objectives, new StoryObjectiveCandidate("hidden", "condition", "", [], [], false)] };
        var two = needed ? Part("two", "Locate the copper antenna on Test Coast", "one") : Part("two", "Locate the copper antenna on Test Coast");
        List<PictureOcrLine> lines = [.. Lines(), Line("Locate the brass receiver", 297, 600)];
        var read = StoryChapterReader.Read(new PictureOcr(2560, 1440, lines), [Chapter(one, two)], box => box.Top > 580 && ticked, At)!;
        Assert.Equal([1, 2], read.CurrentParts);
        Assert.Equal(expected, read.PartStates["one"]);
        Assert.Equal(StoryPartState.Active, read.PartStates["two"]);
    }

    [Fact]
    public void An_earlier_parallel_sibling_is_probably_started_instead_of_done()
    {
        var sibling = Part("sibling", "Locate the silver dish") with
        {
            Needs = ["one"], Requirements = [new("one", ["active", "complete"])],
        };
        var current = Part("current", "Locate the copper antenna on Test Coast") with { Needs = ["one"] };
        var read = Read(Lines(), Part("one", "Locate the brass receiver"), sibling, current);
        Assert.Equal([3], read.CurrentParts);
        Assert.Equal(StoryPartState.Done, read.PartStates["one"]);
        Assert.Equal(StoryPartState.ProbablyStarted, read.PartStates["sibling"]);
        Assert.Equal(StoryPartState.Active, read.PartStates["current"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Only_offscreen_parts_whose_requirements_the_reading_meets_are_probably_started(bool ticked)
    {
        var one = Part("one", "Locate the brass receiver");
        var current = Part("current", "Locate the copper antenna on Test Coast", "one");
        var parallel = Part("parallel", "Locate the silver dish") with
        {
            Needs = ["current"], Requirements = [new("current", ["active", "complete"])],
        };
        var both = Part("both", "Locate the iron mast", "one") with
        {
            Needs = ["one", "current"], Requirements = [new("one", ["complete"]), new("current", ["active", "complete"])],
        };
        var after = Part("after", "Locate the quartz marker", "current");
        var blocked = Part("blocked", "Locate the nickel barrel", "current", "unseen");
        var unseen = Part("unseen", "Locate the amber flag", "hidden-tour");
        var failed = Part("failed", "Locate the cobalt panel") with
        {
            Needs = ["current"], Requirements = [new("current", ["failed"])],
        };
        var next = Part("next", "Locate the bronze pole", "parallel");
        var read = StoryChapterReader.Read(new PictureOcr(2560, 1440, Lines()),
            [Chapter(one, current, parallel, both, after, blocked, unseen, failed, next)], _ => ticked, At)!;
        Assert.Null(read.Failure);
        Assert.Equal(StoryPartState.Done, read.PartStates["one"]);
        Assert.Equal(ticked ? StoryPartState.Done : StoryPartState.Active, read.PartStates["current"]);
        Assert.Equal(StoryPartState.ProbablyStarted, read.PartStates["parallel"]);
        Assert.Equal(StoryPartState.ProbablyStarted, read.PartStates["both"]);
        Assert.Equal(ticked ? StoryPartState.ProbablyStarted : StoryPartState.NotStarted, read.PartStates["after"]);
        foreach (var id in new[] { "blocked", "unseen", "failed", "next" })
            Assert.Equal(StoryPartState.NotStarted, read.PartStates[id]);
    }

    [Fact]
    public void Only_a_successful_current_part_match_exposes_its_objective_words()
    {
        var read = Read(Lines(), Part("one", "Locate the copper antenna on Test Coast"));
        Assert.Equal("Locate the copper antenna on Test Coast", read.ObjectiveWords["test-objective-one"]);
        var failed = Read(Lines(), Part("one", "Locate the copper antenna on Test Coast"), Part("two", "Locate the copper antenna on Test Coast"));
        Assert.Empty(failed.ObjectiveWords);
    }

    [Theory]
    [InlineData("Ü")]
    [InlineData("[3")]
    [InlineData("O")]
    [InlineData("□")]
    [InlineData("0")]
    public void Checkbox_tokens_are_removed_before_matching_and_keeping_objective_words(string glyph)
    {
        const string text = "Locate the copper antenna on Test Coast";
        var lines = Lines();
        lines[^1] = lines[^1] with { Text = glyph + " " + text, X = 257 };
        var read = Read(lines, Part("one", text));
        Assert.Null(read.Failure);
        Assert.Equal(text, read.ObjectiveWords["test-objective-one"]);
    }

    [Theory]
    [InlineData("Ü")]
    [InlineData("[3")]
    [InlineData("NotAWord")]
    [InlineData("Go")]
    public void Anything_overlapping_the_located_box_is_removed_even_when_it_looks_like_a_word(string glyph)
    {
        const string text = "Locate copper antenna";
        var lines = Lines();
        lines[^1] = Line(glyph + " " + text, 250, 535) with
        {
            Words = [new(glyph, 250, 535, 35, 24), new("Locate", 297, 535, 70, 24),
                new("copper", 380, 535, 70, 24), new("antenna", 460, 535, 90, 24)],
        };
        var read = Read(lines, Part("one", text));
        Assert.Null(read.Failure);
        Assert.Equal(text, read.ObjectiveWords["test-objective-one"]);
    }

    [Theory]
    [InlineData("A copper antenna")]
    [InlineData("I need copper antenna")]
    [InlineData("Go to copper antenna")]
    [InlineData("Do locate copper antenna")]
    [InlineData("Be near copper antenna")]
    public void Short_words_at_the_start_of_an_objective_are_kept(string text)
    {
        var lines = Lines();
        lines[^1] = lines[^1] with { Text = text };
        Assert.Equal(text, Read(lines, Part("one", text)).ObjectiveWords["test-objective-one"]);
    }

    [Fact]
    public void Ocr_dump_json_round_trips_original_image_dimensions_and_line_and_word_boxes()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var picture = new PictureOcr(2560, 1440, [Line("Test antenna", 297, 535) with
        {
            Words = [new PictureOcrWord("Test", 297, 535, 45, 24), new PictureOcrWord("antenna", 350, 535, 90, 24)],
        }]);
        var json = JsonSerializer.Serialize(picture, options);
        var copy = JsonSerializer.Deserialize<PictureOcr>(json, options)!;
        Assert.Equal((2560, 1440), (copy.Width, copy.Height));
        var line = Assert.Single(copy.Lines);
        Assert.Equal(("Test antenna", 297d, 535d, 500d, 24d), (line.Text, line.X, line.Y, line.W, line.H));
        Assert.Equal(picture.Lines[0].Words, line.Words);
        Assert.DoesNotContain("bottom", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Recognition_requires_tasks_chapter_label_and_main_objectives_in_their_regions()
    {
        Assert.True(StoryScreen.IsStory(Lines(), 2560, 1440));
        foreach (var heading in new[] { "TASKS", "CHAPTER", "Main objectives" })
            Assert.False(StoryScreen.IsStory(Lines().Where(l => l.Text != heading).ToList(), 2560, 1440));
        Assert.True(StoryScreen.IsStory(Lines().Where(l => l.Text != "STORY").ToList(), 2560, 1440));
        var title = Lines();
        title[2] = title[2] with { Text = "Chapterhouse" };
        title[3] = title[3] with { Text = "Another Chapter" };
        Assert.False(StoryScreen.IsStory(title, 2560, 1440));
        var lines = Lines();
        lines[2] = lines[2] with { Y = 900 };
        Assert.False(StoryScreen.IsStory(lines, 2560, 1440));
        Assert.False(StoryScreen.IsStory(Lines(), 0, 0));
    }

    [Fact]
    public void Operational_table_with_a_story_tab_and_task_item_grids_is_not_story_or_desk()
    {
        var lines = Lines().Where(l => l.Text is "TASKS" or "STORY").ToList();
        var heads = new[] { "Trader", "Type", "Class", "Task", "Location", "Status", "Progress" };
        lines.AddRange(heads.Select((s, i) => Line(s, 80 + i * 240, 156, 100)));
        lines.Add(Line("Task items in stash", 1745, 680));
        Assert.False(StoryScreen.IsStory(lines, 2560, 1440));
        Assert.Null(StoryChapterReader.Read(new PictureOcr(2560, 1440, lines), [], _ => false, At));
        Assert.Equal(TaskScreen.Table, TaskTable.Read(PictureOcr.TaskWords(lines), 2560, 1440).Screen);
        Assert.True(StoryScreen.RefuseDesk(lines, 2560, 1440));
    }

    [Fact]
    public void A_story_screen_is_refused_by_the_desks_own_layout_check() =>
        Assert.True(StoryScreen.RefuseDesk(Lines(), 2560, 1440));

    [Fact]
    public void Recognition_handles_ocr_whitespace_case_and_scaled_image_coordinates()
    {
        var lines = Lines().Select(l => l with { Text = l.Text.ToLowerInvariant(), X = l.X / 2, Y = l.Y / 2, W = l.W / 2, H = l.H / 2 }).ToList();
        lines[5] = lines[5] with { Text = "Mainobjectives" };
        Assert.True(StoryScreen.IsStory(lines, 1280, 720));
    }

    [Fact]
    public void Typed_item_and_map_names_can_match_without_an_objective_description_but_unnamed_conditions_cannot()
    {
        var part = new StoryPartCandidate("one", [new StoryObjectiveCandidate("test-antenna", "visit", "", ["Copper antenna"], ["Test Coast"], false)], []);
        Assert.Equal("test-chapter", Read(Lines(), part).ChapterId);
        var unknown = new StoryPartCandidate("one", [new StoryObjectiveCandidate("test-variable", "condition", "", [], [], false)], []);
        Assert.Equal("current part not identified", Read(Lines(), unknown).Failure);
    }

    [Fact]
    public void A_unique_objective_matches_the_current_part_and_infers_the_whole_chapter_chain()
    {
        var read = Read(Lines(), Part("one", "Locate the brass receiver"),
            Part("two", "Locate the copper antenna on Test Coast", "one"), Part("three", "Locate the silver dish", "two"),
            Part("branch", "Locate the iron mast"));
        Assert.Equal("test-chapter", read.ChapterId);
        Assert.Equal("ACTIVE", read.State);
        Assert.Equal(At, read.ReadAt);
        Assert.Equal(new[] { 2 }, read.CurrentParts);
        Assert.Equal(new[] { StoryPartState.Done, StoryPartState.Active, StoryPartState.NotStarted, StoryPartState.NotStarted }, read.Parts);
        Assert.False(Assert.Single(read.Boxes).Ticked);
    }

    [Fact]
    public void A_separately_recognised_count_on_the_objective_row_is_not_an_extra_objective()
    {
        var lines = Lines();
        lines.Add(Line("0/2000", 832, 534, 100, 19));
        var read = Read(lines, Part("one", "Locate the copper antenna on Test Coast"));
        Assert.Null(read.Failure);
        Assert.Single(read.Boxes);
        Assert.Equal(new[] { 1 }, read.CurrentParts);
    }

    [Fact]
    public void Multiple_visible_parts_stay_active_and_parts_before_them_are_done()
    {
        var lines = Lines();
        lines.Add(Line("Locate the silver dish", 297, 580));
        var read = Read(lines, Part("one", "Locate the brass receiver"), Part("two", "Locate the copper antenna on Test Coast", "one"),
            Part("three", "Locate the silver dish", "two"));
        Assert.Equal(new[] { 2, 3 }, read.CurrentParts);
        Assert.Equal(new[] { StoryPartState.Done, StoryPartState.Active, StoryPartState.Active }, read.Parts);
    }

    [Fact]
    public void Unknown_titles_states_objectives_boxes_and_ties_fail_without_guessing()
    {
        var part = Part("one", "Locate the copper antenna on Test Coast");
        Assert.Null(Read(Lines("SOMETHING NEW"), part).ChapterId);
        Assert.Equal("state not recognised", Read(Lines("SOMETHING NEW"), part).Failure);
        Assert.Equal("current part not identified", Read(Lines(), Part("one", "Locate the iron mast")).Failure);
        var partial = Read(Lines(), part, part with { Id = "two" });
        Assert.Equal("test-chapter", partial.ChapterId);
        Assert.Equal("ACTIVE", partial.State);
        Assert.Equal("current part not identified", partial.Failure);
        Assert.Empty(partial.CurrentParts);
        Assert.All(partial.Parts, p => Assert.Equal(StoryPartState.Unread, p));
        var lines = Lines();
        lines[3] = lines[3] with { Text = "Unknown Chapter" };
        Assert.Null(Read(lines, part).ChapterId);
        Assert.Equal("current part not identified", StoryChapterReader.Read(new PictureOcr(2560, 1440, Lines()), [Chapter(part)], _ => null, At)!.Failure);
    }

    [Theory]
    [InlineData(false, StoryPartState.Failed)]
    [InlineData(true, StoryPartState.Active)]
    public void A_part_whose_visible_objective_failed_is_failed_unless_another_is_open(bool open, StoryPartState expected)
    {
        var lines = Lines();
        lines.Add(Line("(FAILED) Hand over the silver dish", 297, 580));
        if (open)
            lines.Add(Line("Repair the iron mast", 297, 625));
        var lost = new StoryPartCandidate("lost",
        [
            new("test-dish", "giveItem", "silver dish", [], [], false), new("test-mast", "plantItem", "Repair the iron mast", [], [], false),
        ], []);
        var read = StoryChapterReader.Read(new PictureOcr(2560, 1440, lines),
            [Chapter(Part("one", "Locate the copper antenna on Test Coast"), lost, Part("after", "Locate the brass receiver", "lost"))],
            box => box.MidY is > 575 and < 610 ? null : false, At, box => box.MidY is > 575 and < 610)!;
        Assert.Null(read.Failure);
        Assert.Equal(StoryPartState.Active, read.PartStates["one"]);
        Assert.Equal(expected, read.PartStates["lost"]);
        Assert.Equal(StoryPartState.NotStarted, read.PartStates["after"]);
        Assert.Equal(open ? [1, 2] : [1], read.CurrentParts);
        Assert.Equal("Hand over the silver dish", read.ObjectiveWords["test-dish"]);
        Assert.True(read.Boxes[1].Failed);
        Assert.False(read.Boxes[1].Ticked);
    }

    [Fact]
    public void The_same_words_in_several_parts_are_the_one_part_s_that_needs_a_part_on_the_screen()
    {
        var lines = Lines();
        lines.Add(Line("Wait for the bosun's signal", 297, 580));
        StoryPartCandidate Wait(string id, string need) => Part(id, "Wait for the bosun's signal", need);
        var one = Part("one", "Locate the copper antenna on Test Coast");
        var two = Part("two", "Locate the silver dish", "wait-one");
        StoryChapterReading Of(params StoryPartCandidate[] parts) => StoryChapterReader.Read(new PictureOcr(2560, 1440, lines),
            [Chapter(parts)], box => box.MidY < 570, At)!;
        var read = Of(one, Wait("wait-one", "one"), two, Wait("wait-two", "two"));
        Assert.Null(read.Failure);
        Assert.Equal([StoryPartState.Done, StoryPartState.Active, StoryPartState.NotStarted, StoryPartState.NotStarted], read.Parts);
        Assert.Equal(2, read.Boxes[1].Part);
        // A trader's name among a part's facts, in the line too, doesn't outweigh what the screen shows.
        StoryPartCandidate Hashed(string id, string need, string facts) => new(id, [new StoryObjectiveCandidate("test-objective-" + id, "condition", facts, [], [], false)
        {
            WordHashes = StoryObjectiveFingerprint.Create("Wait for the bosun's signal"),
        }], [need]);
        Assert.Equal(2, Of(one, Hashed("wait-one", "one", ""), two, Hashed("wait-two", "two", "Bosun")).Boxes[1].Part);
        // Two that follow the same part, or none that follows one on the screen: never guessed.
        Assert.Equal(StoryChapterReader.CurrentPartNotIdentified, Of(one, Wait("wait-one", "one"), Wait("wait-two", "one")).Failure);
        Assert.Equal(StoryChapterReader.CurrentPartNotIdentified, Of(one, two, Wait("wait-one", "two"), Wait("wait-two", "two")).Failure);
    }

    // A chapter that waits for the same trader three times, each wait beside the work it leads to; the game shows the newest
    // parts alone, newest first.
    [Theory]
    [InlineData("wait-one", false, "one", true)]
    [InlineData("two", false, "wait-one", true)]
    [InlineData("wait-two", false, "two", true)]
    [InlineData("three", false, "wait-two", true)]
    [InlineData("wait-three", false, "three", true)]
    [InlineData("four", false, "wait-three", true)]
    public void A_repeated_wait_is_told_by_the_parts_around_it_at_every_stage(string newest, bool newestTicked, string earlier, bool earlierTicked)
    {
        const string wait = "Wait for the bosun's signal";
        StoryPartCandidate Of(string id, string text, params string[] needs) => new(id, [new StoryObjectiveCandidate("test-objective-" + id, "visit", text, [], [], false)
        {
            WordHashes = StoryObjectiveFingerprint.Create(text),
        }], needs);
        StoryPartCandidate[] parts =
        [
            Of("one", "Locate the copper antenna"), Of("wait-one", wait, "one"), Of("two", "Locate the silver dish", "one"),
            Of("wait-two", wait, "two"), Of("three", "Locate the iron mast", "two"), Of("wait-three", wait, "three"), Of("four", "Locate the brass receiver", "three"),
        ];
        string Words(string id) => parts.Single(p => p.Id == id).Objectives[0].Words;
        var lines = Lines();
        lines[^1] = lines[^1] with { Text = Words(newest) };
        lines.Add(Line(Words(earlier), 297, 580));
        var read = StoryChapterReader.Read(new PictureOcr(2560, 1440, lines), [Chapter(parts)], box => box.MidY < 570 ? newestTicked : earlierTicked, At)!;
        Assert.Null(read.Failure);
        Assert.Equal(StoryPartState.Active, read.PartStates[newest]);
        Assert.Equal(StoryPartState.Done, read.PartStates[earlier]);
        // The wait before the work, still on the screen under it, is the earlier one.
        if (newest != "wait-two")
            return;
        lines.Add(Line(wait, 297, 625));
        read = StoryChapterReader.Read(new PictureOcr(2560, 1440, lines), [Chapter(parts)], box => box.MidY >= 570, At)!;
        Assert.Null(read.Failure);
        Assert.Equal(StoryPartState.Active, read.PartStates["wait-two"]);
        Assert.Equal(StoryPartState.Done, read.PartStates["wait-one"]);
    }

    // Unfolded, the game lists every finished objective under the open ones: the same wait then stands there several times.
    [Theory]
    [InlineData("four", "wait-three", "three", "wait-two", "two", "wait-one", "one")]
    [InlineData("wait-three", "three", "wait-two", "two", "wait-one", "one")]
    [InlineData("three", "wait-two", "two", "wait-one", "one")]
    [InlineData("wait-two", "two", "wait-one", "one")]
    public void Repeated_waits_are_told_together_with_the_finished_objectives_unfolded(string newest, params string[] finished)
    {
        const string wait = "Wait for the bosun's signal";
        StoryPartCandidate Of(string id, string text, params string[] needs) => new(id, [new StoryObjectiveCandidate("test-objective-" + id, "visit", text, [], [], false)
        {
            WordHashes = StoryObjectiveFingerprint.Create(text),
        }], needs);
        StoryPartCandidate[] parts =
        [
            Of("one", "Locate the copper antenna"), Of("wait-one", wait, "one"), Of("two", "Locate the silver dish", "one"),
            Of("wait-two", wait, "two"), Of("three", "Locate the iron mast", "two"), Of("wait-three", wait, "three"), Of("four", "Locate the brass receiver", "three"),
        ];
        string Words(string id) => parts.Single(p => p.Id == id).Objectives[0].Words;
        var lines = Lines();
        lines[^1] = lines[^1] with { Text = Words(newest) };
        for (var i = 0; i < finished.Length; i++)
            lines.Add(Line(Words(finished[i]), 297, 580 + 45 * i));
        var read = StoryChapterReader.Read(new PictureOcr(2560, 1440, lines), [Chapter(parts)], box => box.MidY >= 570, At)!;
        Assert.Null(read.Failure);
        Assert.Equal(StoryPartState.Active, read.PartStates[newest]);
        Assert.All(finished, id => Assert.Equal(StoryPartState.Done, read.PartStates[id]));
        Assert.All(parts.Select(p => p.Id).Except(finished.Append(newest)), id => Assert.NotEqual(StoryPartState.Done, read.PartStates[id]));
    }

    // A part only the wiki tells of: a line the game's own part fits as well is the game's part's, one of its own is its.
    [Fact]
    public void A_part_from_the_wiki_takes_no_line_of_the_games_and_starts_by_none_but_its_own()
    {
        StoryPartCandidate Wiki(string id, string text, params string[] needs) => Part(id, text, needs) with { FromWiki = true };
        var one = Part("one", "Locate the copper antenna on Test Coast");
        var read = Read(Lines(), one, Wiki("wiki:a", "Locate the copper antenna on Test Coast"));
        Assert.Equal([StoryPartState.Active, StoryPartState.NotStarted], read.Parts);

        // Its need met, the game's part has probably started; the wiki's hasn't.
        var done = StoryChapterReader.Read(new PictureOcr(2560, 1440, Lines()), [Chapter(one, Part("two", "Locate the silver dish", "one"),
            Wiki("wiki:a", "Hoist the paper lantern", "one"))], _ => true, At)!;
        Assert.Equal([StoryPartState.Done, StoryPartState.ProbablyStarted, StoryPartState.NotStarted], done.Parts);

        var lines = Lines();
        lines[^1] = Line("Hoist the paper lantern", 297, 535);
        var own = Read(lines, one, Part("two", "Locate the silver dish", "one"), Wiki("wiki:a", "Hoist the paper lantern", "one"));
        Assert.Null(own.Failure);
        Assert.Equal(StoryPartState.Active, own.PartStates["wiki:a"]);
        Assert.Equal(StoryPartState.Done, own.PartStates["one"]);
        // Words no part has: the reading fails as before.
        lines[^1] = Line("Lower the paper boat", 297, 535);
        Assert.Equal(StoryChapterReader.CurrentPartNotIdentified, Read(lines, one, Wiki("wiki:a", "Hoist the wooden lantern", "one")).Failure);
    }

    // The screen lists as optional what the game's data doesn't call so: the wiki's part, which does, takes no such line.
    [Fact]
    public void An_optional_line_of_a_part_from_the_wiki_that_the_games_says_too_is_not_the_wikis()
    {
        StoryObjectiveCandidate Step(string id, string text) => new(id, "visit", text, [], [], true);
        var lines = Lines();
        lines.Add(Line("Optional objectives", 210, 700));
        lines.Add(Line("Locate the silver dish", 297, 745));
        lines.Add(Line("Locate the iron mast", 297, 790));
        var game = Part("one", "Locate the copper antenna on Test Coast");
        var read = Read(lines, game with { Objectives = [.. game.Objectives, Step("game:dish", "Locate the silver dish") with { Optional = false }] },
            new StoryPartCandidate("wiki:a", [Step("wiki:a:dish", "Locate the silver dish"), Step("wiki:a:mast", "Locate the iron mast")], []) { FromWiki = true });
        Assert.Equal(["test-objective-one", "wiki:a:mast"], read.ObjectiveWords.Keys.Order(StringComparer.Ordinal));
    }

    // The way not taken: the part on the screen needs another failed, so that one is no way on for the parts that need it done.
    [Fact]
    public void A_part_needed_failed_is_failed_and_opens_no_part_of_the_other_way()
    {
        var offer = Part("offer", "Accept the harbour master's offer", "one");
        var refused = Part("refused", "Locate the copper antenna on Test Coast") with { Needs = ["offer"], Requirements = [new("offer", ["failed"])] };
        var read = Read(Lines(), Part("one", "Locate the silver dish"), offer, Part("taken", "Locate the iron mast", "offer"), refused);
        Assert.Equal(StoryPartState.Done, read.PartStates["one"]);
        Assert.Equal(StoryPartState.Failed, read.PartStates["offer"]);
        Assert.Equal(StoryPartState.NotStarted, read.PartStates["taken"]);
        Assert.Equal(StoryPartState.Active, read.PartStates["refused"]);
    }

    [Theory]
    [InlineData(18, true)]
    [InlineData(26, true)]
    [InlineData(26, false)]
    [InlineData(38, true)]
    public void A_red_box_with_a_cross_or_a_bar_is_failed_and_no_other_box_is(int size, bool cross)
    {
        using var picture = new SKBitmap(size + 8, size + 8);
        var box = SKRectI.Create(4, 4, size, size);
        void Draw(SKColor frame, SKColor mark, bool marked = true)
        {
            for (var y = 0; y < picture.Height; y++)
                for (var x = 0; x < picture.Width; x++)
                {
                    int bx = x - 4, by = y - 4, thick = Math.Max(2, size / 8);
                    var inside = bx >= 0 && by >= 0 && bx < size && by < size;
                    var onFrame = inside && (bx < 2 || by < 2 || bx >= size - 2 || by >= size - 2);
                    var inset = bx >= size / 4 && bx < size * 3 / 4 && by >= size / 4 && by < size * 3 / 4;
                    var onMark = marked && inset && (cross ? Math.Abs(bx - by) < thick || Math.Abs(bx + by - size + 1) < thick
                        : Math.Abs(by - size / 2) < thick);
                    picture.SetPixel(x, y, onFrame ? frame : onMark ? mark : new SKColor(19, 21, 22));
                }
        }
        SKColor darkRed = new(121, 34, 30), red = new(231, 54, 54), pale = new(233, 224, 177), dimmed = new(91, 88, 72);
        Draw(darkRed, red);
        Assert.True(StoryCheckbox.Failed(picture, box));
        Assert.Null(StoryCheckbox.Read(picture, box));
        Assert.False(StoryCheckbox.Failed(picture, SKRectI.Create(20, 20, size, size)));
        Draw(darkRed, red, marked: false);
        Assert.False(StoryCheckbox.Failed(picture, box));
        foreach (var colour in new[] { pale, dimmed })
        {
            Draw(colour, colour);
            Assert.False(StoryCheckbox.Failed(picture, box));
        }
    }

    [Fact]
    public void Optional_objectives_do_not_complete_the_current_part_and_flavour_is_never_used()
    {
        var lines = Lines();
        lines.Add(Line("Locate the iron mast", 297, 390));
        lines.Add(Line("Optional objectives", 210, 700));
        lines.Add(Line("Locate the iron mast", 297, 745));
        var read = Read(lines, Part("one", "Locate the copper antenna on Test Coast"), Part("two", "Locate the iron mast"));
        Assert.Equal(new[] { 1 }, read.CurrentParts);
        Assert.Equal(2, read.Boxes.Count);
        Assert.True(read.Boxes[1].Optional);
    }

    [Fact]
    public void All_required_boxes_ticked_complete_that_part_and_only_probably_start_the_next()
    {
        var read = StoryChapterReader.Read(new PictureOcr(2560, 1440, Lines()),
            [Chapter(Part("one", "Locate the copper antenna on Test Coast"), Part("two", "Locate the silver dish", "one"))], _ => true, At)!;
        Assert.Equal(new[] { StoryPartState.Done, StoryPartState.ProbablyStarted }, read.Parts);
    }

    [Fact]
    public void Fingerprints_match_without_readable_words_and_ties_or_below_threshold_are_partial()
    {
        var objective = new StoryObjectiveCandidate("test-hash", "condition", "", [], [], false)
        {
            WordHashes = StoryObjectiveFingerprint.Create("Locate the copper antenna on Test Coast"),
        };
        var part = new StoryPartCandidate("one", [objective], []);
        Assert.Equal(new[] { 1 }, Read(Lines(), part).CurrentParts);
        Assert.Equal("current part not identified", Read(Lines(), part, part with { Id = "two" }).Failure);
        var unrelated = objective with { WordHashes = StoryObjectiveFingerprint.Create("Silver dish northern harbour") };
        Assert.Equal("current part not identified", Read(Lines(), part with { Objectives = [unrelated] }).Failure);
        // Two shared words out of four are the boundary; a weaker overlap cannot win on facts alone.
        var boundary = objective with { WordHashes = StoryObjectiveFingerprint.Create("copper antenna") };
        Assert.Equal(new[] { 1 }, Read(Lines(), part with { Objectives = [boundary] }).CurrentParts);
        var weak = objective with { Words = "copper antenna Test Coast", WordHashes = StoryObjectiveFingerprint.Create("copper") };
        Assert.Equal("current part not identified", Read(Lines(), part with { Objectives = [weak] }).Failure);
        var factual = objective with { Items = ["Copper antenna"] };
        Assert.Equal(new[] { 2 }, Read(Lines(), part, new StoryPartCandidate("two", [factual], [])).CurrentParts);
    }

    [Theory]
    [InlineData(18)]
    [InlineData(26)]
    [InlineData(38)]
    public void Pixel_rule_distinguishes_drawn_empty_and_ticked_boxes_and_rejects_missing_frames(int size)
    {
        var pixels = new byte[size * size];
        Array.Fill(pixels, (byte)18);
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                if (x < 2 || y < 2 || x >= size - 2 || y >= size - 2)
                    pixels[y * size + x] = 220;
        Assert.False(StoryCheckbox.Read(pixels, size, size));
        for (var x = size / 4; x < size * 3 / 4; x++)
        {
            var y = x < size / 2 ? x : size - x;
            for (var dy = 0; dy < Math.Max(2, size / 8); dy++)
                pixels[(y + dy) * size + x] = 220;
        }
        Assert.True(StoryCheckbox.Read(pixels, size, size));
        Array.Fill(pixels, (byte)18);
        Assert.Null(StoryCheckbox.Read(pixels, size, size));
        Array.Fill(pixels, (byte)220);
        Assert.Null(StoryCheckbox.Read(pixels, size, size));
        Assert.Null(StoryCheckbox.Read([], 0, 0));
    }

    [Theory]
    [InlineData(18)]
    [InlineData(26)]
    [InlineData(38)]
    public void A_box_the_game_dims_counts_by_its_tick_alone(int size)
    {
        // A finished objective's frame and tick stand at 91 on a ground of 17.
        var pixels = new byte[size * size];
        Array.Fill(pixels, (byte)17);
        for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                if (x < 2 || y < 2 || x >= size - 2 || y >= size - 2)
                    pixels[y * size + x] = 91;
        Assert.Null(StoryCheckbox.Read(pixels, size, size));
        for (var x = size / 4; x < size * 3 / 4; x++)
        {
            var y = x < size / 2 ? x : size - x;
            for (var dy = 0; dy < Math.Max(2, size / 8); dy++)
                pixels[(y + dy) * size + x] = 91;
        }
        Assert.True(StoryCheckbox.Read(pixels, size, size));
    }
}
