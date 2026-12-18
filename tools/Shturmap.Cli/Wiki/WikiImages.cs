using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Shturmap.Cli.Wiki;

/// <summary>A file's picture as the API's imageinfo gives it: the title asked for and the wiki's own, the thumbnail's
/// address, the original's size and type, and the licence, author and credit where the file page gives them (markup
/// stripped).</summary>
internal sealed record WikiImageInfo(string Asked, string Title, Uri? ThumbUrl, int Width, int Height, long Bytes, string Mime,
    string? Licence, string? Artist, string? Credit, string? FilePage)
{
    /// <summary>The SHA-1 of the file's original, as the wiki gives it: it changes when the file is uploaded again.</summary>
    public string? Sha1 { get; init; }

    /// <summary>Reads the imageinfo answer for the titles asked: each through the wiki's normalisation to its file.</summary>
    public static IEnumerable<WikiImageInfo> Read(JsonNode? json, IEnumerable<string> asked)
    {
        var query = json?["query"];
        var renamed = new Dictionary<string, string>();
        foreach (var key in new[] { "normalized", "redirects" })
            foreach (var r in query?[key]?.AsArray() ?? [])
                if (r?["from"]?.GetValue<string>() is { } from && r["to"]?.GetValue<string>() is { } to)
                    renamed[from] = to;
        var pages = (query?["pages"]?.AsArray() ?? []).OfType<JsonNode>()
            .Where(p => p["imageinfo"]?.AsArray().Count > 0)
            .ToDictionary(p => p["title"]!.GetValue<string>());
        foreach (var title in asked)
        {
            var t = title;
            for (var hops = 0; hops < 3 && renamed.TryGetValue(t, out var next); hops++)
                t = next;
            if (!pages.TryGetValue(t, out var page))
                continue;
            var info = page["imageinfo"]![0]!;
            var meta = info["extmetadata"];
            string? Meta(string name) => meta?[name]?["value"]?.GetValue<string>() is { } v && Plain(v) is { Length: > 0 } p ? p : null;
            yield return new WikiImageInfo(title, t,
                Uri.TryCreate(info["thumburl"]?.GetValue<string>(), UriKind.Absolute, out var thumb) ? thumb : null,
                info["width"]?.GetValue<int>() ?? 0, info["height"]?.GetValue<int>() ?? 0, info["size"]?.GetValue<long>() ?? 0,
                info["mime"]?.GetValue<string>() ?? "", Meta("LicenseShortName"), Meta("Artist"), Meta("Credit"),
                info["descriptionurl"]?.GetValue<string>())
            {
                Sha1 = info["sha1"]?.GetValue<string>(),
            };
        }
    }

    /// <summary>Markup stripped: tags dropped, entities decoded, spaces collapsed.</summary>
    public static string Plain(string html) =>
        Regex.Replace(System.Net.WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " ")), @"\s+", " ").Trim();
}

/// <summary>
/// The wiki's pictures for the developer's review window, listed in the shared cache's wiki\images folder: for each file a
/// sidecar &lt;sha1 of its title&gt;.json that says what it is and whose (file title, the page revision it was seen in,
/// the 640 px thumbnail's address on the wiki's image host, the original's size, licence, author and credit, the file
/// page). No picture is downloaded: the image host challenges every client that isn't a browser (Cloudflare, 2026-11-18),
/// so the review window shows the pictures in a browser view of its own (owner, 2026-11-18). A file already listed is not
/// asked for again. Nothing of it is ever written into the repository.
/// </summary>
internal sealed class WikiPictures(WikiApi api, string imagesFolder)
{
    /// <summary>Files listed by an earlier run, not asked again.</summary>
    public int Known { get; private set; }

    /// <summary>Files listed by this instance.</summary>
    public int Listed { get; private set; }

    /// <summary>Files the wiki hasn't got, or whose thumbnail isn't one of the wiki's pictures.</summary>
    public int Missing { get; private set; }

    /// <summary>The imageinfo requests sent to the API.</summary>
    public int Requests => api.Requests;

    /// <summary>The name a file's sidecar is kept under, without its extension: the SHA-1 of its title as the page
    /// spells it, normalised as the wiki normalises titles ("File:" and the name, <see cref="WikiText.FileTitle"/>).</summary>
    public static string KeyOf(string fileTitle) => Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(fileTitle)));

    public bool IsListed(string fileTitle)
    {
        var sidecar = Path.Combine(imagesFolder, KeyOf(fileTitle) + ".json");
        try
        {
            return File.Exists(sidecar) && JsonNode.Parse(File.ReadAllText(sidecar))?["thumbUrl"]?.GetValue<string>() is { Length: > 0 };
        }
        catch (Exception e) when (e is JsonException or IOException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Lists the pictures of these files that aren't listed yet, each seen in the given page revision: one
    /// imageinfo ask per <see cref="WikiApi.Batch"/> files, a sidecar per file.</summary>
    public async Task ListAsync(IReadOnlyList<(string FileTitle, string PageTitle, long RevId)> files, CancellationToken ct = default)
    {
        var wanted = files.DistinctBy(f => f.FileTitle).ToList();
        var missing = wanted.Where(f => !IsListed(f.FileTitle)).ToList();
        Known += wanted.Count - missing.Count;
        if (missing.Count == 0)
            return;
        var infos = (await api.ImageInfoAsync(missing.Select(f => f.FileTitle).ToList(), ct)).ToDictionary(i => i.Asked);
        Directory.CreateDirectory(imagesFolder);
        foreach (var f in missing)
        {
            if (!infos.TryGetValue(f.FileTitle, out var info) || !WikiApi.IsWikiPicture(info.ThumbUrl)
                || !info.Mime.StartsWith("image/", StringComparison.Ordinal))
            {
                Missing++;
                continue;
            }
            var key = KeyOf(f.FileTitle);
            var sidecar = new JsonObject
            {
                ["fileTitle"] = info.Title, ["asked"] = f.FileTitle, ["pageTitle"] = f.PageTitle, ["seenInRevId"] = f.RevId,
                ["thumbUrl"] = info.ThumbUrl!.ToString(), ["width"] = info.Width, ["height"] = info.Height, ["bytes"] = info.Bytes,
                ["mime"] = info.Mime, ["licence"] = info.Licence, ["artist"] = info.Artist, ["credit"] = info.Credit, ["filePage"] = info.FilePage,
                ["listedAt"] = DateTimeOffset.UtcNow.ToString("O"),
            };
            await File.WriteAllTextAsync(Path.Combine(imagesFolder, key + ".json"), sidecar.ToJsonString(), new UTF8Encoding(false), ct);
            Listed++;
        }
    }
}
