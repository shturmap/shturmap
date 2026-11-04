using Shturmap.Core;
using Shturmap.Core.Maps;
using static Shturmap.Map.Tests.TestView;

namespace Shturmap.Map.Tests;

// Screenshot taps' views (owner, 2026-11-04, decision page: D2 A, "Screenshot taps"; docs/DESIGN.md §4, *Screenshot taps*):
// two taps go back and forth between the close-up (near) and the area around them, three show the whole map, and
// two taps from there go back to the view before it; a later tap of a run overrides the code before.
public class TapViewsTests
{
    [Fact]
    public void Two_taps_go_back_and_forth_between_the_area_and_near()
    {
        var taps = new TapViews();
        Assert.Equal(TapView.Area, taps.Code(2, run: 1));
        Assert.Equal(TapView.Near, taps.Code(2, run: 2));
        Assert.Equal(TapView.Area, taps.Code(2, run: 3));
    }

    [Fact]
    public void The_third_tap_overrides_the_second_and_two_taps_go_back_to_the_view_before_the_run()
    {
        var taps = new TapViews();
        // Near (the player's own view): tap 2 starts toward the area, tap 3 turns it to the whole map.
        Assert.Equal(TapView.Area, taps.Code(2, run: 1));
        Assert.Equal(TapView.Whole, taps.Code(3, run: 1));
        // "2 taps: back": to the view before the run (near), not to the area tap 2 set off for.
        Assert.Equal(TapView.Near, taps.Code(2, run: 2));
        Assert.Equal(TapView.Area, taps.Code(2, run: 3));
        Assert.Equal(TapView.Whole, taps.Code(3, run: 4));
        // Before that run the area stood: back to it.
        Assert.Equal(TapView.Whole, taps.Shown);
        Assert.Equal(TapView.Area, taps.Code(2, run: 5));
    }

    [Fact]
    public void From_the_area_the_overridden_code_counts_from_the_area_too()
    {
        var taps = new TapViews();
        taps.Code(2, run: 1); // area
        // A run of three from the area: its second tap would go near, its third shows the whole map.
        Assert.Equal(TapView.Near, taps.Code(2, run: 2));
        Assert.Equal(TapView.Whole, taps.Code(3, run: 2));
        Assert.Equal(TapView.Area, taps.Code(2, run: 3));
    }

    // The close-up is a fixed scale settings choose (owner, 2026-11-04: "The zoomed in zoom needs to be much closer"; "Near
    // should be a fixed close up value that should be able to set in the settings. But it should be really close per
    // default"), never the zoom last set by hand, and always clearly closer than the area.
    [Fact]
    public void The_close_up_is_settings_scale_and_area_and_whole_follow_the_whole_maps_zoom()
    {
        // Customs: 0.239 map units a metre; at the owner's display scale (1) the closest is 12 DIPs a metre, about 50 px a unit.
        var closest = TapViews.CloseUpZoom(CloseUp.Closest, 0.239, 1);
        Assert.Equal(12 / 0.239, closest, 6);
        Assert.InRange(closest, 46, 64);
        Assert.True(TapViews.CloseUpZoom(CloseUp.Closer, 0.239, 1) < closest);
        Assert.True(TapViews.CloseUpZoom(CloseUp.Close, 0.239, 1) < TapViews.CloseUpZoom(CloseUp.Closer, 0.239, 1));
        // The display's scale counts: the same buildings at the same size at 150 %.
        Assert.Equal(closest * 1.5, TapViews.CloseUpZoom(CloseUp.Closest, 0.239, 1.5), 6);
        Assert.Equal(closest, TapViews.Zoom(TapView.Near, 3, closest), 9);
        Assert.Equal(3 * 1.7, TapViews.Zoom(TapView.Area, 3, closest), 9);
        Assert.Equal(3, TapViews.Zoom(TapView.Whole, 3, closest));
    }

    [Fact]
    public void The_close_up_is_at_least_twice_the_areas_zoom()
    {
        // Factory, 1.629 map units a metre, in a large window: its whole map at 9 px a unit, the area at 15.3; 12 DIPs a
        // metre alone would be 7.4, wider than the area.
        var scale = TapViews.CloseUpZoom(CloseUp.Closest, 1.629, 1);
        Assert.True(scale < 9 * TapViews.AreaFactor);
        Assert.Equal(9 * TapViews.AreaFactor * TapViews.NearOverArea, TapViews.Zoom(TapView.Near, 9, scale), 9);
    }

