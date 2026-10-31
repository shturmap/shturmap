using Shturmap.App.Rules;
using Shturmap.Core.Raid;

namespace Shturmap.Core.Tests;

// When Halloween's colony bursts out of the big cue (owner, 2026-10-31; docs/DESIGN.md, "Halloween", *The bats*).
public class ColonyRuleTests
{
    [Theory]
    [InlineData(RaidPhase.Menu)]
    [InlineData(RaidPhase.Loading)]
    public void It_flies_as_a_raid_loads(RaidPhase phase) =>
        Assert.True(ColonyRule.Flies(raidLoading: true, questComplete: false, phase, bats: true, effects: true));

    [Fact]
    public void It_flies_for_a_quest_completed_in_the_menus() =>
        Assert.True(ColonyRule.Flies(raidLoading: false, questComplete: true, RaidPhase.Menu, bats: true, effects: true));

    [Theory]
    [InlineData(RaidPhase.InRaid)]
    [InlineData(RaidPhase.Loading)]
    public void A_quest_completed_in_a_raid_has_none(RaidPhase phase) =>
        Assert.False(ColonyRule.Flies(raidLoading: false, questComplete: true, phase, bats: true, effects: true));

    [Fact]
    public void Nothing_flies_over_a_raid_under_way_whatever_the_cue() =>
        Assert.False(ColonyRule.Flies(raidLoading: true, questComplete: false, RaidPhase.InRaid, bats: true, effects: true));

    [Fact]
    public void No_other_cue_has_one() =>
        Assert.False(ColonyRule.Flies(raidLoading: false, questComplete: false, RaidPhase.Menu, bats: true, effects: true));

    [Fact]
    public void Nothing_flies_with_the_bats_off_or_with_animation_effects_off()
    {
        Assert.False(ColonyRule.Flies(raidLoading: true, questComplete: false, RaidPhase.Menu, bats: false, effects: true));
        Assert.False(ColonyRule.Flies(raidLoading: true, questComplete: false, RaidPhase.Menu, bats: true, effects: false));
        Assert.False(ColonyRule.Flies(raidLoading: false, questComplete: true, RaidPhase.Menu, bats: true, effects: false));
    }
}
