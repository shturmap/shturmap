#if DEVTOOLS
using Shturmap.Data.TarkovDev;
using Shturmap.Data.Wiki;

namespace Shturmap.Session;

/// <summary>How the developer script's made-up pictures load ("wiki pictures …").</summary>
public enum DevPictureState
{
    /// <summary>Every picture drawn.</summary>
    Shown,

    /// <summary>Every picture still loading.</summary>
    Loading,

    /// <summary>Every picture failed, online.</summary>
    Failed,

    /// <summary>Offline with none kept: one line in place of the frames.</summary>
    Offline,

    /// <summary>The first picture of each set drawn, the second failed, the rest loading.</summary>
    Mixed,
}

/// <summary>
/// Made-up raid briefs and wiki pictures for the developer script ("wiki demo"; docs/QUESTVIEW.md §9, §10), so the quest
/// view's briefs, pictures, their states and the larger view can be replayed without the corrections file or the wiki.
/// The lines, sections, uploaders and pictures are invented: each picture is a drawing made here (a hill, a sun and a
/// frame number), written as a bitmap into the session's data folder, never a picture of the game.
/// </summary>
public sealed class DevWikiPictures
{
    private readonly Dictionary<string, RaidBrief> _briefs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<QuestPictureSet>> _sets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _paths = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyList<SourcesDifference>> _differences = new(StringComparer.Ordinal);

    public DevPictureState State { get; set; } = DevPictureState.Shown;

    public bool Offline => State == DevPictureState.Offline;

    /// <summary>Briefs and pictures for these quests: a brief of three lines each, two pictures of the first objective
    /// with a map and one of the second; written into <paramref name="folder"/>.</summary>
    public DevWikiPictures(GameData data, IEnumerable<string> quests, string folder)
    {
        Directory.CreateDirectory(folder);
        var n = 0;
        foreach (var quest in quests)
        {
            if (!data.Tasks.TryGetValue(quest, out var task))
                continue;
            var title = "Made-up quest page " + task.Id[..6];
            _briefs[quest] = new RaidBrief(quest, "en", 1, 1, title, "CC BY-NC-SA 3.0",
            [
                new("Go in by the quay door; the room is on the lower floor.", "Guide", "Guide"),
                new("Bring a key for the locked door and a flashlight.", "Requirements", "Requirements"),
                new("Leave by the way you came: the far side is watched.", "Notes", "Notes"),
            ]);
            var placed = (task.Objectives ?? []).Where(o => o.Maps is { Count: > 0 } || o.Zones is { Count: > 0 }).Take(2).ToList();
            var sets = new List<QuestPictureSet>();
            for (var i = 0; i < placed.Count; i++)
            {
                var objective = placed[i];
                var place = "made-up-place-" + (i + 1);
                var pictures = new List<QuestPicture>();
                for (var k = 0; k < (i == 0 ? 2 : 1); k++)
                {
                    n++;
                    var file = $"File:Made-up place {n}.png";
                    var picture = new QuestPicture(quest, objective.Id, place, title, file,
                        QuestWiki.PageUrl(file), k == 0 ? "Made-up uploader" : "Another uploader", k == 0 ? "CC BY-SA 3.0" : "",
                        k == 0 ? $"Made-up place {n}, from the door" : null);
                    var path = Path.Combine(folder, $"made-up-{n}.bmp");
                    File.WriteAllBytes(path, Drawing(n));
                    _paths[file] = path;
                    pictures.Add(picture);
                }
                sets.Add(new QuestPictureSet(quest, objective.Id, place, pictures));
            }
            _sets[quest] = sets;
            // Made-up differences: the first counted objective's count, the wiki's shown, and where the quest needs another,
            // an "or" only marked, in the details' words (docs/QUESTVIEW.md §7.4).
            var differences = new List<SourcesDifference>();
            if ((task.Objectives ?? []).FirstOrDefault(o => o.Count is > 0) is { Count: { } count } counted)
                differences.Add(new(counted.Id, "count", SessionTexts.SourcesDifferMark(value: (count + 2).ToString()),
                    SessionTexts.SourcesDifferNumberWiki(wiki: (count + 2).ToString(), tarkovDev: count.ToString())));
            if (task.TaskRequirements is [{ Task: { } need }, ..] && data.Tasks.TryGetValue(need, out var needed))
            {
                var or = needed.Name + SessionTexts.QuestViewOr + "Made-up Quest";
                differences.Add(new(null, "unlockedBy", SessionTexts.SourcesDifferMark(value: or),
                    SessionTexts.SourcesDifferWordsTarkovDev(wiki: or, tarkovDev: needed.Name)));
            }
            _differences[quest] = differences;
        }
    }

