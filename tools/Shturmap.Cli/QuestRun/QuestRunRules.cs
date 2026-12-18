using System.Text.Json.Nodes;

namespace Shturmap.Cli.QuestRun;

internal static class QuestRunRules
{
    public const int RulesVersion = 1;
    public const int RecordMinCases = 5;
    public const double RecordAgainstShare = 0.8;

    internal static bool Same(JsonNode? a, JsonNode? b) => JsonNode.DeepEquals(a, b);
    private static bool Gives(FactSource? s) => s is { Usable: true, Value: not null };
    private static bool Empty(FactSource? s) => !Gives(s) || s!.Value is JsonArray { Count: 0 };

    public static QuestFact Decide(QuestFact f)
    {
        var v = f.Values;
        // A story chapter's facts have SPT where other quests have tarkov.dev; the rules are the same.
        var spt = v.TarkovDev is null && v.Spt is not null;
        var td = v.TarkovDev ?? v.Spt;
        var wiki = v.Wiki;
        var tdWikiSame = f.Equivalent || !f.Alternatives && Same(td?.Value, wiki?.Value);
        f.Relation = Empty(wiki) && !Empty(td) ? spt ? "only SPT" : "only tarkov.dev"
            : Empty(td) && !Empty(wiki) ? "only the wiki"
            : tdWikiSame || Empty(td) && Empty(wiki) ? "agree" : "differ";
        if (f.Kind == "zone shape")
            f.Relation = v.Game is null ? "only tarkov.dev" : td is null ? "only game files" : f.GameEquivalent ? "agree" : "differ";
        // A judgement still waiting, or answered unsure or none: its own relation, and the last two are open (R5).
        var judgement = v.Judgement?["state"]?.GetValue<string>();
        var judgementOpen = judgement is "unsure" or "none";
        if (judgement is "pending" or "rejected" || judgementOpen)
            f.Relation = "judgement " + judgement;
        // Keep disagreements visible even when a value cannot be used to decide the fact.
        var raw = new[] { td, wiki, v.Game }.Where(s => s?.Value is not null).Select(s => s!.Value).ToList();
        f.Differ = wiki?.Value is not null && !tdWikiSame
            || v.Game?.Value is not null && td?.Value is not null && !f.GameEquivalent && !Same(v.Game.Value, td.Value)
            || v.History is { TarkovDevOut: true } or { WikiOut: true }
            || v.Owner is { } o && raw.Any(n => !Same(n, o.Value)) || f.PagesContradict;
        f.Notes = f.Notes.Where(n => n != "Sources differ" && n != "changed since your answer").ToList();
        if (f.Differ)
            f.Notes.Add("Sources differ");
        if (v.Owner?.Changed == true)
            f.Notes.Add("changed since your answer");

        void Choose(string rule, string by, JsonNode? value)
        {
            f.Rule = rule;
            f.Result = new FactResult(value?.DeepClone(), by);
        }
        // The owner's standing answer is binding even where another source rules it out.
        if (v.Owner is { } owner)
            Choose("R0 owner", "owner", owner.Value);
        else if (v.History is { TarkovDevOut: true, WikiOut: true } || f.PagesContradict || judgementOpen)
            Choose("R5 open", "open", td?.Value);
        else if (v.History is { TarkovDevOut: true })
            Choose("R2 history", "history", Gives(wiki) ? wiki!.Value : null);
        else if (v.History is { WikiOut: true })
            Choose("R2 history", "history", td?.Value);
        else if (Gives(v.Game))
            Choose(f.GameEquivalent ? "R1 agree" : "R2 game files", f.GameEquivalent ? "agree" : "game", f.GameEquivalent ? td?.Value : v.Game!.Value);
        else if (Gives(td) && Gives(wiki) && tdWikiSame)
            Choose("R1 agree", "agree", td!.Value);
        else if (Gives(wiki))
            Choose("R3 wiki", "wiki", wiki!.Value);
        else if (spt)
            Choose("R4 SPT", "spt", td?.Value);
        else
            Choose("R4 tarkov.dev", "tarkov.dev", td?.Value);
        // A wiki value a model read off the wiki's words is inferred: recorded by the model, not the wiki. A place a person
        // confirmed from a wiki map's mark is recorded by the person.
        if (judgement == "answered" && f.Result.By == "wiki")
            f.Result = f.Result with { By = v.Judgement?["type"]?.GetValue<string>() == QuestRunJudge.PlaceJudgement ? "person" : "model" };

        f.Correction = f.Rule == "R5 open" ? "open" : Same(f.Result.Value, td?.Value) ? "none" : "set";
        if (f.MarkOnly && !Same(f.Result.Value, td?.Value))
        {
            f.Correction = "mark only";
            f.Result = new FactResult(td?.Value?.DeepClone(), f.Result.By);
        }
        return f;
    }

