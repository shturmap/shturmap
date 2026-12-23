namespace Shturmap.App.Rules;

/// <summary>Where the quest details can stand, open or as their strip.</summary>
public enum PanePlace
{
    /// <summary>Nowhere: neither pane nor strip.</summary>
    None,

    /// <summary>Beside the map (below it in a narrow window), in Plan and in a PMC's raid.</summary>
    Map,

    /// <summary>In the quest view.</summary>
    Quests,
}

/// <summary>The one rule for where the quest details' pane or strip stands (docs/QUESTVIEW.md §15).</summary>
public static class PanePlaces
{
    /// <param name="data">The game data stands.</param>
    /// <param name="inRaid">A raid loads or runs.</param>
    /// <param name="pmc">It is a PMC's, or its side isn't known.</param>
    /// <param name="desk">The stash desk is up.</param>
    /// <param name="quests">The quest view is up.</param>
    /// <param name="tour">The tour is up.</param>
    /// <param name="stacked">The window is so narrow that the pane stands below the map.</param>
    public static PanePlace Of(bool data, bool inRaid, bool pmc, bool desk, bool quests, bool tour, bool stacked)
    {
        if (!data)
            return PanePlace.None;
        if (inRaid)
            return pmc ? PanePlace.Map : PanePlace.None;
        if (desk)
            return PanePlace.None;
        if (quests)
            return PanePlace.Quests;
        // The tour's band and its example need the map's whole height.
        return tour && stacked ? PanePlace.None : PanePlace.Map;
    }
}
