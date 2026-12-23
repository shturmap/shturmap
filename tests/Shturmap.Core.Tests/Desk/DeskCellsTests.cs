using Shturmap.App.Rules;
using Shturmap.Core.Desk;

namespace Shturmap.Core.Tests.Desk;

// A desk cell's marks and where they stand (owner, 2026-10-19, from a panel: B1, and the addendum: C1a · Da; docs/DESIGN.md
// §4, *The cell*; Rules.DeskCells): the figure top right after its source, the count bottom right, the notch top left,
// the change bottom left, the tint; the arrow giving way where a long condition takes its room. Made-up cells, English.
public class DeskCellsTests
{
    private static DeskCellSheet Cell(int w, int h, DeskFigure? figure, DeskKeepLevel keep = DeskKeepLevel.None, DeskPrint? print = null, int count = 1,
        params string[] ids) =>
        new(new DeskCell(0, 0, w, h, ids.Length > 0 ? ids : ["item"]) { Print = print, Count = count }, figure, keep, figure?.Plus ?? false);

    private static DeskFigure Flea(double value, DeskArrow arrow = DeskArrow.None, double? change = null, int tint = 0) =>
        new(DeskSource.Flea, value, value, null) { Arrow = arrow, Change48h = change, Tint = tint };

    [Fact]
    public void The_figure_stands_after_its_source_with_its_marks()
    {
        var marks = DeskCells.Of(Cell(2, 1, Flea(902_000)), DeskCells.Small);
        Assert.Equal("902k", marks.Figure);
        Assert.Equal(DeskSourceMark.Flea, marks.Source);
        Assert.Equal(10.5, marks.FigureSize);
        // A trader's person at 40 DIP, the trader's portrait at 56.
        var trader = new DeskFigure(DeskSource.Trader, 31_000, 31_000, "therapist") { Estimate = true };
        Assert.Equal(DeskSourceMark.Trader, DeskCells.Of(Cell(2, 2, trader), DeskCells.Small).Source);
        var large = DeskCells.Of(Cell(2, 2, trader), DeskCells.Large);
        Assert.Equal(DeskSourceMark.Portrait, large.Source);
        Assert.Equal("therapist", large.TraderId);
        Assert.Equal("~31k", large.Figure);
        Assert.Equal(12, large.FigureSize);
        // Contents unseen: "+" after the figure; a weapon's too, with its "~".
        Assert.Equal("34k+", DeskCells.Of(Cell(1, 1, Flea(34_000) with { Plus = true }), DeskCells.Small).Figure);
        Assert.Equal("~83k+", DeskCells.Of(Cell(4, 1, Flea(83_000) with { Plus = true, Estimate = true }), DeskCells.Small).Figure);
    }

    [Fact]
    public void A_cell_with_no_price_has_no_figure()
    {
        var marks = DeskCells.Of(Cell(3, 3, null), DeskCells.Small);
        Assert.Null(marks.Figure);
        Assert.Equal(DeskSourceMark.None, marks.Source);
        Assert.Equal(0, marks.Tint);
        Assert.Null(marks.Change);
    }

    [Fact]
    public void A_cell_that_fits_several_items_has_the_plate_its_range_and_half_its_art()
    {
        var range = new DeskFigure(DeskSource.None, 63_000, 307_000, null) { Unsure = true };
        var marks = DeskCells.Of(Cell(2, 1, range, ids: ["a", "b", "c"]), DeskCells.Small);
        Assert.True(marks.Plate);
        Assert.Equal(0.5, marks.ArtOpacity);
        Assert.Equal("63–307k", marks.Figure);
        Assert.Equal(DeskSourceMark.None, marks.Source);
        // One item named: no plate, the art whole.
        var one = DeskCells.Of(Cell(2, 1, Flea(1_000)), DeskCells.Small);
        Assert.False(one.Plate);
        Assert.Equal(1, one.ArtOpacity);
        // A 1×1 "?" with a wide range: its figure set smaller to stay in the cell, not under 8 px.
        var narrow = DeskCells.Of(Cell(1, 1, new DeskFigure(DeskSource.None, 300, 294_000, null) { Unsure = true }, ids: ["a", "b"]), DeskCells.Small);
        Assert.Equal("0.3–294k", narrow.Figure);
        Assert.InRange(narrow.FigureSize, 8, 10);
        // There the plate leaves the range no room beside it: it stands at the lower left, where a "?" has no change.
        Assert.True(narrow.PlateLow);
        Assert.False(marks.PlateLow);
    }

