using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Shturmap.Session;

namespace Shturmap.App.Controls;

/// <summary>How far an objective is in a raid (docs/QUESTVIEW.md §8, *The quest's contents in a raid*).</summary>
/// <param name="Direction">The words under the distance, the height last ("ahead-left · 5 m down").</param>
/// <param name="Instead">What stands in the distance's place without one here: Anywhere, On this map, After raid, another map's name.</param>
/// <param name="Takes">What it takes: "Bring: … · Without: …".</param>
/// <param name="KeyId">The one key that line names, to light with it.</param>
public sealed record PaneReadout(string Distance, string Direction, string Instead, string Takes, string? KeyId)
{
    /// <summary>The direction alone, without the height.</summary>
    public string Way { get; init; } = "";
}

/// <summary>What a raid adds to the pane's quest: each open objective's readout, their order, nearest first, and the age
/// of the position they were measured from.</summary>
public sealed record PaneRaid(IReadOnlyDictionary<string, PaneReadout> Readouts, IReadOnlyList<string> Order, string Age);

/// <summary>An objective's row in the pane. In a raid its readout follows each position in place, so its pictures stay.</summary>
public sealed partial class PaneObjective(CardObjective card, bool inRaid) : ObservableObject
{
    public CardObjective Card { get; } = card;

    // Out of a raid the row is its item's; in one it is the objective's, whose places it lights, and only the cell the item's.
    public string? RowItem => inRaid ? null : Card.ItemId;

    public string? CellItem => inRaid ? Card.ItemId : null;

    public string? RowObjective => inRaid ? Card.ObjectiveId : null;

    public string? RowQuest => inRaid ? Card.QuestId : null;

    /// <summary>Where its quest item comes from, said by <see cref="Takes"/> in a raid.</summary>
    public string With => inRaid ? "" : Card.With;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Distance), nameof(DistanceShown), nameof(Tags), nameof(Least), nameof(Instead), nameof(InsteadShown))]
    [NotifyPropertyChangedFor(nameof(Takes), nameof(TakesShown), nameof(KeyId), nameof(TextBrush), nameof(GlyphBrush))]
    public partial PaneReadout? Readout { get; set; }

    public string Distance => Readout?.Distance ?? "";

    public string Instead => Readout?.Instead ?? "";

    public string Takes => Readout?.Takes ?? "";

    public string? KeyId => Readout?.KeyId;

    public IReadOnlyList<string> Tags => Readout is { Direction.Length: > 0 } readout ? Caps.Of(readout.Direction).Split(" · ") : [];

    // Nothing to go to here: the row steps back.
    public Brush TextBrush => CardLook.TextBrush(Card.Done || Instead.Length > 0);

    public Brush GlyphBrush => CardLook.GlyphBrush(Card.Done || Instead.Length > 0);

    /// <summary>The distances under each other: a column of at least 64 DIP.</summary>
    public double Least => Distance.Length > 0 ? 64 : 0;

    public Visibility DistanceShown => ShownIf(Distance);

    public Visibility InsteadShown => ShownIf(Instead);

    public Visibility TakesShown => ShownIf(Takes);

    private static Visibility ShownIf(string text) => text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
}
