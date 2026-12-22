using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Screenshots;

namespace Shturmap.Session.Tests;

// Story progress from screenshots (docs/QUESTVIEW.md §19): a reading taken into its chapter's record, the chapters'
// freshness (a raid, a story-related log event, 7 days), drift, the notice's words and UNDO, and the view, answers and counts
// taking a part as done only when done. Every name and id is made up; times are of 2026-01-01.
public class StoryProgressTests
{
    private const string Bosun = "t-bosun";
    private static readonly DateTime Shot = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    private static ApiTask Quest(string id, string name, string? trader, List<ApiTaskRequirement>? needs = null, ApiStory? story = null) =>
        new(id, name, null, trader, null, 0, false, false, null, null, null, false, needs,
            [new ApiObjective("o-" + id, "findItem", "Find the thing", false, null, null, null, 1, null, null, null, null, null, false)],
            null, story);

    // The chapter Long Road with three parts in a line; Bosun's Lamp Room needs the third done, his Cold Storage nothing.
    private static GameData Data() => new()
    {
        Mode = GameMode.Pve,
        Language = "en",
        Maps = new Dictionary<string, ApiMap>(),
        Tasks = new[]
        {
            Quest("ch", "Long Road", null, story: new ApiStory(null, ["p1", "p2", "p3"])),
            Quest("p1", "", null, story: new ApiStory("ch", null)),
            Quest("p2", "", null, needs: [new("p1", ["complete"])], story: new ApiStory("ch", null)),
            Quest("p3", "", null, needs: [new("p2", ["complete"])], story: new ApiStory("ch", null)),
            Quest("q1", "Lamp Room", Bosun, needs: [new("p3", ["complete"])]),
            Quest("q2", "Cold Storage", Bosun),
        }.ToDictionary(t => t.Id),
        Traders = new Dictionary<string, ApiTrader> { [Bosun] = new(Bosun, "Bosun", null, null) },
        ItemNames = new Dictionary<string, string>(),
        MapDefinitions = [],
        CheckedAt = DateTimeOffset.Now,
    };

    private static StoryChapterReading Reading(params StoryPartState[] parts) => new("ch", parts);

    private static StoryRecord Record(params (string Step, StoryPartState State)[] parts) =>
        new(Shot, parts.ToDictionary(p => p.Step, p => p.State));

    private static StoryView View(StoryRecord? record, DateTime now, IReadOnlyDictionary<string, QuestStatus>? log = null,
        IReadOnlyDictionary<string, DateTime>? events = null, params DateTime[] raids) =>
        StoryProgress.View(Data(), record is null ? new Dictionary<string, StoryRecord>() : new Dictionary<string, StoryRecord> { ["ch"] = record },
            log ?? new Dictionary<string, QuestStatus>(), events ?? new Dictionary<string, DateTime>(), raids, now);

    [Fact]
    public void A_reading_and_kept_progress_follow_part_ids_when_the_chapter_order_changes()
    {
        var data = Data();
        var tasks = Assert.IsType<Dictionary<string, ApiTask>>(data.Tasks);
        tasks["ch"] = tasks["ch"] with { Story = new ApiStory(null, ["p3", "p1", "p2"]) };
        var before = Record(("p1", StoryPartState.Done), ("p3", StoryPartState.Active));
        var reading = Reading(StoryPartState.Active, StoryPartState.NotStarted, StoryPartState.Unread) with
        {
            PartStates = new Dictionary<string, StoryPartState>
            {
                ["p3"] = StoryPartState.Unread, ["p1"] = StoryPartState.Active, ["p2"] = StoryPartState.Active,
            },
        };
        var taken = StoryProgress.Take(data, reading, before, Shot)!;
        Assert.Equal(StoryPartState.Done, taken.Record.Parts["p1"]);
        Assert.Equal(StoryPartState.Active, taken.Record.Parts["p2"]);
        Assert.Equal(StoryPartState.Active, taken.Record.Parts["p3"]);
        Assert.Contains("part 2 now active", taken.Notice, StringComparison.Ordinal);
        var settings = new Dictionary<string, string>();
        new StoryBook(k => settings.GetValueOrDefault(k), (k, v) => settings[k] = v).Take(GameMode.Pve, "ch", taken.Record);
        var loaded = new StoryBook(k => settings.GetValueOrDefault(k), (k, v) => settings[k] = v).Get(GameMode.Pve, "ch")!;
        Assert.Equal(taken.Record.Parts.OrderBy(p => p.Key), loaded.Parts.OrderBy(p => p.Key));
    }

