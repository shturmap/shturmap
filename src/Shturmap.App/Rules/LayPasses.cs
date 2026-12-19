namespace Shturmap.App.Rules;

/// <summary>
/// Which layout pass of a view is the latest (a replay of 2026-12-19: pinning a quest from Quests' list opened the pane,
/// the web's own layout pass brought the window's layout up to date, the web narrowed, and its size change laid it out
/// again inside the first pass at fewer columns; the first pass then went on with columns that had left and failed). A
/// pass that another began inside it is stale: it stops, the inner pass having done the whole work at the new size.
/// </summary>
public sealed class LayPasses
{
    private int _latest;

    /// <summary>A pass begins: its number.</summary>
    public int Begin() => ++_latest;

    /// <summary>Whether no other pass began since <paramref name="pass"/>.</summary>
    public bool Current(int pass) => pass == _latest;
}
