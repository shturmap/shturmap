using System.Text.RegularExpressions;
using Shturmap.App.Rules;

namespace Shturmap.Core.Tests;

// Where the quest details' pane or strip stands (docs/QUESTVIEW.md §15), and that every change of view asks.
public class PanePlacesTests
{
    private static PanePlace Of(bool data = true, bool inRaid = false, bool pmc = true, bool desk = false, bool quests = false, bool tour = false, bool stacked = false) =>
        PanePlaces.Of(data, inRaid, pmc, desk, quests, tour, stacked);

    [Fact]
    public void Plan_has_it_at_the_map_and_Quests_its_own() =>
        Assert.Equal((PanePlace.Map, PanePlace.Quests), (Of(), Of(quests: true)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_desk_has_neither_pane_nor_strip(bool overQuests) =>
        Assert.Equal(PanePlace.None, Of(desk: true, quests: overQuests));

    [Fact]
    public void Nothing_stands_before_the_game_data() => Assert.Equal(PanePlace.None, Of(data: false));

    [Fact]
    public void A_raid_has_it_but_for_a_Scav() =>
        Assert.Equal((PanePlace.Map, PanePlace.None), (Of(inRaid: true), Of(inRaid: true, pmc: false)));

    [Fact]
    public void The_tour_takes_its_place_only_where_it_stands_below_the_map() =>
        Assert.Equal((PanePlace.Map, PanePlace.None), (Of(tour: true), Of(tour: true, stacked: true)));

    // The three view flags are set in one method, which places the pane: a switch of view that sets them itself would
    // leave the pane as it was until the next snapshot.
    [Fact]
    public void Every_change_of_view_goes_through_the_method_that_places_it()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Shturmap.slnx")))
            root = root.Parent;
        Assert.NotNull(root);
        var setters = Directory.GetFiles(Path.Combine(root.FullName, "src", "Shturmap.App"), "MainWindow*.cs")
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"ViewModel\.(PlanUp|DeskUp|QuestsUp) = ").Select(m => (File: Path.GetFileName(file), Flag: m.Groups[1].Value)))
            .Order().ToList();
        Assert.Equal([("MainWindow.Pane.cs", "DeskUp"), ("MainWindow.Pane.cs", "PlanUp"), ("MainWindow.Pane.cs", "QuestsUp")], setters);
    }
}
