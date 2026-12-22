using System.Text.RegularExpressions;

namespace Shturmap.Cli.WikiMaps;

/// <summary>A gallery entry of a wiki page: the file's title (normalised as the wiki does) and its caption; and, where the
/// page was read with the maps' names, the wiki title of the map it was taken on.</summary>
internal sealed record GalleryPicture(string File, string Caption)
{
    public string? Map { get; init; }
}

/// <summary>A page's gallery pictures and which of them may be a map, by the study's rules (wiki-mapcrops
/// select_quests.py, classify.py): "map" or "marked" in the caption, or "map" in the file's name, and not the size of a
/// screen (an in-game screenshot).</summary>
internal static partial class WikiGallery
{
    [GeneratedRegex(@"<gallery[^>]*>(.*?)</gallery>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Gallery();

    // The wiki shows a gallery's line with or without "File:" before its name.
    [GeneratedRegex(@"^\s*(?:(?:File|Image):([^|]+)|([^|<>\[\]]+\.(?:png|jpe?g|gif|webp)\s*(?=\||$)))\|?(.*)", RegexOptions.IgnoreCase)]
    private static partial Regex Line();

    [GeneratedRegex(@"\bmap\b|marked", RegexOptions.IgnoreCase)]
    private static partial Regex MapCaption();

    /// <summary>Screen sizes: a picture of exactly one of these sizes is an in-game screenshot.</summary>
    public static readonly IReadOnlySet<(int, int)> ScreenSizes = new HashSet<(int, int)>
    {
        (1280, 720), (1366, 768), (1600, 900), (1920, 1080), (1920, 1200), (2560, 1080), (2560, 1440), (3440, 1440), (3840, 2160),
    };

    public static List<GalleryPicture> Pictures(string source)
    {
        var found = new List<GalleryPicture>();
        foreach (Match g in Gallery().Matches(source))
            foreach (var line in g.Groups[1].Value.Split('\n'))
                if (Line().Match(line.Trim()) is { Success: true } m)
                    found.Add(new GalleryPicture(Normalise(m.Groups[1].Value + m.Groups[2].Value), m.Groups[3].Value.Trim()));
        return found;
    }

    /// <summary>A file title as the wiki keeps it: underscores as spaces, the first letter upper case.</summary>
    public static string Normalise(string file)
    {
        var t = file.Trim().Replace('_', ' ');
        return t.Length == 0 ? t : char.ToUpperInvariant(t[0]) + t[1..];
    }

    public static bool MayBeMap(GalleryPicture p) => MapCaption().IsMatch(p.Caption) || p.File.Contains("map", StringComparison.OrdinalIgnoreCase);

    public static bool IsScreenSize(int width, int height) => ScreenSizes.Contains((width, height));
}
