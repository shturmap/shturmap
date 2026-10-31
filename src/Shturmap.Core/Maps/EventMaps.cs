namespace Shturmap.Core.Maps;

/// <summary>
/// Maps tarkov.dev's data has and its maps.json doesn't draw, drawn here as variants of the map they dress, with its
/// artwork, grid and floors (owner, 2026-10-31: "Add the infected maps as well"; docs/DESIGN.md, "Extract requirements",
/// *The data's defects*). Battlestate's two Halloween maps have no artwork of their own and are in no map's
/// <c>altMaps</c>. A page calls them "Halloween-dressed versions of the maps you already know": that they keep their base
/// map's layout is assumed, not seen, until they have been played. A mapping of two names, nothing of tarkov.dev's.
/// </summary>
public static class EventMaps
{
    /// <summary>An event map's <c>normalizedName</c> to its base map's key in maps.json.</summary>
    public static IReadOnlyDictionary<string, string> Bases { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["infected-factory"] = "factory",
        ["infected-lab"] = "the-lab",
    };

    /// <summary>
    /// The definitions with each event map among its base's <see cref="MapDefinition.AltKeys"/>. It stands aside by itself
    /// where maps.json lists the map under any map or gives it an entry of its own, and where it has no such base.
    /// </summary>
    public static IReadOnlyList<MapDefinition> Supplement(IReadOnlyList<MapDefinition> definitions)
    {
        var result = definitions.ToList();
        foreach (var (variant, key) in Bases)
        {
            if (result.Any(d => d.Matches(variant)))
                continue;
            var at = result.FindIndex(d => string.Equals(d.Key, key, StringComparison.OrdinalIgnoreCase));
            if (at >= 0)
                result[at] = result[at] with { AltKeys = [.. result[at].AltKeys, variant] };
        }
        return result;
    }
}
