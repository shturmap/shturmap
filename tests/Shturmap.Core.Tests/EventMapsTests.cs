using Shturmap.Core.Maps;

namespace Shturmap.Core.Tests;

// Battlestate's Halloween maps are drawn as variants of the map they dress (owner, 2026-10-31: "Add the infected maps as
// well"): the app's own two names beside tarkov.dev's altMaps, standing aside once it lists them. No raid there has been
// seen in a log yet, so the map is named by the data's scene path or its location id, whichever the game writes.
public class EventMapsTests
{
    private const string MapsJson = """
        [ { "normalizedName": "factory", "maps": [ { "key": "factory", "projection": "interactive", "transform": [1, 0, 1, 0],
            "bounds": [[100, -100], [-100, 100]], "altMaps": ["night-factory"] } ] },
          { "normalizedName": "the-lab", "maps": [ { "key": "the-lab", "projection": "interactive", "transform": [1, 0, 1, 0],
            "bounds": [[100, -100], [-100, 100]] } ] } ]
        """;

    private static MapDefinition Definition(string key, params string[] alt) =>
        new() { Key = key, AltKeys = alt, Transform = [1, 0, 1, 0], Bounds = new WorldBox(-100, -100, 100, 100) };

    [Fact]
    public void Reading_maps_json_puts_each_event_map_among_its_bases_alternate_maps()
    {
        var definitions = MapDefinitionReader.Read(MapsJson);
        Assert.Equal(["factory", "the-lab"], definitions.Select(d => d.Key));
        Assert.Equal(["night-factory", "infected-factory"], definitions[0].AltKeys);
        Assert.Equal(["infected-lab"], definitions[1].AltKeys);
        Assert.True(definitions[0].Matches("infected-factory"));
    }

    [Fact]
    public void It_stands_aside_where_maps_json_lists_the_map_or_gives_it_an_entry()
    {
        // Listed by tarkov.dev: not twice.
        var listed = EventMaps.Supplement([Definition("factory", "infected-factory"), Definition("the-lab")]);
        Assert.Equal(["infected-factory"], listed[0].AltKeys);
        // Listed under another map than the app says: tarkov.dev's word stands.
        var elsewhere = EventMaps.Supplement([Definition("factory"), Definition("other", "infected-factory")]);
        Assert.Empty(elsewhere[0].AltKeys);
        // An entry of its own.
        var own = EventMaps.Supplement([Definition("factory"), Definition("infected-factory")]);
        Assert.Empty(own[0].AltKeys);
        // No base to go under: nothing, and nothing added.
        var none = EventMaps.Supplement([Definition("customs")]);
        Assert.Empty(Assert.Single(none).AltKeys);
    }

    [Fact]
    public void An_event_map_has_its_bases_grid()
    {
        foreach (var (variant, key) in EventMaps.Bases)
        {
            var definition = EventMaps.Supplement([Definition(key)]).Single(d => d.Matches(variant));
            Assert.Equal(key, definition.Key);
            Assert.True(GridOrigins.Frozen.ContainsKey(definition.Key));
            Assert.True(SquadGrid.For(definition).Fixed);
        }
    }

    private static readonly MapIdentity[] Maps =
    [
        new("m-f", "factory", "factory4_day", "maps/factory_day_preset.bundle", "Factory"),
        new("m-if", "infected-factory", "factory_event", "maps/factory_event_preset.bundle", "Infected Factory"),
        new("m-l", "the-lab", "laboratory", "maps/laboratory_preset.bundle", "The Lab"),
        new("m-il", "infected-lab", "laboratory_event", "maps/laboratory_event_preset.bundle", "Infected Lab"),
    ];

    [Theory]
    [InlineData("maps/factory_event_preset.bundle", null, "infected-factory")]
    [InlineData("MAPS/FACTORY_EVENT_PRESET.BUNDLE", null, "infected-factory")]
    [InlineData(null, "factory_event", "infected-factory")]
    [InlineData("maps/unseen_preset.bundle", "factory_event", "infected-factory")]
    [InlineData("maps/factory_event.bundle", null, "infected-factory")]
    [InlineData("maps/laboratory_event_preset.bundle", null, "infected-lab")]
    [InlineData(null, "laboratory_event", "infected-lab")]
    [InlineData("maps/laboratory_event.bundle", null, "infected-lab")]
    [InlineData("maps/factory_day_preset.bundle", "factory4_day", "factory")]
    public void The_map_is_named_by_its_scene_or_its_location(string? scene, string? location, string expected) =>
        Assert.Equal(expected, new MapResolver(Maps).Resolve(scene, location)?.NormalizedName);

    [Fact]
    public void A_data_that_gives_no_scene_still_names_the_map_by_its_stem_and_a_data_without_the_map_names_none()
    {
        var noScene = Maps.Select(m => m with { ScenePath = null, NameId = "elsewhere" }).ToList();
        Assert.Equal("infected-lab", new MapResolver(noScene).Resolve("maps/laboratory_event_preset.bundle")?.NormalizedName);
        // The event over and the map gone from the data: not known, never taken for the base map.
        var gone = Maps.Where(m => !m.NormalizedName.StartsWith("infected", StringComparison.Ordinal)).ToList();
        Assert.Null(new MapResolver(gone).Resolve("maps/factory_event_preset.bundle", "factory_event"));
    }
}
