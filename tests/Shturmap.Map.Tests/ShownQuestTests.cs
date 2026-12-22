using SkiaSharp;
using Shturmap.Core.Maps;
using static Shturmap.Map.Tests.TestView;

namespace Shturmap.Map.Tests;

// The quest shown at the right on the map (owner, 2026-12-22; docs/QUESTVIEW.md §15): brackets of ink around each of its open
// places and its name in ink; a marked quest keeps its colour, and nothing steps back for either.
public class ShownQuestTests
{
    private static readonly SKColor Ink = Palette.Sk(Palette.Ink);

    [Fact]
    public void Its_open_places_are_shown_with_its_name_in_ink_whether_it_is_marked_or_not()
    {
        var (camera, scene) = Of([Quest("a", 100, 0, "A", group: "a"), Quest("a2", -100, 0, "A two", group: "a"), Quest("b", 0, 200, "B", group: "b"),
            Quest("done", 0, -200, "A done", MarkerKind.ObjectiveDone, group: "a")]);
        scene.ShownQuest = "a";
        foreach (var marked in new[] { false, true })
        {
            scene.Kept = marked ? new HashSet<string> { "a" } : new HashSet<string>();
            var layout = MapRenderer.Layout(camera, scene, 1);
            Assert.Equal(["A", "A two"], layout.Markers.Where(m => m.InPane).Select(m => m.Marker.Label).Order());
            Assert.All(layout.Labels.Where(l => l.Of.InPane), l => Assert.Equal((Ink, true, true), (l.Color, l.Bold, l.Plate)));
            Assert.Equal(2, layout.Labels.Count(l => l.Of.InPane));
            Assert.All(layout.Markers.Where(m => m.InPane), m => Assert.Equal(marked ? MapRenderer.PickColors[0] : Palette.Sk(Palette.Amber), m.Color));
            Assert.False(scene.HasHighlight);
        }
        scene.ShownQuest = null;
        Assert.DoesNotContain(MapRenderer.Layout(camera, scene, 1).Markers, m => m.InPane);
    }

    [Fact]
    public void No_name_stands_over_the_brackets()
    {
        var (camera, scene) = Of([Quest("a", 0, 0, "A quest", group: "a"), Quest("b", -70, 0, "Its neighbour", group: "b")]);
        scene.ShownQuest = "a";
        var layout = MapRenderer.Layout(camera, scene, 1);
        var brackets = MapRenderer.BracketBox(layout.Markers.Single(m => m.InPane), 1);
        Assert.Equal((44f, 44f), (brackets.Width, brackets.Height));
        Assert.All(layout.Labels, l => Assert.False(l.Box.IntersectsWith(brackets)));
    }

    [Fact]
    public void The_brackets_are_drawn_in_ink_at_the_corners_alone()
    {
        var (camera, scene) = Of([Quest("a", 0, 0, "", group: "a")]);
        SKColor At(int x, int y)
        {
            using var bitmap = new SKBitmap(1000, 1000);
            using (var canvas = new SKCanvas(bitmap))
                MapRenderer.Render(canvas, camera, scene);
            return bitmap.GetPixel(x, y);
        }
        // Half the box is 22: the corner's line lies 0 to 2.5 inside it, 10 long.
        Assert.NotEqual(Ink, At(479, 479));
        scene.ShownQuest = "a";
        foreach (var (x, y) in new[] { (479, 479), (520, 479), (479, 520), (520, 520), (486, 479), (479, 486) })
            Assert.Equal(Ink, At(x, y));
        Assert.NotEqual(Ink, At(500, 479));
    }

    [Fact]
    public void Its_places_out_of_view_get_chevrons()
    {
        var (camera, scene) = Of([Quest("a", 100000, 0, "A", group: "a")]);
        Assert.Empty(MapRenderer.Layout(camera, scene, 1).Chevrons);
        scene.ShownQuest = "a";
        Assert.Single(MapRenderer.Layout(camera, scene, 1).Chevrons);
    }

    [Fact]
    public void Help_lists_the_brackets_only_while_a_quest_is_shown_that_has_a_place_here()
    {
        var (_, scene) = Of([Quest("a", 0, 0, "A", group: "a")]);
        Assert.DoesNotContain(LegendSymbol.ShownQuest, MapLegend.On(scene));
        scene.ShownQuest = "elsewhere";
        Assert.DoesNotContain(LegendSymbol.ShownQuest, MapLegend.On(scene));
        scene.ShownQuest = "a";
        Assert.Contains(LegendSymbol.ShownQuest, MapLegend.On(scene));
    }
}

// The map keeps what it shows while the pane beside it opens, closes or changes its width (owner, 2026-12-22; docs/QUESTVIEW.md
// §15): whole stays whole, a view the player chose keeps its zoom and its middle.
public class WholeMapTests
{
    private static readonly MapRect World = new(0, 0, 2000, 1200);

    private static Camera Whole(float width = 1216)
    {
        var camera = new Camera();
        camera.Resize(new SKSize(width, 828));
        camera.Fit(World, 24, Camera.LabelRoom);
        return camera;
    }

    [Fact]
    public void Whole_stays_whole_at_every_size_and_comes_back_the_same()
    {
        var camera = Whole();
        var before = (camera.Center, camera.Zoom);
        for (var width = 1216f; width >= 770; width -= 60)
        {
            camera.Resize(new SKSize(width, 828));
            Assert.Equal(camera.WholeView(World, 24, Camera.LabelRoom), (camera.Center, camera.Zoom));
        }
        Assert.True(camera.Zoom < before.Zoom);
        camera.Resize(new SKSize(1216, 828));
        Assert.Equal(before, (camera.Center, camera.Zoom));
    }

    [Theory]
    [InlineData("zoom")]
    [InlineData("drag")]
    [InlineData("centre")]
    [InlineData("frame")]
    [InlineData("restore")]
    public void A_view_of_the_players_own_keeps_its_zoom_and_its_middle(string how)
    {
        var camera = Whole();
        switch (how)
        {
            case "zoom": camera.ZoomAt(new SKPoint(300, 300), 2); break;
            case "drag": camera.Pan(40, 0); break;
            case "centre": camera.CenterOn(new MapPoint(500, 500)); break;
            case "frame": camera.Frame(new MapRect(100, 100, 500, 500), 24); break;
            default: camera.Restore(new MapPoint(400, 300), 1.5); break;
        }
        var view = (camera.Center, camera.Zoom);
        camera.Resize(new SKSize(770, 828));
        Assert.Equal(view, (camera.Center, camera.Zoom));
        // 0 begins it again.
        camera.Fit(World, 24, Camera.LabelRoom);
        camera.Resize(new SKSize(1216, 828));
        Assert.Equal(camera.WholeView(World, 24, Camera.LabelRoom), (camera.Center, camera.Zoom));
    }

    [Fact]
    public void A_view_put_back_or_moved_to_that_shows_it_whole_is_whole()
    {
        var camera = Whole();
        var (center, zoom) = (camera.Center, camera.Zoom);
        camera.Restore(new MapPoint(1, 1), 9);
        camera.Restore(center, zoom);
        camera.KeepWhole(World, 24, Camera.LabelRoom);
        camera.Resize(new SKSize(770, 828));
        Assert.Equal(camera.WholeView(World, 24, Camera.LabelRoom), (camera.Center, camera.Zoom));
        camera.Restore(center, zoom * 1.1);
        camera.KeepWhole(World, 24, Camera.LabelRoom);
        camera.Resize(new SKSize(1216, 828));
        Assert.Equal((center, zoom * 1.1), (camera.Center, camera.Zoom));
    }
}