    [Theory]
    [InlineData(DeskKeepLevel.Now, DeskNotch.Now)]
    [InlineData(DeskKeepLevel.Next, DeskNotch.Next)]
    [InlineData(DeskKeepLevel.Later, DeskNotch.Later)]
    [InlineData(DeskKeepLevel.Hideout, DeskNotch.Hideout)]
    [InlineData(DeskKeepLevel.None, DeskNotch.None)]
    public void The_notch_says_the_strongest_need(DeskKeepLevel level, DeskNotch notch)
    {
        Assert.Equal(notch, DeskCells.Of(Cell(2, 1, Flea(50_000), level), DeskCells.Small).Notch);
    }

    // The source's glyph gives way first where the notch, the glyph and the figure don't fit a 1×1 cell at 40 DIP; the
    // figure and the notch stay.
    [Fact]
    public void Beside_a_notch_a_small_cells_source_gives_way()
    {
        var marks = DeskCells.Of(Cell(1, 1, Flea(352_000), DeskKeepLevel.Now), DeskCells.Small);
        Assert.Equal(DeskNotch.Now, marks.Notch);
        Assert.Equal("352k", marks.Figure);
        Assert.Equal(DeskSourceMark.None, marks.Source);
        Assert.Equal(DeskSourceMark.Flea, DeskCells.Of(Cell(1, 1, Flea(46_000)), DeskCells.Small).Source);
    }

    // A UI check of 2026-11-01: the LEDX's 1×1 cell with its keep notch showed no figure at 40 DIP. Its "1.00 M" was
    // counted half an em a character, the point and the space too, 25.4 DIP at 8 px against the 24 the notch leaves; at
    // the font's widths it is 18.9. Counted so, it fits, set smaller than the badges' 10.5, never under 8.
    [Fact]
    public void A_million_fits_a_small_cell_beside_its_notch()
    {
        var marks = DeskCells.Of(Cell(1, 1, Flea(1_000_000), DeskKeepLevel.Now), DeskCells.Small);
        Assert.Equal("1.00\u00A0M", marks.Figure);
        Assert.Equal(DeskNotch.Now, marks.Notch);
        Assert.Equal(DeskSourceMark.None, marks.Source);
        Assert.InRange(marks.FigureSize, DeskCells.LeastFigure, 10);
        // A wider figure still goes to the card: "~1.00 M+" doesn't fit beside the notch even at 8.
        Assert.Null(DeskCells.Of(Cell(1, 1, Flea(1_000_000) with { Estimate = true, Plus = true }, DeskKeepLevel.Now), DeskCells.Small).Figure);
    }

    // At 40 DIP a 1×1 cell with a long condition ("166/400") has no room for the arrow, which gives way (the card keeps the
    // change); a short one ("2/4") keeps it, and so does a wider cell.
    [Fact]
    public void A_long_condition_takes_a_small_cells_arrow()
    {
        var down = Flea(13_000, DeskArrow.Down, -12);
        Assert.Null(DeskCells.Of(Cell(1, 1, down, print: new DeskPrint(166, 400)), DeskCells.Small).Change);
        Assert.Equal("166/400", DeskCells.Of(Cell(1, 1, down, print: new DeskPrint(166, 400)), DeskCells.Small).Count);
        Assert.Equal("↓", DeskCells.Of(Cell(1, 1, down, print: new DeskPrint(2, 4)), DeskCells.Small).Change);
        Assert.Equal("↓", DeskCells.Of(Cell(2, 1, down, print: new DeskPrint(166, 400)), DeskCells.Small).Change);
        Assert.Equal("↑", DeskCells.Of(Cell(2, 1, Flea(630_000, DeskArrow.Up, 14)), DeskCells.Small).Change);
        // Under ±10 %: no arrow at 40 DIP.
        Assert.Null(DeskCells.Of(Cell(2, 1, Flea(1_000, DeskArrow.None, -4)), DeskCells.Small).Change);
    }

    // At 56 DIP the change stands as a figure on every cell, the arrow before it from ±10 %; where the count leaves less
    // room, the figure without its arrow, then the arrow alone, as at 40 (QA pass of 2026-10-19, F5: the Analgin's "2/4"
    // showed no change at 56 and "↓" at 40).
    [Fact]
    public void At_56_the_change_is_a_figure()
    {
        Assert.Equal("−12%", DeskCells.Of(Cell(1, 1, Flea(5_000, DeskArrow.Down, -12), print: new DeskPrint(2, 4)), DeskCells.Large).Change);
        Assert.Equal("−12%", DeskCells.Of(Cell(1, 1, Flea(5_000, DeskArrow.Down, -12), print: new DeskPrint(4, 4)), DeskCells.Large).Change);
        Assert.Equal("↓", DeskCells.Of(Cell(1, 1, Flea(5_000, DeskArrow.Down, -12), print: new DeskPrint(166, 400)), DeskCells.Large).Change);
        Assert.Equal("↓", DeskCells.Of(Cell(1, 1, Flea(5_000, DeskArrow.Down, -12), print: new DeskPrint(2, 4)), DeskCells.Small).Change);
        Assert.Equal("↓\u00A0−12%", DeskCells.Of(Cell(2, 1, Flea(13_000, DeskArrow.Down, -12)), DeskCells.Large).Change);
        Assert.Equal("−1%", DeskCells.Of(Cell(2, 1, Flea(13_000, DeskArrow.None, -1.2)), DeskCells.Large).Change);
        Assert.Null(DeskCells.Of(Cell(2, 1, Flea(13_000)), DeskCells.Large).Change);
    }