    public RaidBrief? Brief(string quest) => _briefs.GetValueOrDefault(quest);

    public IReadOnlyList<SourcesDifference>? Differences(string quest) => _differences.TryGetValue(quest, out var d) ? d : null;

    public IReadOnlyList<QuestPictureSet>? Sets(string quest) => _sets.TryGetValue(quest, out var sets) ? sets : null;

    /// <summary>A picture's load in the current state; null while loading, and for a picture the demo did not draw (a
    /// real quest's, chosen before the demo began).</summary>
    public PictureLoad? Load(QuestPicture picture)
    {
        if (!_paths.TryGetValue(picture.File, out var path))
            return null;
        var index = _sets.Values.SelectMany(s => s).FirstOrDefault(s => s.Pictures.Contains(picture))?.Pictures.ToList().IndexOf(picture) ?? 0;
        return State switch
        {
            DevPictureState.Shown => new(PictureOutcome.Shown, path),
            DevPictureState.Loading => null,
            DevPictureState.Failed => new(PictureOutcome.Failed),
            DevPictureState.Offline => new(PictureOutcome.Offline),
            _ => index switch { 0 => new(PictureOutcome.Shown, path), 1 => new(PictureOutcome.Failed), _ => null },
        };
    }

    // A 320 × 180 bitmap: a dusky ground, a hill, a sun, and stripes as many as its number, in a hue of its own.
    private static byte[] Drawing(int n)
    {
        const int w = 320, h = 180;
        var row = (w * 3 + 3) & ~3;
        var bytes = new byte[54 + row * h];
        void Int(int at, int value) => BitConverter.GetBytes(value).CopyTo(bytes, at);
        bytes[0] = (byte)'B';
        bytes[1] = (byte)'M';
        Int(2, bytes.Length);
        Int(10, 54);
        Int(14, 40);
        Int(18, w);
        Int(22, h);
        bytes[26] = 1;
        bytes[28] = 24;
        Int(34, row * h);
        var hue = n * 47 % 360 / 360.0;
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var top = h - 1 - y; // bitmaps go bottom up
                var hill = 120 - 40 * Math.Sin(x / 60.0 + n);
                var sun = Math.Pow(x - 240, 2) + Math.Pow(top - 50, 2) < 18 * 18;
                var stripe = top > 160 && x < 12 + 14 * n % 300 && x % 14 < 8;
                var (r, g, b) = sun ? (220, 210, 170)
                    : stripe ? (200, 200, 200)
                    : top > hill ? Shade(hue, 0.35 + 0.1 * (top - hill) / h)
                    : Shade(hue + 0.5, 0.18 + 0.12 * top / h);
                var at = 54 + y * row + x * 3;
                bytes[at] = (byte)b;
                bytes[at + 1] = (byte)g;
                bytes[at + 2] = (byte)r;
            }
        }
        return bytes;
    }

    private static (int R, int G, int B) Shade(double hue, double light)
    {
        hue -= Math.Floor(hue);
        double Channel(double shift) => light * 255 * (0.75 + 0.25 * Math.Cos(2 * Math.PI * (hue + shift)));
        return ((int)Channel(0), (int)Channel(1 / 3.0), (int)Channel(2 / 3.0));
    }
}
#endif
