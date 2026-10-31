using Shturmap.Core.Raid;

namespace Shturmap.App.Rules;

/// <summary>
/// When Halloween's colony of bats bursts out of the big cue (owner, 2026-10-31: "change the animation to be one with cool
/// bats flying"; from a panel, the same day; docs/DESIGN.md, "Halloween", *The bats*): as RAID LOADING or QUEST COMPLETE
/// springs open, while the bats are on, with Windows' animation effects on. Never in a raid: RAID LOADING comes before one
/// starts, and a QUEST COMPLETE that comes while one loads or runs has no colony, for it would draw across the map the player
/// is reading.
/// </summary>
public static class ColonyRule
{
    /// <param name="raidLoading">The cue is RAID LOADING.</param>
    /// <param name="questComplete">The cue is QUEST COMPLETE.</param>
    /// <param name="phase">Where the raid is.</param>
    /// <param name="bats">Whether the bats are on: the season (MainWindow.HalloweenNow), or a preview or "--bats" asking.</param>
    /// <param name="effects">Windows' animation effects.</param>
    public static bool Flies(bool raidLoading, bool questComplete, RaidPhase phase, bool bats, bool effects)
    {
        if (!bats || !effects)
            return false;
        return raidLoading ? phase != RaidPhase.InRaid : questComplete && phase == RaidPhase.Menu;
    }
}
