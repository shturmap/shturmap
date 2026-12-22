namespace Shturmap.Session;

/// <summary>What one press does: ticks an objective as done, or takes that tick off again.</summary>
public sealed record NearestTickAct(string ObjectiveId, bool Undo);

/// <summary>
/// The rule behind the shortcut that ticks the nearest objective in a raid (docs/QUESTVIEW.md §17, *Tick the nearest
/// objective*; owner, 2026-12-22): a press ticks the one NEXT names; again within <see cref="UndoWindow"/> it takes that
/// tick off, whatever NEXT names by then; later it ticks the one now nearest. Pure: the app ticks through the tick box's
/// own code and says what happened.
/// </summary>
public sealed class NearestTick(TimeProvider? time = null)
{
    /// <summary>How long a press takes the last tick off (build ruling, 2026-12-22); its notice stands as long.</summary>
    public static readonly TimeSpan UndoWindow = TimeSpan.FromSeconds(5);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private (string Objective, long At)? _last;

    /// <summary>A press: what it does, or null for nothing.</summary>
    /// <param name="next">The open objective NEXT names, or null (no position yet, nothing left).</param>
    /// <param name="ticked">Whether an objective of an active quest is ticked now.</param>
    public NearestTickAct? Press(string? next, Func<string, bool> ticked)
    {
        if (_last is { } last && _time.GetElapsedTime(last.At) <= UndoWindow)
        {
            _last = null;
            // Gone since (its quest completed, or its box clicked): the press meant that tick, so it ticks nothing else.
            return ticked(last.Objective) ? new NearestTickAct(last.Objective, Undo: true) : null;
        }
        _last = null;
        if (next is null || ticked(next))
            return null;
        _last = (next, _time.GetTimestamp());
        return new NearestTickAct(next, Undo: false);
    }

    /// <summary>The raid is over: nothing of it is left to take back.</summary>
    public void End() => _last = null;
}
