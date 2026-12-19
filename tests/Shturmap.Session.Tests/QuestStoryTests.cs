using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session.Tests;

// The quest view's Story group (docs/QUESTVIEW.md §3, §6, §7): story chapters and their steps belong to no trader, a step is
// named by its chapter, and a story quest the logs haven't shown says so in place of a state. Every name and id is made up.
public class QuestStoryTests
{
    private const string Bosun = "t-bosun", Vera = "t-vera", Ghost = "t-ghost";
    private static readonly DateTime Day = new(2026, 1, 1, 12, 0, 0);

    private static ApiTask Quest(string id, string name, string? trader, int level, List<ApiTaskRequirement>? needs = null, ApiStory? story = null) =>
        new(id, name, null, trader, null, level, false, false, null, null, null, false, needs,
            [new ApiObjective("o-" + id, "findItem", "Find the thing", false, null, null, null, 1, null, null, null, null, null, false)],
            null, story);

    // Bosun's Cold Storage and Vera's Lamp Room, which needs the chapter's second step done. The chapter Long Road lists
    // its steps second, then first; the first names Bosun, the second a trader the data doesn't know. A loose step names no
    // chapter the data has.
    private static GameData Data(bool story = true) => new()
    {
        Mode = GameMode.Pve,
        Language = "en",
        Maps = new Dictionary<string, ApiMap>(),
        Tasks = new[]
        {
            Quest("q1", "Cold Storage", Bosun, 5),
            Quest("q2", "Lamp Room", Vera, 3, needs: [new("s2", ["complete"])]),
            Quest("s1", "", Bosun, 0, story: new ApiStory("ch", null)),
            Quest("ch", "Long Road", null, 0, story: new ApiStory(null, ["s2", "s1"])),
            Quest("s2", "", Ghost, 0, needs: [new("s1", ["complete"])], story: new ApiStory("ch", null)),
            Quest("s3", "Loose End", null, 0, story: new ApiStory("ch-gone", null)),
        }.Where(t => story || t.Story is null).ToDictionary(t => t.Id),
        Traders = new Dictionary<string, ApiTrader> { [Bosun] = new(Bosun, "Bosun", null, null), [Vera] = new(Vera, "Vera", null, null) },
        ItemNames = new Dictionary<string, string>(),
        MapDefinitions = [],
        CheckedAt = DateTimeOffset.Now,
    };

    // The logs show the first step active and Cold Storage done.
    private static Dictionary<string, QuestStatus> States() => new()
    {
        ["s1"] = new("s1", QuestState.Active, ObservationSource.Log, Day),
        ["q1"] = new("q1", QuestState.Completed, ObservationSource.Log, Day),
    };

    private static QuestListView List(QuestFilter? filter = null) => QuestList.Build(Data(), null, States(), filter ?? QuestFilter.None);

    [Fact]
    public void Story_stands_after_active_and_before_the_traders_each_chapter_heading_its_steps_in_its_order()
    {
        var view = List();

        Assert.Equal(["active", "story", "trader:t-bosun", "trader:t-vera"], view.Groups.Select(g => g.Id));
        var story = view.Groups[1];
        Assert.Equal("Story", story.Head);
        Assert.Equal(["ch", "s2", "s1", "s3"], story.Rows.Select(r => r.QuestId));
        Assert.Equal(["Long Road", "Long Road · part 1", "Long Road · part 2", "Loose End"], story.Rows.Select(r => r.Name));
        Assert.All(story.Rows, r => { Assert.True(r.Story); Assert.Null(r.TraderId); Assert.Equal("Story", r.TraderName); });
    }

    [Fact]
    public void Story_steps_belong_to_no_trader_whatever_trader_they_name()
    {
        var view = List();

        // Bosun's group and count hold his own quest alone; the trader the data doesn't know gets no group.
        Assert.Equal(["q1"], view.Groups.Single(g => g.Id == "trader:t-bosun").Rows.Select(r => r.QuestId));
        Assert.Equal("Bosun · 1 of 1 done", view.Groups.Single(g => g.Id == "trader:t-bosun").Head);
        Assert.DoesNotContain(view.Groups, g => g.Id == "trader:t-ghost");
        // The active step stands in Active as a story quest.
        Assert.True(Assert.Single(view.Groups[0].Rows).Story);
        // Every quest counts, but a trader only story steps name is none.
        Assert.Equal("6 quests · 2 traders", QuestList.Catalogue(Data()));
    }

