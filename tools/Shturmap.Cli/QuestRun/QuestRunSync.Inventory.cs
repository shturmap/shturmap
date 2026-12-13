using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.Wiki;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Cli.QuestRun;

internal static partial class QuestRunSync
{
    internal static (List<SyncQuest> Quests, List<SyncExcluded> Excluded) Inventory(QuestRunManifest manifest, IReadOnlyList<QuestFact> facts)
    {
        var quests = new List<SyncQuest>();
        var tdQuests = new List<TdQuest>();
        var traders = new Dictionary<string, string>();
        var inputs = manifest.Items.Where(i => i.Source == "tarkov.dev" && !i.Key.Contains("/task:")).ToDictionary(i => i.Key);
        JsonNode? Data(string key) => inputs.TryGetValue(key, out var item) ? JsonNode.Parse(QuestRunFacts.ReadSource(item)) : null;
        foreach (var mode in new[] { "pve", "regular", "pvp-season" })
        {
            var texts = QuestRunFacts.Texts(Data(mode + "/tasks_en"));
            var traderTexts = QuestRunFacts.Texts(Data(mode + "/traders_en"));
            foreach (var t in QuestRunFacts.Entries(Data(mode + "/traders")?["data"]?["traders"]))
                traders[t["id"]!.GetValue<string>()] = JsonTranslator.Text(t["name"]?.GetValue<string>() ?? t["id"]!.GetValue<string>(), traderTexts);
            foreach (var task in QuestRunFacts.Entries(Data(mode + "/tasks")?["data"]?["tasks"]))
            {
                var q = TdQuest.FromJson(task, JsonTranslator.Text(task["name"]?.GetValue<string>() ?? task["id"]!.GetValue<string>(), texts));
                tdQuests.Add(q);
                quests.Add(new SyncQuest(q.Id, q.Name, traders.GetValueOrDefault(q.TraderId ?? "", ""), mode == "pve" ? "Pve" : mode == "regular" ? "Pvp" : "Seasonal",
                    q.Requires.Select(r => new QuestRequirement(r.QuestId, r.Status)).ToList(),
                    q.Name.Equals("Prestige", StringComparison.OrdinalIgnoreCase) || q.Name.StartsWith("Prestige ", StringComparison.OrdinalIgnoreCase)));
            }
        }
        var excluded = new List<SyncExcluded>();
        var cat = new Catalogue(tdQuests.DistinctBy(q => q.Id).ToList(), [], new Dictionary<string, string>(), traders);
        var revisions = manifest.WikiIndex?.Revisions ?? [];
        var covered = revisions.Where(r => tdQuests.Any(q => string.Equals(q.WikiTitle, r.Asked, StringComparison.OrdinalIgnoreCase)
                || string.Equals(q.WikiTitle, r.Title, StringComparison.OrdinalIgnoreCase))).Select(r => r.PageId).ToHashSet();
        var story = manifest.WikiIndex?.Categories.FirstOrDefault(c => c.Title == WikiMissing.StoryCategory)?.Members
            .Where(m => !m.Subcategory).Select(m => m.PageId).ToHashSet() ?? [];
        var pages = manifest.Items.Where(i => i.Source == "wiki" && i.Key.StartsWith("page:", StringComparison.Ordinal))
            .ToDictionary(i => i.Key);
        var members = manifest.WikiIndex?.Categories.SelectMany(c => c.Members).ToList() ?? [];
        foreach (var member in members.Where(m => !m.Subcategory).DistinctBy(m => m.PageId))
        {
            if (story.Contains(member.PageId) && !string.Equals("Category:" + member.Title, WikiMissing.StoryCategory, StringComparison.OrdinalIgnoreCase))
            {
                excluded.Add(new SyncExcluded(WikiMissing.QuestId(member.PageId), member.Title, "", "story chapter: no chapter-state events"));
                continue;
            }
            // Existing game ids and resolved wiki redirects count as links. Never guess an id from a notification.
            if (covered.Contains(member.PageId) || cat.QuestByTitle(member.Title) is not null
                || facts.Any(f => f.Quest.Length == 24 && f.Quest.All(Uri.IsHexDigit)
                    && string.Equals(f.QuestName, member.Title, StringComparison.OrdinalIgnoreCase)))
                continue;
            var source = pages.TryGetValue("page:" + member.PageId, out var item)
                ? JsonSerializer.Deserialize<WikiPageSource>(QuestRunFacts.ReadSource(item))?.Content : null;
            if (WikiMissing.Classify(member.Title, source, false, traders.Values) != WikiMissing.MissingInTarkovDev)
                continue;
            var trader = WikiMissing.GivenBy(WikiText.Read(source!), traders.Values) ?? "";
            excluded.Add(new SyncExcluded(WikiMissing.QuestId(member.PageId), member.Title, trader, "wiki-only quest: no linked game id"));
        }
        return (quests, excluded);
    }
}
