using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.Wiki;

namespace Shturmap.Cli.QuestRun;

internal static class QuestRunOwner
{
    public static List<JsonObject> Read(QuestRunManifest manifest)
    {
        // Match the review window's append/undo actions, including a grouped answer.
        var actions = new List<List<JsonObject>>();
        foreach (var item in manifest.Items.Where(i => i.Source == "owner").OrderBy(i => i.Key == "review answers" ? 0 : 1))
        {
            foreach (var line in File.ReadLines(item.Path).Where(l => l.Length > 0))
            {
                if (JsonNode.Parse(line) is not JsonObject answer || answer["place"] is not null)
                    continue;
                if (answer["answer"]?.GetValue<string>() == "undo")
                {
                    if (actions.Count > 0)
                        actions.RemoveAt(actions.Count - 1);
                    continue;
                }
                if (answer["group"]?["key"] is { } group && actions.Count > 0
                    && JsonNode.DeepEquals(actions[^1][0]["group"]?["key"], group)
                    && JsonNode.DeepEquals(actions[^1][0]["answeredAt"], answer["answeredAt"]))
                    actions[^1].Add(answer);
                else
                    actions.Add([answer]);
            }
        }
        return actions.SelectMany(a => a).ToList();
    }

    public static void Apply(QuestFact f, IReadOnlyList<JsonObject> answers, QuestFact? previous, Catalogue cat)
    {
        var answer = answers.LastOrDefault(a => a["fact"]?.GetValue<string>() == f.Fact
            || a["questId"]?.GetValue<string>() == f.Quest && a["factKind"]?.GetValue<string>() == f.Kind
                && (a["target"] is not null ? a["target"]!.GetValue<string>() == f.Target : (a["factIndex"]?.GetValue<int>() ?? 0) == f.FactIndex));
        if (answer is null)
            return;
        var choice = answer["answer"]?.GetValue<string>();
        if (choice is "skip" or "undo")
            return;
        var pinned = answer["pinned"]?.GetValue<bool>() ?? false;
        var native = answer["fact"] is not null;
        JsonNode? value;
        var changed = false;
        if (native)
        {
            value = answer["value"]?.DeepClone();
            var pair = answer["against"];
            changed = pair is not null && (!JsonNode.DeepEquals(pair["tarkovDev"], f.Values.TarkovDev?.Value)
                || !JsonNode.DeepEquals(pair["wiki"], f.Values.Wiki?.Value));
        }
        else
        {
            if (choice is not ("wiki" or "tarkovDev" or "fixed"))
                return;
            var text = (choice == "fixed" ? answer["value"] : answer[choice == "wiki" ? "wikiValue" : "tarkovDevValue"])?.GetValue<string>() ?? "";
            changed = answer["tarkovDevValue"]?.GetValue<string>() != Text(f.Values.TarkovDev)
                || answer["wikiValue"]?.GetValue<string>() != Text(f.Values.Wiki);
            var sources = new[] { f.Values.TarkovDev, f.Values.Wiki, f.Values.Game, previous?.Values.TarkovDev, previous?.Values.Wiki, previous?.Values.Game };
            var known = sources.FirstOrDefault(s => s is not null && Text(s) == text);
            value = known is not null ? known.Value?.DeepClone() : ParseValue(f.Kind, text, cat);
        }
        // A moved pair retires an unpinned answer once the two sources agree.
        if (!pinned && changed && f.Values.TarkovDev?.Value is not null && f.Values.Wiki is { Usable: true, Value: not null }
            && JsonNode.DeepEquals(f.Values.TarkovDev.Value, f.Values.Wiki.Value))
        {
            f.Notes.Add("owner answer retired: sources now agree");
            return;
        }
        f.Values.Owner = new FactOwner(value, pinned, changed);
    }

    private static string Text(FactSource? source) => source?.Display ?? source?.Value?.ToJsonString() ?? "";

    private static JsonNode? ParseValue(string kind, string text, Catalogue cat)
    {
        if (text is "" or "none" or "none (global variable only)")
            return null;
        if (kind == "zone shape")
            return JsonNode.Parse(text);
        if (text is "yes" or "no")
            return JsonValue.Create(text == "yes");
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
            return JsonValue.Create(number);
        if (kind == WikiCompare.LoyaltyQuests && int.TryParse(text.Split(' ')[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
            return JsonValue.Create(number);
        var values = new List<JsonNode>();
        foreach (var part in Regex.Split(text, @";\s*|\s+or\s+"))
        {
            if (kind == WikiCompare.UnlockedBy && Regex.Match(part, @"^(.*?) \((completed|started|failed)\)$") is { Success: true } req)
                values.Add(new JsonArray(cat.QuestByTitle(req.Groups[1].Value) is { } id ? cat.Canonical(id) : "wiki:" + req.Groups[1].Value, req.Groups[2].Value));
            else if (kind == WikiCompare.LeadsTo)
                values.Add(JsonValue.Create(cat.QuestByTitle(part) is { } id ? cat.Canonical(id) : "wiki:" + part)!);
            else if (kind == WikiCompare.Maps)
                values.Add(JsonValue.Create(cat.MapTitles.OrderBy(m => m.Key, StringComparer.Ordinal).FirstOrDefault(m => m.Value == part).Key ?? "wiki:" + part)!);
            else
                values.Add(JsonValue.Create(cat.ResolveItem(part).FirstOrDefault() ?? "wiki:" + part)!);
        }
        return new JsonArray([.. values.OrderBy(v => v.ToJsonString(), StringComparer.Ordinal)]);
    }
}