    [Fact]
    public void A_story_quest_the_logs_havent_shown_says_so_in_place_of_a_state_and_one_they_show_keeps_it()
    {
        var rows = List().Groups[1].Rows.ToDictionary(r => r.QuestId);

        Assert.Equal(QuestMark.Story, rows["ch"].Mark);
        Assert.Equal(QuestMark.Story, rows["s2"].Mark);
        Assert.Equal(["Story progress isn't in the game's log"], rows["s2"].Notes);
        Assert.Equal(QuestMark.Active, rows["s1"].Mark);
        Assert.Empty(rows["s1"].Notes);
        Assert.Equal("Story progress isn't in the game's log", QuestList.StateWord(QuestMark.Story));
        // In no state chip.
        Assert.Empty(List(QuestFilter.None.WithChip(QuestChip.CouldStart)).Matching);
    }

    [Fact]
    public void The_story_button_shares_the_traders_slot_and_shows_only_the_story_group()
    {
        var story = QuestFilter.None.WithTrader(QuestFilter.Story);
        Assert.Equal(["story"], List(story).Groups.Select(g => g.Id));
        Assert.Null(story.WithTrader(QuestFilter.Story).Trader);
        Assert.Equal(Bosun, story.WithTrader(Bosun).Trader);
        Assert.DoesNotContain(List(QuestFilter.None.WithTrader(Bosun)).Groups, g => g.Id == "story");
        // It stays while the data holds story quests, and lets go when it holds none.
        Assert.Equal(QuestFilter.Story, QuestList.ReconcileFilter(story, Data()).Trader);
        Assert.Null(QuestList.ReconcileFilter(story, Data(story: false)).Trader);
        Assert.True(QuestList.HasStory(Data()));
        Assert.False(QuestList.HasStory(Data(story: false)));
        Assert.DoesNotContain(QuestList.Build(Data(story: false), null, States(), QuestFilter.None).Groups, g => g.Id == "story");
        // A card's link to a story step lifts a portrait's filter that would hide it.
        Assert.Null(QuestList.Reveal(QuestFilter.None.WithTrader(Bosun), "s2", Data(), null, States()).Trader);
        Assert.Equal("story", QuestList.GroupOf(Data().Tasks["s1"]));
    }

    [Fact]
    public void The_search_finds_a_step_by_the_name_it_shows()
    {
        var view = List(QuestFilter.None with { Search = "part 2" });

        Assert.Equal(["s1"], view.Matching);
    }

    [Fact]
    public void A_chapters_details_say_story_in_the_traders_place_and_the_honest_words()
    {
        var details = QuestList.Details(Data(), null, States(), "ch")!;

        Assert.True(details.Story);
        Assert.Equal("Story", details.Facts);
        Assert.Equal("Story progress isn't in the game's log", details.State);
        Assert.Equal(QuestMark.Story, details.Mark);
        Assert.Equal("Long Road · part 1", QuestList.Details(Data(), null, States(), "s2")!.Name);
        Assert.Equal("Long Road · part 1", QuestCards.Build(Data(), States(), "s2")!.Name);
    }

    [Fact]
    public void A_story_step_a_trader_quest_needs_stands_in_its_answer_as_story()
    {
        var states = States();
        states["s1"] = new("s1", QuestState.Completed, ObservationSource.Log, Day);
        var answer = QuestAnswers.Build(Data(), states, QuestAsk.Needs("q2"))!;

        var step = answer.Groups.SelectMany(g => g.Rows).Single(r => r.QuestId == "s2");
        Assert.Equal("Long Road · part 1", step.Row.Name);
        Assert.Equal("Story · No level · Story progress isn't in the game's log", step.Meta);
        // Its need met, it gets no estimate of whether it could start.
        Assert.Null(step.Gates);
    }
}
