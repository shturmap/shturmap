using System.Text.Json.Nodes;
using Shturmap.Cli.Wiki;

namespace Shturmap.Cli.QuestRun;

internal sealed record FactSource(JsonNode? Value, JsonObject From)
{
    public bool Usable { get; init; } = true;
    public string? Display { get; init; }
    public List<string> Notes { get; init; } = [];
    public IReadOnlyList<WikiNeed> Needs { get; init; } = [];
}

internal sealed record FactHistory(bool TarkovDevOut, bool WikiOut, IReadOnlyList<string> Basis, string? ObservedUnder = "unknown")
{
    public string Says => TarkovDevOut && WikiOut ? "rules out both" : TarkovDevOut ? "rules out tarkov.dev" : "rules out the wiki";
}

internal sealed record FactOwner(JsonNode? Value, bool Pinned, bool Changed);
internal sealed record FactResult(JsonNode? Value, string By);
internal sealed record FactPrevious(string Rule, FactResult Result, int Run);

internal sealed class FactValues
{
    public FactSource? TarkovDev { get; set; }
    /// <summary>SPT's quest templates, in tarkov.dev's place for the story chapters, which tarkov.dev leaves out.</summary>
    public FactSource? Spt { get; set; }
    public FactSource? Wiki { get; set; }
    public List<FactSource> WikiConflicts { get; set; } = [];
    public FactHistory? History { get; set; }
    public FactSource? Game { get; set; }
    public FactOwner? Owner { get; set; }
    public JsonNode? Judgement { get; set; }
    /// <summary>A wiki map picture's mark: where it is and what it is near (<see cref="QuestRunMaps"/>).</summary>
    public JsonObject? Mark { get; set; }
}

internal sealed class QuestFact
{
    public string Fact { get; init; } = "";
    public string Quest { get; init; } = "";
    public string QuestName { get; init; } = "";
    public string Trader { get; init; } = "";
    public List<string> Modes { get; set; } = [];
    public string Kind { get; init; } = "";
    public string? Target { get; init; }
    public FactValues Values { get; init; } = new();
    public string Relation { get; set; } = "";
    public bool Differ { get; set; }
    public string Rule { get; set; } = "";
    public FactResult Result { get; set; } = new(null, "tarkov.dev");
    public string Correction { get; set; } = "none";
    public List<string> Notes { get; set; } = [];
    public string Inputs { get; set; } = "";
    public int Run { get; set; }
    public int Since { get; set; }
    public FactPrevious? Previous { get; set; }
    // Extraction metadata is retained so S6 can carry values without parsing the page again.
    public string Extraction { get; init; } = "";
    public List<string> Dependencies { get; init; } = [];
    public bool GameEquivalent { get; init; }
    public bool Equivalent { get; init; }
    public bool Alternatives { get; init; }
    public bool MarkOnly { get; set; }
    public bool PagesContradict { get; set; }
    public int FactIndex { get; init; }
}

internal sealed record FactTrack(int HistoryWiki = 0, int HistoryTarkovDev = 0, int HistoryNeither = 0,
    int OwnerWiki = 0, int OwnerTarkovDev = 0, int GameSame = 0, int GameDiffer = 0,
    int GameOnly = 0, int TarkovDevOnly = 0, int TarkovDevConverged = 0, int WikiConverged = 0)
{
    public bool AgainstWikiOrder => HistoryWiki + HistoryTarkovDev >= QuestRunRules.RecordMinCases
        && (double)HistoryTarkovDev / (HistoryWiki + HistoryTarkovDev) >= QuestRunRules.RecordAgainstShare;

    public static FactTrack operator +(FactTrack a, FactTrack b) => new(
        a.HistoryWiki + b.HistoryWiki, a.HistoryTarkovDev + b.HistoryTarkovDev, a.HistoryNeither + b.HistoryNeither,
        a.OwnerWiki + b.OwnerWiki, a.OwnerTarkovDev + b.OwnerTarkovDev, a.GameSame + b.GameSame,
        a.GameDiffer + b.GameDiffer, a.GameOnly + b.GameOnly, a.TarkovDevOnly + b.TarkovDevOnly,
        a.TarkovDevConverged + b.TarkovDevConverged, a.WikiConverged + b.WikiConverged);
}
