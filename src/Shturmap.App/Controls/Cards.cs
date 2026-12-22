namespace Shturmap.App.Controls;

/// <summary>What a card is about: a quest or an item.</summary>
public abstract record CardKey
{
    /// <param name="Objective">The objective pointed at, where it is one's place or row: its card names it.</param>
    public sealed record Quest(string Id, string? Objective = null) : CardKey
    {
        public override string ToString() => "quest:" + Id;
    }

    public sealed record Item(string Id) : CardKey
    {
        public override string ToString() => "item:" + Id;
    }

    /// <summary>An ending of a story chapter or a decision on the way to one (docs/QUESTVIEW.md §21): a step in the details
    /// alone, never a card.</summary>
    /// <param name="Key">As the graph names it: "end:…", "fork:…".</param>
    public sealed record Ending(string Chapter, string Key) : CardKey
    {
        public override string ToString() => Key;
    }
}

public enum CardMode
{
    /// <summary>
    /// Shown while the pointer is on its subject or on the card; goes away with it. Solid, as a held card is (owner,
    /// 2026-11-01: "It should be opaque right away to improve readability"; until then at 80 %).
    /// </summary>
    Hover,

    /// <summary>Clicked: stays until a click elsewhere, Esc, or another click on its subject. Framed in amber.</summary>
    Held,
}

/// <summary>A card a <see cref="CardStack"/> can show: a quest's short card or an item's card.</summary>
public interface ICard
{
    CardKey Key { get; }

    /// <summary>The quest's or item's name (for the study log).</summary>
    string Title { get; }

    CardMode Mode { get; }

    /// <summary>Whether a click holds it; a quest's short card nothing holds.</summary>
    bool CanHold => true;

    void SetMode(CardMode mode);
}
