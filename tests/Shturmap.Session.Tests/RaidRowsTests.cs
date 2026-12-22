using Shturmap.Core.Quests;

namespace Shturmap.Session.Tests;

// The rows of a raid's quest lists (docs/QUESTVIEW.md §8, *A quest's row*; owner, 2026-12-22). Every quest is made up.
public class RaidRowsTests
{
    private static ObjectiveView Objective(string quest, string id, double? distance, bool place = true, bool done = false, ObjectiveKind kind = ObjectiveKind.Exploration) =>
        new(quest, "Quest " + quest, "Vask", id, "Objective " + id, done, place, distance, null, null, kind, null, TraderId: "vask");

    private static PlanQuestView Planned(string quest, string synopsis = "") => new(quest, "Quest " + quest, ObjectiveKind.Exploration, "vask") { Synopsis = synopsis };

    private static MapPlanView Plan(string[] finish, string[] progress) =>
        new("customs", "Customs", finish.Select(q => Planned(q, "Do " + q)).ToList(), progress.Select(q => Planned(q)).ToList(), [], 40, []);

    private static RaidRowGroups Rows(ObjectiveView[] objectives, MapPlanView plan, string[] marks, params string[] anyMap) =>
        RaidRows.Of(objectives, plan, marks.ToHashSet(StringComparer.Ordinal), anyMap.Select(q => Planned(q)),
            o => o.Kind == ObjectiveKind.Elimination ? RaidInstead.Anywhere : RaidInstead.OnThisMap);

    [Fact]
    public void Each_group_stands_nearest_first_by_the_nearest_open_place()
    {
        var rows = Rows(
            [
                Objective("a", "a1", 300), Objective("b", "b1", 90), Objective("b", "b2", 40, done: true), Objective("m", "m1", 500), Objective("n", "n1", 200),
                Objective("n", "n2", 80), Objective("p", "p1", 10),
            ],
            Plan(["a", "b", "m"], ["n", "p"]), ["n", "m"]);
        Assert.Equal(["n", "m"], rows.Marked.Select(r => r.QuestId));
        Assert.Equal(["b", "a"], rows.Complete.Select(r => r.QuestId));
        Assert.Equal(["p"], rows.Progress.Select(r => r.QuestId));
        Assert.Equal("n2", rows.Marked[0].Nearest?.ObjectiveId);
        // A ticked objective is no place to go to.
        Assert.Equal(90, rows.Complete[0].Nearest?.Distance);
        Assert.Equal("Do b", rows.Complete[0].Open);
    }

    [Fact]
    public void Anywhere_stands_where_what_is_open_needs_no_place()
    {
        var rows = Rows([Objective("a", "a1", null, place: false, kind: ObjectiveKind.Elimination), Objective("b", "b1", null)], Plan(["a", "b"], []), []);
        Assert.Equal(RaidInstead.Anywhere, rows.Complete.Single(r => r.QuestId == "a").Instead);
        // A place without a position yet: neither a distance nor Anywhere.
        Assert.Equal((RaidInstead.Nothing, (ObjectiveView?)null), (rows.Complete.Single(r => r.QuestId == "b").Instead, rows.Complete.Single(r => r.QuestId == "b").Nearest));
    }

    [Fact]
    public void On_this_map_stands_before_anywhere_and_neither_beside_a_place()
    {
        ObjectiveView Kill(string quest, string id) => Objective(quest, id, null, place: false, kind: ObjectiveKind.Elimination);
        var rows = Rows([Kill("a", "a1"), Objective("a", "a2", null, place: false), Kill("b", "b1"), Objective("b", "b2", null, place: false, done: true),
            Objective("c", "c1", 30), Objective("c", "c2", null, place: false)], Plan(["a", "b", "c"], []), []);
        Assert.Equal([RaidInstead.OnThisMap, RaidInstead.Anywhere, RaidInstead.Nothing],
            new[] { "a", "b", "c" }.Select(q => rows.Complete.Single(r => r.QuestId == q).Instead));
    }

    [Fact]
    public void A_quest_with_nothing_open_here_has_no_row()
    {
        var rows = Rows([Objective("a", "a1", 20, done: true), Objective("b", "b1", null, place: false, kind: ObjectiveKind.Trader), Objective("c", "c1", 20)], Plan(["a", "b", "c"], []), ["a"]);
        Assert.Empty(rows.Marked);
        Assert.Equal(["c"], rows.Complete.Select(r => r.QuestId));
    }

    [Fact]
    public void Quests_of_any_map_stand_last_marked_or_in_their_own_group()
    {
        var rows = Rows([Objective("a", "a1", 20)], Plan(["a"], []), ["x", "a"], "x", "y");
        Assert.Equal(["a", "x"], rows.Marked.Select(r => r.QuestId));
        Assert.Equal(RaidInstead.Anywhere, rows.Marked[1].Instead);
        Assert.Equal(["y"], rows.AnyMap.Select(r => r.QuestId));
    }

    [Fact]
    public void Without_objectives_there_are_no_rows() => Assert.Empty(Rows([], Plan(["a"], []), ["a"]).Marked);
}
