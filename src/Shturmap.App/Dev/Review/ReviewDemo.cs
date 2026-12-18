#if DEVTOOLS
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Shturmap.Core.Maps;
using Shturmap.Data.TarkovDev;

namespace Shturmap.App.Dev.Review;

/// <summary>
/// A made-up wiki-check run for the review window's replay (a script's <c>review demo</c>, tools\qa\review-facts): quests
/// of two made-up traders (Alpha and Bravo, Charlie with a fact of each kind, a quest only the wiki has, one the wiki has
/// no page for, a story chapter and thirty more for the list), their made-up page sources, two generated placeholder
/// pictures and a few earlier answers, written into a folder of its own under the data folder (wiki-check-demo), never
/// into the real runs, the shared cache or the real answers. Everything here is invented: no quest, page, text or
/// picture of the game or the wiki; only the map a made-up place stands on comes from the local data.
/// </summary>
internal static class ReviewDemo
{
    public const string FolderName = "wiki-check-demo";

    public const string QuestA = "aaaaaaaaaaaaaaaaaaaaaa01", QuestB = "aaaaaaaaaaaaaaaaaaaaaa02", QuestC = "aaaaaaaaaaaaaaaaaaaaaa03",
        QuestWikiless = "aaaaaaaaaaaaaaaaaaaaaa04", QuestNew = "wiki:9101", StoryChapter = "wiki:9102";

    private const string PageC = """
        {{Infobox quest
        |given by        =[[Test Trader]]
        |previous        =[[Test Quest Bravo]]
        |leads to        =[[Test Quest Delta]], [[Test Quest Foxtrot]]
        }}

        ==Requirements==
        * Must have [[Test Trader]] at loyalty level 3.

        ==Objectives==
        * Hand over 20 [[Test bolts|bolts]]
        * Use the [[Test room key]] to open the store room
        """;

    private const string PageNew = """
        {{Infobox quest
        |given by        =[[Test Trader]]
        |location        =[[MAP]]
        |reqkappa        =No
        }}

        ==Requirements==
        * Must be level 5 to start this quest.

        ==Objectives==
        * Find the [[Test crate]] in the warehouse on [[MAP]]
        * Mark the gate with a [[Test marker]]
        * Hand over 2 [[Test crate|crates]]

        ==Guide==
        The crates stand in the warehouse's back room.
        """;

    private const string PageA = """
        {{Infobox quest
        |given by        =[[Test Trader]]
        |location        =[[Test Map X]], [[Test Map Y]]
        |reqkappa        =Yes
        }}

        ==Requirements==
        * Must be level 12 to start this quest.

        ==Objectives==
        * Find the [[Test ledger]] in the office on [[Test Map X]]
        * Mark the fuel tank with a [[Test marker]] on [[Test Map Y]]
        ** (''Optional'') Survive and extract

        ==Guide==
        The ledger lies on the desk on the '''second floor''' of the office block, next to the window.
        [[File:Test demo office.png|thumb|300px|The office block, from the road]]
        The fuel tank stands behind the garages; place the marker at its north side.
        <gallery>
        File:Test demo tank.png|The tank behind the garages
        </gallery>

        {|class="wikitable"
        |+Related Quest Items
        !Icon!!Item name!!Amount!!Requirement
        |-
        |[[File:Test ledger icon.png]]||[[Test ledger]]||1||Handover item
        |-
        |[[File:Test marker icon.png]]||[[Test marker]]||1||Required
        |}

        ==Rewards==
        * +1,000 EXP
        """;

    private const string PageB = """
        {{Infobox quest
        |given by        =[[Test Trader]]
        |location        =[[Test Map Y]]
        |reqkappa        =Yes
        }}

        ==Objectives==
        * Hand over 3 [[Test bolts|bolts]]

        ==Guide==
        Bolts are found in toolboxes. Any three will do.
        """;

