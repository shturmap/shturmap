#if DEVTOOLS
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Shturmap.App.Dev.Review;

/// <summary>A picture of the card as its sidecar lists it: its number and caption from the page, and from the sidecar the
/// CLI wrote, its thumbnail's address on the wiki's image host, its licence, author and file page; null where the
/// sidecar has none (or there is no sidecar).</summary>
internal sealed record ReviewPictureSource(int Number, string FileTitle, string Caption, string? ThumbUrl, string? Licence, string? Author, string? FilePage)
{
    /// <summary>The caption, or the file's name where the page gives none.</summary>
    public string Shown => Caption.Length > 0 ? Caption : FileTitle.StartsWith("File:", StringComparison.Ordinal) ? FileTitle[5..] : FileTitle;

    /// <summary>"licence · author", the parts known; null with neither.</summary>
    public string? Credit => new[] { Licence, Author }.OfType<string>().ToList() is { Count: > 0 } parts ? string.Join(" · ", parts) : null;
}

/// <summary>What the page in the review window's browser view says back: a key pressed inside it, a picture that didn't
/// load, a picture clicked.</summary>
internal sealed record ReviewPictureMessage(string Kind, string? Key, int Number)
{
    public const string KeyKind = "key", FailedKind = "failed", ShowKind = "show";
}

/// <summary>
/// The review window's pictures in a browser view (owner, 2026-11-18; docs/DESIGN.md §3 and §8, *The review window*):
/// the wiki's image host challenges every client that isn't a browser, so the card shows the pictures in WebView2, which
/// loads them as a reader's browser does. The window builds the page itself, in memory, from the sidecars the CLI's
/// wiki-check listed: only the card's pictures, each with its caption, author and licence (untrusted wiki text, escaped),
/// in the app's palette. A Content-Security-Policy lets the page load pictures from the wiki's picture folder alone (and
/// the replay's made-up host in a demo) and run only its own script. These are the pure parts: the pages, the
/// navigation guard's decision and the messages' parser; the view itself is ReviewWindow's.
/// </summary>
internal static class ReviewPictures
{
    /// <summary>The wiki's own pictures on Fandom's image host: the only place the page loads a real picture from.</summary>
    public const string WikiImages = "https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/";

    /// <summary>The replay's made-up host, mapped by the view to the demo's own folder of generated pictures.</summary>
    public const string DemoHost = "review-demo.example";

    public const string DemoImages = "https://" + DemoHost + "/";

    /// <summary>The host that serves Cloudflare's check in frames of its challenge page.</summary>
    public const string ChallengeHost = "challenges.cloudflare.com";

    /// <summary>The keys the page passes back to the window (ReviewWindow.Key's tokens).</summary>
    public static readonly IReadOnlySet<string> Keys = new HashSet<string>(StringComparer.Ordinal)
    {
        "1", "2", "3", "4", "5", "6", "7", "8", "9", "right", "left", "down", "shift-down", "shift-up", "g", "z", "n", "p", "esc",
    };

    /// <summary>The sources a page may load pictures from: the wiki's, and in the replay its made-up host too.</summary>
    public static IReadOnlyList<string> Sources(bool demo) => demo ? [WikiImages, DemoImages] : [WikiImages];

    /// <summary>A card's picture with what its sidecar in the images folder says; a sidecar that is missing or unreadable
    /// leaves the address and credit out.</summary>
    public static ReviewPictureSource Read(WikiPicture p, string imagesFolder)
    {
        var sidecar = Path.Combine(imagesFolder, WikiReadable.KeyOf(p.FileTitle) + ".json");
        try
        {
            if (File.Exists(sidecar) && JsonNode.Parse(File.ReadAllText(sidecar)) is JsonObject o)
            {
                string? Field(string name) => o[name] is JsonValue v && v.TryGetValue<string>(out var t) && t.Length > 0 ? t : null;
                return new ReviewPictureSource(p.Number, p.FileTitle, p.Caption, Field("thumbUrl"), Field("licence"), Field("artist") ?? Field("credit"),
                    Field("filePage"));
            }
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException)
        {
        }
        return new ReviewPictureSource(p.Number, p.FileTitle, p.Caption, null, null, null, null);
    }

    /// <summary>Whether an address lies in one of the sources: https, no user or port of its own, and its normalised
    /// form starting with the source (so "..", a look-alike host or another wiki's folder doesn't pass).</summary>
    public static bool Allowed(string? address, IReadOnlyList<string> sources) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 && uri.IsDefaultPort
        && sources.Any(s => uri.AbsoluteUri.StartsWith(s, StringComparison.Ordinal));