    [Fact]
    public void The_close_up_is_the_closest_unless_the_player_chose_another()
    {
        Assert.Equal(CloseUp.Closest, TapCloseUp.Default);
        Assert.Equal(CloseUp.Closest, TapCloseUp.Parse(null));
        Assert.Equal(CloseUp.Closest, TapCloseUp.Parse("something else"));
        foreach (var step in Enum.GetValues<CloseUp>())
            Assert.Equal(step, TapCloseUp.Parse(TapCloseUp.Format(step)));
    }

    [Fact]
    public void A_zoom_by_hand_makes_the_view_the_players_own_again_and_leaves_the_close_up_as_it_is()
    {
        var taps = new TapViews();
        taps.Code(2, run: 1); // area
        taps.ZoomedByHand();
        Assert.Equal(TapView.Own, taps.Shown);
        Assert.Equal(TapView.Area, taps.Code(2, run: 2));
        Assert.Equal(TapView.Near, taps.Code(2, run: 3));
        // A zoom by hand took nothing from the close-up: it is settings' scale, whatever the hand did.
        Assert.Equal(50.0, TapViews.Zoom(TapView.Near, 2, 50.0), 9);
    }
    [Fact]
    public void Two_taps_after_the_whole_map_button_go_back_to_the_view_before_it()
    {
        var taps = new TapViews();
        taps.Fitted();
        Assert.Equal(TapView.Near, taps.Code(2, run: 1));
        taps.Code(2, run: 2); // area
        taps.Fitted();
        Assert.Equal(TapView.Area, taps.Code(2, run: 3));
        // A new map, fitted, is nobody's tap view: two taps show its area.
        taps.NewMap();
        Assert.Equal(TapView.Area, taps.Code(2, run: 4));
    }

    // Follow my position stays on: near and area put the view on the player, and the whole map the taps showed stays whole
    // until the player changes the view (MapView.ScreenshotTapped: FollowState.Fitted, as 0 and the button since the owner's
    // "Yes, like the taps" of 2026-11-04).
    [Fact]
    public void Following_the_taps_whole_map_holds_until_the_player_changes_the_view()
    {
        var follow = new FollowState();
        follow.Set(true);
        follow.Fitted();
        Assert.True(follow.HoldsWhole);
        Assert.False(follow.Glides);
        Assert.False(follow.Zoomed());
        // A drag, a zoom by hand, F or two taps (both centre on the player), following switched.
        foreach (var change in new Action[] { follow.Dragged, follow.ZoomedByHand, follow.Centred, () => follow.Set(true) })
        {
            follow.Fitted();
            change();
            Assert.False(follow.HoldsWhole);
            Assert.True(follow.Glides);
        }
        // 0, the button or three taps again: the whole map, still held.
        follow.Fitted();
        follow.Fitted();
        Assert.True(follow.HoldsWhole);
        // Not following, nothing moves the view by itself anyway.
        follow.Set(false);
        follow.Fitted();
        Assert.False(follow.HoldsWhole);
        Assert.False(follow.Glides);
    }

    [Fact]
    public void A_tap_view_puts_the_player_where_following_puts_them_at_its_own_zoom()
    {
        var (camera, scene) = Of([]);
        var now = new DateTime(2026, 1, 1, 12, 0, 0);
        camera.Restore(new MapPoint(0, 0), 1.0);
        scene.Player = new PlayerFix(new WorldPoint(120, 0, -80), 90, now.AddSeconds(-1)) { Quiet = true };
        var zoom = 2.5;
        var at = FollowState.Target(scene, camera.Viewport, zoom, now)!.Value;
        camera.Restore(at, zoom);
        var p = camera.ToScreen(scene.Projection.ToMap(scene.Player.Position));
        var heading = scene.Projection.ScreenHeadingDegrees(scene.Player.Position, 90) * Math.PI / 180;
        Assert.Equal(camera.Viewport.Width / 2 - Math.Sin(heading) * camera.Viewport.Width / 6, p.X, 2);
        Assert.Equal(camera.Viewport.Height / 2 + Math.Cos(heading) * camera.Viewport.Height / 6, p.Y, 2);
    }

    [Fact]
    public void The_taps_whole_map_is_the_view_a_fit_gives()
    {
        var (camera, scene) = Of([]);
        var rect = scene.Projection.WorldRect;
        var whole = camera.WholeView(rect, 24, Camera.LabelRoom);
        camera.Restore(new MapPoint(5, 5), 7);
        camera.Fit(rect, 24, Camera.LabelRoom);
        Assert.Equal(camera.Zoom, whole.Zoom, 9);
        Assert.Equal(camera.Center.X, whole.Center.X, 6);
        Assert.Equal(camera.Center.Y, whole.Center.Y, 6);
    }
}
