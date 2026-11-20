namespace Shturmap.Cli.Wiki;

/// <summary>
/// The other direction of the wiki-check: the wiki's quest pages (Category:Quests, its subcategories, and
/// Category:Story chapters) that no tarkov.dev quest points to, sorted into classes, and the tarkov.dev quests the wiki
/// has no page for. A quest page tarkov.dev lacks gets a claim per fact the wiki gives, with tarkov.dev's side empty,
/// under an id of the wiki's page ("wiki:&lt;page id&gt;") that cannot be a tarkov.dev id.
/// </summary>
internal static class WikiMissing
{
    public const string QuestsCategory = "Category:Quests", StoryCategory = "Category:Story chapters";

    /// <summary>The folder under the data folder's wiki-check that holds this run.</summary>
    public const string Folder = "missing";

    public const string Covered = "in tarkov.dev", MissingInTarkovDev = "missing in tarkov.dev", StoryChapter = "story chapter",
        Historical = "historical", Event = "event", Arena = "Arena", NotAQuest = "not a quest", MissingOnWiki = "missing on the wiki";

    public const string TraderKind = "trader", StoryKind = "story chapter", PageKind = "wiki page";
    public const string ByStoryChapter = "story chapter";

    /// <summary>The id a quest only the wiki has gets: never a tarkov.dev id (those are 24 hex digits).</summary>
    public static string QuestId(long pageId) => $"wiki:{pageId}";

    /// <summary>A page's class: a story chapter (in Category:Story chapters, but not the category's own overview
    /// page); else not a quest without the quest infobox (lists, overviews); else historical (marked {{Historical
    /// content}}: removed from the game); else an event's quest (marked {{Event content}}); else a quest of Escape from
    /// Tarkov Arena, another game (its lead links that game's page); else a missing quest where the infobox's "given
    /// by" names a trader; else not a quest.</summary>
    public static string Classify(string title, string? source, bool inStoryChapters, IEnumerable<string> traders)
    {
        if (inStoryChapters && !string.Equals(StoryCategory, "Category:" + title, StringComparison.OrdinalIgnoreCase))
            return StoryChapter;
        if (source is null || WikiText.Infobox(source, "Infobox quest") is null)
            return NotAQuest;
        var page = WikiText.Read(source);
        if (page.Historical)
            return Historical;
        if (source.Contains("{{Event content", StringComparison.OrdinalIgnoreCase))
            return Event;
        if (WikiText.Links(Lead(source)).Any(l => l.Target.Equals(ArenaGame, StringComparison.OrdinalIgnoreCase)))
            return Arena;
        return GivenBy(page, traders) is null ? NotAQuest : MissingInTarkovDev;
    }

    /// <summary>The wiki's page of the other game, which its quest pages' lead sentence names.</summary>
    public const string ArenaGame = "Escape from Tarkov Arena";

    // The words after the quest infobox, up to the first heading: the page's lead sentence.
    private static string Lead(string source)
    {
        var start = source.IndexOf("{{Infobox quest", StringComparison.OrdinalIgnoreCase);
        var depth = 0;
        var end = start;
        for (; end >= 0 && end < source.Length - 1; end++)
        {
            if (source[end] == '{' && source[end + 1] == '{') { depth++; end++; }
            else if (source[end] == '}' && source[end + 1] == '}' && --depth == 0) { end += 2; break; }
        }
        if (end < 0 || end >= source.Length)
            return "";
        var heading = source.IndexOf("\n==", end, StringComparison.Ordinal);
        return heading < 0 ? source[end..] : source[end..heading];
    }

