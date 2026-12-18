namespace Shturmap.App.Rules;

/// <summary>
/// PLAN | DESK | QUESTS, the one choice of view out of a raid (owner, 2026-12-11, approved 2026-12-12;
/// docs/QUESTVIEW.md §2), and the quest view's list rules that don't need the window (§3).
/// </summary>
public static class QuestsSwitch
{
    private static readonly WindowState[] Order = [WindowState.Plan, WindowState.Desk, WindowState.Quests];

    /// <summary>What the window shows: Raid while one loads or runs, else the view chosen (the desk over the quest view
    /// when a stash screenshot opened it there).</summary>
    public static WindowState Shown(bool inRaid, bool deskChosen, bool questsChosen) =>
        inRaid ? WindowState.Raid : deskChosen ? WindowState.Desk : questsChosen ? WindowState.Quests : WindowState.Plan;

    /// <summary>What ← or → on the switch picks: the view before or after the one shown, the ends staying where they are;
    /// any other key nothing (Windows' virtual-key codes).</summary>
    public static WindowState? ByArrow(WindowState shown, int virtualKey)
    {
        var at = Array.IndexOf(Order, shown);
        if (at < 0)
            return null;
        return virtualKey switch
        {
            0x25 => Order[Math.Max(0, at - 1)],
            0x27 => Order[Math.Min(Order.Length - 1, at + 1)],
            _ => null,
        };
    }

    /// <summary>
    /// Where Esc with nothing else open goes (§2, *Leaving*): from the quest view to Plan; from a desk that a stash
    /// screenshot opened over the quest view back to the quest view, from any other desk to Plan.
    /// </summary>
    public static WindowState Escape(WindowState shown, bool deskOverQuests) =>
        shown == WindowState.Desk && deskOverQuests ? WindowState.Quests : WindowState.Plan;

    /// <summary>
    /// Whether leaving the quest view puts the keyboard focus on the MAP list (§2, *Leaving*; owner, 2026-12-18): when the
    /// focus was inside the view (its rail or its panel) and the player went to Plan or the desk, where the list shows.
    /// The map itself is no focus stop. A raid taking the window, or a focus elsewhere, leaves the focus alone.
    /// </summary>
    public static bool FocusToMapList(WindowState shown, bool focusInside) =>
        focusInside && shown is WindowState.Plan or WindowState.Desk;

    /// <summary>
    /// Whether a new layout of the list waits (§3, *Re-orders*): one from the logs or new data waits while the pointer is
    /// over the list; the player's own change (a filter, a search, a choice) moves it at once.
    /// </summary>
    public static bool Waits(bool fromPlayer, bool pointerOverList) => !fromPlayer && pointerOverList;

    /// <summary>
    /// Where the keyboard focus goes when the row it was on goes (§3, *Choosing*): the next row of its old group that is
    /// still shown, else the previous one, else none (then the switch's QUESTS).
    /// </summary>
    /// <param name="group">The old group's rows, in their order, by key.</param>
    public static string? FocusAfter(IReadOnlyList<string> group, string gone, IReadOnlySet<string> shown)
    {
        var at = group.ToList().IndexOf(gone);
        if (at < 0)
            return null;
        for (var i = at + 1; i < group.Count; i++)
        {
            if (shown.Contains(group[i]))
                return group[i];
        }
        for (var i = at - 1; i >= 0; i--)
        {
            if (shown.Contains(group[i]))
                return group[i];
        }
        return null;
    }
}