    // At a larger text size the marks are laid out by the size they are drawn at, and a number is never cut: the arrow
    // gives way first, then the source's glyph; the figure is set smaller, never drawn under 8 px; a count or a figure that
    // doesn't fit even so moves to the card (QA pass of 2026-10-19, F6: at 125 % "166/300" read "166/30", and a keycard's
    // notch stood under its figure).
    [Fact]
    public void At_a_larger_text_size_no_number_is_cut()
    {
        static Func<double, double> At(double factor) => size => TextSize.Scaled(size, factor);
        const double em = 0.53;
        var meds = Cell(1, 1, Flea(13_000, DeskArrow.Down, -12), print: new DeskPrint(166, 300));
        Assert.Equal("166/300", DeskCells.Of(meds, DeskCells.Small).Count);
        var larger = DeskCells.Of(meds, DeskCells.Small, At(1.25));
        Assert.Null(larger.Count);
        Assert.Equal("↓", larger.Change);
        Assert.Equal("2/4", DeskCells.Of(Cell(1, 1, Flea(5_000), print: new DeskPrint(2, 4)), DeskCells.Small, At(1.5)).Count);
        // The keycard beside its notch: its figure smaller, so it stays clear of the notch.
        var key = DeskCells.Of(Cell(1, 1, Flea(433_000), DeskKeepLevel.Now), DeskCells.Small, At(1.25));
        Assert.Equal("433k", key.Figure);
        Assert.True(key.FigureSize < 10.5);
        Assert.True(key.Figure!.Length * TextSize.Scaled(key.FigureSize, 1.25) * em <= DeskCells.Small - 4 - DeskCells.NotchSize - 1);
        Assert.True(TextSize.Scaled(key.FigureSize, 1.25) >= DeskCells.LeastFigure);
        // A "?" cell's long range on a 1×1 at 150 %: no size fits, so it moves to the card; its plate stays.
        var range = DeskCells.Of(Cell(1, 1, new DeskFigure(DeskSource.None, 300, 294_000, null) { Unsure = true }, ids: ["a", "b"]), DeskCells.Small, At(1.5));
        Assert.Null(range.Figure);
        Assert.True(range.Plate);
        // At 100 % nothing changes: the same marks as without the text size.
        Assert.Equal(DeskCells.Of(meds, DeskCells.Small), DeskCells.Of(meds, DeskCells.Small, At(1)));
    }

    // In the cells of a window wider than its column (32 DIP and up) a price still stands beside the keep notch, which shrinks
    // with them (2026-12-23: at 32 every 1×1 cell with a notch had lost its figure).
    [Theory]
    [InlineData(980_000, "980k")]
    [InlineData(1_000_000, "1.00\u00A0M")]
    [InlineData(45_600, "46k")]
    public void A_wide_windows_smaller_cells_keep_their_price_beside_the_notch(double price, string figure)
    {
        foreach (var size in new[] { DeskPageRules.LeastWindowCell, 36, DeskCells.Small })
        {
            var marks = DeskCells.Of(Cell(1, 1, Flea(price), DeskKeepLevel.Now), size);
            Assert.Equal(figure, marks.Figure);
            Assert.NotEqual(DeskNotch.None, marks.Notch);
        }
        Assert.Equal([5.5, 5.5, 8.25, 11], new double[] { 28, 32, 36, 40 }.Select(DeskCells.NotchAt));
    }