    /// <summary>The trader the infobox's "given by" names (a link or the plain name), as tarkov.dev spells it; null
    /// without a quest infobox or a trader there.</summary>
    public static string? GivenBy(WikiQuestPage page, IEnumerable<string> traders)
    {
        if (page.Infobox.GetValueOrDefault("given by") is not { } given)
            return null;
        var named = WikiText.Links(given).Select(l => l.Target).Append(WikiText.StripMarkup(given)).ToList();
        return traders.FirstOrDefault(t => named.Any(n => string.Equals(n.Trim(), t, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>The members no tarkov.dev quest points to: neither its wikiLink's page (by page id, after the wiki's
    /// redirects) nor its title or name (with the " (quest)" fallback). Subcategories are left out.</summary>
    public static List<WikiMember> Unmatched(IEnumerable<WikiMember> members, IReadOnlySet<long> coveredPageIds, Catalogue cat) =>
        members.Where(m => !m.Subcategory && !coveredPageIds.Contains(m.PageId) && cat.QuestByTitle(m.Title) is null)
            .DistinctBy(m => m.PageId).ToList();

    /// <summary>One claim per fact a page of a quest tarkov.dev lacks gives: the trader, level, loyalty level, LL
    /// quests, previous, leads to, objective maps, hand-over items and counts, keys, Kappa. tarkov.dev's side is empty
    /// and every claim open.</summary>
    public static List<Claim> MissingClaims(long pageId, string title, WikiQuestPage page, Catalogue cat, string trader)
    {
        var claims = new List<Claim>();
        void Add(string kind, string wiki) =>
            claims.Add(new Claim(QuestId(pageId), title, kind, "", wiki, MissingInTarkovDev, WikiCompare.Open, ["tarkov.dev has no quest for this wiki page"]));
        static string Join(IEnumerable<string> values) => string.Join("; ", values.Distinct());

        Add(TraderKind, trader);
        if (page.MinLevel is { } level)
            Add(WikiCompare.MinLevel, level.ToString());
        if (page.LoyaltyLevel is { } ll)
            Add(WikiCompare.Loyalty, ll.ToString());
        if (page.LoyaltyQuests is { } llq)
            Add(WikiCompare.LoyaltyQuests, llq.ToString());
        var previous = page.Previous.Where(p => !string.Equals(p.Title, title, StringComparison.OrdinalIgnoreCase)).ToList();
        if (previous.Count > 0)
            Add(WikiCompare.UnlockedBy, Join(previous.Select(p => $"{p.Title} ({p.State})")));
        if (page.LeadsTo.Count > 0)
            Add(WikiCompare.LeadsTo, Join(page.LeadsTo));
        var maps = page.Location.Concat(page.Objectives.SelectMany(o => o.Links).Select(l => l.Target)).Where(cat.IsMap)
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToList();
        if (maps.Count > 0)
            Add(WikiCompare.Maps, Join(maps));

        // Hand-overs: the items table's rows, else the objectives' "Hand over" lines that link an item.
        var rows = page.Items.Where(WikiCompare.IsHandOver).ToList();
        if (rows.Count > 0)
            foreach (var r in rows)
            {
                Add(WikiCompare.HandOverItem, string.Join(" or ", r.Items.Select(l => l.Target).Distinct()));
                if (r.Amount is { } n)
                    Add(WikiCompare.HandOverCount, n.ToString());
            }
        else
            foreach (var line in page.Objectives.Where(WikiCompare.HandOverLine).Where(l => l.Links.Count > 0))
            {
                Add(WikiCompare.HandOverItem, string.Join(" or ", line.Links.Select(l => l.Target).Distinct()));
                if (WikiCompare.NumberOutsideLinks(line) is { } n)
                    Add(WikiCompare.HandOverCount, n.ToString());
            }

        // Keys: what the items table and the objectives link that is a key, without what is handed over.
        var handedOver = rows.SelectMany(r => r.Items).Concat(page.Objectives.Where(WikiCompare.HandOverLine).SelectMany(o => o.Links))
            .Select(l => l.Target).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var keys = page.Items.SelectMany(r => r.Items).Concat(page.Objectives.SelectMany(o => o.Links)).Select(l => l.Target)
            .Where(t => !handedOver.Contains(t))
            .Where(t => t.EndsWith(" key", StringComparison.OrdinalIgnoreCase) || t.EndsWith(" keycard", StringComparison.OrdinalIgnoreCase)
                        || cat.ResolveItem(t).Any(id => cat.Items.TryGetValue(id, out var i) && i.IsKey))
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToList();
        if (keys.Count > 0)
            Add(WikiCompare.Keys, Join(keys));
        if (page.Kappa is { } kappa)
            Add(WikiCompare.Kappa, kappa ? "yes" : "no");
        return claims;
    }

    /// <summary>A story chapter's one claim: held back by tarkov.dev, with its objectives where the page lists them.
    /// Not open: tarkov.dev leaves the story chapters out on purpose.</summary>
    public static Claim StoryClaim(long pageId, string title, string source)
    {
        var objectives = WikiText.Section(source, "Objectives") is { } s ? WikiText.ObjectiveLines(s).Count(l => l.Depth == 1) : (int?)null;
        return new Claim(QuestId(pageId), title, StoryKind, "", objectives is { } n ? $"story chapter, held back by tarkov.dev; {n} objectives" : "story chapter, held back by tarkov.dev",
            MissingInTarkovDev, ByStoryChapter, []);
    }

    /// <summary>A tarkov.dev quest the wiki has no page for: its wikiLink is missing, or names no page.</summary>
    public static Claim WikiGap(TdQuest q) =>
        new(q.Id, q.Name, PageKind, q.WikiTitle ?? "no wikiLink", "none", MissingOnWiki, WikiCompare.Open,
            [q.WikiTitle is null ? "tarkov.dev: no wikiLink" : "wiki: no page of this title"]);

    /// <summary>Since when each quest of the run before was seen missing from tarkov.dev ("missingSince" of its lines in
    /// claims.jsonl), by quest id; lines without it, or that aren't claims, are passed over.</summary>
    public static Dictionary<string, string> SinceOf(IEnumerable<string> previousLines)
    {
        var since = new Dictionary<string, string>();
        foreach (var line in previousLines)
        {
            try
            {
                if (System.Text.Json.Nodes.JsonNode.Parse(line) is System.Text.Json.Nodes.JsonObject o && o["questId"]?.GetValue<string>() is { } id
                    && o["missingSince"]?.GetValue<string>() is { } at)
                    since.TryAdd(id, at);
            }
            catch (System.Text.Json.JsonException)
            {
                // Not a claim's line: nothing to carry.
            }
        }
        return since;
    }

    /// <summary>summary.txt's count lines, a class per line in a fixed order.</summary>
    public static List<string> CountLines(IReadOnlyDictionary<string, int> counts) =>
        new[] { Covered, MissingInTarkovDev, StoryChapter, Historical, Event, Arena, NotAQuest, MissingOnWiki }
            .Select(c => $"  {c,-22} {counts.GetValueOrDefault(c),4}").ToList();
}