    [Fact]
    public void A_part_read_as_failed_stays_failed_off_the_screen_and_is_no_work_until_it_is_shown_again()
    {
        var data = Data();
        var taken = StoryProgress.Take(data, Reading(StoryPartState.Active, StoryPartState.Failed), Record(("p2", StoryPartState.Active)), Shot)!;
        var settings = new Dictionary<string, string>();
        new StoryBook(k => settings.GetValueOrDefault(k), (k, v) => settings[k] = v).Take(GameMode.Pve, "ch", taken.Record);
        var record = new StoryBook(k => settings.GetValueOrDefault(k), (k, v) => settings[k] = v).Get(GameMode.Pve, "ch")!;
        Assert.Equal(StoryPartState.Failed, record.Parts["p2"]);
        var story = View(record, Shot);
        var quests = StoryProgress.WithActive(data, new Dictionary<string, QuestStatus>(), story);
        Assert.False(quests.ContainsKey("p2"));
        Assert.Equal("Failed", story.Note(data, quests, data.Tasks["p2"])!.Part);
        foreach (var offScreen in new[] { StoryPartState.NotStarted, StoryPartState.ProbablyStarted, StoryPartState.Unread })
            Assert.Equal(StoryPartState.Failed, StoryProgress.Take(data, Reading(StoryPartState.Active, offScreen), record, Shot)!.Record.Parts["p2"]);
        Assert.Equal(StoryPartState.Active, StoryProgress.Take(data, Reading(StoryPartState.Done, StoryPartState.Active), record, Shot)!.Record.Parts["p2"]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void Offscreen_probably_started_parts_keep_their_own_words_and_count_as_active_but_never_done(int days)
    {
        var data = Data();
        var taken = StoryProgress.Take(data, Reading(StoryPartState.Done, StoryPartState.ProbablyStarted, StoryPartState.NotStarted), null, Shot)!;
        Assert.Equal("Long Road: part 1 done", taken.Notice);
        var settings = new Dictionary<string, string>();
        new StoryBook(k => settings.GetValueOrDefault(k), (k, v) => settings[k] = v).Take(GameMode.Pve, "ch", taken.Record);
        var record = new StoryBook(k => settings.GetValueOrDefault(k), (k, v) => settings[k] = v).Get(GameMode.Pve, "ch")!;
        Assert.Equal(StoryPartState.ProbablyStarted, record.Parts["p2"]);
        var story = View(record, Shot.AddDays(days));
        var quests = StoryProgress.WithActive(data, new Dictionary<string, QuestStatus>(), story);
        Assert.Equal(QuestState.Active, quests["p2"].State);
        Assert.Equal(ObservationSource.StoryScreenshot, quests["p2"].Source);
        Assert.False(quests.ContainsKey("p3"));
        var note = story.Note(data, quests, data.Tasks["p2"])!;
        Assert.Equal("Probably started · not on the screen", note.Part);
        Assert.Equal(days >= 7, note.Stale);
        Assert.True(Assert.Single(story.Chips(data, new Dictionary<string, QuestStatus>())).Active);
        Assert.Equal("p1", Assert.Single(StoryProgress.DoneObservations(GameMode.Pve,
            new Dictionary<string, StoryRecord> { ["ch"] = record }, TimeZoneInfo.Utc)).QuestId);
        var completed = new Dictionary<string, QuestStatus> { ["p2"] = new("p2", QuestState.Completed, ObservationSource.Log, Shot) };
        Assert.Equal(QuestState.Completed, StoryProgress.WithActive(data, completed, story)["p2"].State);
        Assert.True(View(record, Shot, completed).Of("ch").Drift);
        Assert.Equal(StoryPartState.Done, StoryProgress.Take(data, Reading(StoryPartState.ProbablyStarted),
            Record(("p1", StoryPartState.Done)), Shot)!.Record.Parts["p1"]);
    }

    [Theory]
    [InlineData("ch", "Story · Long Road", true, null)]
    [InlineData("p1", "Story · Long Road", true, null)]
    [InlineData("q1", "Bosun · Trader quest", false, Bosun)]
    public void Details_heads_identify_the_chapter_or_trader_without_changing_the_name(string id, string eyebrow, bool story, string? trader)
    {
        var data = Data();
        // A trader id on a story part must never turn its book into a trader portrait.
        var tasks = Assert.IsType<Dictionary<string, ApiTask>>(data.Tasks);
        tasks["p1"] = tasks["p1"] with { Trader = Bosun };
        var card = QuestCards.Build(data, new Dictionary<string, QuestStatus>(), id)!;
        Assert.Equal(eyebrow, card.Eyebrow);
        Assert.Equal(story, card.Story);
        Assert.Equal(trader, card.TraderId);
        Assert.Equal(StoryView.None.Name(data, data.Tasks[id]), card.Name);
        Assert.Equal(card.Eyebrow, QuestList.Details(data, null, new Dictionary<string, QuestStatus>(), id)!.Card.Eyebrow);
    }

    [Fact]
    public void A_story_heads_chapter_label_is_independent_of_the_parts_matched_title()
    {
        var record = Record(("p1", StoryPartState.Active)) with
        {
            ObjectiveWords = new Dictionary<string, string> { ["o-p1"] = "Locate the copper test beacon" },
        };
        var view = View(record, Shot.AddHours(1));
        var card = QuestCards.Build(Data(), new Dictionary<string, QuestStatus>(), "p1", story: view)!;
        Assert.Equal("Story · Long Road", card.Eyebrow);
        Assert.Equal("Long Road · Locate the copper test beacon", card.Name);
    }

    [Theory]
    [InlineData(0, StoryFreshness.Fresh)]
    [InlineData(8, StoryFreshness.Stale)]
    public void Only_read_active_parts_join_active_quests_even_when_stale(int days, StoryFreshness freshness)
    {
        var record = Record(("p1", StoryPartState.Done), ("p2", StoryPartState.Active), ("p3", StoryPartState.NotStarted));
        var view = View(record, Shot.AddDays(days));
        var quests = StoryProgress.WithActive(Data(), Merged(record), view);
        Assert.Equal(QuestState.Active, quests["p2"].State);
        Assert.Equal(ObservationSource.StoryScreenshot, quests["p2"].Source);
        Assert.False(quests.ContainsKey("p3"));
        Assert.Equal(freshness, view.Note(Data(), quests, Data().Tasks["p2"])!.Freshness);
        Assert.Contains("active", view.Note(Data(), quests, Data().Tasks["p2"])!.Part!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("p2", StoryProgress.WithActive(Data(), new Dictionary<string, QuestStatus>(), StoryView.None).Keys);
        var log = new Dictionary<string, QuestStatus> { ["p2"] = new("p2", QuestState.Completed, ObservationSource.Log, Shot) };
        Assert.Equal(QuestState.Completed, StoryProgress.WithActive(Data(), log, view)["p2"].State);
        log["p2"] = new("p2", QuestState.Failed, ObservationSource.Log, Shot);
        Assert.Equal(QuestState.Failed, StoryProgress.WithActive(Data(), log, view)["p2"].State);
        log["p3"] = new("p3", QuestState.Active, ObservationSource.Log, Shot);
        Assert.Equal(QuestState.Active, StoryProgress.WithActive(Data(), log, StoryView.None)["p3"].State);
    }

    [Fact]
    public void Matched_own_words_survive_storage_and_undo_and_supply_the_display_with_a_typed_fallback()
    {
        var reading = Reading(StoryPartState.Active) with
        {
            ObjectiveWords = new Dictionary<string, string> { ["o-p1"] = "Locate the copper test beacon", ["unknown"] = "Do not keep this" },
        };
        var taken = StoryProgress.Take(Data(), reading, null, Shot)!;
        var settings = new Dictionary<string, string>();
        StoryBook Book() => new(k => settings.GetValueOrDefault(k), (k, v) => settings[k] = v);
        var book = Book();
        book.Take(GameMode.Pve, "ch", taken.Record);
        var kept = Book().Get(GameMode.Pve, "ch")!;
        Assert.Equal("Locate the copper test beacon", kept.ObjectiveWords["o-p1"]);
        Assert.False(kept.ObjectiveWords.ContainsKey("unknown"));
        var view = View(kept, Shot);
        Assert.Equal("Long Road · Locate the copper test beacon", view.Name(Data(), Data().Tasks["p1"]));
        var card = QuestCards.Build(Data(), StoryProgress.WithActive(Data(), Merged(kept), view), "p1", story: view)!;
        Assert.Equal("Locate the copper test beacon", Assert.Single(card.Objectives).Text);
        Assert.Equal("Find the thing", Assert.Single(QuestCards.Build(Data(), new Dictionary<string, QuestStatus>(), "p1")!.Objectives).Text);
        Assert.Equal(SessionTexts.StoryAsYourGame, card.OwnWords);
        Assert.Equal("Find the thing", Assert.Single(card.Objectives).Typed);
        var next = StoryProgress.Take(Data(), Reading(StoryPartState.Active), kept, Shot.AddHours(1))!;
        book.Take(GameMode.Pve, "ch", next.Record);
        Assert.True(book.Undo(GameMode.Pve, "ch", next.Record.ShotAt));
        Assert.Equal(kept.ObjectiveWords["o-p1"], book.Get(GameMode.Pve, "ch")!.ObjectiveWords["o-p1"]);
    }

    [Fact]
    public void A_chapter_chip_filters_to_its_chapter_and_parts_and_a_trader_clears_it()
    {
        var filter = QuestFilter.None.WithChapter("ch");
        var list = QuestList.Build(Data(), null, new Dictionary<string, QuestStatus>(), filter, new HashSet<string> { "ch" });
        Assert.Equal(new[] { "ch", "p1", "p2", "p3" }, list.Groups.Single().Rows.Select(r => r.QuestId));
        Assert.Null(filter.WithTrader(Bosun).Chapter);
        Assert.Null(filter.Cleared().Chapter);
        Assert.Null(filter.WithChapter("ch").Chapter);
        Assert.Null(QuestList.ReconcileFilter(filter with { Chapter = "gone" }, Data()).Chapter);
        var chip = Assert.Single(View(Record(("p2", StoryPartState.Active)), Shot).Chips(Data(), new Dictionary<string, QuestStatus>()));
        Assert.True(chip.Active);
        Assert.Equal(StoryFreshness.Fresh, chip.Freshness);
    }

    [Fact]
    public void A_partial_reading_keeps_the_previous_record_and_its_freshness()
    {
        var before = Record(("p1", StoryPartState.Done));
        var partial = Reading(StoryPartState.Unread, StoryPartState.Unread, StoryPartState.Unread) with
        {
            State = "ACTIVE", Failure = "current part not identified",
        };
        Assert.Null(StoryProgress.Take(Data(), partial, before, Shot.AddHours(1)));
        Assert.Equal(Shot, before.ShotAt);
    }

    [Fact]
    public void A_first_reading_keeps_each_part_as_read_and_its_notice_says_what_is_new()
    {
        var taken = StoryProgress.Take(Data(), Reading(StoryPartState.Done, StoryPartState.Done, StoryPartState.Active), null, Shot)!;

        Assert.Equal("ch", taken.ChapterId);
        Assert.Equal(Shot, taken.Record.ShotAt);
        Assert.Equal(StoryPartState.Done, taken.Record.Parts["p1"]);
        Assert.Equal(StoryPartState.Active, taken.Record.Parts["p3"]);
        Assert.Equal("Long Road: parts 1–2 done, part 3 now active", taken.Notice);
    }

    [Fact]
    public void A_part_read_as_done_stays_done_and_an_unread_part_keeps_its_last_state()
    {
        var before = Record(("p1", StoryPartState.Done), ("p2", StoryPartState.Active));

        var taken = StoryProgress.Take(Data(), Reading(StoryPartState.NotStarted, StoryPartState.Unread, StoryPartState.NotStarted), before, Shot.AddHours(1))!;

        Assert.Equal(StoryPartState.Done, taken.Record.Parts["p1"]);
        Assert.Equal(StoryPartState.Active, taken.Record.Parts["p2"]);
        Assert.Equal(StoryPartState.NotStarted, taken.Record.Parts["p3"]);
        Assert.Equal("Long Road: nothing new", taken.Notice);
        // A reading short of parts leaves the rest unread: a part never read has no state.
        Assert.False(StoryProgress.Take(Data(), Reading(StoryPartState.Done), null, Shot)!.Record.Parts.ContainsKey("p2"));
    }

    [Fact]
    public void A_reading_of_no_chapter_or_of_one_the_data_lacks_changes_nothing()
    {
        Assert.Null(StoryProgress.Take(Data(), new StoryChapterReading(null, []), null, Shot));
        Assert.Null(StoryProgress.Take(Data(), new StoryChapterReading("ch-gone", [StoryPartState.Done]), null, Shot));
        // A step is no chapter.
        Assert.Null(StoryProgress.Take(Data(), new StoryChapterReading("p1", [StoryPartState.Done]), null, Shot));
    }

    [Fact]
    public void The_changes_join_runs_of_parts_done_then_each_part_now_active()
    {
        Assert.Equal("parts 1–3 done, part 5 done, part 6 now active", StoryProgress.Changes([1, 2, 3, 5], [6]));
        Assert.Equal("nothing new", StoryProgress.Changes([], []));
    }

    [Fact]
    public void A_reading_is_fresh_until_a_raid_ends_a_related_log_event_comes_or_seven_days_pass()
    {
        var record = Record(("p1", StoryPartState.Done), ("p2", StoryPartState.Active));
        StoryFreshness Of(StoryView view) => view.Of("ch").Freshness;

        Assert.Equal(StoryFreshness.NotRead, Of(View(null, Shot)));
        Assert.Equal(StoryFreshness.Fresh, Of(View(record, Shot.AddHours(2))));
        // A raid that ended before the screenshot doesn't count; one after does, and the line says how many.
        Assert.Equal(StoryFreshness.Fresh, Of(View(record, Shot.AddHours(2), raids: Shot.AddMinutes(-5))));
        var raided = View(record, Shot.AddHours(2), raids: [Shot.AddMinutes(-5), Shot.AddMinutes(30)]);
        Assert.Equal(StoryFreshness.Stale, Of(raided));
        Assert.Equal("From your screenshot · 2 h · 1 raid since", raided.Of("ch").Line);
        // Lamp Room needs a part: its start is a story-related event; Cold Storage's isn't.
        Assert.Equal(StoryFreshness.Stale, Of(View(record, Shot.AddHours(2), events: new Dictionary<string, DateTime> { ["q1"] = Shot.AddHours(1) })));
        Assert.Equal(StoryFreshness.Fresh, Of(View(record, Shot.AddHours(2), events: new Dictionary<string, DateTime> { ["q2"] = Shot.AddHours(1), ["q1"] = Shot.AddHours(-1) })));
        // Seven days.
        Assert.Equal(StoryFreshness.Fresh, Of(View(record, Shot.AddDays(7).AddMinutes(-1))));
        Assert.Equal(StoryFreshness.Stale, Of(View(record, Shot.AddDays(7))));
        Assert.Equal("From your screenshot · 7 days", View(record, Shot.AddDays(7)).Of("ch").Line);
    }

    [Fact]
    public void The_logs_showing_a_part_done_the_reading_has_active_is_drift()
    {
        var record = Record(("p1", StoryPartState.Done), ("p2", StoryPartState.Active));
        var log = new Dictionary<string, QuestStatus> { ["p2"] = new("p2", QuestState.Completed, null, null, "Long Road · part 3") };

        var view = View(record, Shot.AddMinutes(10), log);

        var chapter = view.Note(Data(), log, Data().Tasks["ch"])!;
        Assert.True(chapter.Stale);
        Assert.True(chapter.Drift);
        Assert.Equal("The game shows progress your last screenshot doesn't: take a new one.", chapter.DriftLine);
        // Done as read is no drift.
        Assert.False(View(record, Shot.AddMinutes(10), new Dictionary<string, QuestStatus> { ["p1"] = new("p1", QuestState.Completed, null, null, "x") }).Of("ch").Drift);
    }

    [Fact]
    public void A_part_says_its_state_as_read_and_possibly_out_of_date_what_it_probably_is()
    {
        var record = Record(("p1", StoryPartState.Done), ("p2", StoryPartState.Active), ("p3", StoryPartState.NotStarted));
        var none = new Dictionary<string, QuestStatus>();
        string? Part(StoryView view, string id) => view.Note(Data(), none, Data().Tasks[id])!.Part;

        var fresh = View(record, Shot.AddMinutes(4));
        Assert.Equal(["Done", "Active", "Not started"], new[] { "p1", "p2", "p3" }.Select(id => Part(fresh, id)));
        Assert.Equal("From your screenshot · 4 min", fresh.Of("ch").Line);
        var note = fresh.Note(Data(), none, Data().Tasks["p2"])!;
        Assert.Equal("Active", note.State);
        Assert.Equal("From your screenshot · 4 min", note.Under);

        var stale = View(record, Shot.AddHours(2), raids: Shot.AddHours(1));
        Assert.Equal(["Done", "Probably active · last seen 2 h ago", "Probably not started · last seen 2 h ago"],
            new[] { "p1", "p2", "p3" }.Select(id => Part(stale, id)));
        // The chapter's line stands in the block, not under the word; a part read as done has no block, its line under it.
        Assert.Null(stale.Note(Data(), none, Data().Tasks["p2"])!.Under);
        Assert.False(stale.Note(Data(), none, Data().Tasks["p1"])!.Stale);
        Assert.Equal("From your screenshot · 2 h · 1 raid since", stale.Note(Data(), none, Data().Tasks["p1"])!.Under);
        // Not read: the line alone, no part word.
        var unread = View(null, Shot).Note(Data(), none, Data().Tasks["p2"])!;
        Assert.Null(unread.Part);
        Assert.Equal("Not read yet", unread.State);
        // A part the logs show keeps the logs' state: no story note.
        Assert.Null(fresh.Note(Data(), new Dictionary<string, QuestStatus> { ["p2"] = new("p2", QuestState.Active, ObservationSource.Log, Shot) }, Data().Tasks["p2"]));
    }

    [Fact]
    public void The_story_heads_overview_counts_chapters_and_leaves_a_zero_out()
    {
        var record = Record(("p1", StoryPartState.Done));

        Assert.Equal("Story · 1 not read yet", View(null, Shot).Overview(Data()));
        Assert.Equal("Story · 1 up to date", View(record, Shot.AddHours(1)).Overview(Data()));
        Assert.Equal("Story · 1 possibly out of date", View(record, Shot.AddDays(8)).Overview(Data()));
    }

    // The statuses the session hands the view: the logs' with the parts read as done.
    private static Dictionary<string, QuestStatus> Merged(StoryRecord record, params QuestObservation[] log) =>
        QuestProgress.Resolve(log.Concat(StoryProgress.DoneObservations(GameMode.Pve, new Dictionary<string, StoryRecord> { ["ch"] = record }, TimeZoneInfo.Utc)),
            id => Data().Tasks.GetValueOrDefault(id)?.TaskRequirements?.Select(r => new QuestRequirement(r.Task, r.Status ?? [])) ?? [],
            id => id);

    [Fact]
    public void The_list_shows_a_chapters_line_once_and_its_parts_states_under_it()
    {
        var record = Record(("p1", StoryPartState.Done), ("p2", StoryPartState.Active));
        var quests = Merged(record);

        var fresh = QuestList.Build(Data(), null, quests, QuestFilter.None, new HashSet<string> { "ch" }, View(record, Shot.AddHours(2)));
        var story = fresh.Groups.Single(g => g.Id == "story");
        Assert.Equal("Story · 1 up to date", story.Head);
        var rows = story.Rows.ToDictionary(r => r.QuestId);
        Assert.Equal(["3 steps", "From your screenshot · 2 h"], rows["ch"].Notes);
        // A part read as done is done; one read active says so, without the line again; one unread says nothing.
        Assert.Equal(QuestMark.Done, rows["p1"].Mark);
        Assert.Equal(["Done"], rows["p1"].Notes);
        Assert.Equal(QuestMark.Active, rows["p2"].Mark);
        Assert.Equal(["Active"], rows["p2"].Notes);
        Assert.Empty(rows["p3"].Notes);
        Assert.Equal("Active", QuestList.StateWord(rows["p2"]));

        // Possibly out of date: the chapter's line goes into its block, out of the notes.
        var stale = QuestList.Build(Data(), null, quests, QuestFilter.None, new HashSet<string> { "ch" }, View(record, Shot.AddHours(2), raids: Shot.AddHours(1)));
        var chapter = stale.Groups.Single(g => g.Id == "story").Rows[0];
        Assert.Equal(["3 steps"], chapter.Notes);
        Assert.True(chapter.Progress!.Stale);
        Assert.Equal("From your screenshot · 2 h · 1 raid since", chapter.Progress.Line);
        Assert.Equal(["Probably active · last seen 2 h ago"], stale.Groups.Single(g => g.Id == "story").Rows.Single(r => r.QuestId == "p2").Notes);
    }

    [Fact]
    public void A_part_counts_as_met_only_when_done_never_as_read_active_or_unknown()
    {
        var record = Record(("p1", StoryPartState.Done), ("p2", StoryPartState.Done), ("p3", StoryPartState.Active));
        var quests = Merged(record);
        var stale = View(record, Shot.AddHours(2), raids: Shot.AddHours(1));

        Assert.Equal(QuestState.Completed, quests["p2"].State);
        Assert.Equal(ObservationSource.StoryScreenshot, quests["p2"].Source);
        Assert.False(quests.ContainsKey("p3"));
        var answer = QuestAnswers.Build(Data(), quests, QuestAsk.Needs("q1"), story: stale)!;
        var rows = answer.Groups.SelectMany(g => g.Rows).ToDictionary(r => r.QuestId);
        // The part read active, possibly out of date, is an unmet need with its word and its chapter's line in the block.
        Assert.Equal("Story · No level · Probably active · last seen 2 h ago", rows["p3"].Meta);
        Assert.True(rows["p3"].Row.Progress!.Stale);
        Assert.Contains("Long Road · part 3", rows["q1"].Gates);
        // Done as read: met, so not in the answer of what is still needed.
        Assert.DoesNotContain("p2", rows.Keys);
        // The details' state line: the part's word, the line in its block.
        var details = QuestList.Details(Data(), null, quests, "p3", story: stale)!;
        Assert.Equal("Probably active · last seen 2 h ago", details.State);
        Assert.True(details.Progress!.Stale);
        // The chapter's details list its parts with their states.
        var parts = QuestList.Details(Data(), null, quests, "ch", story: stale)!;
        Assert.Equal("", parts.State);
        Assert.Equal(["Done", "Done", "Probably active · last seen 2 h ago"], parts.Parts.Select(p => p.State));
    }

    [Fact]
    public void A_logs_implied_part_shows_done_because_a_later_quest_shows_it()
    {
        // Lamp Room active: the third part is done, and so the two before it.
        var quests = QuestProgress.Resolve([new QuestObservation(GameMode.Pve, "q1", QuestState.Active, ObservationSource.Log, Shot, "n1")],
            id => Data().Tasks.GetValueOrDefault(id)?.TaskRequirements?.Select(r => new QuestRequirement(r.Task, r.Status ?? [])) ?? [], id => id);

        var parts = QuestList.Details(Data(), null, quests, "ch", story: StoryView.None)!;

        Assert.All(parts.Parts, p => Assert.Equal("Done (a later quest shows it)", p.State));
        Assert.All(parts.Parts, p => Assert.Equal(QuestMark.Done, p.Link.Mark));
    }

    [Fact]
    public void The_book_keeps_a_record_per_mode_and_undo_puts_back_the_one_before()
    {
        var settings = new Dictionary<string, string>();
        var book = new StoryBook(settings.GetValueOrDefault, (k, v) => settings[k] = v);
        var first = Record(("p1", StoryPartState.Active));
        var second = new StoryRecord(Shot.AddHours(1), new Dictionary<string, StoryPartState> { ["p1"] = StoryPartState.Done });

        book.Take(GameMode.Pve, "ch", first);
        book.Take(GameMode.Pve, "ch", second);
        Assert.Contains("story.Pve", settings.Keys);
        Assert.Empty(new StoryBook(settings.GetValueOrDefault, (_, _) => { }).Of(GameMode.Pvp));

        // Kept over a restart, with the one before.
        var again = new StoryBook(settings.GetValueOrDefault, (k, v) => settings[k] = v);
        Assert.Equal(StoryPartState.Done, again.Get(GameMode.Pve, "ch")!.Parts["p1"]);
        Assert.Equal(Shot.AddHours(1), again.Get(GameMode.Pve, "ch")!.ShotAt);
        // UNDO of an older reading does nothing; of the last, the one before is back, and once only.
        Assert.False(again.Undo(GameMode.Pve, "ch", Shot));
        Assert.True(again.Undo(GameMode.Pve, "ch", Shot.AddHours(1)));
        Assert.Equal(StoryPartState.Active, again.Get(GameMode.Pve, "ch")!.Parts["p1"]);
        Assert.True(again.Undo(GameMode.Pve, "ch", Shot));
        Assert.Null(again.Get(GameMode.Pve, "ch"));
        Assert.Null(new StoryBook(settings.GetValueOrDefault, (_, _) => { }).Get(GameMode.Pve, "ch"));
    }

    [Fact]
    public void Ages_read_as_the_status_bar_says_them_and_in_days_from_a_day_on()
    {
        Assert.Equal("12 s", StoryProgress.AgeText(TimeSpan.FromSeconds(12)));
        Assert.Equal("4 min", StoryProgress.AgeText(TimeSpan.FromMinutes(4.9)));
        Assert.Equal("23 h", StoryProgress.AgeText(TimeSpan.FromHours(23.9)));
        Assert.Equal("1 day", StoryProgress.AgeText(TimeSpan.FromHours(30)));
        Assert.Equal("3 days", StoryProgress.AgeText(TimeSpan.FromDays(3)));
    }

    [Fact]
    public async Task The_session_takes_a_reading_says_it_with_undo_and_counts_its_done_parts_done()
    {
        await using var rig = new SessionRig(configure: (paths, locations) => new GameSession(paths, locations) { GivenData = _ => Data() });
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Mode == GameMode.Pve, "the data");

        await rig.Session.TakeStoryAsync(Reading(StoryPartState.Done, StoryPartState.Active, StoryPartState.NotStarted), DateTime.Now);

        var notice = rig.Said[^1];
        Assert.Equal("Long Road: part 1 done, part 2 now active", notice.Text);
        Assert.NotNull(notice.StoryUndo);
        Assert.Equal(TimeSpan.FromSeconds(GameSession.StoryUndoSeconds), notice.Duration);
        Assert.Equal(ObservationSource.StoryScreenshot, rig.Snapshot.Quests["p1"].Source);
        Assert.Equal(StoryFreshness.Fresh, rig.Snapshot.Story.Of("ch").Freshness);
        Assert.NotNull(rig.Session.GetSetting(StoryBook.Key(GameMode.Pve)));

        Assert.True(await rig.Session.UndoStoryAsync(notice.StoryUndo!.Id));
        Assert.False(rig.Snapshot.Quests.ContainsKey("p1"));
        Assert.Equal(StoryFreshness.NotRead, rig.Snapshot.Story.Of("ch").Freshness);
        Assert.False(await rig.Session.UndoStoryAsync(notice.StoryUndo.Id));

        await rig.Session.TakeStoryAsync(Reading(StoryPartState.Unread) with
        {
            State = "ACTIVE", Failure = "current part not identified",
        }, DateTime.Now);
        Assert.Equal("Long Road: the current part couldn't be identified; its parts keep their last state.", rig.Said[^1].Text);
        Assert.Null(rig.Said[^1].StoryUndo);
        Assert.Equal(StoryFreshness.NotRead, rig.Snapshot.Story.Of("ch").Freshness);

        // A screen that couldn't be read, or of a chapter the data lacks: nothing changes, and the notice says so.
        await rig.Session.TakeStoryAsync(new StoryChapterReading("ch-gone", [StoryPartState.Done]), DateTime.Now);
        Assert.Equal("Couldn't read the story chapter in your screenshot. Take it again with the whole chapter in view.", rig.Said[^1].Text);
        Assert.Null(rig.Said[^1].StoryUndo);
        Assert.Equal(StoryFreshness.NotRead, rig.Snapshot.Story.Of("ch").Freshness);
    }
    [Theory]
    [InlineData(1)]
    [InlineData(13)]
    public async Task A_chapter_with_many_parts_reports_changes_or_its_current_part_without_offscreen_failures(int current)
    {
        var data = Data();
        var ids = Enumerable.Range(1, 25).Select(n => $"test-part-{n}").ToList();
        var tasks = new[] { Quest("ch", "Long Road", null, story: new ApiStory(null, ids)) }
            .Concat(ids.Select((id, i) => Quest(id, "", null,
                needs: i == 0 ? [] : [new(ids[i - 1], ["active", "complete"])], story: new ApiStory("ch", null)) with
            {
                Objectives = [new ApiObjective("test-objective-" + id, "visit",
                    i + 1 == current ? "copper antenna" : "silver dish", false, null, null, null, 1, null, null, null, null, null, false)],
            })).ToDictionary(q => q.Id);
        var chapterData = new GameData
        {
            Mode = data.Mode, Language = data.Language, Maps = data.Maps, Traders = data.Traders, ItemNames = data.ItemNames,
            MapDefinitions = data.MapDefinitions, CheckedAt = data.CheckedAt, Tasks = tasks,
        };
        var catalogue = Assert.Single(GameSession.StoryCandidates(chapterData));
        var picture = new PictureOcr(2560, 1440,
        [
            new("TASKS", 1510, 24, 90, 24), new("CHAPTER", 230, 194, 110, 24),
            new("Long Road", 230, 226, 300, 40), new("ACTIVE", 1560, 220, 95, 24),
            new("Main objectives", 210, 495, 180, 24), new("Locate the copper antenna", 297, 535, 500, 24),
        ]);
        var reading = StoryChapterReader.Read(picture, [catalogue], _ => false, new DateTimeOffset(Shot))!;
        await using var rig = new SessionRig(configure: (paths, locations) => new GameSession(paths, locations)
        {
            GivenData = _ => chapterData,
        });
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Mode == GameMode.Pve, "the data");

        await rig.Session.TakeStoryAsync(reading, Shot);
        var changed = current == 1 ? "part 1 now active" : "parts 1–12 done, part 13 now active";
        Assert.Equal("Long Road: " + changed, rig.Said[^1].Text);
        var first = rig.Snapshot.Story.Of("ch").Record!;
        Assert.Equal(25, first.Parts.Count);
        for (var i = 0; i < ids.Count; i++)
            Assert.Equal(i + 1 < current ? StoryPartState.Done : i + 1 == current ? StoryPartState.Active
                    : i == current ? StoryPartState.ProbablyStarted : StoryPartState.NotStarted,
                first.Parts[ids[i]]);

        await rig.Session.TakeStoryAsync(reading, Shot.AddMinutes(1));
        Assert.Equal($"Long Road: on part {current}", rig.Said[^1].Text);
        Assert.NotNull(rig.Said[^1].StoryUndo);
        Assert.True(await rig.Session.UndoStoryAsync(rig.Said[^1].StoryUndo!.Id));
        Assert.Equal(Shot, rig.Snapshot.Story.Of("ch").Record!.ShotAt);

        await rig.Session.TakeStoryAsync(reading with
        {
            CurrentParts = [], Parts = Enumerable.Repeat(StoryPartState.Unread, 25).ToArray(),
            Failure = StoryChapterReader.CurrentPartNotIdentified,
        }, Shot.AddMinutes(2));
        Assert.Equal("Long Road: the current part couldn't be identified; its parts keep their last state.", rig.Said[^1].Text);
        Assert.Null(rig.Said[^1].StoryUndo);
        Assert.Equal(first, rig.Snapshot.Story.Of("ch").Record);
    }

    [Fact]
    public async Task A_notice_names_a_story_step_without_a_name_by_its_chapter_and_part()
    {
        // The second part under a game-shaped id, as the game's messages name quests.
        const string part = "aaaaaaaaaaaaaaaaaaaaaa02";
        var data = Data();
        var tasks = data.Tasks.Values.Where(q => q.Id != "p2").Select(q => q.Id switch
        {
            "ch" => q with { Story = new ApiStory(null, ["p1", part, "p3"]) },
            "p3" => q with { TaskRequirements = [new(part, ["complete"])] },
            _ => q,
        }).Append(Quest(part, "", null, needs: [new("p1", ["complete"])], story: new ApiStory("ch", null))).ToDictionary(q => q.Id);
        await using var rig = new SessionRig(configure: (paths, locations) => new GameSession(paths, locations)
        {
            GivenData = _ => new GameData
            {
                Mode = data.Mode, Language = data.Language, Maps = data.Maps, Traders = data.Traders, ItemNames = data.ItemNames,
                MapDefinitions = data.MapDefinitions, CheckedAt = data.CheckedAt, Tasks = tasks,
            },
        });
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Mode == GameMode.Pve, "the data");

        rig.Notification("ChatMessageReceived", $$"""
            {
              "type": "new_message",
              "eventId": "test-event-{{part}}",
              "dialogId": "54cb50c76803fa8b248b4571",
              "message": { "_id": "test-message-{{part}}", "type": 10, "dt": {{DateTimeOffset.Now.ToUnixTimeSeconds()}}, "text": "quest", "templateId": "{{part}} description" }
            }
            """, DateTime.Now);
        await rig.Until(s => s.Quests.ContainsKey(part), "the part started");
        await rig.Until(() => rig.Notices.Contains("Long Road · part 2: started"), "the part's notice");
        // The part it needs is done because a later quest shows it, said by the part's name.
        Assert.Equal("Done · because Long Road · part 2 needs it", QuestList.StateLine(rig.Snapshot.Quests["p1"]));
    }
}