    [Fact]
    public void The_count_is_the_print_or_a_stack_from_two()
    {
        Assert.Equal("46/50", DeskCells.Of(Cell(1, 1, Flea(1), print: new DeskPrint(46, 50)), DeskCells.Small).Count);
        Assert.Equal("120", DeskCells.Of(Cell(1, 1, Flea(1), count: 120), DeskCells.Small).Count);
        Assert.Null(DeskCells.Of(Cell(1, 1, Flea(1)), DeskCells.Small).Count);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0.05)]
    [InlineData(2, 0.10)]
    [InlineData(3, 0.16)]
    public void The_tint_is_ink_at_5_10_or_16_percent(int step, double opacity)
    {
        Assert.Equal(opacity, DeskCells.Of(Cell(1, 1, Flea(1, tint: step)), DeskCells.Small).Tint);
    }

    // The short name a grid image prints at its top never shows (2026-12-22, the guns by their presets' images): under the
    // figure's band where the image has its cell's shape; else not drawn, the rest whole in the room there is. Here a gun of
    // four by two in its cell and in the sling's box; a preset of three by one in a cell of four by two; one of five by two
    // in a cell of three by one, folded; one of six by two standing upright.
    [Theory]
    [InlineData(4, 2, 253, 127, false, false)]
    [InlineData(5, 2, 316, 127, true, false)]
    [InlineData(5, 2, 253, 127, true, true)]
    [InlineData(4, 2, 190, 64, false, true)]
    [InlineData(3, 1, 316, 127, false, true)]
    [InlineData(2, 5, 379, 127, false, true)]
    [InlineData(1, 2, 127, 64, false, true)]
    public void The_name_a_picture_prints_never_shows(int cols, int rows, int pixelWidth, int pixelHeight, bool slot, bool cut)
    {
        foreach (var (size, band) in new[] { (40.0, 13.5), (72.0, 21.0) })
        {
            double w = cols * size - 2, h = rows * size - 2;
            var art = DeskCells.Art(w, h, band, pixelWidth, pixelHeight, slot)!;
            var turned = rows > cols;
            Assert.Equal((turned, cut), (art.Turned, art.Cut > 0));
            Assert.Equal(pixelWidth / (double)pixelHeight, art.Width / art.Height, 6);
            // What is drawn, as it stands in the cell: inside it, in its middle across.
            var (left, top, right, bottom) = (art.Left, art.Top + art.Cut, art.Left + art.Width, art.Top + art.Height);
            if (turned)
            {
                double cx = art.Left + art.Width / 2, cy = art.Top + art.Height / 2;
                (left, top, right, bottom) = (cx - art.Height / 2, cy - art.Width / 2, cx + art.Height / 2 - art.Cut, cy + art.Width / 2);
            }
            Assert.True(left >= -0.01 && top >= -0.01 && right <= w + 0.01 && bottom <= h + 0.01, $"{left:0},{top:0} to {right:0},{bottom:0} in {w}×{h}");
            Assert.Equal(w, left + right, 6);
            var name = DeskCells.NameRows * art.Width / pixelWidth;
            if (cut)
            {
                Assert.Equal(name, art.Cut, 6);
                Assert.Equal(art.Width / pixelWidth, art.FramePixel, 6);
            }
            else
                Assert.True(name <= band + 0.01, $"the name's {name:0.0} under a band of {band}");
            if (cut && !turned)
                Assert.True(top >= band - 0.01);
        }
    }

    // An image one row high has its item in the rows of its name: in a slot of another shape, or one it would be enlarged in
    // past the band, the icon stands instead, whole and without a name (null): a pistol in the holster's box and in the
    // glance's strip, a face cover of one cell in its box, the armband. A long rifle's icon would be less than two fifths as wide.
    [Theory]
    [InlineData(78, 78, 127, 64, true)]
    [InlineData(326, 78, 127, 64, true)]
    [InlineData(78, 78, 64, 64, true)]
    [InlineData(78, 28, 64, 64, true)]
    [InlineData(198, 78, 316, 64, false)]
    [InlineData(78, 38, 127, 64, false)]
    public void A_one_row_picture_gives_way_to_the_icon_in_a_slot_of_another_shape(double w, double h, int pixelWidth, int pixelHeight, bool icon)
    {
        Assert.Equal(icon, DeskCells.Art(w, h, 13.5, pixelWidth, pixelHeight, slot: true) is null);
        Assert.NotNull(DeskCells.Art(w, h, 13.5, pixelWidth, pixelHeight, slot: false));
    }

    // The loadout's slot cells: 80×40 DIP a slot, 164×40 a weapon (*What it mirrors*, LOADOUT); a grid cell its footprint.
    [Fact]
    public void Slots_are_two_cells_wide_and_weapons_four_and_a_gap()
    {
        Assert.Equal(80, DeskCells.Width(new DeskCell(0, 0, 0, 0, ["x"]) { Slot = "headwear" }, DeskCells.Small));
        Assert.Equal(164, DeskCells.Width(new DeskCell(0, 0, 0, 0, ["x"]) { Slot = "onsling" }, DeskCells.Small));
        Assert.Equal(40, DeskCells.Height(new DeskCell(0, 0, 0, 0, ["x"]) { Slot = "onsling" }, DeskCells.Small));
        Assert.Equal(112, DeskCells.Width(new DeskCell(0, 0, 0, 0, ["x"]) { Slot = "headwear" }, DeskCells.Large));
        Assert.Equal(80, DeskCells.Width(new DeskCell(3, 2, 2, 3, ["x"]), DeskCells.Small));
        Assert.Equal(120, DeskCells.Height(new DeskCell(3, 2, 2, 3, ["x"]), DeskCells.Small));
    }
}
