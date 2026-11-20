#if DEVTOOLS
using System.Globalization;
using System.Text.RegularExpressions;

namespace Shturmap.App.Dev.Review;

/// <summary>What kind of problem an open fact is (owner, 2026-11-20, option C of the card's focus: a kind per fact row, a
/// line of what to check, and a card of its own for a new quest), in the order the card and the list name them.</summary>
internal enum FactProblem { Disagree, Contradicts, MissingInTarkovDev, MissingOnWiki, NewQuest }

/// <summary>How a part of a value is drawn: plainly, Muted (both sources have it), Amber and underlined (only this source
/// has it), Amber (a single value or number that differs), or struck (the quest's own text rules it out).</summary>
internal enum PartMark { Plain, Shared, Only, Differs, Struck }

internal readonly record struct ValuePart(string Text, PartMark Mark);

/// <summary>Where tarkov.dev's record says otherwise than its own objective text (the wiki-check's "tarkov.dev contradicts
/// itself" note): what (objective count or maps), the record's value, the text's, and whether the text rules the record's
/// value out (a count) or only names more (maps).</summary>
internal sealed record Contradiction(string What, string Record, string Text, bool RulesOut);

/// <summary>
/// The pure parts of the card's focus: the kind of each open fact from its claim (verdict, rule, notes, the missing run's
/// classes), the one line of what to check, and the parts of each side's value marked as only one source has them.
/// </summary>
internal static partial class ReviewFocus
{
    // The wiki-check's verdicts and rules these kinds are read from (tools\Shturmap.Cli\Wiki: WikiCompare, WikiMissing).
    public const string Differ = "differ", TarkovDevSilent = "tarkov.dev silent", WikiSilent = "wiki silent",
        MissingInTarkovDev = "missing in tarkov.dev", MissingOnWiki = "missing on the wiki", StoryChapter = "story chapter";

    public const string WikiIdPrefix = "wiki:";

    /// <summary>The fact kind of a tarkov.dev quest the wiki has no page for.</summary>
    public const string PageKind = "wiki page";

    private const string ContradictsNote = "tarkov.dev contradicts itself";

    /// <summary>A quest only the wiki has (the missing run's "wiki:&lt;page id&gt;").</summary>
    public static bool IsNewQuest(string questId) => questId.StartsWith(WikiIdPrefix, StringComparison.Ordinal);

    /// <summary>A tarkov.dev quest the wiki has no page for.</summary>
    public static bool IsWikiGap(ReviewClaim c) => c.Verdict == MissingOnWiki;

    /// <summary>A story chapter the missing run settled as such: listed, never in the queue.</summary>
    public static bool IsStoryChapter(ReviewClaim c) => c.SettledBy == StoryChapter;

    public static FactProblem KindOf(ReviewClaim c) =>
        IsNewQuest(c.QuestId) || c.Verdict == MissingInTarkovDev ? FactProblem.NewQuest
        : c.Verdict is MissingOnWiki or WikiSilent ? FactProblem.MissingOnWiki
        : c.Notes.Any(n => n.StartsWith(ContradictsNote, StringComparison.Ordinal)) ? FactProblem.Contradicts
        : c.Verdict == TarkovDevSilent ? FactProblem.MissingInTarkovDev
        : FactProblem.Disagree;

    public static string Words(FactProblem p) => p switch
    {
        FactProblem.Disagree => "Sources disagree",
        FactProblem.Contradicts => "tarkov.dev contradicts itself",
        FactProblem.MissingInTarkovDev => "Missing in tarkov.dev",
        FactProblem.MissingOnWiki => "Missing on the wiki",
        _ => "New quest, not in tarkov.dev",
    };

    /// <summary>The list's compact words for a kind.</summary>
    public static string Short(FactProblem p) => p switch
    {
        FactProblem.Disagree => "Disagree",
        FactProblem.Contradicts => "Contradicts",
        FactProblem.MissingInTarkovDev => "Not in tarkov.dev",
        FactProblem.MissingOnWiki => "Not on wiki",
        _ => "New quest",
    };

    /// <summary>The note of a claim that the card draws as its contradiction line, parsed; null without one.</summary>
    public static Contradiction? ContradictionOf(ReviewClaim c)
    {
        foreach (var note in c.Notes)
            if (ContradictionPattern().Match(note) is { Success: true } m)
                return new Contradiction("objective " + m.Groups[1].Value, m.Groups[2].Value, m.Groups[4].Value, m.Groups[3].Value == "says");
        return null;
    }