    /// <summary>The page's policy: pictures from the sources only, its own script and style (by nonce) only, nothing else.</summary>
    public static string Csp(IReadOnlyList<string> sources, string nonce) =>
        $"default-src 'none'; img-src {string.Join(' ', sources)}; style-src 'nonce-{nonce}'; script-src 'nonce-{nonce}'; "
        + "base-uri 'none'; form-action 'none'; frame-src 'none'; connect-src 'none'";

    /// <summary>A fresh nonce for a page.</summary>
    public static string Nonce() => Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(18));

    private static string E(string? text) => WebUtility.HtmlEncode(text ?? "");

    /// <summary>The strip: every picture of the card in a row that scrolls sideways, numbered, its caption and credit under
    /// it. A picture without an address in the sources is left out and the page says why.</summary>
    public static string Strip(IReadOnlyList<ReviewPictureSource> pictures, IReadOnlyList<string> sources, string nonce)
    {
        var body = new StringBuilder("<div class=\"strip\">");
        foreach (var p in pictures)
        {
            var allowed = Allowed(p.ThumbUrl, sources);
            body.Append(CultureInfo.InvariantCulture, $"<figure data-n=\"{p.Number}\"><div class=\"frame\">");
            if (allowed)
                body.Append(CultureInfo.InvariantCulture, $"<img data-n=\"{p.Number}\" src=\"{E(p.ThumbUrl)}\" alt=\"\">");
            else
                body.Append("<p class=\"why\">").Append(p.ThumbUrl is null
                    ? "Not listed: run the wiki-check for this trader."
                    : "Left out: its address isn't in the wiki's picture folder.").Append("</p>");
            body.Append(CultureInfo.InvariantCulture, $"<span class=\"n\">{p.Number}</span></div>");
            body.Append("<figcaption><span class=\"cap\">").Append(E(p.Shown)).Append("</span>");
            if (p.Credit is { } credit)
                body.Append("<span class=\"credit\">").Append(E(credit)).Append("</span>");
            body.Append("</figcaption></figure>");
        }
        body.Append("</div>");
        return Page(body.ToString(), sources, nonce, large: false);
    }

    /// <summary>One picture large (P): the picture alone, as big as the view; the window's foot says what it is.</summary>
    public static string Large(ReviewPictureSource p, IReadOnlyList<string> sources, string nonce)
    {
        var body = Allowed(p.ThumbUrl, sources)
            ? $"<figure class=\"large\" data-n=\"{p.Number}\"><img data-n=\"{p.Number}\" src=\"{E(p.ThumbUrl)}\" alt=\"\"></figure>"
            : $"<p class=\"why large\">{(p.ThumbUrl is null ? "Not listed: run the wiki-check for this trader." : "Left out: its address isn't in the wiki's picture folder.")}</p>";
        return Page(body, sources, nonce, large: true);
    }

    // The app's palette and type (docs/DESIGN.md §4): the card's raised ground, ink and muted text, the amber number,
    // Bahnschrift semi-condensed.
    private const string Style = """
        html,body{margin:0;padding:0;background:#1E1F1B;color:#D9D5C4;font-family:Bahnschrift,'Segoe UI',sans-serif;font-size:12px;overflow:hidden;height:100%}
        .strip{display:flex;gap:10px;overflow-x:auto;overflow-y:hidden;height:100%;align-items:flex-start;padding:0 0 4px 0;box-sizing:border-box}
        figure{margin:0;width:168px;flex:0 0 168px;cursor:pointer}
        .frame{position:relative;height:104px;background:#1A1B18;border:1px solid #2A2B27;display:flex;align-items:center;justify-content:center;overflow:hidden}
        .frame img{max-width:100%;max-height:100%;object-fit:contain}
        .n{position:absolute;left:0;top:0;background:#141512;color:#C9AD62;font-weight:600;font-size:11px;padding:0 5px 1px 5px}
        figcaption{margin-top:3px;display:flex;flex-direction:column;gap:2px}
        .cap{color:#D9D5C4;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden}
        .credit{color:#8A8778;font-size:11px;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden}
        .why{color:#8A8778;margin:0 8px;font-size:11.5px;text-align:center}
        .failed .frame img{display:none}
        body.big{background:#0B0C0B}
        figure.large{width:100%;height:100%;display:flex;align-items:center;justify-content:center;cursor:default}
        figure.large img{max-width:calc(100% - 48px);max-height:calc(100% - 28px);object-fit:contain}
        p.why.large{display:flex;height:100%;align-items:center;justify-content:center;font-size:13px}
        """;

    // The page's own script: a picture that fails to load says so (the window then lets Cloudflare's check run), a click
    // on a picture shows it large, and the window's keys are passed back while the view has the focus.
    private const string Script = """
        (function(){
          var post=function(m){if(window.chrome&&chrome.webview){chrome.webview.postMessage(m);}};
          document.querySelectorAll('img[data-n]').forEach(function(img){
            var n=+img.getAttribute('data-n');
            var fail=function(){var f=img.closest('figure');if(f){f.classList.add('failed');}post({failed:n});};
            img.addEventListener('error',fail);
            if(img.complete&&img.naturalWidth===0){fail();}
          });
          document.querySelectorAll('.strip figure[data-n]').forEach(function(f){
            f.addEventListener('click',function(){post({show:+f.getAttribute('data-n')});});
          });
          document.addEventListener('keydown',function(e){
            if(e.ctrlKey||e.altKey||e.metaKey){return;}
            var k=e.key,t=null;
            if(k.length===1&&k>='1'&&k<='9'){t=k;}
            else if(k==='ArrowRight'){t='right';}
            else if(k==='ArrowLeft'){t='left';}
            else if(k==='ArrowDown'){t=e.shiftKey?'shift-down':'down';}
            else if(k==='ArrowUp'&&e.shiftKey){t='shift-up';}
            else if(k==='Escape'){t='esc';}
            else if('gGzZnNpP'.indexOf(k)>=0){t=k.toLowerCase();}
            if(t){e.preventDefault();post({key:t});}
          });
        })();
        """;

    private static string Page(string body, IReadOnlyList<string> sources, string nonce, bool large) =>
        "<!DOCTYPE html><html><head><meta charset=\"utf-8\">"
        + $"<meta http-equiv=\"Content-Security-Policy\" content=\"{E(Csp(sources, nonce))}\">"
        + "<meta name=\"referrer\" content=\"no-referrer\">"
        + $"<style nonce=\"{E(nonce)}\">{Style}</style></head>"
        + $"<body{(large ? " class=\"big\"" : "")}>{body}<script nonce=\"{E(nonce)}\">{Script}</script></body></html>";

    /// <summary>
    /// The navigation guard's decision. Top level: the window's own page while it is navigating to it (NavigateToString:
    /// a data: or about:blank address), and during Cloudflare's check the picture's thumbnail (its scheme, host and path;
    /// the check may add a query). Frames only during the check: Cloudflare's challenge host, or the image host's own
    /// /cdn-cgi/ path. Anything else is cancelled.
    /// </summary>
    public static bool MayNavigate(string? address, bool ownPagePending, string? checking, bool frame)
    {
        if (address is null)
            return false;
        if (!frame && ownPagePending && (address == "about:blank" || address.StartsWith("data:text/html", StringComparison.OrdinalIgnoreCase)))
            return true;
        if (checking is null || !Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length > 0
            || !uri.IsDefaultPort || !Uri.TryCreate(checking, UriKind.Absolute, out var check))
            return false;
        if (!frame)
            return uri.IdnHost == check.IdnHost && uri.AbsolutePath == check.AbsolutePath;
        return uri.IdnHost == ChallengeHost
               || (uri.IdnHost == check.IdnHost && uri.AbsolutePath.StartsWith("/cdn-cgi/", StringComparison.Ordinal));
    }

    /// <summary>A message from the page, of exactly one of the shapes it sends — {"key":"g"} with a known key,
    /// {"failed":n} or {"show":n} with a picture's number of the card — or null.</summary>
    public static ReviewPictureMessage? Message(string? json, int pictures)
    {
        try
        {
            if (json is null || JsonNode.Parse(json) is not JsonObject { Count: 1 } o)
                return null;
            var (name, value) = o.First();
            if (value is not JsonValue v)
                return null;
            switch (name)
            {
                case ReviewPictureMessage.KeyKind:
                    return v.GetValueKind() == JsonValueKind.String && v.GetValue<string>() is { } key && Keys.Contains(key)
                        ? new ReviewPictureMessage(name, key, 0)
                        : null;
                case ReviewPictureMessage.FailedKind or ReviewPictureMessage.ShowKind:
                    return v.GetValueKind() == JsonValueKind.Number && v.TryGetValue<int>(out var n) && n >= 1 && n <= pictures
                        ? new ReviewPictureMessage(name, null, n)
                        : null;
                default:
                    return null;
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}
#endif
