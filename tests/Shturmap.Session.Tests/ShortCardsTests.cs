using Shturmap.Core.Quests;

namespace Shturmap.Session.Tests;

// The objectives a quest's short card names (docs/QUESTVIEW.md §15, *Pointing: the short card*; owner, 2026-12-22).
public class ShortCardsTests
{
    private static string[] Open(int n) => Enumerable.Range(1, n).Select(i => "o" + i).ToArray();

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(5, 5, 0)]
    [InlineData(6, 4, 2)]
    [InlineData(27, 4, 23)]
    public void Five_are_all_named_and_of_six_four(int open, int shown, int more)
    {
        var lines = ShortCards.Lines(Open(open), [], null);
        Assert.Equal(Open(open)[..shown], lines.Shown);
        Assert.Equal(more, lines.More);
    }

    [Fact]
    public void The_one_pointed_at_is_never_among_the_rest()
    {
        Assert.Equal(["o1", "o2", "o3", "o9"], ShortCards.Lines(Open(12), [], "o9").Shown);
        Assert.Equal(["o1", "o2", "o3", "o4"], ShortCards.Lines(Open(12), [], "o2").Shown);
        Assert.Equal(["o1", "o9"], ShortCards.Lines(Open(12), [], "o9", most: 2).Shown);
        var one = ShortCards.Lines(Open(2), [], "o2", most: 1);
        Assert.Equal(["o2"], one.Shown);
        Assert.Equal(1, one.More);
        // A place of an objective that is done, or another quest's.
        Assert.Equal(["o1", "o2", "o3", "o4"], ShortCards.Lines(Open(12), [], "x").Shown);
    }

    [Fact]
    public void One_ticked_on_the_card_keeps_its_place_and_nothing_moves_up()
    {
        var shown = ShortCards.Lines(Open(7), [], null).Shown;
        var ticked = ShortCards.Lines(Open(7).Except(["o2"]).ToList(), shown, null);
        Assert.Equal(shown, ticked.Shown);
        Assert.Equal(3, ticked.More);
        // Unticked again, and another order after a new position.
        var again = ShortCards.Lines(Open(7).Reverse().ToList(), ticked.Shown, null);
        Assert.Equal(shown, again.Shown);
        Assert.Equal(3, again.More);
        Assert.Equal(0, ShortCards.Lines([], shown, null).More);
    }

    [Theory]
    [InlineData(new[] { QuestMark.Done, QuestMark.Active, QuestMark.NotSeen }, 1)]
    [InlineData(new[] { QuestMark.NotSeen, QuestMark.Active }, 1)]
    [InlineData(new[] { QuestMark.Done, QuestMark.Failed, QuestMark.NotSeen }, 2)]
    [InlineData(new[] { QuestMark.Done, QuestMark.Done }, -1)]
    [InlineData(new QuestMark[0], -1)]
    public void A_chapter_shows_the_part_the_player_is_at(QuestMark[] parts, int current)
    {
        var card = new QuestCardView("ch", "Chapter", ObjectiveKind.Pickup, null, "", "", QuestState.Active, [], [], [], "", null);
        var details = new QuestDetails(card, "", QuestMark.Active, [], "", [], [])
            { Parts = parts.Select((m, i) => new QuestPart(new QuestLink("p" + i, "Part " + i, ObjectiveKind.Pickup, m), [], "")).ToList() };
        Assert.Equal(current < 0 ? null : "p" + current, ShortCards.CurrentPart(details)?.Link.QuestId);
    }
}
