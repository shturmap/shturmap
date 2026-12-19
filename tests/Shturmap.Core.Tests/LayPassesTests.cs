using Shturmap.App.Rules;

namespace Shturmap.Core.Tests;

/// <summary>
/// A layout pass begun inside another makes the outer one stale (the quest web's replay of 2026-12-19: the pane opening
/// narrowed the web while it was being laid out, and the outer pass went on with columns the inner one had dropped).
/// </summary>
public class LayPassesTests
{
    [Fact]
    public void A_pass_alone_stays_current()
    {
        var passes = new LayPasses();
        var pass = passes.Begin();
        Assert.True(passes.Current(pass));
    }

    [Fact]
    public void A_pass_begun_inside_another_makes_the_outer_one_stale()
    {
        var passes = new LayPasses();
        var outer = passes.Begin();
        var inner = passes.Begin();
        Assert.False(passes.Current(outer));
        Assert.True(passes.Current(inner));
    }
}
