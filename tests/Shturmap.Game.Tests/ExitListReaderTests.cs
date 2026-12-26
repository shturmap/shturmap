using Shturmap.Core.Screenshots;
using Shturmap.Game.Screenshots;
using SkiaSharp;

namespace Shturmap.Game.Tests;

// The extract list read from a screenshot's top right corner (owner, 2026-10-05). The first tests draw a picture of a
// list themselves, laid out as the game's at 2560×1440 (a green bar, rows under it, a right column), so they run on
// any PC whose Windows has text recognition for English. The last ones read real screenshots, which stay on the PC
// that took them (tests\fixtures\ocr, ignored by git) and are skipped elsewhere.
public sealed class ExitListReaderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("shturmap-exits-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    /// <param name="gameLanguage">The game's language as its settings name it: its text recognition where Windows has
    /// it, else English's.</param>
    private static ExitListReader Reader(string gameLanguage = "en")
    {
        var reader = ExitListReader.Create(gameLanguage);
        if (reader is null)
            Assert.Skip("This Windows has no text recognition language installed.");
        return reader;
    }

    private static readonly ExitName[] Streets =
    [
        new("courtyard", ["Courtyard"]),
        new("taxi", ["Primorsky Ave Taxi V-Ex"]),
        new("crash", ["Crash Site"]),
        new("house", ["Damaged House"]),
        new("klimov", ["Klimov Street (Flare)"]),
        new("pinewood", ["Pinewood Basement (Co-op)"]),
        new("sewer", ["Sewer River"]),
    ];

    /// <summary>A picture with a list in its top right corner, in the game's layout scaled to the picture's height.</summary>
    /// <param name="header">The green bar's words; "" for the bar without words, null for no bar.</param>
    private string Picture(string name, int width, int height, string? header, params (string Label, string Name, string Right)[] rows) =>
        Picture(name, width, height, header, fadedTo: 1, rows);

    // The bar until game 1.4.0.0 and since, there over a dark scene and over a bright one, which shines through it.
    private static readonly SKColor OldBar = new(124, 167, 14), NewBar = new(95, 185, 115), NewBarInTheSun = new(114, 211, 145);

    private SKColor _bar = OldBar;

    /// <param name="fadedTo">How much of its light the picture has: 1 in full light, less while the game fades a raid in
    /// from black (everything in it, the list too, darkened alike).</param>
    private string Picture(string name, int width, int height, string? header, double fadedTo, params (string Label, string Name, string Right)[] rows)
    {
        var k = height / 1440f;
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(96, 104, 92)); // some scene
            float left = width - 768 * k, top = 5 * k;
            using var panel = new SKPaint { Color = new SKColor(14, 16, 14) };
            canvas.DrawRect(left, top, 768 * k, (74 + 70 * rows.Length) * k, panel);
            if (header is not null)
            {
                using var green = new SKPaint { Color = _bar };
                canvas.DrawRect(left, top, 573 * k, 74 * k, green);
            }
            using var face = SKTypeface.FromFamilyName("Bahnschrift", SKFontStyle.Bold) ?? SKTypeface.Default;
            using var big = new SKFont(face, 30 * k);
            using var small = new SKFont(face, 24 * k);
            using var dark = new SKPaint { Color = new SKColor(10, 12, 10), IsAntialias = true };
            using var light = new SKPaint { Color = new SKColor(205, 210, 205), IsAntialias = true };
            canvas.DrawText(header ?? "", left + 70 * k, top + 48 * k, SKTextAlign.Left, big, dark);
            canvas.DrawText("0:39:51", left + 610 * k, top + 48 * k, SKTextAlign.Left, big, light);
            for (var i = 0; i < rows.Length; i++)
            {
                var y = top + (74 + 70 * i + 46) * k;
                canvas.DrawText(rows[i].Label, left + 14 * k, y, SKTextAlign.Left, big, light);
                canvas.DrawText(rows[i].Name, left + 14 * k + big.MeasureText(rows[i].Label) + 14 * k, y, SKTextAlign.Left, small, light);
                canvas.DrawText(rows[i].Right, left + 605 * k, y, SKTextAlign.Left, big, light);
            }
            using var fade = new SKPaint { Color = new SKColor(0, 0, 0, (byte)Math.Round(255 * (1 - fadedTo))) };
            canvas.DrawRect(0, 0, width, height, fade);
        }
        var path = Path.Combine(_root, name);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    [Theory]
    [InlineData(2560, 1440)]
    [InlineData(1920, 1080)]
    [InlineData(3840, 2160)]
    [InlineData(3440, 1440)]
    public async Task A_list_in_the_corner_is_read_with_its_marks(int width, int height)
    {
        var path = Picture("list.png", width, height, ExitList.EnglishHeader,
            ("EXFIL01", "Courtyard", "??:??:??"), ("EXFIL02", "Primorsky Ave Taxi V-Ex", "??:??:??"), ("EXFIL03", "Crash Site", ""),
            ("EXFIL04", "Damaged House", ""), ("TRANSIT01", "Transit to Ground Zero", "0:00:50"));
        var reading = await Reader().ReadAsync(path, tries: 1, ct: TestContext.Current.CancellationToken);
        Assert.NotNull(reading);
        var found = ExitList.Match(reading, Streets);
        Assert.Equal(["courtyard", "crash", "house", "taxi"], found.Keys.Order());
        Assert.True(found["courtyard"]);
        Assert.True(found["taxi"]);
        Assert.False(found["crash"]);
        Assert.False(found["house"]);
        Assert.True(ExitList.IsList(reading, found.Count));
    }

    // Game 1.4.0.0 (2026-12-26) made the bar's green bluer, and no list was found any more.
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 0.3)]
    public async Task The_new_bar_is_found_too(bool inTheSun, double fadedTo)
    {
        _bar = inTheSun ? NewBarInTheSun : NewBar;
        var path = Picture("new.png", 1920, 1080, ExitList.EnglishHeader, fadedTo,
            ("EXFIL01", "Courtyard", "??:??:??"), ("EXFIL02", "Crash Site", ""), ("TRANSIT01", "Transit to Ground Zero", "0:00:55"));
        var reading = await Reader().ReadAsync(path, tries: 1, ct: TestContext.Current.CancellationToken);
        Assert.NotNull(reading);
        var found = ExitList.Match(reading, Streets);
        Assert.Equal(["courtyard", "crash"], found.Keys.Order());
        Assert.Equal(["courtyard"], found.Where(f => f.Value).Select(f => f.Key));
        Assert.True(ExitList.IsList(reading, found.Count));
    }

    [Fact]
    public async Task A_picture_without_the_green_bar_has_no_list()
    {
        var path = Picture("none.png", 2560, 1440, null, ("EXFIL01", "Courtyard", ""), ("EXFIL02", "Crash Site", ""));
        Assert.Null(await Reader().ReadAsync(path, tries: 1, ct: TestContext.Current.CancellationToken));
    }

    // The game fades a raid in from black, and its first seconds are when the list shows by itself: a screenshot taken
    // then is dark all over, the list with it. Five of the owner's ten latest that showed the list peaked at 69 to 121
    // of 255, and none of the five was read until 2026-10-15: the bar's green fell short of what was looked for.
    [Theory]
    [InlineData(0.6)]
    [InlineData(0.3)]
    [InlineData(0.2)]
    public async Task A_list_the_game_is_still_fading_in_is_read_with_its_marks(double fadedTo)
    {
        var path = Picture("fading.png", 2560, 1440, ExitList.EnglishHeader, fadedTo,
            ("EXFIL01", "Courtyard", "??:??:??"), ("EXFIL02", "Primorsky Ave Taxi V-Ex", ""), ("EXFIL03", "Crash Site", ""),
            ("EXFIL04", "Damaged House", "??:??:??"), ("TRANSIT01", "Transit to Ground Zero", "0:00:50"));
        var reading = await Reader().ReadAsync(path, tries: 1, ct: TestContext.Current.CancellationToken);
        Assert.NotNull(reading);
        Assert.True(reading.Gain > 1);
        var found = ExitList.Match(reading, Streets);
        Assert.Equal(["courtyard", "crash", "house", "taxi"], found.Keys.Order());
        Assert.Equal(["courtyard", "house"], found.Where(f => f.Value).Select(f => f.Key).Order());
        Assert.True(ExitList.IsList(reading, found.Count));
    }

    [Fact]
    public async Task A_dark_picture_without_the_green_bar_has_no_list()
    {
        var path = Picture("dark.png", 2560, 1440, null, fadedTo: 0.25, ("EXFIL01", "Courtyard", ""), ("EXFIL02", "Crash Site", ""));
        Assert.Null(await Reader().ReadAsync(path, tries: 1, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public void A_corner_in_full_light_is_left_as_it_is()
    {
        // The lightest of the corner at 210 of 255, as a list's words stand in full light.
        var pixels = new byte[4 * 100 * 100];
        for (var i = 0; i < pixels.Length; i += 4)
            (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = i % 40 == 0 ? ((byte)200, (byte)210, (byte)205, (byte)255) : ((byte)20, (byte)30, (byte)25, (byte)255);
        var before = pixels.ToArray();
        Assert.Equal(1, ExitListReader.Brighten(pixels));
        Assert.Equal(before, pixels);
    }

    [Fact]
    public async Task What_is_no_picture_is_let_be()
    {
        var reader = Reader();
        var empty = Path.Combine(_root, "empty.png");
        File.WriteAllText(empty, "");
        var text = Path.Combine(_root, "text.png");
        File.WriteAllText(text, "picture");
        var wait = TimeSpan.FromMilliseconds(5);
        Assert.Null(await reader.ReadAsync(empty, tries: 2, wait, TestContext.Current.CancellationToken));
        Assert.Null(await reader.ReadAsync(text, tries: 2, wait, TestContext.Current.CancellationToken));
        Assert.Null(await reader.ReadAsync(Path.Combine(_root, "gone.png"), tries: 2, wait, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_picture_the_game_is_still_writing_is_read_once_it_is_whole()
    {
        var whole = Picture("whole.png", 2560, 1440, ExitList.EnglishHeader, ("EXFIL01", "Crash Site", ""), ("EXFIL02", "Damaged House", ""));
        var bytes = await File.ReadAllBytesAsync(whole, TestContext.Current.CancellationToken);
        var path = Path.Combine(_root, "written.png");
        // The game's way: the file is there, empty, and stays open while the picture is written.
        await using (var writing = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
        {
            var read = Reader().ReadAsync(path, tries: 40, TimeSpan.FromMilliseconds(50), TestContext.Current.CancellationToken);
            await Task.Delay(150, TestContext.Current.CancellationToken);
            await writing.WriteAsync(bytes.AsMemory(0, bytes.Length / 3), TestContext.Current.CancellationToken);
            await writing.FlushAsync(TestContext.Current.CancellationToken);
            await Task.Delay(150, TestContext.Current.CancellationToken);
            await writing.WriteAsync(bytes.AsMemory(bytes.Length / 3), TestContext.Current.CancellationToken);
            await writing.FlushAsync(TestContext.Current.CancellationToken);
            var reading = await read;
            Assert.NotNull(reading);
            Assert.Equal(["crash", "house"], ExitList.Match(reading, Streets).Keys.Order());
        }
    }

    [Theory]
    [InlineData("ge", "de")]
    [InlineData("en", "en")]
    [InlineData("ru", "ru")]
    [InlineData("ES-MX", "es")]
    [InlineData(null, null)]
    public void The_games_language_codes_become_windows_ones(string? game, string? windows) =>
        Assert.Equal(windows, ExitListReader.WindowsLanguage(game));

    // ---- a German game (docs/DESIGN.md §8, "Language") ----

    // Streets' exits by their names in tarkov.dev's German texts and in English, the names the session matches a German
    // game's rows by (GameSession.ExitNames). German writes "Klimov-Straße" without the English name's "(Flare)".
    private static readonly ExitName[] StreetsInGerman =
    [
        new("courtyard", ["Hinterhof", "Courtyard"]),
        new("taxi", ["Taxi in der Primorsky-Straße", "Primorsky Ave Taxi V-Ex"]),
        new("crash", ["Absturzstelle", "Crash Site"]),
        new("house", ["Beschädigtes Haus", "Damaged House"]),
        new("klimov", ["Klimov-Straße", "Klimov Street (Flare)"]),
        new("sewer", ["Abwasserkanal", "Sewer River"]),
    ];

    // A German game's list, read with Windows' German text recognition ("ge", where Windows has it) and with English's
    // (a Windows without German's): English's reads the German names too, an umlaut or ß read wrong being one letter off
    // (of tarkov.dev's 132 German extract names on 2026-10-10, 30 have one, the shortest 11 letters long). What the
    // green bar says in a German game, and whether its rows are labelled as in English, isn't known: no German
    // screenshot of the list has been seen yet. So the bar is drawn without words and the rows with the English game's
    // labels (a row is matched with and without up to two words of label), and the list is taken by its names alone:
    // two or more. A list of one exit isn't taken (ExitList.IsList): without the header's words it can't be told from
    // the box the game shows inside an exit.
    [Theory]
    [InlineData("ge")]
    [InlineData("en")]
    public async Task A_german_games_list_is_read_by_its_names(string recognition)
    {
        var reader = Reader(recognition);
        if (recognition == "ge" && Windows.Media.Ocr.OcrEngine.AvailableRecognizerLanguages.Any(l => l.LanguageTag.StartsWith("de", StringComparison.OrdinalIgnoreCase)))
            Assert.StartsWith("de", reader.LanguageTag, StringComparison.OrdinalIgnoreCase);
        var path = Picture("list-de.png", 2560, 1440, "",
            ("EXFIL01", "Hinterhof", "??:??:??"), ("EXFIL02", "Taxi in der Primorsky-Straße", ""), ("EXFIL03", "Beschädigtes Haus", ""),
            ("EXFIL04", "Klimov-Straße", "??:??:??"));
        var reading = await reader.ReadAsync(path, tries: 1, ct: TestContext.Current.CancellationToken);
        Assert.NotNull(reading);
        var found = ExitList.Match(reading, StreetsInGerman);
        Assert.Equal(["courtyard", "house", "klimov", "taxi"], found.Keys.Order());
        Assert.Equal(["courtyard", "klimov"], found.Where(f => f.Value).Select(f => f.Key).Order());
        Assert.True(ExitList.IsList(reading, found.Count));

        var one = await reader.ReadAsync(Picture("one-de.png", 2560, 1440, "", ("EXFIL01", "Absturzstelle", "")), tries: 1,
            ct: TestContext.Current.CancellationToken);
        Assert.NotNull(one);
        var named = ExitList.Match(one, StreetsInGerman);
        Assert.Equal(["crash"], named.Keys);
        Assert.False(ExitList.IsList(one, named.Count));
    }

    // ---- real screenshots, where a PC has them ----

    private static string Real(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "ocr", name);
        if (!File.Exists(path))
            Assert.Skip(@"Real screenshots stay out of the repository: this one isn't on this PC (tests\fixtures\ocr).");
        return path;
    }

    [Fact]
    public async Task A_real_list_of_six_is_read()
    {
        var reading = await Reader().ReadAsync(Real("exits-streets-six.png"), tries: 1, ct: TestContext.Current.CancellationToken);
        Assert.NotNull(reading);
        var found = ExitList.Match(reading, Streets);
        Assert.Equal(["courtyard", "crash", "house", "klimov", "pinewood", "taxi"], found.Keys.Order());
        // The game's "??:??:??" stands beside the first two.
        Assert.Equal(["courtyard", "taxi"], found.Where(f => f.Value).Select(f => f.Key).Order());
    }

    [Theory]
    [InlineData("exits-streets-two-a.png")]
    [InlineData("exits-streets-two-b.png")]
    public async Task A_real_list_of_two_is_read(string name)
    {
        var reading = await Reader().ReadAsync(Real(name), tries: 1, ct: TestContext.Current.CancellationToken);
        Assert.NotNull(reading);
        var found = ExitList.Match(reading, Streets);
        Assert.Equal(["klimov", "pinewood"], found.Keys.Order());
        Assert.DoesNotContain(true, found.Values);
        Assert.True(ExitList.IsList(reading, found.Count));
    }

    [Theory]
    [InlineData("no-list-timer.png")]
    [InlineData("no-list-trees.png")]
    [InlineData("no-list-sky.png")]
    [InlineData("no-list-dark-a.png")]
    [InlineData("no-list-dark-b.png")]
    [InlineData("no-list-dark-c.png")]
    [InlineData("no-list-ground-zero.png")]
    public async Task A_real_screenshot_without_the_list_has_none(string name) =>
        Assert.Null(await Reader().ReadAsync(Real(name), tries: 1, ct: TestContext.Current.CancellationToken));

    private static ExitName[] Exits(params string[] names) => names.Select(n => new ExitName(n, [n])).ToArray();

    // The PMC's extracts of four maps as tarkov.dev names them (2026-10-15).
    private static readonly Dictionary<string, ExitName[]> MapExits = new()
    {
        ["customs"] = Exits("Boiler Room Basement (Co-op)", "Crossroads", "Dorms V-Ex", "Old Gas Station", "RUAF Roadblock",
            "Railroad Passage (Flare)", "Smugglers' Boat", "Smugglers' Bunker (ZB-1012)", "Trailer Park", "ZB-1011", "ZB-1013"),
        ["factory"] = Exits("Cellars", "Courtyard Gate", "Gate 0", "Gate 2", "Gate 3", "Med Tent Gate", "Smugglers' Passage"),
        ["woods"] = Exits("Bridge V-Ex", "Friendship Bridge (Co-Op)", "Northern UN Roadblock", "Outskirts", "Power Line Passage (Flare)",
            "RUAF Gate", "Railway Bridge to Tarkov", "UN Roadblock", "ZB-014", "ZB-016"),
        ["ground-zero"] = Exits("Emercom Checkpoint", "Mira Ave (Flare)", "Nakatani Basement Stairs", "Police Cordon V-Ex", "Scav Checkpoint (Co-op)"),
        ["shoreline"] = Exits("CCP Temporary", "Cliff Descent", "Climber's Trail", "Mountain Bunker", "Path to Lighthouse", "Pier Boat",
            "Railway Bridge", "Road to Customs", "Road to North V-Ex", "Rock Passage", "Smugglers' Path (Co-op)", "Tunnel"),
    };

    // The owner's ten latest screenshots that showed the list (2026-10-15), under made-up names: what the list says
    // (looked at by eye), which of its rows the game marked "??:??:??", and what the reader still misses. The "fading"
    // ones were taken while the raid faded in, the "dim" one in a dimmed moment; none of those five was read before
    // 2026-10-15. Factory's "Gate Ø" is read "Gate" (ExitList.Match); ZB-1013 read "ZB-IØI$" is as near to ZB-1011
    // and names neither.
    [Theory]
    [InlineData("exits-customs-ten.png", "customs", "Dorms V-Ex|ZB-1013|Crossroads|Trailer Park|Railroad Passage (Flare)|Boiler Room Basement (Co-op)", "Dorms V-Ex", "")]
    [InlineData("exits-customs-fading-a.png", "customs", "Dorms V-Ex|ZB-1013|Crossroads|Trailer Park|Railroad Passage (Flare)|Boiler Room Basement (Co-op)", "Dorms V-Ex", "")]
    [InlineData("exits-customs-fading-b.png", "customs", "Dorms V-Ex|ZB-1013|Crossroads|Trailer Park|Railroad Passage (Flare)|Boiler Room Basement (Co-op)", "Dorms V-Ex", "ZB-1013")]
    [InlineData("exits-factory-nine.png", "factory", "Cellars|Gate 3|Gate 0|Med Tent Gate|Courtyard Gate", "", "")]
    [InlineData("exits-factory-fading-a.png", "factory", "Cellars|Gate 3|Gate 0|Med Tent Gate|Courtyard Gate", "", "")]
    [InlineData("exits-factory-fading-b.png", "factory", "Cellars|Gate 3|Gate 0|Med Tent Gate|Courtyard Gate", "", "")]
    [InlineData("exits-woods-ten.png", "woods", "Friendship Bridge (Co-Op)|ZB-014|Bridge V-Ex|Outskirts|Power Line Passage (Flare)", "ZB-014|Bridge V-Ex", "")]
    [InlineData("exits-shoreline-seven.png", "shoreline", "Road to North V-Ex|Tunnel|Path to Lighthouse|Smugglers' Path (Co-op)|Pier Boat|Climber's Trail", "Pier Boat", "")]
    // Game 1.4.0.0: the bluer bar, in a dark hall, in the sun and fading in; a transit's countdown beside its row.
    [InlineData("exits-ground-zero-hall.png", "ground-zero", "Police Cordon V-Ex|Scav Checkpoint (Co-op)|Nakatani Basement Stairs|Mira Ave (Flare)", "", "")]
    [InlineData("exits-ground-zero-sun.png", "ground-zero", "Police Cordon V-Ex|Scav Checkpoint (Co-op)|Nakatani Basement Stairs|Mira Ave (Flare)", "", "")]
    [InlineData("exits-ground-zero-fading.png", "ground-zero", "Police Cordon V-Ex|Emercom Checkpoint|Scav Checkpoint (Co-op)|Mira Ave (Flare)", "", "")]
    [InlineData("exits-ground-zero-blue.png", "ground-zero", "Police Cordon V-Ex|Emercom Checkpoint|Scav Checkpoint (Co-op)|Mira Ave (Flare)", "", "")]
    [InlineData("exits-shoreline-dim.png", "shoreline", "Road to North V-Ex|Tunnel|Path to Lighthouse|Smugglers' Path (Co-op)|Pier Boat|Climber's Trail", "Pier Boat", "")]
    public async Task Every_real_list_is_read(string name, string map, string listed, string marked, string missed)
    {
        static string[] Split(string names) => names.Split('|', StringSplitOptions.RemoveEmptyEntries);
        var reading = await Reader().ReadAsync(Real(name), tries: 1, ct: TestContext.Current.CancellationToken);
        Assert.NotNull(reading);
        var found = ExitList.Match(reading, MapExits[map]);
        Assert.True(ExitList.IsList(reading, found.Count));
        Assert.Equal(Split(listed).Except(Split(missed)).Order(), found.Keys.Order());
        Assert.Equal(Split(marked).Except(Split(missed)).Order(), found.Where(f => f.Value).Select(f => f.Key).Order());
    }
}
