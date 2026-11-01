namespace Shturmap.App.Controls;

/// <summary>What a card is about: a quest or an item.</summary>
public abstract record CardKey
{
    public sealed record Quest(string Id) : CardKey
    {
        public override string ToString() => "quest:" + Id;
    }

    public sealed record Item(string Id) : CardKey
    {
        public override string ToString() => "item:" + Id;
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

/// <summary>A card a <see cref="CardStack"/> can show: the quest card or the item card.</summary>
public interface ICard
{
    CardKey Key { get; }

    /// <summary>The quest's or item's name (for the study log).</summary>
    string Title { get; }

    CardMode Mode { get; }

    void SetMode(CardMode mode);
}
