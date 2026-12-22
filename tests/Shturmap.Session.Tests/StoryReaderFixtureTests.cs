using System.Text.Json;
using Shturmap.Game.Screenshots;
using SkiaSharp;

namespace Shturmap.Session.Tests;

// Local OCR dumps and manually checked expectations; the picture, its words and its name never enter tracked fixtures.
public sealed class StoryReaderFixtureTests(ITestOutputHelper output)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset At = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private sealed record Truth(string File, bool Story, string? Chapter, string? State, int[] CurrentParts, int MainBoxes, int OptionalBoxes, string? Failure = null, string[]? ObjectiveWords = null, StoryPartState[]? PartStates = null, int[]? Ticked = null, int[]? Failed = null);

    [Fact]
    public async Task Local_story_dumps_recognise_every_screen_and_read_all_visible_boxes()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "fixtures", "ocr", "story");
        var truthPath = Path.Combine(folder, "truth.json");
        if (!File.Exists(truthPath))
            Assert.Skip("Local story screenshots and truths are absent (tests/fixtures/ocr/story).");
        var truths = JsonSerializer.Deserialize<List<Truth>>(await File.ReadAllTextAsync(truthPath), Json)!;
        Assert.Equal(Directory.EnumerateFiles(folder, "*.png").Select(Path.GetFileName).Order(), truths.Select(t => t.File).Order());
        if (!truths.Any(t => File.Exists(Path.Combine(folder, Path.ChangeExtension(t.File, ".json")))))
            Assert.Skip("Run ocr-dump on the local story fixtures to supply Windows OCR JSON.");
        var errors = new List<string>();
        var sample = 0;
        foreach (var truth in truths)
        {
            var png = Path.Combine(folder, truth.File);
            var dump = Path.Combine(folder, Path.ChangeExtension(truth.File, ".json"));
            Assert.True(File.Exists(png) && File.Exists(dump), $"sample {sample}: expected local picture or OCR dump is missing.");
            var ocr = JsonSerializer.Deserialize<PictureOcr>(await File.ReadAllTextAsync(dump), Json)!;
            using var picture = await MenuPicture.OpenAsync(png);
            Assert.NotNull(picture);
            // An empty catalogue part list isolates the pixel/heading check from objective-matching coverage.
            var reader = new DumpReader(ocr, truth.Chapter is { } name ? [new StoryChapterCandidate("test-chapter", name, [])] : [], picture);
            var read = await reader.ReadAsync(picture);
            Report(sample++, Differences(truth, ocr, picture, read, compareParts: false), errors);
        }
        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    [Fact]
    public async Task Local_operational_negative_keeps_the_tasks_reader_and_never_opens_the_desk()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "fixtures", "ocr", "story");
        var truthPath = Path.Combine(folder, "truth.json");
        if (!File.Exists(truthPath))
            Assert.Skip("Local story screenshots and truths are absent (tests/fixtures/ocr/story).");
        var truths = JsonSerializer.Deserialize<List<Truth>>(await File.ReadAllTextAsync(truthPath), Json)!;
        var truth = Assert.Single(truths, t => !t.Story);
        var png = Path.Combine(folder, truth.File);
        var dump = Path.Combine(folder, Path.ChangeExtension(truth.File, ".json"));
        if (!File.Exists(dump))
            Assert.Skip("Run ocr-dump on the local story fixtures to supply Windows OCR JSON.");
        var ocr = JsonSerializer.Deserialize<PictureOcr>(await File.ReadAllTextAsync(dump), Json)!;
        using var picture = await MenuPicture.OpenAsync(png);
        Assert.NotNull(picture);
        Assert.False(StoryScreen.IsStory(ocr.Lines, ocr.Width, ocr.Height));
        var reader = new DumpReader(ocr, [], picture);
        Assert.Null(await reader.ReadAsync(picture));
        var tasks = TasksReader.Create();
        var desk = DeskReader.Create("en");
        if (tasks is null || desk is null)
            Assert.Skip("This Windows has no English recognition for the OPERATIONAL routing check.");
        var steps = new List<DeskStep>();
        var menu = await new MenuScreenshotReader(tasks, null, desk, reader).ReadAsync(png, [], new DeskCatalogue([]), At,
            step: s => { steps.Add(s); return Task.CompletedTask; });
        Assert.Null(menu!.Story);
        Assert.Null(menu.Desk);
        Assert.Null(menu.Stash);
        Assert.Equal(TaskScreen.Table, menu.Tasks!.Screen);
        Assert.Equal(3, menu.Tasks.Rows.Count);
        Assert.Empty(steps);
    }

    [Fact]
    public async Task Local_story_dumps_match_the_chapters_states_parts_and_boxes()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "fixtures", "ocr", "story");
        var truthPath = Path.Combine(folder, "truth.json");
        if (!File.Exists(truthPath))
            Assert.Skip("Local story screenshots and truths are absent (tests/fixtures/ocr/story).");
        var truths = JsonSerializer.Deserialize<List<Truth>>(await File.ReadAllTextAsync(truthPath), Json)!;
        if (!truths.Any(t => File.Exists(Path.Combine(folder, Path.ChangeExtension(t.File, ".json")))))
            Assert.Skip("Run ocr-dump on the local story fixtures to supply Windows OCR JSON.");
        var (data, _) = await DeskRealPictureTests.CatalogueAsync();
        var catalogue = GameSession.StoryCandidates(data);
        var errors = new List<string>();
        var sample = 0;
        foreach (var truth in truths)
        {
            var png = Path.Combine(folder, truth.File);
            var dump = Path.Combine(folder, Path.ChangeExtension(truth.File, ".json"));
            Assert.True(File.Exists(png) && File.Exists(dump), $"sample {sample}: expected local picture or OCR dump is missing.");
            var ocr = JsonSerializer.Deserialize<PictureOcr>(await File.ReadAllTextAsync(dump), Json)!;
            using var picture = await MenuPicture.OpenAsync(png);
            Assert.NotNull(picture);
            // Use the exact same pixel adapter as production; no Windows OCR is run on the story fixtures here.
            var reader = new DumpReader(ocr, catalogue, picture);
            var read = await reader.ReadAsync(picture);
            var differences = Differences(truth, ocr, picture, read, compareParts: true);
            var chapter = data.Tasks.GetValueOrDefault(read?.ChapterId ?? "")?.Name;
            if (chapter != truth.Chapter)
                differences.Add($"chapter: expected {truth.Chapter ?? "null"}, read {chapter ?? "null"}");
            Report(sample++, differences, errors);
            if (!truth.Story)
                continue;
            var menu = await new MenuScreenshotReader(null, null, story: reader).ReadAsync(png, [], null, At);
            if (menu?.Story is null || menu.Desk is not null || menu.Stash is not null || menu.Tasks is not null || menu.Story.ReadAt != At)
                errors.Add($"sample {sample - 1}: story routing or screenshot time differs");
        }
        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    // The dumps hold the whole picture's words; the app has Windows read the left pane alone, which can come out otherwise.
    [Fact]
    public async Task Windows_reads_the_local_story_pictures_as_the_app_does()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "fixtures", "ocr", "story");
        var truthPath = Path.Combine(folder, "truth.json");
        if (!File.Exists(truthPath))
            Assert.Skip("Local story screenshots and truths are absent (tests/fixtures/ocr/story).");
        var truths = JsonSerializer.Deserialize<List<Truth>>(await File.ReadAllTextAsync(truthPath), Json)!;
        var (data, _) = await DeskRealPictureTests.CatalogueAsync();
        var catalogue = GameSession.StoryCandidates(data);
        if (StoryChapterReader.Create(() => catalogue) is not { } reader)
        {
            Assert.Skip("This Windows has no English recognition.");
            return;
        }
        var errors = new List<string>();
        for (var i = 0; i < truths.Count; i++)
        {
            using var picture = await MenuPicture.OpenAsync(Path.Combine(folder, truths[i].File));
            var read = await reader.ReadAsync(picture!);
            var differences = new List<string>();
            if (truths[i].Story != (read is not null) || truths[i].Failure != read?.Failure)
                differences.Add($"failure: expected {truths[i].Failure ?? "none"}, read {read?.Failure ?? "none"}");
            else if (truths[i].PartStates is { } states && !states.SequenceEqual(read!.Parts))
                differences.Add($"part states: expected {string.Join(',', states)}, read {string.Join(',', read.Parts)}");
            Report(i, differences, errors);
        }
        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    private void Report(int sample, List<string> differences, List<string> errors)
    {
        var report = $"sample {sample}: " + (differences.Count == 0 ? "PASS" : string.Join("; ", differences));
        output.WriteLine(report);
        if (differences.Count > 0)
            errors.Add(report);
    }

    private static List<string> Differences(Truth truth, PictureOcr ocr, SKBitmap picture, StoryChapterReading? read, bool compareParts)
    {
        var differences = new List<string>();
        void Check<T>(string field, T expected, T actual)
        {
            var wanted = JsonSerializer.Serialize(expected, Json);
            var got = JsonSerializer.Serialize(actual, Json);
            if (wanted != got)
                differences.Add($"{field}: expected {wanted}, read {got}");
        }
        Check("story", truth.Story, StoryScreen.IsStory(ocr.Lines, ocr.Width, ocr.Height));
        Check("picture size", new[] { ocr.Width, ocr.Height }, new[] { picture.Width, picture.Height });
        Check("has reading", truth.Story, read is not null);
        Check("state", truth.State, read?.State);
        Check("main boxes", truth.MainBoxes, read?.Boxes.Count(b => !b.Optional) ?? 0);
        Check("optional boxes", truth.OptionalBoxes, read?.Boxes.Count(b => b.Optional) ?? 0);
        if (compareParts)
        {
            Check("current parts", truth.CurrentParts, read?.CurrentParts.ToArray() ?? []);
            Check("failure", truth.Failure, read?.Failure);
            if (truth.ObjectiveWords is not null)
                Check("objective words", truth.ObjectiveWords, read?.ObjectiveWords.Values.ToArray() ?? []);
            if (truth.Failure == "current part not identified" && read is not null)
                Check("all parts unread", true, read.Parts.All(p => p == StoryPartState.Unread));
            if (truth.Story && truth.Failure is null && truth.CurrentParts.Length > 0 && read is not null)
                Check("part states", truth.PartStates ?? [], read.Parts.ToArray());
        }
        if (read is not null)
            for (var i = 0; i < read.Boxes.Count; i++)
            {
                Check<bool?>($"box {i} ticked", truth.Ticked?.Contains(i) == true, read.Boxes[i].Ticked);
                Check($"box {i} failed", truth.Failed?.Contains(i) == true, read.Boxes[i].Failed);
            }
        return differences;
    }

    private sealed class DumpReader(PictureOcr ocr, IReadOnlyList<StoryChapterCandidate> catalogue, SKBitmap pixels) : IStoryChapterReader
    {
        public Task<StoryChapterReading?> ReadAsync(SKBitmap picture, CancellationToken ct = default) =>
            Task.FromResult(StoryChapterReader.Read(ocr, catalogue, box => ReadBox(pixels, box), At, box => StoryCheckbox.Failed(pixels, box)));

        private static bool? ReadBox(SKBitmap picture, SKRectI box)
        {
            if (box.Left < 0 || box.Top < 0 || box.Right > picture.Width || box.Bottom > picture.Height)
                return null;
            var pixels = new byte[box.Width * box.Height];
            for (var y = 0; y < box.Height; y++)
                for (var x = 0; x < box.Width; x++)
                {
                    var p = picture.GetPixel(box.Left + x, box.Top + y);
                    pixels[y * box.Width + x] = Math.Max(p.Red, Math.Max(p.Green, p.Blue));
                }
            return StoryCheckbox.Read(pixels, box.Width, box.Height);
        }
    }
}
