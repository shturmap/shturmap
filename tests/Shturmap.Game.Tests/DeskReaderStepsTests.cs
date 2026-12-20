using Shturmap.Core.Desk;
using Shturmap.Game.Screenshots;

namespace Shturmap.Game.Tests;

// What the desk's reading hands over as it reads (owner, 2026-11-04, decision page: D1 C + D): the outline once the layout
// pass is done, every item's frame from the lines alone; then each region as it is read; then, through the menus' reader,
// the whole reading before the Tasks check and the stash marks. On the drawn GEAR tab.
public sealed partial class DeskReaderTests
{
    private sealed class DeclaredStory : IStoryChapterReader
    {
        public Task<StoryChapterReading?> ReadAsync(SkiaSharp.SKBitmap picture, CancellationToken ct = default) =>
            Task.FromResult<StoryChapterReading?>(new StoryChapterReading(null, []) { Failure = "current part not recognised" });
    }

    [Fact]
    public async Task A_recognised_but_unread_story_screen_stops_before_any_desk_outline_or_page()
    {
        var folder = Directory.CreateTempSubdirectory("shturmap-story-route-");
        try
        {
            var path = Path.Combine(folder.FullName, "chapter.png");
            using (var picture = Gear().Bitmap.Copy())
                await File.WriteAllBytesAsync(path, picture.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray(), Ct);
            var steps = new List<DeskStep>();
            var at = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
            var menu = await new MenuScreenshotReader(null, null, Reader(), new DeclaredStory()).ReadAsync(path, [],
                new DeskCatalogue(Catalogue), at, Ct, s => { steps.Add(s); return Task.CompletedTask; });
            Assert.NotNull(menu!.Story);
            Assert.Null(menu.Story.ChapterId);
            Assert.Equal(at, menu.Story.ReadAt);
            Assert.Null(menu.Desk);
            Assert.Null(menu.Stash);
            Assert.Empty(steps);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task The_gear_tab_hands_over_its_outline_first_then_each_region_and_the_frames_are_the_cells_read()
    {
        using var picture = Gear().Bitmap.Copy();
        var steps = new List<DeskStep>();
        var look = await Reader().LookAsync(picture, new DeskCatalogue(Catalogue), new DateTimeOffset(2026, 1, 1, 15, 40, 0, TimeSpan.Zero), Ct, raid: false,
            step: s =>
            {
                steps.Add(s);
                return Task.CompletedTask;
            });
        var page = look.Page!;
        var outlined = Assert.IsType<DeskOutlined>(steps[0]);
        Assert.Equal(DeskScreen.Gear, outlined.Screen);
        // Each region after it, in the reading's order, as the page holds it.
        Assert.Equal(page.Regions.Select(r => r.Key), steps.Skip(1).Select(s => Assert.IsType<DeskRegionRead>(s).Region.Key));
        var outline = outlined.Outline;
        Assert.Equal(page.Regions.Select(r => r.Key).Order(), outline.Regions.Select(r => r.Key).Order());
        foreach (var region in page.Regions)
        {
            var frames = outline.Region(region.Key)!;
            Assert.All(frames.Cells, c => Assert.Empty(c.Ids));
            Assert.Equal(region.Parts, frames.Parts);
            Assert.Equal((region.Cols, region.Rows), (frames.Cols, frames.Rows));
            // Every item read in a grid stands where a frame of the outline stood (the shapes are the screenshot's own).
            foreach (var cell in region.Cells.Where(c => !c.IsSlot))
                Assert.Contains(frames.Cells, f => !f.IsSlot && f.Rect.Overlaps(cell.Rect));
            // Every slot read had its frame; a slot with no label (the headwear) none.
            foreach (var slot in region.Cells.Where(c => c.IsSlot))
                Assert.Contains(frames.Cells, f => f.Slot == slot.Slot);
        }
        Assert.DoesNotContain(outline.Region("loadout")!.Cells, c => c.Slot == "headwear");
    }

    [Fact]
    public async Task The_menus_reader_hands_the_desk_over_whole_and_a_picture_of_none_of_its_screens_hands_over_nothing()
    {
        var reader = new MenuScreenshotReader(null, null, Reader());
        var folder = Directory.CreateTempSubdirectory("shturmap-steps-");
        try
        {
            var gear = Path.Combine(folder.FullName, "gear.png");
            using (var picture = Gear().Bitmap.Copy())
                await File.WriteAllBytesAsync(gear, picture.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray(), Ct);
            var steps = new List<DeskStep>();
            Task Step(DeskStep s)
            {
                steps.Add(s);
                return Task.CompletedTask;
            }
            var menu = await reader.ReadAsync(gear, [], new DeskCatalogue(Catalogue), new DateTimeOffset(2026, 1, 1, 15, 40, 0, TimeSpan.Zero), Ct, Step);
            Assert.IsType<DeskOutlined>(steps[0]);
            var whole = Assert.IsType<DeskRead>(steps[^1]);
            Assert.Same(menu!.Desk, whole.Reading);
            Assert.All(steps.Skip(1).SkipLast(1), s => Assert.IsType<DeskRegionRead>(s));

            // A dark picture of nothing: the layout pass alone, nothing handed over, no page.
            var dark = Path.Combine(folder.FullName, "dark.png");
            using (var nothing = new SkiaSharp.SKBitmap(1920, 1080))
            {
                nothing.Erase(new SkiaSharp.SKColor(12, 12, 12));
                await File.WriteAllBytesAsync(dark, nothing.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray(), Ct);
            }
            steps.Clear();
            menu = await reader.ReadAsync(dark, [], new DeskCatalogue(Catalogue), default, Ct, Step);
            Assert.Empty(steps);
            Assert.Null(menu!.Desk!.Page);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
