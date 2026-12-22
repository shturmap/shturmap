namespace Shturmap.Session;

/// <summary>
/// Whether the quest pane stands open, and beside that the chosen quest it shows out of a raid (docs/QUESTVIEW.md §15; owner,
/// 2026-12-22). Open or closed is one state for Plan, Quests and a raid, from its loading on: the player's choice, kept in
/// <see cref="Setting"/> over a restart, open until they close it. Which quest a raid shows is <see cref="RaidDetails"/>'.
/// </summary>
public sealed class QuestPaneState
{
    /// <summary>The setting in shturmap.db: "0" while closed.</summary>
    public const string Setting = "details.open";

    private readonly Action<string, string>? _save;
    private string? _last;

    /// <param name="read">Reads a setting; null where there is none.</param>
    /// <param name="save">Writes one.</param>
    public QuestPaneState(Func<string, string?>? read = null, Action<string, string>? save = null)
    {
        _save = save;
        Open = read?.Invoke(Setting) != "0";
    }

    public bool Open { get; private set; }

    /// <summary>The quest shown out of a raid; null where the pane is closed, or open with nothing to show.</summary>
    public string? Chosen { get; private set; }

    private void Keep(bool open)
    {
        if (Open == open)
            return;
        Open = open;
        _save?.Invoke(Setting, open ? "1" : "0");
    }

    /// <summary>A quest shown, which opens the pane; or none, which leaves the pane as it is.</summary>
    public void Choose(string? quest)
    {
        Chosen = quest;
        if (quest is not null)
            Keep(true);
    }

    /// <summary>In Plan, the open pane with nothing chosen shows the map's first marked quest, chosen from then on, so that
    /// taking its mark off doesn't take it away.</summary>
    /// <returns>Whether one was chosen now.</returns>
    public bool Offer(IEnumerable<string> marks)
    {
        if (!Open || Chosen is not null)
            return false;
        Chosen = marks.FirstOrDefault();
        return Chosen is not null;
    }

    /// <summary>×, in a raid too: nothing is chosen, the last quest is remembered.</summary>
    public void Close()
    {
        _last = Chosen ?? _last;
        Chosen = null;
        Keep(false);
    }

    /// <summary>The strip, or a quest shown in a raid: open, out of a raid with the quest shown last, where the data still
    /// has it.</summary>
    public void Reopen(Func<string, bool> known)
    {
        if (Open)
            return;
        Keep(true);
        Chosen = _last is { } last && known(last) ? last : null;
    }

    /// <summary>Another mode: no quest, chosen or remembered; open or closed as it was.</summary>
    public void Forget() => Chosen = _last = null;
}