    /// <summary>Writes the made-up run (anew) under the data folder and returns where it is. With a real map from the
    /// local data (its id, bounds and name), Test Quest Alpha gets a made-up record on it: two objectives with a made-up
    /// place each, inside the map's bounds, and one with none, for the review's map; Test Quest New's page names it.</summary>
    public static ReviewPlace Write(string dataRoot, (string MapId, WorldBox Bounds, string Name)? map = null)
    {
        var root = Path.Combine(dataRoot, FolderName);
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
        // The browser view's data beside the real runs' (the data folder's wiki-check\browser), not in the demo's folder, which
        // is written anew while the view may hold it.
        var place = new ReviewPlace(Path.Combine(root, ReviewPlace.RunsName), Path.Combine(root, "cache", "wiki"), Demo: true,
            Browser: Path.Combine(dataRoot, ReviewPlace.RunsName, "browser"));
        var run = Path.Combine(place.RunsFolder, "test-trader");
        Directory.CreateDirectory(run);
        Directory.CreateDirectory(place.Images);

        const long pageA = 9001, revA = 100001, pageB = 9002, revB = 100002;
        const string revTime = "2026-01-01T00:00:00.0000000+00:00";
        Page(place, "Test Quest Alpha", pageA, revA, PageA);
        Page(place, "Test Quest Bravo", pageB, revB, PageB);
        Page(place, "Test Quest Charlie", pageA + 2, revA + 2, PageC);
        const long pageNew = 9101, revNew = 100101;
        var mapName = map?.Name ?? "Test Map X";
        Page(place, "Test Quest New", pageNew, revNew, PageNew.Replace("MAP", mapName, StringComparison.Ordinal));

        var tdFile = new JsonObject { ["name"] = "pve_tasks.json", ["downloadedAt"] = revTime, ["etag"] = "W/\"0000\"" };
        JsonObject Claim(string quest, string name, long page, long rev, string kind, string td, string wiki, string verdict, string settledBy,
            params string[] notes) => new()
        {
            ["questId"] = quest, ["questName"] = name, ["trader"] = "Test Trader", ["factKind"] = kind, ["tarkovDevValue"] = td, ["wikiValue"] = wiki,
            ["verdict"] = verdict, ["settledBy"] = settledBy, ["wikiTitle"] = rev == 0 ? "" : name, ["wikiPageId"] = page, ["wikiRevId"] = rev,
            ["wikiRevTimestamp"] = rev == 0 ? null : revTime, ["wikiReadAt"] = revTime, ["tarkovDevFile"] = tdFile.DeepClone(),
            ["tarkovDevQuestFingerprint"] = ReviewFocus.IsNewQuest(quest) ? "" : "0000000000000" + quest[^3..],
            ["parseNotes"] = new JsonArray([.. notes.Select(n => (JsonNode)n)]),
        };
        // A quest only the wiki has, as the missing run writes it: tarkov.dev's side empty, every fact open.
        JsonObject New(string kind, string wiki)
        {
            var c = Claim(QuestNew, "Test Quest New", pageNew, revNew, kind, "", wiki, ReviewFocus.MissingInTarkovDev, "open", "tarkov.dev has no quest for this wiki page");
            c["missingSince"] = revTime;
            return c;
        }
        // A story chapter as the missing run writes it: settled, no trader.
        var story = Claim(StoryChapter, "Test Story Chapter", 9102, 100102, ReviewFocus.StoryChapter, "", "story chapter, held back by tarkov.dev; 3 objectives",
            ReviewFocus.MissingInTarkovDev, ReviewFocus.StoryChapter);
        story["trader"] = "";
        var claims = new[]
        {
            Claim(QuestA, "Test Quest Alpha", pageA, revA, "unlocked by", "Test Quest Zero (completed)", "Test Quest Zero (completed)", "agree", "agree"),
            Claim(QuestA, "Test Quest Alpha", pageA, revA, "min level", "12", "12", "agree", "agree"),
            Claim(QuestA, "Test Quest Alpha", pageA, revA, "hand-over item", "Test ledger", "Test ledger", "agree", "agree"),
            Claim(QuestA, "Test Quest Alpha", pageA, revA, "objective maps", "Test Map X; Test Map Z", "Test Map X; Test Map Y", "differ", "open",
                "tarkov.dev contradicts itself: objective maps Test Map Z, its text names Test Map Y"),
            Claim(QuestA, "Test Quest Alpha", pageA, revA, "kappa", "no", "yes", "differ", "open"),
            Claim(QuestB, "Test Quest Bravo", pageB, revB, "hand-over count", "3", "3", "agree", "agree"),
            Claim(QuestB, "Test Quest Bravo", pageB, revB, "loyalty level", "none", "1", "tarkov.dev silent", "wiki fills"),
            Claim(QuestB, "Test Quest Bravo", pageB, revB, "kappa", "no", "yes", "differ", "open"),
            // Charlie: an open fact of every kind a tarkov.dev quest's facts come in, and a number that differs.
            Claim(QuestC, "Test Quest Charlie", pageA + 2, revA + 2, "leads to", "Test Quest Delta; Test Quest Echo", "Test Quest Delta; Test Quest Foxtrot", "differ", "open"),
            Claim(QuestC, "Test Quest Charlie", pageA + 2, revA + 2, "hand-over count", "10", "20", "differ", "open",
                "tarkov.dev contradicts itself: objective count 10, its text says 20"),
            Claim(QuestC, "Test Quest Charlie", pageA + 2, revA + 2, "needed keys", "none", "Test room key", "tarkov.dev silent", "open"),
            Claim(QuestC, "Test Quest Charlie", pageA + 2, revA + 2, "min level", "15", "none", "wiki silent", "open"),
            Claim(QuestC, "Test Quest Charlie", pageA + 2, revA + 2, "loyalty level", "2", "3", "differ", "open"),
            New("trader", "Test Trader"), New("min level", "5"), New("unlocked by", "Test Quest Alpha (completed)"), New("leads to", "Test Quest Charlie"),
            New("objective maps", mapName), New("hand-over item", "Test crate"), New("hand-over count", "2"), New("kappa", "no"),
            Claim(QuestWikiless, "Test Quest Wikiless", 0, 0, ReviewFocus.PageKind, "no wikiLink", "none", ReviewFocus.MissingOnWiki, "open", "tarkov.dev: no wikiLink"),
            story,
        };
        File.WriteAllLines(Path.Combine(run, "claims.jsonl"), claims.Select(c => c.ToJsonString()), new UTF8Encoding(false));
        // Thirty more of a second made-up trader, for the list to sort, filter and scroll: a third with an open level each
        // (no two alike), the rest all agreed; two answered before the replay, one of them against an older value pair.
        var more = Path.Combine(place.RunsFolder, "test-trader-two");
        Directory.CreateDirectory(more);
        var lines = new List<JsonObject>();
        for (var i = 1; i <= 30; i++)
        {
            var id = $"aaaaaaaaaaaaaaaaaaaab{i:000}";
            var name = $"Test Quest {i:00}";
            var level = (i * 7 % 40 + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            JsonObject Two(string kind, string td, string wiki, string verdict, string settledBy)
            {
                var c = Claim(id, name, 9200 + i, 100200 + i, kind, td, wiki, verdict, settledBy);
                c["trader"] = "Test Trader Two";
                return c;
            }
            lines.Add(Two("kappa", "no", "no", "agree", "agree"));
            lines.Add(i % 3 == 0 ? Two("min level", level, (i * 7 % 40 + 3).ToString(System.Globalization.CultureInfo.InvariantCulture), "differ", "open")
                : Two("min level", level, level, "agree", "agree"));
        }
        File.WriteAllLines(Path.Combine(more, "claims.jsonl"), lines.Select(c => c.ToJsonString()), new UTF8Encoding(false));
        var answered = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        ReviewAnswers.Append(place.AnswersFile, new[] { 3, 6 }.Select(i =>
        {
            var c = ReviewClaim.Parse(lines[i * 2 - 1].ToJsonString(), 0)!;
            return ReviewAnswer.For(i == 6 ? c with { WikiRevId = c.WikiRevId - 1, WikiValue = "2" } : c, ReviewAnswer.Wiki, i == 6 ? "2" : c.WikiValue, answered);
        }));
        File.WriteAllText(place.SiteInfoFile, new JsonObject { ["licence"] = "CC BY-NC-SA (made up for the replay)", ["url"] = "" }.ToJsonString());

        Picture(place, "File:Test demo office.png", "Test Quest Alpha", revA, 640, 400, (0x45, 0x46, 0x3F), (0xC9, 0xAD, 0x62));
        Picture(place, "File:Test demo tank.png", "Test Quest Alpha", revA, 640, 480, (0x2A, 0x2B, 0x27), (0x8D, 0xA6, 0x5E));
        WriteFacts(Path.Combine(root, "facts-demo"));
        return map is { } m ? place with { Tasks = new Dictionary<string, ApiTask> { [QuestA] = Task(m.MapId, m.Bounds) } } : place;
    }

    // A separate quest-run fixture for the replay's `review open`: the original demo keeps testing claims fallback.
    private static void WriteFacts(string root)
    {
        var place = ReviewPlace.For(root, Path.Combine(root, "cache"));
        Directory.CreateDirectory(Path.GetDirectoryName(place.FactsFile)!);
        JsonObject Fact(string quest, string name, string rule, string by, string correction, string kind = "min level", int wiki = 12) => new()
        {
            ["fact"] = $"{quest}|{kind}||pve", ["quest"] = quest, ["questName"] = name, ["trader"] = "Test Trader",
            ["kind"] = kind, ["factIndex"] = 0, ["modes"] = new JsonArray("pve"),
            ["values"] = new JsonObject
            {
                ["tarkovDev"] = new JsonObject { ["value"] = 10, ["display"] = "10", ["from"] = new JsonObject { ["file"] = "pve/tasks", ["fingerprint"] = "test-f1" } },
                ["wiki"] = new JsonObject { ["value"] = wiki, ["display"] = wiki.ToString(System.Globalization.CultureInfo.InvariantCulture), ["from"] = new JsonObject() },
            },
            ["relation"] = wiki == 10 ? "agree" : "differ", ["differ"] = wiki != 10, ["rule"] = rule,
            ["result"] = new JsonObject { ["value"] = by == "wiki" ? wiki : 10, ["by"] = by },
            ["correction"] = correction, ["run"] = 7, ["since"] = 5,
        };
        var history = Fact("test-history", "Test Fact History", "R5 open", "open", "open");
        history["values"]!["history"] = new JsonObject { ["tarkovDevOut"] = true, ["wikiOut"] = true, ["basis"] = new JsonArray("Made-up history rules out both") };
        var secondHistory = history.DeepClone().AsObject();
        secondHistory["fact"] = "test-history|hand-over count||pve";
        secondHistory["kind"] = "hand-over count";
        secondHistory["run"] = 6;
        var pages = Fact("test-pages", "Test Fact Pages", "R5 open", "open", "open");
        pages["pagesContradict"] = true;
        var marked = Fact("test-marked", "Test Fact Marked", "R3 wiki", "wiki", "mark only", "loyalty level");
        marked["result"]!["value"] = 10;
        var changed = Fact("test-changed", "Test Fact Changed", "R0 owner", "owner", "none");
        changed["values"]!["owner"] = new JsonObject { ["value"] = 10, ["pinned"] = false, ["changed"] = true };
        var answered = Fact("test-answered", "Test Fact Answered", "R0 owner", "owner", "set");
        answered["values"]!["owner"] = new JsonObject { ["value"] = 12, ["pinned"] = false, ["changed"] = false };
        answered["result"]!["value"] = 12;
        var agree = Fact("test-agree", "Test Fact Agree", "R1 agree", "agree", "none", wiki: 10);
        File.WriteAllLines(place.FactsFile, new[] { history, secondHistory, pages, marked, changed, answered, agree }.Select(f => f.ToJsonString()), new UTF8Encoding(false));
        var at = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var changedClaim = ReviewClaim.ParseFact(changed.ToJsonString())!;
        var answeredClaim = ReviewClaim.ParseFact(answered.ToJsonString())!;
        ReviewAnswers.Append(place.AnswersFile,
        [
            ReviewAnswer.For(changedClaim with { WikiValue = "11" }, ReviewAnswer.TarkovDev, "10", at),
            ReviewAnswer.For(answeredClaim with { Fingerprint = "test-f0", WikiRevId = 1 }, ReviewAnswer.Wiki, "12", at),
        ]);
    }

    /// <summary>Test Quest Alpha's made-up record on a real map: the ledger's place and the fuel tank's zone at fractions of
    /// the map's bounds, and an objective with no place.</summary>
    public static ApiTask Task(string mapId, WorldBox bounds)
    {
        ApiPosition At(double fx, double fz) => new(bounds.X1 + (bounds.X2 - bounds.X1) * fx, 1, bounds.Z1 + (bounds.Z2 - bounds.Z1) * fz);
        var ledger = new ApiObjective("aaaaaaaaaaaaaaaaaaaaab01", "findQuestItem", "Find the Test ledger in the office", false, [mapId], [],
            [new ApiPossibleLocation(mapId, [At(0.42, 0.55)])], 1, null, null, null, null, null, false);
        var tank = new ApiObjective("aaaaaaaaaaaaaaaaaaaaab02", "mark", "Mark the fuel tank with a Test marker", false, [mapId],
            [new ApiZone("aaaaaaaaaaaaaaaaaaaaac02", "Test tank", mapId, At(0.58, 0.47), null, null, null)], null, null, null, null, null, null, null, false);
        var handOver = new ApiObjective("aaaaaaaaaaaaaaaaaaaaab03", "giveQuestItem", "Hand over the Test ledger", false, [], null, null, 1, null, null, null,
            null, null, false);
        return new ApiTask(QuestA, "Test Quest Alpha", "test-quest-alpha", null, mapId, 12, true, false, null, null, null, false, null, [ledger, tank, handOver], null);
    }

    private static void Page(ReviewPlace place, string title, long pageId, long revId, string content)
    {
        var json = new JsonObject
        {
            ["Title"] = title, ["PageId"] = pageId, ["RevId"] = revId, ["ParentId"] = revId - 1, ["Timestamp"] = "2026-01-01T00:00:00+00:00",
            ["ReadAt"] = "2026-01-01T00:00:00+00:00", ["Content"] = content,
        };
        File.WriteAllText(place.PageFile(pageId, revId), json.ToJsonString());
    }

    // A placeholder picture: two colour bands and a grid, a PNG written by hand, with its sidecar as the CLI writes one; its
    // address is on the replay's made-up host, which the browser view maps to the demo's images folder.
    private static void Picture(ReviewPlace place, string fileTitle, string page, long revId, int width, int height, (byte R, byte G, byte B) back,
        (byte R, byte G, byte B) fore)
    {
        var key = WikiReadable.KeyOf(fileTitle);
        var raw = new byte[height * (1 + width * 3)];
        for (var y = 0; y < height; y++)
        {
            var row = y * (1 + width * 3);
            for (var x = 0; x < width; x++)
            {
                var line = x % 80 == 0 || y % 80 == 0;
                var band = y > height * 2 / 3;
                var (r, g, b) = line || band ? fore : back;
                raw[row + 1 + x * 3] = r;
                raw[row + 2 + x * 3] = g;
                raw[row + 3 + x * 3] = b;
            }
        }
        File.WriteAllBytes(Path.Combine(place.Images, key + ".png"), Png(width, height, raw));
        var sidecar = new JsonObject
        {
            ["fileTitle"] = fileTitle, ["asked"] = fileTitle, ["pageTitle"] = page, ["seenInRevId"] = revId,
            ["thumbUrl"] = ReviewPictures.DemoImages + key + ".png",
            ["width"] = width, ["height"] = height, ["mime"] = "image/png", ["licence"] = "made up", ["artist"] = "Shturmap's replay",
        };
        File.WriteAllText(Path.Combine(place.Images, key + ".json"), sidecar.ToJsonString());
    }

    private static byte[] Png(int width, int height, byte[] raw)
    {
        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        BigEndian(header, 0, (uint)width);
        BigEndian(header, 4, (uint)height);
        header[8] = 8; // bit depth
        header[9] = 2; // RGB
        Chunk(png, "IHDR", header);
        using (var z = new MemoryStream())
        {
            using (var deflate = new ZLibStream(z, CompressionLevel.Fastest, leaveOpen: true))
                deflate.Write(raw);
            Chunk(png, "IDAT", z.ToArray());
        }
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var length = new byte[4];
        BigEndian(length, 0, (uint)data.Length);
        s.Write(length);
        var typed = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
        s.Write(typed);
        var crc = new byte[4];
        BigEndian(crc, 0, Crc32(typed));
        s.Write(crc);
    }

    private static void BigEndian(byte[] b, int at, uint v)
    {
        b[at] = (byte)(v >> 24);
        b[at + 1] = (byte)(v >> 16);
        b[at + 2] = (byte)(v >> 8);
        b[at + 3] = (byte)v;
    }

    private static uint Crc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++)
                crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
        }
        return ~crc;
    }
}
#endif