    [GeneratedRegex(@"^tarkov\.dev contradicts itself: objective (count|maps) (.+), its text (says|names) (.+)$")]
    private static partial Regex ContradictionPattern();

    // The kinds whose values are lists ("A; B; C"), compared part by part.
    private static readonly HashSet<string> ListKinds = ["objective maps", "unlocked by", "leads to", "needed keys"];

    private const string None = "none";

    private static IReadOnlyList<string> Parts(string kind, string value) =>
        value.Length == 0 || value == None ? [] : ListKinds.Contains(kind) ? value.Split("; ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : [value];

    /// <summary>
    /// Each side's value in marked parts: for a list, what both have Muted and what only this side has Amber and
    /// underlined; a single value or number that differs Amber on both sides; tarkov.dev's value that its own text rules
    /// out struck. An empty side is one plain "none".
    /// </summary>
    public static (IReadOnlyList<ValuePart> TarkovDev, IReadOnlyList<ValuePart> Wiki) Marks(ReviewClaim c)
    {
        var td = Parts(c.FactKind, c.TarkovDevValue);
        var wiki = Parts(c.FactKind, c.WikiValue);
        var ruledOut = ContradictionOf(c) is { RulesOut: true } x ? x.Record : null;
        var list = ListKinds.Contains(c.FactKind);
        IReadOnlyList<ValuePart> Side(IReadOnlyList<string> mine, IReadOnlyList<string> other, string raw, bool tarkovDev)
        {
            if (mine.Count == 0)
                return [new(raw.Length == 0 ? None : raw, PartMark.Plain)];
            return mine.Select(p => new ValuePart(p,
                tarkovDev && ruledOut is not null && string.Equals(p, ruledOut, StringComparison.OrdinalIgnoreCase) ? PartMark.Struck
                : other.Contains(p, StringComparer.OrdinalIgnoreCase) ? (list ? PartMark.Shared : PartMark.Plain)
                : list ? PartMark.Only
                : PartMark.Differs)).ToList();
        }
        return (Side(td, wiki, c.TarkovDevValue, true), Side(wiki, td, c.WikiValue, false));
    }

    /// <summary>The one sentence at the card's top: what to look at for the lit fact.</summary>
    public static string CheckLine(ReviewClaim c)
    {
        var (td, wiki) = Marks(c);
        static string Only(IReadOnlyList<ValuePart> parts) => string.Join(", ", parts.Where(p => p.Mark == PartMark.Only).Select(p => p.Text));
        switch (KindOf(c))
        {
            case FactProblem.NewQuest:
                return "Check this: the wiki has this quest and tarkov.dev has no record of it. Confirm what the wiki says, then place its objectives.";
            case FactProblem.MissingOnWiki when c.FactKind == PageKind:
                return "Check this: tarkov.dev has this quest and the wiki has no page for it. If the wiki lacks it, 1 says so.";
            case FactProblem.MissingOnWiki:
                return $"Check this: the wiki gives no {c.FactKind}; tarkov.dev says {c.TarkovDevValue}.";
            case FactProblem.MissingInTarkovDev:
                return $"Check this: tarkov.dev gives no {c.FactKind}; the wiki says {c.WikiValue}.";
            case FactProblem.Contradicts when ContradictionOf(c) is { } x:
                return x.RulesOut
                    ? $"Check this: tarkov.dev's {x.What} is {x.Record}, its own objective text says {x.Text}; the wiki says {c.WikiValue}."
                    : $"Check this: tarkov.dev's objective text names {x.Text}, its {x.What} don't; the wiki says {c.WikiValue}.";
        }
        var (onlyTd, onlyWiki) = (Only(td), Only(wiki));
        if (onlyTd.Length > 0 && onlyWiki.Length > 0)
            return $"Check this: {onlyTd} only in tarkov.dev, {onlyWiki} only on the wiki.";
        if (onlyTd.Length > 0)
            return $"Check this: tarkov.dev also names {onlyTd}; the wiki doesn't.";
        if (onlyWiki.Length > 0)
            return $"Check this: the wiki also names {onlyWiki}; tarkov.dev doesn't.";
        return IsNumber(c.TarkovDevValue) && IsNumber(c.WikiValue)
            ? $"Check this: the numbers differ, tarkov.dev {c.TarkovDevValue}, the wiki {c.WikiValue}."
            : $"Check this: tarkov.dev says {c.TarkovDevValue}, the wiki {c.WikiValue}.";
    }

    private static bool IsNumber(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
}
#endif
