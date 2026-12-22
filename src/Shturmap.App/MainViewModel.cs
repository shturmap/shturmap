using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Shturmap.Core.Quests;

namespace Shturmap.App;

/// <param name="Needs">Keys or items this objective needs, or empty.</param>
/// <param name="ObjectiveId">The objective, for linked highlighting: its line marks it within its quest.</param>
/// <param name="KeyId">The key the gold "Key: …" line stands for, when it names exactly one: the line is that key.</param>
/// <param name="Handover">What the line gets goes to the trader after the raid ("Hand over ×3 to Therapist"), or empty.</param>
/// <param name="HandoverCount">How many go, 0 without a hand-over.</param>
/// <param name="ItemId">The item the line is about, pictured before a hand-over's mark.</param>
public sealed record ObjectiveItem(string QuestId, string Text, string Quest, string Distance, string Direction, bool Done, ObjectiveKind Kind, string Needs,
    string? TraderId = null, string? TraderName = null, string? ObjectiveId = null, string? KeyId = null, string Handover = "",
    int HandoverCount = 0, string? ItemId = null)
{
    /// <summary>The hand-over mark before the distance (the item's cell, its count, an arrow, the trader); the tooltip
    /// says it in words.</summary>
    public Visibility HandoverVisibility => Handover.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ItemVisibility => ItemId is not null ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The item whose icon pictures <see cref="ItemId"/>: a gun's default preset, else the item itself
    /// (Data.TarkovDev.ItemSources.PictureId).</summary>
    public string? PictureId { get; init; } = ItemId;

    public string HandoverTip => Handover.Length > 0 ? AppTexts.HandoverAfterRaid(handover: Handover) : "";

    // An objective ticked as done needs nothing any more.
    public Visibility NeedsVisibility => Needs.Length > 0 && !Done ? Visibility.Visible : Visibility.Collapsed;

    // Without a position there is no distance and no direction; an empty line would still take its height.
    public Visibility DistanceVisibility => Distance.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility DirectionVisibility => Direction.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The tag under the distance, in capitals, by its parts (the direction, the height): given less room they
    /// stand one under the other (Controls.TagLines, Rules.LineRoom).</summary>
    public IReadOnlyList<string> TagParts => Caps.Of(Direction).Split(" · ");

    /// <summary>Muted for what is done at a trader after the raid, and for what the player ticked as done: nothing to
    /// do about either here.</summary>
    public Microsoft.UI.Xaml.Media.Brush TextBrush =>
        (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[QuestTaxonomy.InRaid(Kind) && !Done ? "InkBrush" : "MutedBrush"];
}

/// <param name="Id">The map marker's id, for linked highlighting.</param>
/// <param name="Needs">What it takes to leave ("Pay 5,000 ₽", "Red Rebel ice pick and paracord, no armored rig"), or empty.</param>
/// <param name="Marker">What kind of way out it is on the map: its colour here is its symbol's there.</param>
public sealed record ExtractItem(string Id, string Name, string Kind, string Distance, string Direction, string Needs = "", string? NeedItemId = null,
    Shturmap.Map.MarkerKind Marker = Shturmap.Map.MarkerKind.ExtractPmc)
{
    /// <summary>Whether the game's own list names it this raid, once a screenshot showed that list (owner, 2026-10-05).</summary>
    public Shturmap.Session.ExitState State { get; init; }

    /// <summary>The list can be read from a screenshot: the setting is ticked and Windows has text recognition.</summary>
    public bool ListReadable { get; init; }

    private bool Listed => State == Shturmap.Session.ExitState.Listed;

    private bool Unsure => State == Shturmap.Session.ExitState.Unsure;

    private bool NotListed => State == Shturmap.Session.ExitState.NotListed;

    // What an exit that isn't the player's this raid would take doesn't matter.
    public Visibility NeedsVisibility => Needs.Length > 0 && !NotListed ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ItemVisibility => NeedItemId is null ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>
    /// What is so of it, muted under what it takes (owner, 2026-10-17): "may be closed" until the game's list was read,
    /// the times it keeps ("Train from 16 min left · stays 7 min"); <see cref="Shturmap.Session.ExtractRules.NoteLine"/>.
    /// </summary>
    public string Note { get; init; } = "";

    /// <summary>A window on <see cref="Note"/> has passed by the raid's clock: the line steps back further.</summary>
    public bool NotePassed { get; init; }

    public Visibility NoteVisibility => Note.Length > 0 && !NotListed ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Muted, and at the stepped-back measure (45 %) once its window has passed.</summary>
    public double NoteStrength => NotePassed ? Rules.TraderFocus.SteppedBack : 1;

    /// <summary>The row's small line: its kind, and once the list was read whether it is on it ("PMC extract · on your list").</summary>
    public string KindLine => Rules.ExitsNote.Row(Listed, Unsure, NotListed) is { Length: > 0 } said ? $"{Kind} · {said}" : Kind;

    /// <summary>
    /// Under the glance's EXIT. Unchecked, an extract is only the nearest one for the player's side: the game opens
    /// only some extracts in each raid, by where the player started (owner, 2026-10-04: say so in the row), and at a
    /// raid's start the nearest is usually not one of the player's. Once a screenshot showed the game's list, it says
    /// that the list names it (owner, 2026-10-05). A transit is open to everyone: no note.
    /// </summary>
    public string NearestNote => Marker == Shturmap.Map.MarkerKind.Transit ? "" : Rules.ExitsNote.Glance(Listed, Unsure, ListReadable);

    public string NearestTip => Rules.ExitsNote.GlanceTip(Listed, Unsure, ListReadable);

    /// <summary>The note in the way out's colour once the list names it; muted while it is only the nearest.</summary>
    public Microsoft.UI.Xaml.Media.Brush NoteBrush => Listed || Unsure ? KindBrush : (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["MutedBrush"];

    /// <summary>An exit the list doesn't name steps back: its name and distance muted.</summary>
    public Microsoft.UI.Xaml.Media.Brush NameBrush => (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[NotListed ? "MutedBrush" : "InkBrush"];

    public Microsoft.UI.Xaml.Media.Brush DistanceBrush => NotListed ? (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["MutedBrush"] : KindBrush;

    /// <summary>The kind line in the way out's colour while the list names it, muted otherwise.</summary>
    public Microsoft.UI.Xaml.Media.Brush KindLineBrush => Listed || Unsure ? KindBrush : (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["MutedBrush"];

    /// <summary>
    /// A way out wears the colour of its kind, in the rail as on the map: a PMC extract green, a Scav's teal, one for
    /// both sides khaki, a transit violet (one colour, one meaning; 2026-10-04: in the rail every way out was green,
    /// which is the PMC extract's on the map).
    /// </summary>
    public Microsoft.UI.Xaml.Media.Brush KindBrush => (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[Marker switch
    {
        Shturmap.Map.MarkerKind.ExtractScav => "TealBrush",
        Shturmap.Map.MarkerKind.ExtractShared => "KhakiBrush",
        Shturmap.Map.MarkerKind.Transit => "VioletBrush",
        _ => "GreenBrush",
    }];
}

/// <param name="Needs">What it needs brought on the map (empty: nothing), or null where bringing doesn't apply.</param>
/// <param name="Synopsis">What it asks on the map in a few words, under the name; empty for none.</param>
/// <param name="StartsGroup">The first row of a later effort group in a Plan section (Session.Planning.Rows).</param>
/// <param name="Note">For a PROGRESS row, why it only progresses here ("2 of 5 objectives here"); else empty.</param>
public sealed record QuestLine(string QuestId, ObjectiveKind Kind, string Name, string? TraderId, string TraderName,
    IReadOnlyList<Controls.NeedChip>? Needs = null, string Synopsis = "", bool StartsGroup = false, string Note = "")
{
    public Visibility SynopsisVisibility => Synopsis.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NoteVisibility => Note.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Which of the picks' colours the quest has on the map of its row (picks are kept per map), or -1.</summary>
    public int PickSlot { get; init; } = -1;

    /// <summary>The colour the quest has as a pick, for its glyph in a map's row.</summary>
    public Microsoft.UI.Xaml.Media.Brush PickBrush => PickSlot >= 0 ? Controls.Linked.PickBrush(PickSlot) : Controls.Linked.PickBrush(QuestId);

    /// <summary>Another trader's quest while a trader's focus is held: its row and its glyph step back
    /// (<see cref="Rules.TraderFocus.StepsBack(string?, bool, string?, bool)"/>).</summary>
    public bool SteppedBack { get; init; }

    /// <summary>How strongly the row is drawn: in full, or stepped back for a trader's focus.</summary>
    public double Strength => SteppedBack ? Rules.TraderFocus.SteppedBack : 1;

    /// <summary>A hairline above the row where a later effort group starts; no heading (owner, 2026-10-03).</summary>
    public Thickness GroupLine => StartsGroup ? new Thickness(0, 1, 0, 0) : new Thickness(0);

    /// <summary>Whether two rows say the same, their need cells too: then the one on screen stays (Rules.RowLists).</summary>
    public static bool Same(QuestLine a, QuestLine b) =>
        a == b with { Needs = a.Needs } && Rules.RowLists.Same(a.Needs, b.Needs, Controls.NeedChip.Same);
}

/// <summary>
/// One daily or weekly operational task in a map's card or the raid card, or as a framed glyph on a NEXT RAID row (owner,
/// 2026-10-19: from a panel of four, B; Rules.OperationalRail): its kind's glyph (the generic operational one for a kind
/// not known), its synopsis, and its muted line; no portrait, no click.
/// </summary>
/// <param name="Key">Which task and what the readings said of it: a row a newer screenshot brought or changed glows in.</param>
/// <param name="Line">Its progress and time in muted capitals ("4 of 7 · 8 h left"), or empty.</param>
/// <param name="Alert">In a raid, the time when the task ends before the raid could ("ends in 25 min"), in the clock's red; else empty.</param>
/// <param name="Right">In a raid, "anywhere" where a quest row has its distance, for a task on any map; else empty.</param>
/// <param name="StartsAnywhere">The first any-map task after the map's own: a hairline above it.</param>
public sealed record OperationalLine(string Key, Shturmap.Core.Operational.OperationalKind Kind, string Synopsis, string Line,
    string Alert = "", string Right = "", bool StartsAnywhere = false)
{
    /// <summary>The items a hand-over names that the catalogue knows by their whole name, as cells.</summary>
    public IReadOnlyList<Controls.NeedChip>? Items { get; init; }

    /// <summary>It arrived this moment (a screenshot of the Tasks screen was read): the row glows in once, as a mark does
    /// (Controls.Glow). Left out of <see cref="Same"/>: a row on screen keeps its glow.</summary>
    public bool Fresh { get; init; }

    public Visibility FreshVisibility => Fresh ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>While a trader's focus is held, in Plan: not that trader's quest, so it steps back as the others do.</summary>
    public bool SteppedBack { get; init; }

    public double Strength => SteppedBack ? Rules.TraderFocus.SteppedBack : 1;

    /// <summary>The quest type's glyph its kind is drawn with: a kill's, a survival's, a find-in-raid's.</summary>
    public ObjectiveKind GlyphKind => GlyphOf(Kind);

    /// <summary>The quest type's glyph an operational task's kind is drawn with, here and in the cue of the tasks read.</summary>
    public static ObjectiveKind GlyphOf(Shturmap.Core.Operational.OperationalKind kind) => kind switch
    {
        Shturmap.Core.Operational.OperationalKind.Kill => ObjectiveKind.Elimination,
        Shturmap.Core.Operational.OperationalKind.Survive => ObjectiveKind.Survive,
        _ => ObjectiveKind.FindInRaid,
    };

    public Visibility KnownVisibility => Kind == Shturmap.Core.Operational.OperationalKind.Unknown ? Visibility.Collapsed : Visibility.Visible;

    public Visibility UnknownVisibility => Kind == Shturmap.Core.Operational.OperationalKind.Unknown ? Visibility.Visible : Visibility.Collapsed;

    public Visibility LineVisibility => Line.Length + Alert.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The muted line's parts and then the red time, in capitals, each but the last with its dot: the row
    /// breaks the line only between them (QA, 2026-10-19: "HAND OVER AFTER THE / RAID"), a part too long for a line
    /// between its words. Made once with the row: a binding read again finds the same list, so the parts on screen
    /// stay (a new list each time emptied them until the next layout, and the layout check found none).</summary>
    public IReadOnlyList<OperationalPart> Parts { get; init; } = PartsOf(Line, Alert);

    private static List<OperationalPart> PartsOf(string line, string alert)
    {
        var parts = Rules.OperationalRail.Parts(line).Select(p => (Text: p, Alert: false)).ToList();
        if (alert.Length > 0)
            parts.Add((alert, true));
        return parts.Select((p, i) => new OperationalPart(Caps.Of(p.Text), p.Alert, i == parts.Count - 1)).ToList();
    }

    public Visibility RightVisibility => Right.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Thickness AnywhereLine => StartsAnywhere ? new Thickness(0, 1, 0, 0) : new Thickness(0);

    /// <summary>Whether two rows say the same, their cells too: then the one on screen stays (Rules.RowLists).</summary>
    public static bool Same(OperationalLine a, OperationalLine b) =>
        a == b with { Items = a.Items, Fresh = a.Fresh, Parts = a.Parts }
        && Rules.RowLists.Same(a.Items, b.Items, Controls.NeedChip.Same);
}

/// <summary>One part of an operational row's muted line, in capitals: muted with the dot that follows it, or the red
/// time ("ENDS IN 24 MIN"), which comes last.</summary>
public sealed record OperationalPart(string Text, bool Alert, bool Last)
{
    public string Muted => Alert ? "" : Last ? Text : Text + " ·";

    public string Red => Alert ? Text : "";
}

/// <param name="Glyph">Segoe Fluent Icons character: key or briefcase, shown until the item's icon arrives.</param>
/// <param name="QuestIds">The quests it is for, for linked highlighting.</param>
/// <param name="Source">The easiest way to get it ("Prapor LL1 · 18,936 ₽"), or empty.</param>
/// <param name="StartsOthers">The first row that serves no pick, after rows that do: a hairline above it.</param>
public sealed record RequirementLine(string Glyph, string Text, string For, string ItemId, IReadOnlyList<string> QuestIds, string Source,
    bool StartsOthers = false)
{
    /// <summary>Every item the row stands for when it stands for several ("A or B", gear worn together, a weapon
    /// class): the row is each of them for the linked highlight.</summary>
    public IReadOnlyList<string>? Alternatives { get; init; }

    /// <summary>The item whose icon pictures <see cref="ItemId"/>: a gun's default preset, the assembled gun, else the
    /// item itself (Data.TarkovDev.ItemSources.PictureId; owner, 2026-10-19). The row is still the gun's.</summary>
    public string PictureId { get; init; } = ItemId;

    /// <summary>What Shturmap learned of having the item ("Seen in your stash · 5 Oct"), in ink under the row; empty
    /// when nothing is known. <see cref="Source"/> then says where to get the rest, if any (Session.StashMarks).</summary>
    public string Mark { get; init; } = "";

    public Visibility MarkVisibility => Mark.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The mark arrived this moment (a reading, a message of the log): its line glows in, gold easing to ink,
    /// and the row flashes once (Controls.Glow). Left out of <see cref="Same"/>: a row on screen keeps its glow.</summary>
    public bool Fresh { get; init; }

    public Visibility FreshVisibility => Fresh && Mark.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility SourceVisibility => Source.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Thickness OthersLine => StartsOthers ? new Thickness(0, 1, 0, 0) : new Thickness(0);

    /// <summary>While a trader's focus is held, a row that serves none of that trader's quests (nor a pick) steps back.</summary>
    public bool SteppedBack { get; init; }

    public double Strength => SteppedBack ? Rules.TraderFocus.SteppedBack : 1;

    /// <inheritdoc cref="QuestLine.Same"/>
    public static bool Same(RequirementLine a, RequirementLine b) =>
        a == b with { QuestIds = a.QuestIds, Alternatives = a.Alternatives, Fresh = a.Fresh }
        && Rules.RowLists.Same(a.QuestIds, b.QuestIds) && Rules.RowLists.Same(a.Alternatives, b.Alternatives);
}

/// <summary>One floor in the map's floor picker, top floor first.</summary>
/// <param name="PlayerHere">The floor of the last position fix.</param>
public sealed record FloorChoice(int Index, string Name, bool Shown, bool PlayerHere)
{
    public Microsoft.UI.Xaml.Media.Brush Foreground => (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[Shown ? "AmberBrush" : "InkBrush"];

    public Microsoft.UI.Xaml.Media.Brush Border => (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[Shown ? "AmberBrush" : "LineBrush"];

    public Visibility PlayerVisibility => PlayerHere ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>
/// One part of a line of facts ("40 min raid", "Kaban 75%"), an element of its own so that a boss's name can be
/// linked to its spawn zones on the map (the review of 2026-10-04, E3: the line was one text).
/// </summary>
/// <param name="Groups">The map markers' groups this part stands for (a boss's spawn zones), or null: plain text.</param>
public sealed record LinePart(string Text, IReadOnlyList<string>? Groups = null)
{
    /// <summary>The last part of its line: no dot after it.</summary>
    public bool Last { get; init; }

    public Visibility DotVisibility => Last ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>The parts of a line, the last one marked.</summary>
    public static IReadOnlyList<LinePart> Line(IEnumerable<LinePart> parts)
    {
        var list = parts.Where(p => p.Text.Length > 0).ToList();
        return list.Select((p, i) => p with { Last = i == list.Count - 1 }).ToList();
    }

    /// <summary>Whether two lines say and link the same: then the one on screen stays, with the pointer's state on it.</summary>
    public static bool Same(IReadOnlyList<LinePart> a, IReadOnlyList<LinePart> b) =>
        a.Count == b.Count && a.Zip(b).All(p => p.First.Text == p.Second.Text && p.First.Last == p.Second.Last
            && (p.First.Groups ?? []).SequenceEqual(p.Second.Groups ?? []) && (p.First.Groups is null) == (p.Second.Groups is null));
}

/// <summary>One suggested map in Plan. Only the expanded card shows its quests and requirements.</summary>
/// <param name="Summary">"Complete 8 quests · progress 2 more".</param>
/// <param name="Rank">Its place in the suggestions: "1", "2", ….</param>
public sealed record PlanCard(
    string NormalizedName,
    string MapName,
    string Summary,
    string Detail,
    bool Expanded,
    IReadOnlyList<QuestLine> Finish,
    IReadOnlyList<QuestLine> Progress,
    IReadOnlyList<RequirementLine> Requirements,
    string Rank = "",
    IReadOnlyList<Controls.NeedChip>? Needs = null,
    IReadOnlyList<QuestLine>? Picks = null)
{
    public string MapTitle => Caps.Of(MapName);

    /// <summary>The summary's counts for the map's row in Plan's list: "Complete 5 · progress 1"; with a trader's focus
    /// held, that trader's quests there ("Ragman 2"), or nothing (<see cref="Rules.PlanList.Count"/>).</summary>
    public string ShortSummary { get; init; } = "";

    /// <summary>A trader's focus is held and none of that trader's quests is on the map: its row steps back.</summary>
    public bool RowSteppedBack { get; init; }

    /// <summary>How strongly the row's name and cells are drawn; its glyphs step back each by its own quest.</summary>
    public double RowStrength => RowSteppedBack ? Rules.TraderFocus.SteppedBack : 1;

    /// <summary><see cref="Detail"/> part by part: the raid's length, then each boss, linked to its markers.</summary>
    public IReadOnlyList<LinePart> DetailParts { get; init; } = [];

    /// <summary>The quests picked for the coming raid on this map, first in the card (owner, 2026-10-03).</summary>
    public IReadOnlyList<QuestLine> Picked => Picks ?? [];

    /// <summary>The open card's MARKED rows: <see cref="Picked"/>, then the marked quests that move on on any map.</summary>
    public IReadOnlyList<QuestLine> Marked { get; init; } = [];

    /// <summary>Whether the card has a quest that can be marked: then MARKED stands on it, with or without a mark.</summary>
    public bool Markable { get; init; }

    public Visibility MarkedVisibility => Expanded && Markable ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NothingMarkedVisibility => Expanded && Markable && Marked.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility UnmarkVisibility => Marked.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>On a map's row, the picks' glyphs come first, each in its colour, then a hairline.</summary>
    public Visibility FoldedPicksVisibility => Picked.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility PickDividerVisibility => Picked.Count > 0 && Finish.Count + Progress.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Microsoft.UI.Xaml.Media.Brush CardBorder =>
        (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[Expanded ? "LineStrongBrush" : "LineBrush"];

    public Visibility ExpandedVisibility => Expanded ? Visibility.Visible : Visibility.Collapsed;

    public Visibility FinishVisibility => Expanded && Finish.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ProgressVisibility => Expanded && Progress.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>On a folded card, a hairline between the glyphs of quests to complete and those to progress.</summary>
    public Visibility GlyphDividerVisibility => Finish.Count > 0 && Progress.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility RequirementsVisibility => Expanded && Requirements.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether BRING ends with the note that teaches the menu screenshot: until the first mark from one
    /// (SessionSnapshot.StashNoteShown), on the open card, under rows there are.</summary>
    public bool StashNote { get; init; }

    public Visibility StashNoteVisibility => StashNote && Expanded && Requirements.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Microsoft.UI.Xaml.Media.Brush CardBackground =>
        (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[Expanded ? "RaisedBrush" : "RailBrush"];

    /// <summary>
    /// A card without a row in the list: the card of a map on screen that none of your quests is on (owner, 2026-10-08:
    /// the rail follows the map on screen). Its summary says so, muted; there is nothing to compare in a row.
    /// </summary>
    public bool CardOnly { get; init; }

    public Visibility RowVisibility => CardOnly ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>A map in the list for its operational tasks alone (owner, 2026-10-19, B): its row has no counts, and its
    /// card says, muted, that none of your quests is on it.</summary>
    public bool NoQuests { get; init; }

    public Microsoft.UI.Xaml.Media.Brush SummaryBrush =>
        (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[CardOnly || NoQuests ? "MutedBrush" : "AmberBrush"];

    /// <summary>The map's operational tasks as framed glyphs on its row, after its quests' (owner, 2026-10-19, B).</summary>
    public IReadOnlyList<OperationalLine> OperationalGlyphs { get; init; } = [];

    public Visibility OperationalGlyphsVisibility => OperationalGlyphs.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>A hairline between the quests' glyphs and the operational ones, when both are there.</summary>
    public Visibility OperationalDividerVisibility => OperationalGlyphs.Count > 0 && Picked.Count + Finish.Count + Progress.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The open card's OPERATIONAL rows: the map's tasks, then the any-map tasks after a hairline.</summary>
    public IReadOnlyList<OperationalLine> Operational { get; init; } = [];

    /// <summary>The eyebrow's right part, "As of 14:02".</summary>
    public string OperationalAsOf { get; init; } = "";

    /// <summary>Under the eyebrow, muted: "1 ended at 22:35. Screenshot your tasks for the new one."; empty without.</summary>
    public string OperationalEnded { get; init; } = "";

    public Visibility OperationalVisibility => Expanded && Operational.Count + OperationalEnded.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility OperationalEndedVisibility => OperationalEnded.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether two cards say the same, row by row: then the one on screen stays (Rules.RowLists).</summary>
    public static bool Same(PlanCard a, PlanCard b) =>
        a == b with { Finish = a.Finish, Progress = a.Progress, Requirements = a.Requirements, Needs = a.Needs, Picks = a.Picks, Marked = a.Marked, DetailParts = a.DetailParts,
            OperationalGlyphs = a.OperationalGlyphs, Operational = a.Operational }
        && Rules.RowLists.Same(a.Finish, b.Finish, QuestLine.Same) && Rules.RowLists.Same(a.Progress, b.Progress, QuestLine.Same)
        && Rules.RowLists.Same(a.Picks, b.Picks, QuestLine.Same) && Rules.RowLists.Same(a.Marked, b.Marked, QuestLine.Same) && Rules.RowLists.Same(a.Requirements, b.Requirements, RequirementLine.Same)
        && Rules.RowLists.Same(a.Needs, b.Needs, Controls.NeedChip.Same) && LinePart.Same(a.DetailParts, b.DetailParts)
        && Rules.RowLists.Same(a.OperationalGlyphs, b.OperationalGlyphs, OperationalLine.Same) && Rules.RowLists.Same(a.Operational, b.Operational, OperationalLine.Same);
}

/// <summary>
/// A trader's portrait in the strip under the MAP list (owner, 2026-10-17, from a panel of three: "B"): the portrait and
/// the count of the trader's active quests beside it. Pointing at it lights those quests; a click holds the focus.
/// </summary>
/// <param name="Quests">The trader's active quests, for the linked highlight.</param>
/// <param name="Tip">"Ragman · 4 active quests" (<see cref="Rules.TraderFocus.Tip"/>).</param>
/// <param name="Held">Its focus is held: the portrait is framed in amber.</param>
/// <param name="Cells">The strip's layout, every cell's the same (<see cref="Rules.TraderStrip.Layout"/>).</param>
/// <param name="Last">The row's last cell: no gap after it.</param>
public sealed record TraderChip(string TraderId, string Count, IReadOnlyList<string> Quests, string Tip, bool Held, Rules.TraderStrip.Cells Cells, bool Last)
{
    public double Width => Cells.Width;

    public double Portrait => Cells.Portrait;

    public double CountSize => Cells.Count;

    /// <summary>The gap to the next cell.</summary>
    public Thickness Gap => new(0, 0, Last ? 0 : Rules.TraderStrip.Gap, 0);

    /// <summary>With the count on the portrait, room for its badge to stand out at the lower right.</summary>
    public Thickness BadgeRoom => Cells.Badge ? new Thickness(0, 0, Rules.TraderStrip.BadgeRight, Rules.TraderStrip.BadgeDown) : new Thickness(0);

    public Visibility BadgeVisibility => Cells.Badge ? Visibility.Visible : Visibility.Collapsed;

    public Visibility BesideVisibility => Cells.Badge ? Visibility.Collapsed : Visibility.Visible;

    /// <inheritdoc cref="QuestLine.Same"/>
    public static bool Same(TraderChip a, TraderChip b) => a == b with { Quests = a.Quests } && a.Quests.SequenceEqual(b.Quests);
}

/// <summary>The MAP list's item template: a map's name and count, or the OTHER MAPS heading (<see cref="Rules.MapChoice"/>
/// stays free of the window's types, so its rules can be tested).</summary>
public static class MapChoiceView
{
    public static Visibility ForMap(bool isHeader) => isHeader ? Visibility.Collapsed : Visibility.Visible;

    public static Visibility ForHeader(bool isHeader) => isHeader ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>A quest in the raid card: its line as in Plan, with its objectives on this map under it.</summary>
/// <param name="Complete">Whether this raid can complete it (Plan's COMPLETE), or only progress it.</param>
public sealed record RaidQuest(string QuestId, ObjectiveKind Kind, string Name, string? TraderId, string TraderName,
    IReadOnlyList<ObjectiveItem> Objectives, bool Complete, IReadOnlyList<Controls.NeedChip>? Needs = null)
{
    /// <summary>Whether two quests say the same, their lines and need cells too: then the one on screen stays
    /// (Rules.RowLists).</summary>
    public static bool Same(RaidQuest a, RaidQuest b) =>
        a == b with { Objectives = a.Objectives, Needs = a.Needs }
        && Rules.RowLists.Same(a.Objectives, b.Objectives) && Rules.RowLists.Same(a.Needs, b.Needs, Controls.NeedChip.Same);
}

public sealed record LegendItem(ObjectiveKind Kind, string Label, string Explanation);

/// <summary>A line of the What's New card: what is new, and its picture (a map symbol, or the clock's small drawing).</summary>
/// <param name="Key">Which line it is, for the preview: "0.4.0:2".</param>
/// <param name="Clock">The line's picture is the raid card's clock, drawn in XAML.</param>
/// <param name="Stash">The line's picture is the stash grid glyph the marks carry (what you have).</param>
/// <param name="AboutTour">A line about the tour: its picture is the tour's drawn pointer (owner, 2026-10-15).</param>
/// <param name="Notes">A line about quest notes: its picture is a note glyph.</param>
public sealed record WhatsNewRow(string Key, string Name, string Text, Microsoft.UI.Xaml.Media.ImageSource? Swatch, bool Clock, bool Stash = false,
    bool AboutTour = false, bool Notes = false)
{
    public Visibility SwatchVisibility => Swatch is null ? Visibility.Collapsed : Visibility.Visible;

    public Visibility ClockVisibility => Clock ? Visibility.Visible : Visibility.Collapsed;

    public Visibility StashVisibility => Stash ? Visibility.Visible : Visibility.Collapsed;

    public Visibility TourVisibility => AboutTour ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NotesVisibility => Notes ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>A version's lines on the What's New card, under "NEW IN 0.4.0".</summary>
public sealed record WhatsNewBlock(string Heading, IReadOnlyList<WhatsNewRow> Rows);

/// <summary>What the window shows, as display-ready text. Filled from each session snapshot.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    [ObservableProperty] public partial string ModeText { get; set; } = Shturmap.Session.ModeReading.Text(Shturmap.Core.Logs.GameMode.Pve);

    /// <summary>Where the mode comes from: the game's log and when, or the mode last played.</summary>
    [ObservableProperty] public partial string ModeDetail { get; set; } = "";

    [ObservableProperty] public partial string RaidText { get; set; } = AppTexts.StatusStarting;

    /// <summary>Where the raid state comes from (the game's log), for its tooltip.</summary>
    [ObservableProperty] public partial string RaidDetail { get; set; } = "";

    [ObservableProperty] public partial bool InRaid { get; set; }

    /// <summary>The stash desk is in the map's place (out of a raid; docs/DESIGN.md §4, principle 3, *Desk*).</summary>
    [ObservableProperty] public partial bool DeskUp { get; set; }

    /// <summary>The quest view is in the map's place (out of a raid; docs/QUESTVIEW.md §2).</summary>
    [ObservableProperty] public partial bool QuestsUp { get; set; }

    /// <summary>The rail's body is Plan's (and the desk's and the raid's): the MAP list, the trader strip and what scrolls.
    /// While the view changes with motion the old body stays a moment, fading out (docs/QUESTVIEW.md §12).</summary>
    [ObservableProperty] public partial bool PlanRailUp { get; set; } = true;

    /// <summary>The rail's body is the quest view's: its fixed part and its list.</summary>
    [ObservableProperty] public partial bool QuestsRailUp { get; set; }

    /// <summary>The raid's quest details cover the raid card's lists (docs/QUESTVIEW.md §8): they give way until closed.</summary>
    [ObservableProperty] public partial bool RaidListsHidden { get; set; }

    /// <summary>The raid's quest details stand in the rail (from their opening's start to their closing's end): the MAP list
    /// and the trader strip give way (docs/QUESTVIEW.md §8).</summary>
    [ObservableProperty] public partial bool RaidDetailsUp { get; set; }

    /// <summary>The quest view's trader strip: the portraits as Plan's, each a filter (docs/QUESTVIEW.md §3).</summary>
    [ObservableProperty] public partial IReadOnlyList<TraderChip> QuestTraders { get; set; } = [];

    /// <summary>Plan is on screen: out of a raid, neither the desk nor the quest view up.</summary>
    [ObservableProperty] public partial bool PlanUp { get; set; } = true;

    /// <summary>A raid is loading or running: what comes up by itself and waits for a click stays away until it is
    /// over (<see cref="Rules.WhileInRaid.Waits"/>).</summary>
    [ObservableProperty] public partial bool RaidHoldsBack { get; set; }

    /// <summary>The last fix in the status bar ("Fix 4 s ago · ground · height 4 m"); in a raid without one, how to
    /// get one; else empty (<see cref="Rules.StatusBarFit.NoPosition"/>).</summary>
    [ObservableProperty] public partial string FixText { get; set; } = "";

    /// <summary>Whether the status bar's three lights keep their words: the first thing to go in a narrow window
    /// (<see cref="Rules.StatusBarFit.Words"/>).</summary>
    [ObservableProperty] public partial bool LightWords { get; set; } = true;

    [ObservableProperty] public partial string LogsText { get; set; } = AppTexts.StatusLogs;

    [ObservableProperty] public partial bool LogsOk { get; set; }

    /// <summary>The LOGS light's tooltip: which logs are followed, and newer game logs elsewhere if a folder was chosen.</summary>
    [ObservableProperty] public partial string LogsDetail { get; set; } = "";

    [ObservableProperty] public partial string ScreenshotsText { get; set; } = AppTexts.StatusScreenshots;

    [ObservableProperty] public partial bool ScreenshotsOk { get; set; }

    /// <summary>A menu screenshot is being read: "· READING" in amber after the SCREENSHOTS word (owner, 2026-11-04, D1 C + D).</summary>
    [ObservableProperty] public partial bool ScreenshotReading { get; set; }

    [ObservableProperty] public partial string DataText { get; set; } = AppTexts.StatusData;

    [ObservableProperty] public partial bool DataOk { get; set; }

    /// <summary>The data chip's tooltip: where the data is from, or why there is none, in plain words.</summary>
    [ObservableProperty] public partial string DataDetail { get; set; } = AppTexts.StatusDataLoading;

    [ObservableProperty] public partial bool StudyLogOn { get; set; }

    /// <summary>"Grid on the map" in settings: the squad grid, on unless the player unticked it (owner, 2026-10-26).</summary>
    [ObservableProperty] public partial bool MapGrid { get; set; } = true;

    /// <summary>"Delete screenshots after reading" in settings: off unless the player ticked it.</summary>
    [ObservableProperty] public partial bool DeleteScreenshots { get; set; }

    /// <summary>"Read the extract list from screenshots" in settings: on unless the player unticked it.</summary>
    [ObservableProperty] public partial bool ReadExits { get; set; } = true;

    /// <summary>"Read your stash and tasks from menu screenshots" in settings: on unless the player unticked it.</summary>
    [ObservableProperty] public partial bool ReadStash { get; set; } = true;

    /// <summary>Whether anything is known of the stash: FORGET STASH MARKS in settings is live then.</summary>
    [ObservableProperty] public partial bool HasMarks { get; set; }

    /// <summary>Whether the stash desk has a page in this mode: CLEAR THE DESK in settings is live then.</summary>
    [ObservableProperty] public partial bool HasDeskPage { get; set; }

    /// <summary>"Detailed log" in settings: off unless the player ticked it (owner, 2026-11-01).</summary>
    [ObservableProperty] public partial bool DetailedLog { get; set; }

    /// <summary>Help's "Uninstall Shturmap…" asks its one question.</summary>
    [ObservableProperty] public partial bool UninstallAsking { get; set; }

    /// <summary>"Also delete my Shturmap data": unticked until the player ticks it, and each time the question opens.</summary>
    [ObservableProperty] public partial bool UninstallDeleteData { get; set; }

    /// <summary>The MAP list: the maps with your quests and their counts, then the other maps (<see cref="Rules.MapList"/>).</summary>
    [ObservableProperty] public partial IReadOnlyList<Rules.MapChoice> MapChoices { get; set; } = [];

    [ObservableProperty] public partial Rules.MapChoice? SelectedMap { get; set; }

    /// <summary>The strip under the MAP list: a portrait per trader with active quests, in the game's order; in a raid
    /// only the held one (<see cref="Rules.TraderFocus.Shown"/>).</summary>
    [ObservableProperty] public partial IReadOnlyList<TraderChip> Traders { get; set; } = [];

    /// <summary>The raid card's title: the map, in capitals like Plan's cards.</summary>
    [ObservableProperty] public partial string RaidTitle { get; set; } = "";

    /// <summary>"Complete 3 quests · progress 2 more", as on the map's Plan card.</summary>
    [ObservableProperty] public partial string RaidSummary { get; set; } = "";

    /// <summary>What the distances are measured from when it isn't a fresh screenshot, or empty.</summary>
    [ObservableProperty] public partial string RaidFixNote { get; set; } = "";

    /// <summary>The nearest objective with a place, from the last position: the first thing a glance should find.</summary>
    [ObservableProperty] public partial ObjectiveItem? RaidNext { get; set; }

    /// <summary>The nearest extract or transit for your side, from the last position.</summary>
    [ObservableProperty] public partial ExtractItem? RaidExit { get; set; }

    /// <summary>Under EXIT: the nearest extract on the list that takes nothing, where EXIT isn't it (Rules.ExitsNote.Plain).</summary>
    [ObservableProperty] public partial ExtractItem? RaidPlainExit { get; set; }

    /// <summary>The picked quests on the raid's map, first in the raid card, nearest first.</summary>
    [ObservableProperty] public partial IReadOnlyList<RaidQuest> RaidPicks { get; set; } = [];

    [ObservableProperty] public partial IReadOnlyList<RaidQuest> RaidComplete { get; set; } = [];

    [ObservableProperty] public partial IReadOnlyList<RaidQuest> RaidProgress { get; set; } = [];

    [ObservableProperty] public partial IReadOnlyList<RequirementLine> RaidBring { get; set; } = [];

    /// <summary>While the raid loads, "CHECK YOUR KIT": what gets you in or out, then what the picks need (or all of
    /// it without picks here); BRING itself steps aside until the raid starts (Planning.KitWhileLoading).</summary>
    [ObservableProperty] public partial IReadOnlyList<RequirementLine> RaidKit { get; set; } = [];

    /// <summary>With picks here, the kit's other rows, under "ALSO USEFUL".</summary>
    [ObservableProperty] public partial IReadOnlyList<RequirementLine> RaidKitMore { get; set; } = [];

    /// <summary>"PMC" or "SCAV" beside the raid card's title, or empty when the logs can't tell.</summary>
    [ObservableProperty] public partial string RaidSide { get; set; } = "";

    /// <summary>The logs can't tell the side (PvE): the side tag is a switch.</summary>
    [ObservableProperty] public partial bool SideSwitchable { get; set; }

    /// <summary>A Scav raid: the card shows the loot your quests need instead of their objectives.</summary>
    [ObservableProperty] public partial bool ScavRaid { get; set; }

    /// <summary>One line on what the side means for your quests, or empty.</summary>
    [ObservableProperty] public partial string RaidNote { get; set; } = "";

    /// <summary>In a Scav raid: items your quests need found in raid, the ones loose here first.</summary>
    [ObservableProperty] public partial IReadOnlyList<RequirementLine> RaidLoot { get; set; } = [];

    /// <summary>The raid card's OPERATIONAL rows: the raid's map's tasks, then the any-map ones (owner, 2026-10-19, B).</summary>
    [ObservableProperty] public partial IReadOnlyList<OperationalLine> RaidOperational { get; set; } = [];

    /// <summary>Under the raid card's OPERATIONAL eyebrow: tasks that ran out since the last screenshot of them.</summary>
    [ObservableProperty] public partial string RaidOperationalEnded { get; set; } = "";

    /// <summary>"And 14 more items …" when the loot list is cut short, or empty.</summary>
    [ObservableProperty] public partial string RaidLootMore { get; set; } = "";

    [ObservableProperty] public partial IReadOnlyList<ExtractItem> Extracts { get; set; } = [];

    /// <summary>The EXIT row's link to the whole list under the card, "ALL 11 ↓", or empty when the list holds no more
    /// than the row shows.</summary>
    [ObservableProperty] public partial string AllExitsText { get; set; } = "";

    [ObservableProperty] public partial string Hint { get; set; } = "";

    [ObservableProperty] public partial string RaidLine { get; set; } = "";

    /// <summary>The raid's time while a raid runs, for the raid card's readout (Rules.RaidTime, Controls.RaidClock); else null.</summary>
    [ObservableProperty] public partial Rules.RaidTime.Reading? RaidClock { get; set; }

    /// <summary>Under EXTRACTS AND TRANSITS in a raid: whether the game's extract list was read, or how to have it
    /// read (Rules.ExitsNote); empty outside a raid and with the reading unticked.</summary>
    [ObservableProperty] public partial string ExitsNote { get; set; } = "";

    /// <summary>The raid line part by part (<see cref="RaidLine"/> is the same as one text): its bosses are linked to
    /// their markers.</summary>
    [ObservableProperty] public partial IReadOnlyList<LinePart> RaidLineParts { get; set; } = [];

    /// <summary>"LOADING · PLAYER SPAWNED" (the last step the log reported) while the raid loads, else empty.</summary>

    /// <summary>"PREVIEW · CUSTOMS" while another map is shown from its row in Plan under the pointer; else empty.</summary>
    [ObservableProperty] public partial string PreviewText { get; set; } = "";

    /// <summary>Beside <see cref="PreviewText"/>: what to do about it, or that it is an example (What's New).</summary>
    [ObservableProperty] public partial string PreviewHint { get; set; } = AppTexts.PreviewClickToPlan;

    /// <summary>The last raid can be replayed: REPLAY on its line, until the next raid loads.</summary>
    [ObservableProperty] public partial bool ReplayOffered { get; set; }

    /// <summary>What's New, at the top of Plan's rail after an update, until closed or the first raid is over.</summary>
    [ObservableProperty] public partial bool WhatsNewShown { get; set; }

    [ObservableProperty] public partial IReadOnlyList<WhatsNewBlock> WhatsNewBlocks { get; set; } = [];

    /// <summary>The note at the card's foot: what its lines do when pointed at or clicked (Rules.WhatsNew.FootOf).</summary>
    [ObservableProperty] public partial string WhatsNewFoot { get; set; } = "";

    /// <summary>Help's link that brings the card back ("WHAT'S NEW IN 0.4.0 · PRAETORIAN"), or empty.</summary>
    [ObservableProperty] public partial string WhatsNewHelp { get; set; } = "";

    /// <summary>"LOOKING AT WOODS" while another map than the raid's is on screen in a raid (the MAP list); else empty.</summary>
    [ObservableProperty] public partial string LookText { get; set; } = "";

    /// <summary>Beside <see cref="LookText"/>: where the raid is, and what brings its map back.</summary>
    [ObservableProperty] public partial string LookNote { get; set; } = "";

    [ObservableProperty] public partial string LastRaidText { get; set; } = "";

    [ObservableProperty] public partial IReadOnlyList<PlanCard> Plans { get; set; } = [];

    /// <summary>Whether Plan lists the suggested maps above the open map's card (<see cref="Rules.PlanList.Shown"/>).</summary>
    [ObservableProperty] public partial bool PlanListShown { get; set; }

    [ObservableProperty] public partial IReadOnlyList<QuestLine> AnyMap { get; set; } = [];

    [ObservableProperty] public partial string HelpKeys { get; set; } = AppTexts.ScreenshotKeyUnknown;

    [ObservableProperty] public partial bool NoticeOpen { get; set; }

    [ObservableProperty] public partial string NoticeText { get; set; } = "";

    /// <summary>The notice asks for a report: it shows a REPORT link (COPY DIAGNOSTICS where reporting isn't set up).</summary>
    [ObservableProperty] public partial bool NoticeOffersReport { get; set; }

    /// <summary>The notice offers the desk's page back: it shows an UNDO link (owner, 2026-10-26: a new page after a
    /// raid).</summary>
    [ObservableProperty] public partial bool NoticeOffersUndo { get; set; }

    /// <summary>What the notice says after its message, " · price 2 min old" (the desk's copy; owner, 2026-10-27), muted, or
    /// amber with <see cref="NoticeTailAmber"/>; empty for most notices.</summary>
    [ObservableProperty] public partial string NoticeTail { get; set; } = "";

    [ObservableProperty] public partial bool NoticeTailAmber { get; set; }

    /// <summary>The "Crash reports" setting in settings: "Ask", "Always" or "Never".</summary>
    [ObservableProperty] public partial string CrashMode { get; set; } = "Ask";

    /// <summary>The "Text size" setting in settings: "Normal", "Larger" or "Largest" (Rules.TextStep).</summary>
    [ObservableProperty] public partial string TextSizeStep { get; set; } = "Normal";

    /// <summary>The screenshot taps' "Close-up" in settings: "Close", "Closer" or "Closest" (Map.CloseUp).</summary>
    [ObservableProperty] public partial string CloseUpStep { get; set; } = "Closest";

    /// <summary>The optional global hotkeys switched on in settings (docs/QUESTVIEW.md §17): off unless ticked.</summary>
    [ObservableProperty] public partial bool HotkeysOn { get; set; }

    /// <summary>What settings say under "Updates" when this run can't update, and why (Distribution.NoUpdatesText).</summary>
    [ObservableProperty] public partial string UpdatesNote { get; set; } = Shturmap.Session.Distribution.NoUpdatesText(false, false);

    /// <summary>The "Updates" setting in settings: "Automatic", "TellOnly" or "Off".</summary>
    [ObservableProperty] public partial string UpdateMode { get; set; } = "Automatic";

    /// <summary>This build can update itself (installed by its Setup); otherwise help says it can't.</summary>
    [ObservableProperty] public partial bool UpdatesAvailable { get; set; }

    /// <summary>The update band's eyebrow (UPDATE READY), pinned under MAP between raids; empty when there is no band
    /// (owner, 2026-10-15, from a panel of four: B, "A cue, then the band").</summary>
    [ObservableProperty] public partial string UpdateEyebrow { get; set; } = "";

    /// <summary>The band's version with its release's name, "0.6.1 · OKAMI", or the version alone.</summary>
    [ObservableProperty] public partial string UpdateTitle { get; set; } = "";

    /// <summary>The band's note line: what RESTART NOW does, what to close where the version didn't apply.</summary>
    [ObservableProperty] public partial string UpdateNote { get; set; } = "";

    /// <summary>The rail's line while the game, or its logs, aren't found (<see cref="Shturmap.Session.GameStateLine"/>); empty otherwise.</summary>
    [ObservableProperty] public partial string GameLine { get; set; } = "";

    [ObservableProperty] public partial string GameNote { get; set; } = "";

    [ObservableProperty] public partial bool GameFolderChoosable { get; set; }

    /// <summary>Settings' "GAME FOLDER" row: where Shturmap found the game, or that it didn't.</summary>
    [ObservableProperty] public partial string GameFolderText { get; set; } = "";

    /// <summary>Settings' CHOOSE… beside the game folder: whenever a folder can be chosen (not in a fake game).</summary>
    [ObservableProperty] public partial bool GameFolderChangeable { get; set; }

    /// <summary>Settings' FIND AUTOMATICALLY: only while a chosen folder is saved (owner, 2026-10-04).</summary>
    [ObservableProperty] public partial bool FindGameAutomatically { get; set; }

    /// <summary>"Newer game logs in C:\…" when another install has newer logs than the chosen folder; empty otherwise.</summary>
    [ObservableProperty] public partial string NewerGameLogs { get; set; } = "";

    /// <summary>No game logs to plan from (no game, or it hasn't run): NEXT RAID and its cards step aside for the line.</summary>
    [ObservableProperty] public partial bool NoGameLogs { get; set; }

    /// <summary>No game on this PC: the mode is chosen by hand instead of read from the log.</summary>
    [ObservableProperty] public partial bool ModeChoosable { get; set; }

    [ObservableProperty] public partial bool UpdateOffersDownload { get; set; }

    [ObservableProperty] public partial bool UpdateOffersRestart { get; set; }

    /// <summary>The question after a crash, then what came of the answer; empty when there is nothing to say.</summary>
    [ObservableProperty] public partial string CrashQuestion { get; set; } = "";

    /// <summary>Still asking: Send, Don't send, Always send.</summary>
    [ObservableProperty] public partial bool CrashAsking { get; set; }

    /// <summary>Sent: a note can be added through the Report dialog.</summary>
    [ObservableProperty] public partial bool CrashSent { get; set; }

    /// <summary>Exactly what the crash report would send, when the player asked to see it.</summary>
    [ObservableProperty] public partial string CrashDetails { get; set; } = "";

    [ObservableProperty] public partial string Attribution { get; set; } = "";

    [ObservableProperty] public partial IReadOnlyList<FloorChoice> Floors { get; set; } = [];

    /// <summary>The wiki's interactive map for the shown map, or null.</summary>
    [ObservableProperty] public partial Uri? WikiMap { get; set; }

    /// <summary>Settings' "Language": Automatic, then each language offered, in its own name.</summary>
    [ObservableProperty] public partial IReadOnlyList<LanguageOption> LanguageOptions { get; set; } = [];

    /// <summary>Under it: what Automatic comes to, and why ("Automatic: English, from the game.").</summary>
    [ObservableProperty] public partial string LanguageNote { get; set; } = "";

    // Made anew when read: after a switch of language, Bindings.Update reads it in the new one.
    public IReadOnlyList<LegendItem> Legend => Enum.GetValues<ObjectiveKind>()
        .Select(k => new LegendItem(k, QuestTaxonomy.Label(k), QuestTaxonomy.Explanation(k)))
        .ToList();
}
