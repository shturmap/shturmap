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
                info["descriptionurl"]?.GetValue<string>());
        }
    }

    /// <summary>Markup stripped: tags dropped, entities decoded, spaces collapsed.</summary>
    public static string Plain(string html) =>
        Regex.Replace(System.Net.WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " ")), @"\s+", " ").Trim();
}

/// <summary>
/// The wiki's pictures for the developer's review window, kept in the shared cache's wiki\images folder: each file's
/// 640 px thumbnail as &lt;sha1 of its title&gt;.&lt;ext&gt;, with a sidecar &lt;sha1&gt;.json that says what it is and
/// whose (file title, the page revision it was seen in, the thumbnail's address, the original's size, licence, author
/// and credit, the file page). A file already kept is not asked for again. Downloads go one after the other, at most
/// two a second. Nothing of it is ever written into the repository.
/// </summary>
internal sealed class WikiPictures(WikiApi api, string imagesFolder)
{
    public static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(500);

    public int Kept { get; private set; }

    public int Fetched { get; private set; }

    public long FetchedBytes { get; private set; }

    public int Missing { get; private set; }

    /// <summary>The requests sent for pictures: imageinfo to the API and downloads from the image host.</summary>
    public int Requests => api.Requests + api.Downloads;

    /// <summary>What the image host answered when it gave no picture (the fetching stops there); null while it gives them.</summary>
    public string? Refused { get; private set; }

    /// <summary>The name a file's picture is kept under, without its extension: the SHA-1 of its title as the page
    /// spells it, normalised as the wiki normalises titles ("File:" and the name, <see cref="WikiText.FileTitle"/>).</summary>
    public static string KeyOf(string fileTitle) => Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(fileTitle)));

    public bool IsKept(string fileTitle)
    {
        var sidecar = Path.Combine(imagesFolder, KeyOf(fileTitle) + ".json");
        try
        {
            return File.Exists(sidecar) && JsonNode.Parse(File.ReadAllText(sidecar))?["file"]?.GetValue<string>() is { } file
                                       && File.Exists(Path.Combine(imagesFolder, file));
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            return false;
        }
    }

    /// <summary>Fetches the pictures of these files that aren't kept yet, each seen in the given page revision.</summary>
    public async Task FetchAsync(IReadOnlyList<(string FileTitle, string PageTitle, long RevId)> files, CancellationToken ct = default)
    {
        var wanted = files.DistinctBy(f => f.FileTitle).ToList();
        var missing = wanted.Where(f => !IsKept(f.FileTitle)).ToList();
        Kept += wanted.Count - missing.Count;
        if (missing.Count == 0 || Refused is not null)
        {
            Missing += missing.Count;
            return;
        }
        var infos = (await api.ImageInfoAsync(missing.Select(f => f.FileTitle).ToList(), ct)).ToDictionary(i => i.Asked);
        Directory.CreateDirectory(imagesFolder);
        var first = true;
        foreach (var f in missing)
        {
            if (!infos.TryGetValue(f.FileTitle, out var info) || info.ThumbUrl is null || !WikiApi.Allows(info.ThumbUrl)
                || !info.Mime.StartsWith("image/", StringComparison.Ordinal))
            {
                Missing++;
                continue;
            }
            if (!first)
                await Task.Delay(Pace, ct);
            first = false;
            var picture = await api.PictureAsync(info.ThumbUrl, ct);
            if (picture.Bytes is null)
            {
                // The host refuses (403 to this client, 2026-11-18) or sends no picture: no more asks this run.
                Refused = $"HTTP {(int)picture.Status} {picture.Status}" + (picture.Mime.Length > 0 ? $", {picture.Mime}" : "");
                Missing += missing.Count - missing.IndexOf(f);
                break;
            }
            var key = KeyOf(f.FileTitle);
            var ext = picture.Mime switch
            {
                "image/jpeg" => "jpg",
                "image/png" => "png",
                "image/gif" => "gif",
                "image/webp" => "webp",
                _ => "img",
            };
            var file = $"{key}.{ext}";
            await File.WriteAllBytesAsync(Path.Combine(imagesFolder, file), picture.Bytes, ct);
            var sidecar = new JsonObject
            {
                ["file"] = file, ["fileTitle"] = info.Title, ["asked"] = f.FileTitle, ["pageTitle"] = f.PageTitle, ["seenInRevId"] = f.RevId,
                ["thumbUrl"] = info.ThumbUrl.ToString(), ["width"] = info.Width, ["height"] = info.Height, ["bytes"] = info.Bytes,
                ["mime"] = info.Mime, ["licence"] = info.Licence, ["artist"] = info.Artist, ["credit"] = info.Credit, ["filePage"] = info.FilePage,
                ["fetchedAt"] = DateTimeOffset.UtcNow.ToString("O"),
            };
            await File.WriteAllTextAsync(Path.Combine(imagesFolder, key + ".json"), sidecar.ToJsonString(), new UTF8Encoding(false), ct);
            Fetched++;
            FetchedBytes += picture.Bytes.Length;
        }
    }
}
