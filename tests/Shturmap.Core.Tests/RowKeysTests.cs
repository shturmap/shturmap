using Shturmap.App.Rules;

namespace Shturmap.Core.Tests;

// The keys in the quest lists and the pane's tabs (docs/QUESTVIEW.md §15, *Keyboard and focus*).
public class RowKeysTests
{
    private const int Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28, Enter = 0x0D, Space = 0x20, Tab = 0x09;

    [Theory]
    [InlineData(Up, false, RowKey.Up)]
    [InlineData(Up, true, RowKey.Up)]
    [InlineData(Down, false, RowKey.Down)]
    [InlineData(Down, true, RowKey.Down)]
    [InlineData(Right, false, RowKey.Marker)]
    [InlineData(Right, true, RowKey.None)]
    [InlineData(Left, true, RowKey.Row)]
    [InlineData(Left, false, RowKey.None)]
    [InlineData(Enter, false, RowKey.Press)]
    [InlineData(Space, true, RowKey.Press)]
    [InlineData(Tab, false, RowKey.None)]
    public void A_row_s_keys(int key, bool onMarker, RowKey does) => Assert.Equal(does, RowKeys.Of(key, onMarker));

    [Fact]
    public void Left_and_right_go_through_the_tabs_and_stop_at_the_ends()
    {
        Assert.Equal(1, RowKeys.Tab(Right, 0, 3));
        Assert.Equal(2, RowKeys.Tab(Right, 2, 3));
        Assert.Equal(1, RowKeys.Tab(Left, 2, 3));
        Assert.Equal(0, RowKeys.Tab(Left, 0, 3));
        Assert.Null(RowKeys.Tab(Down, 1, 3));
    }

    [Fact]
    public void A_row_is_read_without_its_empty_parts() =>
        Assert.Equal("Made-up quest, Made-up trader, 120 m", RowKeys.Spoken("Made-up quest", "Made-up trader", "", "120 m", null));
}
