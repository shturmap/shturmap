#if DEVTOOLS
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Shturmap.Core.Maps;
using Shturmap.Data.TarkovDev;

namespace Shturmap.App.Dev.Review;

/// <summary>
/// A made-up wiki-check run for the review window's replay (a script's <c>review demo</c>, tools\qa\review-facts): two
/// quests of a made-up trader, their made-up page sources and two generated placeholder pictures, written into a folder
/// of its own under the data folder (wiki-check-demo), never into the real runs, the shared cache or the real answers.
/// Everything here is invented: no quest, page, text or picture of the game or the wiki.
/// </summary>
internal static class ReviewDemo
{
    public const string FolderName = "wiki-check-demo";

    public const string QuestA = "aaaaaaaaaaaaaaaaaaaaaa01", QuestB = "aaaaaaaaaaaaaaaaaaaaaa02";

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
    /// local data (its id and bounds), Test Quest Alpha gets a made-up record on it: two objectives with a made-up place
    /// each, inside the map's bounds, and one with none, for the review's map.</summary>
    public static ReviewPlace Write(string dataRoot, (string MapId, WorldBox Bounds)? map = null)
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

        var tdFile = new JsonObject { ["name"] = "pve_tasks.json", ["downloadedAt"] = revTime, ["etag"] = "W/\"0000\"" };
        JsonObject Claim(string quest, string name, long page, long rev, string kind, string td, string wiki, string verdict, string settledBy,
            params string[] notes) => new()
        {
            ["questId"] = quest, ["questName"] = name, ["trader"] = "Test Trader", ["factKind"] = kind, ["tarkovDevValue"] = td, ["wikiValue"] = wiki,
            ["verdict"] = verdict, ["settledBy"] = settledBy, ["wikiTitle"] = name, ["wikiPageId"] = page, ["wikiRevId"] = rev,
            ["wikiRevTimestamp"] = revTime, ["wikiReadAt"] = revTime, ["tarkovDevFile"] = tdFile.DeepClone(),
            ["tarkovDevQuestFingerprint"] = quest == QuestA ? "0000000000000a01" : "0000000000000a02",
            ["parseNotes"] = new JsonArray([.. notes.Select(n => (JsonNode)n)]),
        };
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
        };
        File.WriteAllLines(Path.Combine(run, "claims.jsonl"), claims.Select(c => c.ToJsonString()), new UTF8Encoding(false));
        File.WriteAllText(place.SiteInfoFile, new JsonObject { ["licence"] = "CC BY-NC-SA (made up for the replay)", ["url"] = "" }.ToJsonString());

        Picture(place, "File:Test demo office.png", "Test Quest Alpha", revA, 640, 400, (0x45, 0x46, 0x3F), (0xC9, 0xAD, 0x62));
        Picture(place, "File:Test demo tank.png", "Test Quest Alpha", revA, 640, 480, (0x2A, 0x2B, 0x27), (0x8D, 0xA6, 0x5E));
        return map is { } m ? place with { Tasks = new Dictionary<string, ApiTask> { [QuestA] = Task(m.MapId, m.Bounds) } } : place;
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
