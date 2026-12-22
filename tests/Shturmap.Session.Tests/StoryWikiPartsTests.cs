using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Screenshots;

namespace Shturmap.Session.Tests;

// The published file's story parts from the wiki, among the game's own as the app lists and reads them (docs/QUESTVIEW.md,
// "Story sources").
public class StoryWikiPartsTests
{
    private const string Survivor = "wiki:ticket:survivor:tasks", Fallen = "wiki:ticket:fallen:tasks";

    private static GameData Published(GameMode mode)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Shturmap.slnx")))
            root = root.Parent;
        var result = QuestCorrections.Apply(new Dictionary<string, ApiTask>(), File.ReadAllText(Path.Combine(root!.FullName, "data", "quest-corrections.json")), mode);
        Assert.Null(result.Problem);
        return new()
        {
            Mode = mode, Language = "en", Maps = new Dictionary<string, ApiMap>(), Tasks = result.Tasks, Traders = new Dictionary<string, ApiTrader>(),
            ItemNames = result.ItemNames, MapDefinitions = [], CheckedAt = DateTimeOffset.Now,
        };
    }

    private static bool FromWiki(GameData data, string id) => data.Tasks[id].Story!.WikiLicence is not null;

    [Theory]
    [InlineData(GameMode.Pve)]
    [InlineData(GameMode.Pvp)]
    public void The_parts_stand_in_their_chapter_and_wait_for_a_reading(GameMode mode)
    {
        var data = Published(mode);
        var found = GameSession.StoryCandidates(data).Single(c => c.Parts.Any(p => p.Id == Survivor));
        var (chapter, steps) = (found.Id, found.Parts.Select(p => p.Id).ToList());
        Assert.Equal(mode == GameMode.Pvp, steps.Contains("wiki:ticket:savior:scav-lands"));
        // After all of the game's, none of which gets another number.
        var own = steps.Where(s => !FromWiki(data, s)).ToList();
        Assert.Equal(own, steps.Take(own.Count));
        var needs = steps.SelectMany(s => data.Tasks[s].TaskRequirements!).Select(r => r.Task).Where(r => r.StartsWith("wiki:", StringComparison.Ordinal));
        Assert.All(needs, n => Assert.Contains(n, steps));
        Assert.All(own, s => Assert.DoesNotContain(data.Tasks[s].TaskRequirements!, r => r.Task.StartsWith("wiki:", StringComparison.Ordinal)));
        // With every part of the game's done, nothing of the wiki's is active.
        var record = new StoryRecord(DateTime.UtcNow, own.ToDictionary(s => s, _ => StoryPartState.Done));
        var story = StoryProgress.View(data, new Dictionary<string, StoryRecord> { [chapter] = record }, new Dictionary<string, QuestStatus>(), new Dictionary<string, DateTime>(), [], DateTime.UtcNow);
        Assert.Empty(StoryProgress.WithActive(data, new Dictionary<string, QuestStatus>(), story));
    }

    // The game's lines, each as it opens a part, against the published hashes.
    [Theory]
    [InlineData("Complete all Prapor's tasks in time|Eliminate any 50 targets on Streets of Tarkov", Survivor)]
    [InlineData("Complete Prapor's tasks|Hand over any military or advanced electronics to Prapor", Fallen)]
    [InlineData("Hand over Secure container Kappa to Prapor", "wiki:ticket:survivor:late")]
    [InlineData("Hand over Case with dangerous cargo to Prapor", "wiki:ticket:fallen:case")]
    [InlineData("Wait for the info from Prapor", "wiki:ticket:fallen:codes")]
    [InlineData("Extract through the Scav Lands (Co-Op) on Reserve", "wiki:ticket:savior:scav-lands")]
    // Words the game's own parts have too stay theirs.
    [InlineData("Hand over the cash to Prapor", "67c0970d2669b12ac6034baa")]
    [InlineData("Ask the traders how to leave Tarkov", "67c87a7228d3adac2e09a16f")]
    public void A_screenshot_of_a_part_tells_it(string shown, string part)
    {
        var data = Published(GameMode.Pvp);
        var chapter = GameSession.StoryCandidates(data).Single(c => c.Parts.Any(p => p.Id == Survivor));
        PictureOcrLine Line(string text, double x, double y, double w = 500, double h = 24) => new(text, x, y, w, h);
        List<PictureOcrLine> lines =
        [
            Line("TASKS", 1510, 24, 90), Line("STORY", 80, 80, 100), Line("CHAPTER", 230, 194, 110), Line(chapter.Name, 230, 226, 300, 40),
            Line("ACTIVE", 1560, 220, 95), Line("Main objectives", 210, 495, 180),
        ];
        lines.AddRange(shown.Split('|').Select((t, i) => Line(t, 297, 535 + 45 * i)));
        var read = StoryChapterReader.Read(new PictureOcr(2560, 1440, lines), [chapter], _ => false, DateTimeOffset.UtcNow)!;
        Assert.Null(read.Failure);
        var active = read.PartStates.Where(p => p.Value is StoryPartState.Active or StoryPartState.ProbablyStarted).Select(p => p.Key).ToList();
        Assert.Contains(part, active);
        Assert.All(active.Where(a => a.StartsWith("wiki:", StringComparison.Ordinal)), a => Assert.Equal(part, a));
        // The Fallen ending's parts say the evidence was refused, so none of the endings that agreed to it opens.
        if (part.StartsWith("wiki:ticket:fallen", StringComparison.Ordinal))
        {
            Assert.Equal(StoryPartState.Failed, read.PartStates["68e7e20801bd936405037bee"]);
            Assert.DoesNotContain("67bdeeee884b40ea9d08b5c4", active);
        }
    }
}