    public static string Outcome(QuestFact f) => f.Rule == "R0 owner" ? "owner"
        : f.Rule == "R5 open" ? "open" : f.Correction == "mark only" ? "mark only"
        : f.Result.By == "history" ? "differ → history" : f.Result.By == "game" && f.Differ ? "differ → game files"
        : f.Relation == "differ" ? "differ → wiki" : f.Relation;

    // Convergence needs the source itself to move (a new tarkov.dev record, a new wiki revision); reading the same
    // revision again with a new parser or rules version is not convergence.
    internal static bool Moved(FactSource? before, FactSource? now, string field) =>
        before?.From[field]?.ToJsonString() != now?.From[field]?.ToJsonString();

    public static Dictionary<string, FactTrack> Track(IEnumerable<QuestFact> facts, IReadOnlyDictionary<string, QuestFact>? previous = null)
    {
        var track = new Dictionary<string, FactTrack>(StringComparer.Ordinal);
        foreach (var f in facts)
        {
            var v = f.Values;
            var differs = !f.Equivalent && (f.Alternatives || !Same(v.TarkovDev?.Value, v.Wiki?.Value));
            var h = differs ? v.History : null;
            var g = v.Game;
            var old = previous?.GetValueOrDefault(f.Fact);
            var convergence = old is { Differ: true };
            var record = new FactTrack(
                h is { TarkovDevOut: true, WikiOut: false } ? 1 : 0,
                h is { TarkovDevOut: false, WikiOut: true } ? 1 : 0,
                h is { TarkovDevOut: true, WikiOut: true } ? 1 : 0,
                v.Owner is { } o && Same(o.Value, v.Wiki?.Value) ? 1 : 0,
                v.Owner is { } p && Same(p.Value, v.TarkovDev?.Value) ? 1 : 0,
                g is not null && v.TarkovDev is not null && (f.GameEquivalent || Same(g.Value, v.TarkovDev.Value)) ? 1 : 0,
                g is not null && v.TarkovDev is not null && !f.GameEquivalent && !Same(g.Value, v.TarkovDev.Value) ? 1 : 0,
                g is not null && v.TarkovDev is null ? 1 : 0,
                f.Kind == "zone shape" && g is null && v.TarkovDev is not null ? 1 : 0,
                convergence && Moved(old!.Values.TarkovDev, v.TarkovDev, "fingerprint")
                    && !Same(old.Values.TarkovDev?.Value, v.TarkovDev?.Value) && Same(v.TarkovDev?.Value, old.Result.Value) ? 1 : 0,
                convergence && Moved(old!.Values.Wiki, v.Wiki, "rev")
                    && !Same(old.Values.Wiki?.Value, v.Wiki?.Value) && Same(v.Wiki?.Value, old.Values.TarkovDev?.Value) ? 1 : 0);
            track[f.Kind] = track.GetValueOrDefault(f.Kind, new FactTrack()) + record;
        }
        return track;
    }
}
