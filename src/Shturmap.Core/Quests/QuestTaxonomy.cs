namespace Shturmap.Core.Quests;

/// <summary>
/// What an objective asks the player to do. See docs/DESIGN.md §5. Names follow the game's own task types where one
/// fits (Elimination, Exploration, Pickup) and the community's terms otherwise (found in raid).
/// </summary>
public enum ObjectiveKind
{
    Elimination,
    Exploration,
    Pickup,
    Place,
    FindInRaid,
    Survive,

    /// <summary>Done outside the raid: hand-ins, builds, skills, trader levels.</summary>
    Trader,
}

public static class QuestTaxonomy
{
    // Tie-break order when a quest's in-raid objectives are split evenly between types.
    private static readonly ObjectiveKind[] Priority =
        [ObjectiveKind.Elimination, ObjectiveKind.Pickup, ObjectiveKind.Place, ObjectiveKind.Exploration, ObjectiveKind.Survive, ObjectiveKind.FindInRaid];

    /// <summary>
    /// What an objective asks, from all that tells it: a tarkov.dev objective <c>type</c>; for one of type "condition" (a
    /// story part's) the game's kind of <paramref name="condition"/>; and whether the data says that it is
    /// <paramref name="onMap"/>. An item, note or tape to get ("CompletableItem") on a map is picked up there; without one
    /// it is made, given or sent, which is no raid work. Every other condition waits for something reached elsewhere, on
    /// whatever map (build ruling, 2026-12-22). The app reads it as <c>ApiObjective.Kind</c>.
    /// </summary>
    public static ObjectiveKind Classify(string? objectiveType, string? condition = null, bool onMap = false) => objectiveType switch
    {
        "condition" when condition == "CompletableItem" && onMap => ObjectiveKind.Pickup,
        "shoot" => ObjectiveKind.Elimination,
        "visit" => ObjectiveKind.Exploration,
        "findQuestItem" => ObjectiveKind.Pickup,
        "plantItem" or "plantQuestItem" or "mark" or "useItem" => ObjectiveKind.Place,
        "findItem" => ObjectiveKind.FindInRaid,
        // tarkov.dev's "experience" is an in-raid health condition (e.g. stay under an effect), not player XP.
        "extract" or "experience" => ObjectiveKind.Survive,
        _ => ObjectiveKind.Trader,
    };

    public static bool InRaid(ObjectiveKind kind) => kind != ObjectiveKind.Trader;

    /// <summary>Kinds that count on any map when the objective names none.</summary>
    public static bool WorksAnywhere(ObjectiveKind kind) => kind is ObjectiveKind.Elimination or ObjectiveKind.FindInRaid or ObjectiveKind.Survive;

    /// <summary>A quest's kind: its most common in-raid objective kind, or Trader if it has none.</summary>
    public static ObjectiveKind QuestKind(IEnumerable<ObjectiveKind> objectiveKinds)
    {
        var counts = objectiveKinds.Where(InRaid).GroupBy(k => k).ToDictionary(g => g.Key, g => g.Count());
        if (counts.Count == 0)
            return ObjectiveKind.Trader;
        var most = counts.Values.Max();
        return Priority.First(k => counts.GetValueOrDefault(k) == most);
    }

    public static string Label(ObjectiveKind kind) => kind switch
    {
        ObjectiveKind.Elimination => CoreTexts.QuestKindElimination,
        ObjectiveKind.Exploration => CoreTexts.QuestKindExploration,
        ObjectiveKind.Pickup => CoreTexts.QuestKindPickup,
        ObjectiveKind.Place => CoreTexts.QuestKindPlace,
        ObjectiveKind.FindInRaid => CoreTexts.QuestKindFindInRaid,
        ObjectiveKind.Survive => CoreTexts.QuestKindSurvive,
        _ => CoreTexts.QuestKindTrader,
    };

    public static string Explanation(ObjectiveKind kind) => kind switch
    {
        ObjectiveKind.Elimination => CoreTexts.QuestKindEliminationMeans,
        ObjectiveKind.Exploration => CoreTexts.QuestKindExplorationMeans,
        ObjectiveKind.Pickup => CoreTexts.QuestKindPickupMeans,
        ObjectiveKind.Place => CoreTexts.QuestKindPlaceMeans,
        ObjectiveKind.FindInRaid => CoreTexts.QuestKindFindInRaidMeans,
        ObjectiveKind.Survive => CoreTexts.QuestKindSurviveMeans,
        _ => CoreTexts.QuestKindTraderMeans,
    };

    // The type symbol's tooltip: the name and what it asks, one whole text per type, so that each language writes what
    // follows the colon as it should (owner, 2026-10-11: German writes lower case there, help's table a capital).
    public static string Tip(ObjectiveKind kind) => kind switch
    {
        ObjectiveKind.Elimination => CoreTexts.QuestKindEliminationTip,
        ObjectiveKind.Exploration => CoreTexts.QuestKindExplorationTip,
        ObjectiveKind.Pickup => CoreTexts.QuestKindPickupTip,
        ObjectiveKind.Place => CoreTexts.QuestKindPlaceTip,
        ObjectiveKind.FindInRaid => CoreTexts.QuestKindFindInRaidTip,
        ObjectiveKind.Survive => CoreTexts.QuestKindSurviveTip,
        _ => CoreTexts.QuestKindTraderTip,
    };
}
