namespace Shturmap.App.Rules;

/// <summary>What a key does on a quest's row that has the keyboard's focus.</summary>
public enum RowKey
{
    /// <summary>Not a key of the rows: it goes on to whoever takes it.</summary>
    None,
    Up,
    Down,

    /// <summary>To the row's marker.</summary>
    Marker,

    /// <summary>From the marker back to its row.</summary>
    Row,

    /// <summary>Presses what has the focus: the row shows its quest, the marker marks it.</summary>
    Press,
}

/// <summary>
/// The keys in a list of quest rows and in the quest pane's tabs (docs/QUESTVIEW.md §15, *Keyboard and focus*). They work only
/// on what has the focus; nothing here is a key of the window. Windows' virtual-key codes.
/// </summary>
public static class RowKeys
{
    /// <param name="onMarker">The focus is on the row's marker, else on the row.</param>
    public static RowKey Of(int virtualKey, bool onMarker) => virtualKey switch
    {
        0x26 => RowKey.Up,
        0x28 => RowKey.Down,
        0x27 when !onMarker => RowKey.Marker,
        0x25 when onMarker => RowKey.Row,
        0x0D or 0x20 => RowKey.Press,
        _ => RowKey.None,
    };

    /// <summary>The tab ← or → goes to from the <paramref name="at"/>-th of <paramref name="count"/>, the ends staying where they
    /// are, as on PLAN | DESK | QUESTS; null for any other key.</summary>
    public static int? Tab(int virtualKey, int at, int count) => virtualKey switch
    {
        0x25 => Math.Max(0, at - 1),
        0x27 => Math.Min(count - 1, at + 1),
        _ => null,
    };

    /// <summary>What a screen reader says of a row: its parts that say something, as a list.</summary>
    public static string Spoken(params string?[] parts) => string.Join(RuleTexts.ListSeparator, parts.Where(p => !string.IsNullOrEmpty(p)));
}
