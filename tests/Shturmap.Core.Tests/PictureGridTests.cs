using Shturmap.App.Rules;

namespace Shturmap.Core.Tests;

// A quest's pictures all at once in the middle (docs/QUESTVIEW.md §16, *All pictures*): the balanced grid, no empty cell,
// the first picture spanning rows where it must, a 200 DIP floor under which the view scrolls down, never sideways.
public class PictureGridTests
{
    // The caption block under each frame (padding 10, the caption, the maps, the credit) at 100 %.
    private const double Caption = 88;

    // The middle's sizes the spec names (Plan at 1600 × 900, Quests' widest at 1920 × 1080, a stacked 900 × 560's upper
    // part), less the view's 22 DIP padding and its head and switch rows.
    public static TheoryData<int, double, double> Rooms()
    {
        var rooms = new TheoryData<int, double, double>();
        foreach (var (width, height) in new[] { (768.0, 777.0), (1158.0, 832.0), (270.0, 400.0) })
            for (var n = 1; n <= 12; n++)
                rooms.Add(n, width - 44, height - 134);
        return rooms;
    }

    [Theory]
    [MemberData(nameof(Rooms))]
    public void No_cell_stays_empty_and_nothing_is_wider_than_the_room(int n, double width, double height)
    {
        var grid = PictureGrid.Of(n, width, height, Caption);

        Assert.InRange(grid.FirstSpan, 1, grid.Rows);
        // The cells the first picture spans beyond its own fill exactly the cells the last row leaves empty.
        Assert.Equal(grid.Columns * grid.Rows - n, grid.FirstSpan - 1);
        Assert.True(grid.Columns * grid.CellWidth + (grid.Columns - 1) * PictureGrid.Gap <= width + 0.01, "wider than the room");
        if (grid.Scrolls)
            Assert.True(grid.CellWidth >= PictureGrid.Floor || grid.Columns == 1, $"{n}: scrolling frames under the floor");
        else
        {
            Assert.True(PictureGrid.FrameWidth(grid.CellWidth, grid.CellHeight, Caption) >= PictureGrid.Floor, $"{n}: a frame under the floor");
            Assert.True(grid.Rows * grid.CellHeight + (grid.Rows - 1) * PictureGrid.Gap <= height + 0.01, $"{n}: taller than the room");
        }
    }

    [Fact]
    public void Three_pictures_in_Plans_middle_stand_as_the_mock_up_has_them()
    {
        // 768 × 777 at 1600 × 900: two columns, the first picture down the whole first column, the others beside it.
        var grid = PictureGrid.Of(3, 724, 643, Caption);

        Assert.Equal((2, 2, 2, false), (grid.Columns, grid.Rows, grid.FirstSpan, grid.Scrolls));
        Assert.Equal(355, grid.CellWidth);
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(2, 2, 1)]
    [InlineData(4, 2, 2)]
    public void The_columns_that_make_the_smallest_frame_largest_win(int n, int columns, int rows)
    {
        var grid = PictureGrid.Of(n, 1114, 698, Caption);

        Assert.Equal((columns, rows), (grid.Columns, grid.Rows));
    }

    [Fact]
    public void A_caption_is_measured_at_its_frames_own_width()
    {
        // A credit on one line at 300 DIP and more, on two under it.
        static double Wraps(double width) => width < 300 ? 70 : 54;

        // A frame in a 400 × 177 cell would be 219 wide under a one-line caption; at that width the caption takes two.
        Assert.Equal((177 - 70) * 16 / 9.0, PictureGrid.FrameWidth(400, 177, Wraps), 3);
        // Under the floor, the rows are as tall as a frame of the cell's width over its caption at that width.
        var grid = PictureGrid.Of(12, 856, 180, Wraps);
        Assert.True(grid.Scrolls);
        Assert.Equal(Math.Round(grid.CellWidth * 9 / 16) + Wraps(grid.CellWidth), grid.CellHeight);
    }

    [Fact]
    public void Under_the_floor_the_frames_keep_it_and_the_view_scrolls_down()
    {
        // Twelve pictures in a stacked window's short middle.
        var grid = PictureGrid.Of(12, 856, 180, Caption);

        Assert.True(grid.Scrolls);
        Assert.Equal(4, grid.Columns);
        Assert.True(grid.CellWidth >= PictureGrid.Floor);
        Assert.Equal(Math.Round(grid.CellWidth * 9 / 16) + Caption, grid.CellHeight);
    }
}
