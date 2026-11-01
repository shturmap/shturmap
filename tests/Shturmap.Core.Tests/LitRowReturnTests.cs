using Shturmap.App.Rules;

namespace Shturmap.Core.Tests;

/// <summary>
/// The rail when the light from the map goes out (docs/DESIGN.md §4, "Quest cards", *The lit row comes into view*; a UI
/// check of 2026-11-01: in a raid, a late objective pointed at on the map scrolled the rail past the glance, NEXT and EXIT,
/// and it stayed there once the pointer had left the map): in a raid it goes back to where it stood before the light
/// moved it; out of a raid, and where the light didn't move it, it stays.
/// </summary>
public class LitRowReturnTests
{
    [Fact]
    public void In_a_raid_the_rail_goes_back_where_it_stood_before_the_light()
    {
        Assert.Equal(0, LitRowReturn.Back(inRaid: true, home: 0, now: 640));
        // Scrolled by hand before the light came on: back there, not to the top.
        Assert.Equal(120, LitRowReturn.Back(inRaid: true, home: 120, now: 640));
    }

    [Fact]
    public void Out_of_a_raid_the_rail_stays_where_the_light_took_it() =>
        Assert.Null(LitRowReturn.Back(inRaid: false, home: 0, now: 640));

    [Fact]
    public void Where_the_light_moved_nothing_nothing_moves()
    {
        Assert.Null(LitRowReturn.Back(inRaid: true, home: 120, now: 120));
        Assert.Null(LitRowReturn.Back(inRaid: true, home: 120, now: 120.3));
        // No light from the map was on.
        Assert.Null(LitRowReturn.Back(inRaid: true, home: null, now: 640));
    }
}
