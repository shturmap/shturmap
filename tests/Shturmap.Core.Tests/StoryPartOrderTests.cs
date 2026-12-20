using Shturmap.Core.Quests;

namespace Shturmap.Core.Tests;

public sealed class StoryPartOrderTests
{
    [Fact]
    public void A_plain_chain_keeps_its_numbers()
    {
        var needs = new Dictionary<string, string[]> { ["one"] = ["chapter"], ["two"] = ["one"], ["three"] = ["two"] };
        Assert.Equal(["one", "two", "three"], StoryPartOrder.Order("chapter", ["one", "two", "three"], id => needs[id]));
    }

    [Fact]
    public void An_external_root_and_its_followers_come_after_the_main_line()
    {
        var needs = new Dictionary<string, string[]>
        {
            ["side"] = ["hidden-tour"], ["side-next"] = ["side"],
            ["one"] = ["chapter"], ["two"] = ["one"], ["three"] = ["two"],
        };
        Assert.Equal(["one", "two", "three", "side", "side-next"],
            StoryPartOrder.Order("chapter", ["side-next", "side", "three", "one", "two"], id => needs[id]));
    }

    [Fact]
    public void Equally_available_parts_keep_the_list_order()
    {
        var needs = new Dictionary<string, string[]> { ["one"] = [], ["left"] = ["one"], ["right"] = ["one"] };
        Assert.Equal(["one", "right", "left"], StoryPartOrder.Order("chapter", ["right", "left", "one"], id => needs[id]));
    }
}
