#if DEVTOOLS
using System.Globalization;
using System.Text;

namespace Shturmap.Session.Dev;

/// <summary>One step of a developer script: the verb and its arguments, with its line for errors.</summary>
public sealed record DevStep(int Line, string Verb, IReadOnlyList<string> Args)
{
    public string Arg(int i, string fallback = "") => i < Args.Count ? Args[i] : fallback;

    public double Number(int i, double fallback = 0) =>
        i < Args.Count && double.TryParse(Args[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    public override string ToString() => Args.Count == 0 ? Verb : $"{Verb} {string.Join(' ', Args)}";
}

/// <summary>
/// "--dev-script &lt;file&gt;": the developer view's buttons, one per line, played in order after the session has
/// started, so a dev raid can be replayed headless and snapshotted (docs/DESIGN.md §8, "Developer aids"). A line is a
/// verb and its arguments, separated by spaces ("quotes" keep spaces); "#" starts a comment. A step is followed by
/// 0.3 s for the app to read what it wrote, but the pointer's steps and "wait" (<see cref="FollowsAtOnce"/>). The
/// file's path and a snapshot's folder are read from the app's working folder, %USERPROFILE% (Program): give them
/// whole, a folder with %VARIABLES% if it likes (<see cref="Folder"/>). A session of "--dev-view" starts on settings
/// of its own, as at a first start, so the tour opens by itself once the data is there: "tour end" ends it.
/// </summary>
public static class DevScript
{
    /// <summary>The verbs and what they take; the developer view's buttons do the same.</summary>
    public static IReadOnlyDictionary<string, string> Verbs { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["mode"] = "pve | pvp | seasonal: the Session mode line",
        ["map"] = "<normalized name> [look]: the map the next raid commands use, shown in the app; with look, only shown, as a pick in the MAP list (in a raid, a look at another map)",
        ["side"] = "pmc | scav",
        ["hosting"] = "server | local",
        ["group"] = "the leader picks the current map",
        ["load"] = "loading starts: scene line, and match setup (server) or transit line (local)",
        ["steps"] = "the loading steps up to the spawn",
        ["start"] = "the raid starts",
        ["end"] = "the raid ends",
        ["cancel"] = "matching cancelled",
        ["transit"] = "<normalized name>: a transit to that map, during a raid",
        ["quest"] = "start | complete | fail <quest id or part of its name>; here [<n>]: starts the first n (8) of the shown map's quests by level",
        ["place"] = "<fx> <fy> [<to fx> <to fy>]: a click (or drag, for the facing) on the map at fractions of its size",
        ["pointer"] = "<fx> <fy> | leave: the mouse moved onto the map at fractions of its size, through the code the pointer's moves call "
            + "(with the grid, the square under it lit and its reference in the readout at the map's top left); leave, off the map, as leaving does",
        ["pick"] = "<id or name>: picks (or unpicks) the quest for the coming raid, as its marker does",
        ["trader"] = "[<trader's name or id>]: holds that trader's focus, as a click on its portrait in the strip under the MAP list does; alone, lets go of it",
        ["tick"] = "<quest id or name> <n>: ticks (or unticks) the quest's n-th objective as done, as the box on its card does; not saved",
        ["show"] = "<part of a quest's name> [at row]: its card held and the first thing it needs beside it, as --show-quest does for snapshots; "
            + "with at row, its card held at the quest's own row in the rail, as a click on the row holds it (a row near the window's foot: where its card opens)",
        ["key"] = "up | down | left | right | enter | space: the key on the quest row, marker or tab that has the focus (focus, before it), through the "
            + "code its own key press calls; the log names what has the focus then",
        ["focus"] = "next | previous (as Tab and Shift+Tab move it; the log names what has it) | help | feedback | settings | map | rail | <x:Name>: the keyboard focus on that control (in the map or the rail, the first that takes it), "
            + "as Tab moves it there, so a snapshot shows its focus ring",
        ["hover"] = "[<quest id or name> [<n> | cell | key]]: the pointer on the quest's block in the lists, and in it on its n-th objective's line, its first need cell or a gold line that is a key, through the code the pointer's events call; alone, it leaves the innermost of them",
        ["point"] = "[<quest id or name> [<n>] [card] | item <id or name>]: points at the quest, at its n-th objective or at an item, as the pointer on one of its places on the map would "
            + "(its rows lit, a list one stands in out of view scrolled to it); card, its hover card opens too, as a rest on the place opens it; alone, at nothing again, as the pointer leaving the map does (in a raid the rail back where it stood)",
        ["trail"] = "<x> <y> [<x> <y> ...]: where the pointer has been in the main window, for the cards to tell where it is heading; no pointer moves",
        ["cards"] = "[enter | leave | tick <n>]: the pointer onto the open card or off it, or a click on the box of the n-th objective on a quest's card; then writes the open cards' titles to the app log, with its time",
        ["lit"] = "writes what the linked highlight lights to the app log, with its time, and whether a lost focus is still waiting (a snapshot takes longer than the wait)",
        ["deco"] = "spider | stone [<n>] | cross [<n>] | pumpkin, then hover | click; or hits: Halloween's figure under the pointer, or clicked, through the code the pointer's events call "
            + "(the n-th tombstone or cross standing, from the left, 1 without a number), what it did written to the app log with its time; "
            + "hits, what the window's own hit test finds at places of the decoration (the web, the thread, the spider, the tape, the mound, the fog, the tree, the glow, each figure)",
        ["pos"] = "<x> <y> <z> [yaw]: a screenshot at that world position",
        ["exits"] = "<name> [<name> ...] | all: the game's extract list as a screenshot taken now shows it, read from where text recognition hands it over (\"quoted\" names with spaces; a name ending in ? is marked ??:??:??); all: every extract of the raid's map for the side",
        ["repeat"] = "a screenshot at the last position again",
        ["taps"] = "[<n>] [<seconds>]: screenshot taps, n screenshots at the last position (2), seconds apart (0.2, quick presses' pace), each written then: the first an ordinary screenshot, the second and third a code the map answers",
        ["age"] = "<minutes>: the last position becomes older",
        ["walk"] = "<seconds between>: a screenshot at each place picked for the path",
        ["trigger"] = "report | crash | update | offline | 404 | 503 | nogame | reload | contend | notice (nogame: as if no game were on this PC; contend: the window's thread waits 0.4 s for a lock another thread holds, inside a frame XAML draws, as in the crash of 2026-11-04; "
            + "notice: an example developer notice, as a newer game build's, which shows in the developer view only)",
        ["choose"] = "<folder> | game | auto: \"Choose game folder…\" with that folder; game is this view's fake game; auto is FIND AUTOMATICALLY",
        ["whatsnew"] = "[<version>] [<n>] | [<version>] click <n> | leave: What's New of the newest version, as help's link shows it, or of that version (0.4.0), its card alone; "
            + "with n, the pointer on its n-th line (its preview; a line about the tour previews nothing, as for the pointer); "
            + "click n, the pointer onto line n and a tap there, through the code the pointer's events call (it holds the line's preview, or on the line held lets it go; no line opens the tour); "
            + "leave, the pointer off the line it is on, as leaving the card does",
        ["replay"] = "the made-up raid of What's New's preview replayed on Customs, as at a raid's end",
        ["stash"] = "the SEEN IN YOUR STASH cue with the example items of What's New's preview, as a reading shows it",
        ["desk"] = "[<n>] | point|pin|copy <region> [<i> <j> | <slot>] | unpin [<region> <i> <j> | all] | pick <region> <i> <j> | <slot> <n> "
            + "| rule match|under:<n>|over:<n> | plan | show [<n>] | remove <window> [focus] | clear: the made-up stash desk's n-th reading as a reading in the menus brings it "
            + "(1, the first, every region read but the POUCH, which no reading shows; 2, seven minutes on, one that showed and changed the backpack alone, "
            + "the rest stepped back and dated, its windows folded; 3, the same again, which changed nothing); "
            + "point, the pointer on a region's cell at that grid place or slot (alone, its first cell: a slot, else its top left item), as the pointer's events do "
            + "(a stepped-back region or a folded window shown whole while pointed at); "
            + "pin, the cell right-clicked (its card pinned in the rail, or unpinned); unpin, a pinned card's pin clicked, all of them with all or nothing; "
            + "copy, the cell clicked (its flash, decode and notice; the clipboard left alone in a script); pick, the n-th candidate (from 1) clicked on a \"?\" cell's card; "
            + "rule, the copy's rule as the card's − and + set it; plan and show, PLAN and DESK at the rail's head; "
            + "show n, the n-th pinned line in the rail's foot clicked, from the top (its card whole in the pointed card's place); "
            + "remove, the × at a window's head clicked (the window off the page, the notice with UNDO), or with focus the keyboard put on it, and how far the page is "
            + "scrolled before and after; "
            + "clear, settings opened as the gear opens it and its CLEAR THE DESK clicked, through the code the click calls (settings closed, the page forgotten, "
            + "the made-up one let go, and the notice \"Desk cleared.\" with UNDO), and where the notice, its UNDO "
            + "and settings stand into the app log",
        ["quests"] = "[show] | plan | choose <quest id or name> | card <quest id or name> | search [<text>] | chip active|couldstart|done|kappa "
            + "| trader [<trader's name or id>] | chapter <chapter id or name> | map <map's name>|all | filters clear "
            + "| scroll top|end|<dip> | details top|end|<dip> | tile <quest id or name> | focus <quest id or name> | endings <key of a story chapter's endings, as end:savior or stretch:codes> | web left|right|top|end|<x> <y> | esc "
            + "| pointer on|off | ask needs|opens [<quest id or name>] | ask kappa | ask unlock [<n>] | answer clear | later | done | graph first|goal "
            + "| picture <n>|close | plansearch [<text>] | suggestion <n>|item|map|quest|trader|down|up|enter|tab|esc | token clear: "
            + "the quest view (docs/QUESTVIEW.md): QUESTS at the rail's head, or PLAN; "
            + "a quest chosen as a click on its row does; card, a quest card's IN THE QUEST WEB → clicked (the filters that would hide it cleared, its row focused); "
            + "search, the words typed into its field (alone, the field emptied); chip, a filter clicked; trader, a portrait clicked (alone, the trader filter lifted); "
            + "scroll and details, the list's or the details' scroller at its top, its end or that many DIP down; tile, a tile in the web clicked; focus, a tile "
            + "in the web given the keyboard's focus and brought into view; web, the web's scroller at its left or right end, its top or foot, or that many DIP "
            + "across and down; esc, Esc as the window takes it (in the field, the field's); "
            + "pointer, the pointer onto the list or off it, as its events do (a layout from the logs waits while it is on); "
            + "map, the map menu's choice (all, All maps); filters clear, Clear filters clicked; ask, a question asked: What do I still need? or What does "
            + "it open? for the quest (alone, the chosen one), Kappa's What's left?, an unlock row's What do I still need? (the n-th, from 1); answer clear, "
            + "Clear answer clicked; later, Show or Hide later quests clicked; done, the goal graph's done quests shown or folded; graph, First steps or Go to "
            + "goal → clicked (slice 3, 2026-12-18); picture, the details' n-th picture thumbnail clicked (the quest's pictures over the middle, §16), "
            + "or the pictures closed; "
            + "plansearch, Plan shown and the words typed into the search field at the top of its rail (alone, the field emptied); suggestion, the n-th "
            + "row of the search's suggestions clicked (from 1, heads not counted) or the first item's, map's, quest's or trader's, or Down, Up, Enter, Tab or Esc pressed in the field they stand under "
            + "(§18); token clear, the item token's × clicked",
        ["pane"] = "show <quest id or name> | close | open | strip over|off | done | start | width <dip> | step <quest or item, id or name> | back | crumb <n> | items [<n>]: the quest pane "
            + "(docs/QUESTVIEW.md §15) in Plan or Quests: show, a click on the quest as its row, its marker, its tab or a tile takes it (on the shown one, nothing); "
            + "close, ×; open, the strip; strip, the strip as the pointer over it makes it look; done, the done objectives unfolded or folded; start, the pictures of where a chapter that has begun starts; width, the splitter dragged to that width and let go (clamped to the room, kept in details.width); step, a quest chip "
            + "or an item in the pane clicked, its element opened as a step; back, ← Back; crumb, the breadcrumb's n-th part clicked (0, the shown "
            + "quest); items, the n-th Show the items link in the shown details clicked (from 1, 1 without one)",
        ["hotkey"] = "on | off | <action> | refuse <action> | start | record <action> [<combination>] | reset <action> | game [<key> ...] "
            + "| settings [close]: the optional global hotkeys (docs/QUESTVIEW.md §17), never asked of Windows in a script: every "
            + "combination counts as registered but those refused here. on and off, settings' tick; <action> (previous, next, pin, "
            + "pictures, details, zoomIn, zoomOut), its action run as a press of its combination runs it; refuse, Windows refusing that "
            + "action's combination from now on; start, every combination asked again as at a start (a refusal's notice); record, the "
            + "row's box clicked (waiting for a combination) or, with a combination as the game writes keys (LeftControl+LeftAlt+Q), "
            + "that combination pressed in it; reset, its Reset; game, the game's bound keys made up (LeftControl+K K) in place of "
            + "Control.ini's; settings, settings opened for the next snapshot's settings.png, or closed",
        ["raid"] = "show <quest id or name> | next | close | open | done | more | picture <n>|close | rail top|end | left <minutes>: the raid's "
            + "pane (docs/QUESTVIEW.md §8) as the player drives it: show, a quest clicked, which holds it; next, the Next tab; close, its ×; open, "
            + "the strip at the right edge; done, the done objectives' row clicked; more, the fold's; picture, the quest's n-th picture clicked (all of "
            + "them over the map's room, §16), or the pictures closed; rail, the raid's lists scrolled; left, the raid's clock at that many minutes left",
        ["pictures"] = "open <quest id or name> [<k>] | grid | large <k> | next | previous | close: a quest's pictures over the middle "
            + "(docs/QUESTVIEW.md §16): open, its k-th picture's thumbnail clicked (the first without one; out of a raid it pins the quest first); grid, "
            + "All pictures; large, the k-th picture clicked in All pictures; next and previous, Right and Left in One large; close, ← Back",
        ["wiki"] = "demo <quest id or name> | active [...] | pictures shown|loading|failed|offline|mixed | off: made-up raid briefs and "
            + "wiki pictures (drawn here, never the game's) for those quests (active: every quest the log shows active) in place of the corrections file's (docs/QUESTVIEW.md §9, §10), "
            + "their pictures shown, loading, failed, offline with none kept, or mixed (each set's first shown, its second failed, the rest "
            + "loading); off, the corrections file's again",
        ["story"] = "words <chapter> <part> (made-up matched objective words) | read <chapter id or name> [done <n>...] [active <n>...] [unread <n>...] [failed <n>...] | fail | age <days> | undo: a made-up reading of the game's story chapter screen, "
            + "as a screenshot taken now would give it, handed to the consumer the story reader will feed (docs/QUESTVIEW.md §19): the parts named done, active, "
            + "unread or failed (numbers from 1, or ranges 1-4), the others not started; a chapter the data doesn't have is told as one that couldn't be read; "
            + "fail, a story chapter screen that couldn't be read at all; age, every story reading of the mode that many days older; "
            + "undo, the standing notice's UNDO clicked, through the code the click calls",
        ["glance"] = "[<n> | reading | nothing]: the made-up in-raid glance's n-th reading (1, a drawer with three items; 2, a body: its slots, an UNSEARCHED rig, "
            + "pockets being searched and a searched backpack) as a raid screenshot of an inventory screen brings it; reading, such a screenshot being read, held until the next "
            + "glance; nothing, its reading over with nothing to show; in a raid only",
        ["tasks"] = "[<n>] [ended]: the Tasks screen's OPERATIONAL table as a screenshot taken now shows it, n made-up tasks (3; at most 9: "
            + "a survival on Streets ending in 25 min, a kill on Customs, a weekly's hand-overs on any map, a kill without a countdown on Shoreline, "
            + "a line of no known kind on Woods, a survival on Interchange, a kill on Lighthouse, a weekly's kill on Reserve, a kill on Ground Zero at 0 % with no single count (the rail's 0%); 7 to 9 bring "
            + "the cue's +N); "
            + "with ended, one more that runs out 3 s later",
        ["tour"] = "end: ends the tour as Esc does (a --dev-view session starts as a first start, and the tour opens by itself)",
        ["textsize"] = "normal | larger | largest: settings' Text size, chosen as its row chooses it and saved in the session's settings; the window's text, "
            + "the map and the smallest window follow at once (a run with --text-scale draws at that factor whatever the step)",
        ["language"] = "<culture>: settings' Language for this run, chosen as its row chooses it and not saved (en-US, de-DE, qps-ploc); the window's "
            + "texts, the desk's among them, follow at once, the game data in the new language a moment later",
        ["wait"] = "<seconds>",
        ["snapshot"] = "<folder>: the window and the map as PNGs, written over what the folder had; %VARIABLES% in it are expanded",
        ["exit"] = "closes the app",
        ["note"] = "<quest id or name> <text>: adds a note to the quest, as the field on its card does (the quest one word or \"quoted\"; \\n in the text breaks the line); not saved",
        ["request"] = "press | write <text> | save | cancel: F11 pressed (what the window shows, with its state, held for a request), the request typed (\\n "
            + "breaks the line), Save (the clipboard left alone in a script) or Cancel; a snapshot while the dialog is up adds its request.png",
        ["review"] = "open [<data folder>] | demo | answer <key> [<value>] | page-key <key> | group | undo | next-quest | picture <n> | off | "
            + "place select | nudge <right> <up> | save | cancel | wrong | add | drag <fx> <fy> | map next | prev | "
            + "list [key <key> | type <text> | filter status|trader|kind <words> | sort <column>] | size <width> <height> | close: "
            + "the review of quest facts, as its button in the developer view opens it (open: on the wiki-check's runs in the data folder, this session's "
            + "--data folder without one; demo: on a made-up run of two quests, written anew into the data folder's wiki-check-demo, the real runs, "
            + "cache and answers untouched); answer, a key as the window takes it (1, 2, right, left, down, shift-up, shift-down, g, z, n, p, esc; "
            + "left with a value saves that fix at once); page-key, the browser view of the card's pictures given the focus, as a click into it "
            + "gives it, and the key pressed inside its page, which passes it back to the window; group, undo and next-quest as G, Z and N; picture, the page's n-th picture shown large, "
            + "off closes it; place, the card's map as its keys do it (select as M, the next place; nudge, the selected place moved that many metres right and "
            + "up as the map is drawn, as the arrows; save as Enter, cancel as Esc, wrong as Del, add as A) or drag, the selected place (else the lit "
            + "objective's first) dragged to those fractions of the map and let go, through the code the pointer calls; map, the quest's next or previous "
            + "map as ] and [; list, the list of checked quests from the card as L, or the card from the list (key, a key as the list takes it: "
            + "down, up, pagedown, pageup, enter, esc, left, right, shift-left, shift-right, backspace; type, words typed into its search; "
            + "filter, a filter chosen by its entry's words, any for all; sort, by a column: status, trader, quest, level, open, answered, agree, "
            + "kinds, lastanswered, page, the same again reversed); size, the window at that size in DIP; close, the window closed",
    };

    private static readonly HashSet<string> ReviewKeys = ["1", "2", "right", "left", "down", "shift-up", "shift-down", "g", "z", "n", "p", "esc"];

    private static readonly HashSet<string> ReviewListKeys = ["down", "up", "pagedown", "pageup", "enter", "esc", "left", "right", "shift-left", "shift-right", "backspace"];

    private static readonly HashSet<string> ReviewListColumns = ["status", "trader", "quest", "level", "open", "answered", "agree", "kinds", "lastanswered", "page"];

    /// <summary>Whether a <c>quests</c> step reads: a known act with what it takes.</summary>
    public static bool QuestsReads(DevStep step) => step.Arg(0, "show").ToLowerInvariant() switch
    {
        "show" or "plan" or "esc" => step.Args.Count <= 1,
        "choose" or "card" or "tile" or "focus" or "open" or "close" => step.Args.Count >= 2,
        "search" or "trader" or "plansearch" => true,
        "suggestion" => step.Args.Count == 2 && (step.Arg(1).ToLowerInvariant() is "down" or "up" or "enter" or "tab" or "esc" or "item" or "map" or "quest" or "trader"
            || int.TryParse(step.Arg(1), NumberStyles.None, CultureInfo.InvariantCulture, out var row) && row >= 1),
        "token" => step.Args.Count == 2 && step.Arg(1).Equals("clear", StringComparison.OrdinalIgnoreCase),
        "story" => step.Args.Count == 1,
        "chapter" => step.Args.Count >= 2,
        "endings" => step.Args.Count == 2,
        "chip" => step.Args.Count == 2 && step.Arg(1).ToLowerInvariant() is "active" or "couldstart" or "done" or "kappa",
        "map" => step.Args.Count >= 2,
        "filters" or "answer" => step.Args.Count == 2 && step.Arg(1).Equals("clear", StringComparison.OrdinalIgnoreCase),
        "later" or "done" => step.Args.Count == 1,
        "graph" => step.Args.Count == 2 && step.Arg(1).ToLowerInvariant() is "first" or "goal",
        "ask" => step.Args.Count >= 2 && step.Arg(1).ToLowerInvariant() switch
        {
            "needs" or "opens" => true,
            "kappa" => step.Args.Count == 2,
            "unlock" => step.Args.Count == 2 || step.Args.Count == 3 && int.TryParse(step.Arg(2), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1,
            _ => false,
        },
        "scroll" or "details" => step.Args.Count == 2 && (step.Arg(1).ToLowerInvariant() is "top" or "end"
            || double.TryParse(step.Arg(1), NumberStyles.Float, CultureInfo.InvariantCulture, out _)),
        "pointer" => step.Args.Count == 2 && step.Arg(1).ToLowerInvariant() is "on" or "off",
        "picture" => step.Args.Count == 2 && (step.Arg(1).Equals("close", StringComparison.OrdinalIgnoreCase)
            || int.TryParse(step.Arg(1), NumberStyles.None, CultureInfo.InvariantCulture, out var k) && k >= 1),
        "web" => step.Args.Count == 2 && step.Arg(1).ToLowerInvariant() is "left" or "right" or "top" or "end"
            || step.Args.Count == 3 && step.Args.Skip(1).All(a => double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out _)),
        _ => false,
    };

    /// <summary>Whether a <c>pictures</c> step reads: a known act with what it takes.</summary>
    public static bool PicturesReads(DevStep step) => step.Arg(0).ToLowerInvariant() switch
    {
        "open" => step.Args.Count >= 2,
        "large" => step.Args.Count == 2 && int.TryParse(step.Arg(1), NumberStyles.None, CultureInfo.InvariantCulture, out var k) && k > 0,
        "grid" or "next" or "previous" or "close" => step.Args.Count == 1,
        _ => false,
    };

    /// <summary>Whether a <c>pane</c> step reads: a known act with what it takes.</summary>
    public static bool PaneReads(DevStep step) => step.Arg(0).ToLowerInvariant() switch
    {
        "width" => step.Args.Count == 2 && double.TryParse(step.Arg(1), NumberStyles.Float, CultureInfo.InvariantCulture, out var w) && w > 0,
        "crumb" => step.Args.Count == 2 && int.TryParse(step.Arg(1), NumberStyles.None, CultureInfo.InvariantCulture, out _),
        "step" => step.Args.Count >= 2,
        "back" or "close" or "open" or "done" or "start" => step.Args.Count == 1,
        "show" => step.Args.Count >= 2,
        "strip" => step.Args.Count == 2 && step.Arg(1) is ("over" or "off"),
        "items" => step.Args.Count == 1 || step.Args.Count == 2 && int.TryParse(step.Arg(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0,
        _ => false,
    };

    /// <summary>Whether a <c>raid</c> step reads: a known act with what it takes.</summary>
    public static bool RaidReads(DevStep step) => step.Arg(0).ToLowerInvariant() switch
    {
        "show" => step.Args.Count >= 2,
        "next" or "close" or "open" or "done" or "more" or "maps" => step.Args.Count == 1,
        "rail" => step.Args.Count == 2 && step.Arg(1).ToLowerInvariant() is "top" or "end",
        "left" => step.Args.Count == 2 && int.TryParse(step.Arg(1), NumberStyles.None, CultureInfo.InvariantCulture, out _),
        "picture" => step.Args.Count == 2 && (step.Arg(1).Equals("close", StringComparison.OrdinalIgnoreCase)
            || int.TryParse(step.Arg(1), NumberStyles.None, CultureInfo.InvariantCulture, out var k) && k >= 1),
        _ => false,
    };

    /// <summary>Whether a <c>wiki</c> step reads.</summary>
    public static bool WikiReads(DevStep step) => step.Arg(0).ToLowerInvariant() switch
    {
        "demo" => step.Args.Count >= 2,
        "pictures" => step.Args.Count == 2 && Enum.TryParse<DevPictureState>(step.Arg(1), ignoreCase: true, out _),
        "off" => step.Args.Count == 1,
        _ => false,
    };

    /// <summary>Whether a <c>review</c> step reads: a known subcommand with what it takes.</summary>
    public static bool ReviewReads(DevStep step) => step.Arg(0).ToLowerInvariant() switch
    {
        "open" => step.Args.Count <= 2,
        "demo" or "group" or "undo" or "next-quest" or "close" => step.Args.Count == 1,
        "page-key" => step.Args.Count == 2 && ReviewKeys.Contains(step.Arg(1).ToLowerInvariant()),
        "answer" => step.Args.Count >= 2 && ReviewKeys.Contains(step.Arg(1).ToLowerInvariant()) && (step.Args.Count == 2 || step.Arg(1).Equals("left", StringComparison.OrdinalIgnoreCase)),
        "picture" => step.Args.Count == 2 && (step.Arg(1) == "off" || int.TryParse(step.Arg(1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1),
        "place" => step.Args.Count >= 2 && step.Arg(1).ToLowerInvariant() switch
        {
            "select" or "save" or "cancel" or "wrong" or "add" => step.Args.Count == 2,
            "nudge" or "drag" => step.Args.Count == 4 && double.TryParse(step.Arg(2), NumberStyles.Float, CultureInfo.InvariantCulture, out _)
                                 && double.TryParse(step.Arg(3), NumberStyles.Float, CultureInfo.InvariantCulture, out _),
            _ => false,
        },
        "map" => step.Args.Count == 2 && step.Arg(1).ToLowerInvariant() is "next" or "prev",
        "list" => step.Args.Count == 1 || step.Arg(1).ToLowerInvariant() switch
        {
            "key" => step.Args.Count == 3 && ReviewListKeys.Contains(step.Arg(2).ToLowerInvariant()),
            "type" => step.Args.Count >= 3,
            "filter" => step.Args.Count >= 4 && step.Arg(2).ToLowerInvariant() is "status" or "trader" or "kind",
            "sort" => step.Args.Count == 3 && ReviewListColumns.Contains(step.Arg(2).ToLowerInvariant()),
            _ => false,
        },
        "size" => step.Args.Count == 3 && int.TryParse(step.Arg(1), NumberStyles.None, CultureInfo.InvariantCulture, out var w) && w >= 400
                  && int.TryParse(step.Arg(2), NumberStyles.None, CultureInfo.InvariantCulture, out var h) && h >= 300,
        _ => false,
    };

    /// <summary>
    /// A <c>note</c> step's quest and words: the first word is the quest (its id or its name, "quoted" when the name has
    /// spaces), the rest of the line is the note, where "\n" breaks the line. Null without both.
    /// </summary>
    public static (string Quest, string Text)? Note(DevStep step) =>
        step.Args.Count < 2 ? null : (step.Args[0], string.Join(' ', step.Args.Skip(1)).Replace("\\n", "\n", StringComparison.Ordinal));

    /// <summary>What a "request" step does, or null where it reads as none; "write" has its words.</summary>
    public static (string Act, string Text)? RequestOf(DevStep step) => step.Arg(0).ToLowerInvariant() switch
    {
        "write" when step.Args.Count > 1 => ("write", string.Join(' ', step.Args.Skip(1)).Replace("\\n", "\n", StringComparison.Ordinal)),
        var act and ("press" or "save" or "cancel") when step.Args.Count == 1 => (act, ""),
        _ => null,
    };

    /// <summary>
    /// An "exits" step's rows, in the order the list shows them: each name, and whether the game marks it "??:??:??" (the
    /// name ends in "?", which goes; "ZB-1013?"). Null for "exits all": every extract of the raid's map for the side,
    /// none marked. Empty without names.
    /// </summary>
    public static IReadOnlyList<(string Name, bool Marked)>? ExitsOf(DevStep step) =>
        step.Args is [var only] && only.Equals("all", StringComparison.OrdinalIgnoreCase) ? null
            : step.Args.Select(a => a.Trim()).Where(a => a.TrimEnd('?').Length > 0)
                .Select(a => a.EndsWith('?') ? (a.TrimEnd('?').TrimEnd(), true) : (a, false)).ToList();

    /// <summary>
    /// A "tasks" step's made-up operational tasks (owner, 2026-10-19, B): how many (3 without a number, at most 9, so the
    /// cue's last place can say "+N": QA pass of 2026-10-19, F3; the ninth the rail's "0%": UI QA re-check of 94591a5, F3) and whether one more runs out at once ("ended"). Null for
    /// any other word.
    /// </summary>
    /// <summary>A "story" step (docs/QUESTVIEW.md §19): read with its chapter and the parts named done, active and unread;
    /// fail; or age with its days. Null for anything else.</summary>
    public static DevStory? StoryOf(DevStep step)
    {
        switch (step.Arg(0).ToLowerInvariant())
        {
            case "fail" when step.Args.Count == 1:
                return new DevStory(DevStoryAct.Fail, "", [], [], [], 0);
            case "undo" when step.Args.Count == 1:
                return new DevStory(DevStoryAct.Undo, "", [], [], [], 0);
            case "age" when step.Args.Count == 2 && double.TryParse(step.Arg(1), NumberStyles.Float, CultureInfo.InvariantCulture, out var days) && days >= 0:
                return new DevStory(DevStoryAct.Age, "", [], [], [], days);
            case "words" when step.Args.Count == 3 && int.TryParse(step.Arg(2), NumberStyles.None, CultureInfo.InvariantCulture, out var part) && part > 0:
                return new DevStory(DevStoryAct.Read, step.Arg(1), [], [part], [], 0) { WithWords = true };
            case "read" when step.Args.Count >= 2:
                var lists = new Dictionary<string, List<int>> { ["done"] = [], ["active"] = [], ["unread"] = [], ["failed"] = [] };
                List<int>? into = null;
                foreach (var arg in step.Args.Skip(2))
                {
                    if (lists.TryGetValue(arg.ToLowerInvariant(), out var list))
                        into = list;
                    else if (into is null || Parts(arg) is not { } parts)
                        return null;
                    else
                        into.AddRange(parts);
                }
                return new DevStory(DevStoryAct.Read, step.Arg(1), lists["done"], lists["active"], lists["unread"], 0) { Failed = lists["failed"] };
            default:
                return null;
        }

        // "4", or a range "1-4" (an en dash too).
        static IEnumerable<int>? Parts(string arg)
        {
            var ends = arg.Split('-', '–');
            if (ends.Length is < 1 or > 2 || !ends.All(e => int.TryParse(e, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 1))
                return null;
            var first = int.Parse(ends[0], CultureInfo.InvariantCulture);
            var last = int.Parse(ends[^1], CultureInfo.InvariantCulture);
            return last < first ? null : Enumerable.Range(first, last - first + 1);
        }
    }

    public static (int Count, bool Ended)? TasksOf(DevStep step)
    {
        var count = 3;
        var ended = false;
        foreach (var arg in step.Args)
        {
            if (arg.Equals("ended", StringComparison.OrdinalIgnoreCase))
                ended = true;
            else if (int.TryParse(arg, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n <= MostExampleTasks)
                count = n;
            else
                return null;
        }
        return (count, ended);
    }

    /// <summary>What a "desk" step does: shows a made-up reading, points at a cell, pins, unpins, clicks (copies) or picks
    /// one, sets the copy's rule, goes back to Plan or to the desk, or clicks a pinned line in the rail's foot. (Until
    /// 2026-10-25 "open" clicked a folded region's name; the fold is gone.)</summary>
    public enum DeskAct
    {
        Reading,
        Point,
        Plan,
        Show,
        ShowPin,
        Pin,
        Unpin,
        UnpinAll,
        Copy,
        Pick,
        Rule,
        Prices,
        Clear,
        Read,
        Remove,
        FocusRemove,
    }

    /// <summary>A "desk" step's parts: the act; the reading; the region and the cell's grid place (−1, −1 for its first
    /// cell) or slot; a pick's candidate or a pinned line (from 1); a rule ("match", "under:3", "over:2").</summary>
    public sealed record DeskStep(DeskAct Act, int Reading = 0, string Region = "", int I = 0, int J = 0)
    {
        public string? Slot { get; init; }

        public int N { get; init; }

        public string? Rule { get; init; }

        /// <summary>The pictures looked at in the first frame after the step, before and after it ("desk probe &lt;n&gt;",
        /// "desk prices").</summary>
        public bool Probe { get; init; }
    }

    /// <summary>
    /// A "desk" step (step B of the stash desk, 2026-10-19; step C, 2026-10-19): "desk [&lt;n&gt;]" the made-up desk's
    /// reading n (1 without a number, at most 3), "desk point
    /// &lt;region&gt; [&lt;i&gt; &lt;j&gt; | &lt;slot&gt;]" the pointer on its cell at that grid place or slot (alone, its first
    /// cell), "desk pin …" the cell right-clicked, "desk copy …" the cell clicked, "desk unpin [&lt;region&gt; &lt;i&gt; &lt;j&gt; |
    /// all]" a pin clicked (all, or nothing named: every pin), "desk pick &lt;region&gt; &lt;i&gt; &lt;j&gt; | &lt;slot&gt; &lt;n&gt;" a
    /// "?" cell's n-th candidate clicked on its card, "desk rule match | under:&lt;n&gt; | over:&lt;n&gt;" the copy's rule, "desk
    /// plan" and "desk show" PLAN and DESK clicked, "desk show &lt;n&gt;" the n-th pinned line in the rail's foot clicked, from
    /// the top (UI QA pass of the second round, F3, 2026-10-19), so its card shows whole. "desk prices" the made-up desk's
    /// flea prices a tenth up, as the session's new prices bring them, and "desk probe &lt;n&gt;" its reading
    /// n: each says how many of the page's pictures the first frame after it drew (2026-10-26). "desk clear" settings'
    /// CLEAR THE DESK clicked, settings opened around it as the player has it, the click closing it (2026-11-01; until
    /// 2026-10-27 "desk clear" and "desk undo" were CLEAR in the desk's head and its UNDO, which went with them). A region
    /// is its key (loadout, rig,
    /// pockets, special, backpack, pouch, stash) or a window's title (zhuk); a slot its key (headwear, armband). Null for
    /// anything else. "desk read &lt;n&gt; [&lt;ms&gt;]" stages the made-up desk's reading n as a screenshot's reading under way
    /// brings it (owner, 2026-11-04, D1 C + D): the status bar's READING at once, the outline 0.3 s in, then a region every
    /// &lt;ms&gt; (600 without), then the page in hand; over no page (C) or over the page up (D). "desk remove &lt;window&gt;"
    /// the × at a window's head clicked, "desk remove &lt;window&gt; focus" the keyboard put on it (owner, 2026-12-22).
    /// </summary>
    public static DeskStep? DeskOf(DevStep step)
    {
        static bool Number(string text, out int n) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out n);
        static bool Is(string text, string word) => text.Equals(word, StringComparison.OrdinalIgnoreCase);
        static DeskAct? CellAct(string verb) => Is(verb, "point") ? DeskAct.Point : Is(verb, "pin") ? DeskAct.Pin : Is(verb, "copy") ? DeskAct.Copy
            : Is(verb, "unpin") ? DeskAct.Unpin : null;
        return step.Args switch
        {
            [] => new DeskStep(DeskAct.Reading, 1),
            [var n] when Number(n, out var reading) && reading is >= 1 and <= 3 => new DeskStep(DeskAct.Reading, reading),
            [var probe, var n] when Is(probe, "probe") && Number(n, out var reading) && reading is >= 1 and <= 3 => new DeskStep(DeskAct.Reading, reading) { Probe = true },
            [var prices] when Is(prices, "prices") => new DeskStep(DeskAct.Prices) { Probe = true },
            [var clear] when Is(clear, "clear") => new DeskStep(DeskAct.Clear),
            [var remove, var window] when Is(remove, "remove") => new DeskStep(DeskAct.Remove, 0, window.ToLowerInvariant()),
            [var remove, var window, var focus] when Is(remove, "remove") && Is(focus, "focus") => new DeskStep(DeskAct.FocusRemove, 0, window.ToLowerInvariant()),
            [var read, var n] when Is(read, "read") && Number(n, out var reading) && reading is >= 1 and <= 4 => new DeskStep(DeskAct.Read, reading) { N = 600 },
            [var read, var n, var ms] when Is(read, "read") && Number(n, out var reading) && reading is >= 1 and <= 4 && Number(ms, out var each) && each is >= 50 and <= 10000
                => new DeskStep(DeskAct.Read, reading) { N = each },
            [var plan] when Is(plan, "plan") => new DeskStep(DeskAct.Plan),
            [var show] when Is(show, "show") => new DeskStep(DeskAct.Show),
            [var show, var n] when Is(show, "show") && Number(n, out var line) && line >= 1 => new DeskStep(DeskAct.ShowPin) { N = line },
            [var unpin] when Is(unpin, "unpin") => new DeskStep(DeskAct.UnpinAll),
            [var unpin, var all] when Is(unpin, "unpin") && Is(all, "all") => new DeskStep(DeskAct.UnpinAll),
            [var rule, var said] when Is(rule, "rule") && Core.Desk.DeskCopyRule.Parse(said) is { } parsed => new DeskStep(DeskAct.Rule) { Rule = parsed.Format() },
            [var verb, var region] when CellAct(verb) is { } act && act != DeskAct.Unpin => new DeskStep(act, 0, region.ToLowerInvariant(), -1, -1),
            [var verb, var region, var slot] when CellAct(verb) is { } act && !Number(slot, out _) => new DeskStep(act, 0, region.ToLowerInvariant()) { Slot = slot.ToLowerInvariant() },
            [var verb, var region, var i, var j] when CellAct(verb) is { } act && Number(i, out var x) && Number(j, out var y)
                => new DeskStep(act, 0, region.ToLowerInvariant(), x, y),
            [var pick, var region, var slot, var n] when Is(pick, "pick") && !Number(slot, out _) && Number(n, out var nth) && nth >= 1
                => new DeskStep(DeskAct.Pick, 0, region.ToLowerInvariant()) { Slot = slot.ToLowerInvariant(), N = nth },
            [var pick, var region, var i, var j, var n] when Is(pick, "pick") && Number(i, out var x) && Number(j, out var y) && Number(n, out var nth) && nth >= 1
                => new DeskStep(DeskAct.Pick, 0, region.ToLowerInvariant(), x, y) { N = nth },
            _ => null,
        };
    }

    /// <summary>
    /// A "glance" step's reading of the made-up in-raid glance (owner, 2026-10-19; docs/DESIGN.md §4, *The in-raid glance*):
    /// 1 without a number, 1 or 2; <see cref="GlanceReading"/> while its screenshot is read, <see cref="GlanceNothing"/> when
    /// that reading ends with nothing to show (owner, 2026-12-22); null for anything else.
    /// </summary>
    public static int? GlanceOf(DevStep step) => step.Args switch
    {
        [] => 1,
        [var n] when int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out var reading) && reading is 1 or 2 => reading,
        [var word] when word.Equals("reading", StringComparison.OrdinalIgnoreCase) => GlanceReading,
        [var word] when word.Equals("nothing", StringComparison.OrdinalIgnoreCase) => GlanceNothing,
        _ => null,
    };

    /// <summary>"glance reading".</summary>
    public const int GlanceReading = 0;

    /// <summary>"glance nothing".</summary>
    public const int GlanceNothing = -1;

    /// <summary>The most made-up tasks a "tasks" step takes: the session's table has nine (GameSession.ReadExampleTasksAsync).</summary>
    public const int MostExampleTasks = 9;

    /// <summary>The steps of settings' Text size a "textsize" step takes, as shturmap.db keeps them (Rules.TextSize).</summary>
    public static IReadOnlyList<string> TextSizes { get; } = ["normal", "larger", "largest"];

    /// <summary>
    /// A "textsize" step's step of settings' Text size (QA pass of 2026-10-19, F4: no step chose one live, so the
    /// setting's change while Shturmap runs couldn't be pictured), lower case; null for anything else.
    /// </summary>
    public static string? TextSizeOf(DevStep step) =>
        step.Args is [var only] && TextSizes.FirstOrDefault(t => t.Equals(only, StringComparison.OrdinalIgnoreCase)) is { } size ? size : null;

    /// <summary>
    /// A "language" step's culture, as --culture takes it ("de-DE", "en", "qps-ploc"; release QA pass of 2026-10-19, F1: no
    /// step switched the language while a desk's cards were up, so the switch couldn't be pictured with them); null for
    /// anything that isn't one culture's name. Whether Windows knows it, the window says.
    /// </summary>
    public static string? LanguageOf(DevStep step) =>
        step.Args is [var only] && System.Text.RegularExpressions.Regex.IsMatch(only, "^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})*$") ? only : null;

    /// <summary>What a "whatsnew" step does with the card: the pointer onto a line (or, with none, off the card), a tap
    /// on a line, or the pointer off the line it is on.</summary>
    public enum WhatsNewAct
    {
        Point,
        Click,
        Leave,
    }

    /// <summary>
    /// "whatsnew [&lt;n&gt;]", "whatsnew click &lt;n&gt;", "whatsnew leave", each after a version if it names one
    /// (<see cref="WhatsNewVersionOf"/>): what the step does, and the line it is about, counted from 1 (0: none). Null
    /// for a click without a line.
    /// </summary>
    public static (WhatsNewAct Act, int Line)? WhatsNewOf(DevStep step)
    {
        var at = WhatsNewVersionOf(step) is null ? 0 : 1;
        return step.Arg(at).ToLowerInvariant() switch
        {
            "click" => step.Number(at + 1) >= 1 ? (WhatsNewAct.Click, (int)step.Number(at + 1)) : null,
            "leave" => (WhatsNewAct.Leave, 0),
            _ => (WhatsNewAct.Point, (int)step.Number(at, 0)),
        };
    }

    /// <summary>
    /// The version a "whatsnew" step names before what it does ("whatsnew 0.4.0 2"; owner, 2026-10-15, D10: a script
    /// reaches an older version's lines, 0.4.0's extracts preview among them), as docs/whats-new.md heads its section;
    /// null for the newest version's card. A version has a dot, so a line's number is never taken for one; a suffix (0.9.0-beta.1) is part of it.
    /// </summary>
    public static string? WhatsNewVersionOf(DevStep step) =>
        step.Args.Count > 0 && step.Args[0].Contains('.', StringComparison.Ordinal) && Version.TryParse(step.Args[0].Split('-', '+')[0], out _) ? step.Args[0] : null;

    /// <summary>
    /// A "show" step's quest, and whether its card is held at the quest's own row ("show Dandies at row"; owner,
    /// 2026-10-15, D10), as a click on the row holds it, rather than where --show-quest puts it. Null without a quest.
    /// </summary>
    public static (string Quest, bool AtRow)? ShowOf(DevStep step)
    {
        var atRow = step.Args.Count > 2 && step.Args[^2].Equals("at", StringComparison.OrdinalIgnoreCase)
            && step.Args[^1].Equals("row", StringComparison.OrdinalIgnoreCase);
        var quest = string.Join(' ', atRow ? step.Args.Take(step.Args.Count - 2) : step.Args);
        return quest.Length == 0 ? null : (quest, atRow);
    }

    // The keys a "key" step names: those of the quest rows and the pane's tabs.
    private static readonly HashSet<string> KeyNames = new(StringComparer.OrdinalIgnoreCase) { "up", "down", "left", "right", "enter", "space" };

    /// <summary>The words a "focus" step knows, and the x:Name in MainWindow.xaml each stands for; any other word is
    /// taken for an x:Name itself.</summary>
    public static IReadOnlyDictionary<string, string> FocusParts { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["help"] = "HelpButton",
        ["feedback"] = "FeedbackButton",
        ["settings"] = "SettingsButton",
        ["map"] = "Map",
        ["rail"] = "Rail",
    };

    /// <summary>
    /// The control a "focus" step moves the keyboard focus to, by its x:Name (QA pass, 2026-10-15: no step could focus a
    /// status bar button, so no still showed a focus ring). Null without one.
    /// </summary>
    public static string? FocusOf(DevStep step) =>
        step.Args.Count != 1 ? null : FocusParts.GetValueOrDefault(step.Args[0]) ?? step.Args[0];

    /// <summary>
    /// A "pointer" step's place on the map, as fractions of its size (0 to 1 each way; "pointer 0.4 0.5"), or null for
    /// "pointer leave": the mouse off the map. A step with anything else doesn't get past <see cref="Parse"/>.
    /// </summary>
    public static (double X, double Y)? PointerOf(DevStep step) =>
        step.Args is [var x, var y]
        && double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out var fx) && fx is >= 0 and <= 1
        && double.TryParse(y, NumberStyles.Float, CultureInfo.InvariantCulture, out var fy) && fy is >= 0 and <= 1
            ? (fx, fy)
            : null;

    // Whether a "pointer" step says where: two fractions, or "leave".
    private static bool PointerReads(DevStep step) =>
        PointerOf(step) is not null || step.Args is [var only] && only.Equals("leave", StringComparison.OrdinalIgnoreCase);

    /// <summary>What a "deco" step does with one of Halloween's figures: the pointer comes over it, or clicks it; or the hit
    /// test's findings over the decoration.</summary>
    public enum DecoAct
    {
        Hover,
        Click,
        Hits,
    }

    /// <summary>The figures a "deco" step names: the spider, a tombstone, a cross, the pumpkin.</summary>
    public static IReadOnlyList<string> DecoFigures { get; } = ["spider", "stone", "cross", "pumpkin"];

    /// <summary>
    /// A "deco" step (owner, 2026-11-01: Halloween's figures answer the pointer; docs/DESIGN.md "Halloween", *The reactions*):
    /// "deco spider hover", "deco stone 2 click", "deco pumpkin click", the figure in lower case and which of its kind
    /// standing, from the left (1 without a number; the spider and the pumpkin are one each), or "deco hits". Null for
    /// anything else.
    /// </summary>
    public static (DecoAct Act, string Figure, int N)? DecoOf(DevStep step)
    {
        static DecoAct? Touch(string word) =>
            word.Equals("hover", StringComparison.OrdinalIgnoreCase) ? DecoAct.Hover
            : word.Equals("click", StringComparison.OrdinalIgnoreCase) ? DecoAct.Click
            : null;
        static string? Figure(string word) => DecoFigures.FirstOrDefault(f => f.Equals(word, StringComparison.OrdinalIgnoreCase));
        return step.Args switch
        {
            [var hits] when hits.Equals("hits", StringComparison.OrdinalIgnoreCase) => (DecoAct.Hits, "", 0),
            [var figure, var touch] when Figure(figure) is { } f && Touch(touch) is { } act => (act, f, 1),
            [var figure, var n, var touch] when Figure(figure) is { } f && f is "stone" or "cross"
                && int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out var nth) && nth >= 1 && Touch(touch) is { } act => (act, f, nth),
            _ => null,
        };
    }

    /// <summary>
    /// Whether the next step follows at once. The pointer's steps (hover, point, pointer, trail, cards, lit, deco, and What's
    /// New's click and leave) and "wait" write nothing for the app to read, and what they check is a matter of tenths of a
    /// second; after every other step the app is given 0.3 s, as it reads the logs about twice a second.
    /// </summary>
    public static bool FollowsAtOnce(DevStep step) =>
        step.Verb is "hover" or "point" or "pointer" or "trail" or "cards" or "lit" or "deco" or "wait"
        || step.Verb == "whatsnew" && WhatsNewOf(step) is { Act: WhatsNewAct.Click or WhatsNewAct.Leave };

    /// <summary>A folder a step names, with its %VARIABLES% expanded: a script kept in the repository names no user's
    /// folder ("%TEMP%\shturmap-qa\t0"). One left relative is in the app's working folder, %USERPROFILE%.</summary>
    public static string Folder(string folder) => Environment.ExpandEnvironmentVariables(folder);

    public static (IReadOnlyList<DevStep> Steps, IReadOnlyList<string> Errors) Parse(string text)
    {
        var steps = new List<DevStep>();
        var errors = new List<string>();
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var hash = line.IndexOf('#');
            if (hash >= 0)
                line = line[..hash];
            var words = Words(line);
            if (words.Count == 0)
                continue;
            var verb = words[0].ToLowerInvariant();
            if (!Verbs.ContainsKey(verb))
            {
                errors.Add($"line {i + 1}: unknown step '{words[0]}'");
                continue;
            }
            var step = new DevStep(i + 1, verb, words.Skip(1).ToList());
            if (verb == "whatsnew" && WhatsNewOf(step) is null)
            {
                errors.Add($"line {i + 1}: 'whatsnew click' needs the line's number, from 1");
                continue;
            }
            if (verb == "pointer" && !PointerReads(step))
            {
                errors.Add($"line {i + 1}: 'pointer' takes where on the map, two fractions of its size from 0 to 1 ('pointer 0.4 0.5'), or 'leave'");
                continue;
            }
            if (verb == "tasks" && TasksOf(step) is null)
            {
                errors.Add($"line {i + 1}: 'tasks' takes how many (0 to {MostExampleTasks}) and 'ended'");
                continue;
            }
            if (verb == "review" && !ReviewReads(step))
            {
                errors.Add($"line {i + 1}: 'review' takes open [<data folder>], demo, answer <key> [<value>], page-key <key>, group, undo, next-quest, picture <n> | off, "
                    + "place select | nudge <right> <up> | save | cancel | wrong | add | drag <fx> <fy>, map next | prev, size <width> <height> or close");
                continue;
            }
            if (verb == "desk" && DeskOf(step) is null)
            {
                errors.Add($"line {i + 1}: 'desk' takes a reading (1 to 3), 'point|pin|copy <region> [<i> <j> | <slot>]', 'unpin [<region> <i> <j> | all]', "
                    + "'pick <region> <i> <j> | <slot> <n>', 'rule match|under:<n>|over:<n>', 'plan', 'show [<n>]', 'remove <window> [focus]', 'prices', 'probe <n>' or 'clear'");
                continue;
            }
            if (verb == "quests" && !QuestsReads(step))
            {
                errors.Add($"line {i + 1}: 'quests' takes show, plan, choose <quest>, card <quest>, search [<text>], chip active|couldstart|done|kappa, trader [<name>], story, chapter <chapter>, open|close <chapter>, "
                    + "map <name>|all, filters clear, scroll top|end|<dip>, details top|end|<dip>, tile <quest>, focus <quest>, endings <key>, web left|right|top|end|<x> <y>, esc, "
                    + "pointer on|off, ask needs|opens [<quest>], ask kappa, ask unlock [<n>], answer clear, later, done, graph first|goal, picture <n>|close, "
                    + "plansearch [<text>], suggestion <n>|item|map|quest|trader|down|up|enter|tab|esc or token clear");
                continue;
            }
            if (verb == "pictures" && !PicturesReads(step))
            {
                errors.Add($"line {i + 1}: 'pictures' takes open <quest> [<k>], grid, large <k>, next, previous or close");
                continue;
            }
            if (verb == "pane" && !PaneReads(step))
            {
                errors.Add($"line {i + 1}: 'pane' takes show <quest>, close, open, done, width <dip>, step <quest or item>, back, crumb <n> or items [<n>]");
                continue;
            }
            if (verb == "raid" && !RaidReads(step))
            {
                errors.Add($"line {i + 1}: 'raid' takes show <quest>, next, close, open, done, more, picture <n>|close, rail top|end or left <minutes>");
                continue;
            }
            if (verb == "wiki" && !WikiReads(step))
            {
                errors.Add($"line {i + 1}: 'wiki' takes demo <quest> [<quest> ...], pictures shown|loading|failed|offline|mixed or off");
                continue;
            }
            if (verb == "story" && StoryOf(step) is null)
            {
                errors.Add($"line {i + 1}: 'story' takes words <chapter> <part>, read <chapter> [done <n>...] [active <n>...] [unread <n>...] [failed <n>...], fail, age <days> or undo");
                continue;
            }
            if (verb == "request" && RequestOf(step) is null)
            {
                errors.Add($"line {i + 1}: 'request' takes press, write <text>, save or cancel");
                continue;
            }
            if (verb == "glance" && GlanceOf(step) is null)
            {
                errors.Add($"line {i + 1}: 'glance' takes a reading, 1 or 2, or 'reading' or 'nothing'");
                continue;
            }
            if (verb == "textsize" && TextSizeOf(step) is null)
            {
                errors.Add($"line {i + 1}: 'textsize' takes normal, larger or largest");
                continue;
            }
            if (verb == "language" && LanguageOf(step) is null)
            {
                errors.Add($"line {i + 1}: 'language' takes a culture (en-US, de-DE, qps-ploc)");
                continue;
            }
            if (verb == "tour" && !step.Arg(0).Equals("end", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"line {i + 1}: 'tour' takes 'end'");
                continue;
            }
            if (verb == "exits" && ExitsOf(step) is { Count: 0 })
            {
                errors.Add($"line {i + 1}: 'exits' needs the extracts' names, or 'all'");
                continue;
            }
            if (verb == "show" && ShowOf(step) is null)
            {
                errors.Add($"line {i + 1}: 'show' needs a quest's name");
                continue;
            }
            if (verb == "key" && (step.Args.Count != 1 || !KeyNames.Contains(step.Args[0])))
            {
                errors.Add($"line {i + 1}: 'key' takes one of up, down, left, right, enter or space");
                continue;
            }
            if (verb == "focus" && FocusOf(step) is null)
            {
                errors.Add($"line {i + 1}: 'focus' takes one of help, feedback, settings, map, rail or a control's x:Name");
                continue;
            }
            if (verb == "deco" && DecoOf(step) is null)
            {
                errors.Add($"line {i + 1}: 'deco' takes spider, stone [<n>], cross [<n>] or pumpkin, then hover or click; or hits");
                continue;
            }
            steps.Add(step);
        }
        return (steps, errors);
    }

    // Space-separated words; "double quotes" keep spaces inside a word.
    private static List<string> Words(string line)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        var quoted = false;
        var any = false;
        foreach (var ch in line)
        {
            if (ch == '"')
            {
                quoted = !quoted;
                any = true;
            }
            else if (char.IsWhiteSpace(ch) && !quoted)
            {
                if (any)
                    words.Add(word.ToString());
                word.Clear();
                any = false;
            }
            else
            {
                word.Append(ch);
                any = true;
            }
        }
        if (any)
            words.Add(word.ToString());
        return words;
    }
}
/// <summary>What a "story" step does (docs/QUESTVIEW.md §19).</summary>
public enum DevStoryAct
{
    Read,
    Fail,
    Age,
    Undo,
}

/// <summary>A "story" step: a made-up reading of a chapter (its parts done, active, unread, failed by number from 1), a failed one,
/// or the readings aged by days.</summary>
public sealed record DevStory(DevStoryAct Act, string Chapter, IReadOnlyList<int> Done, IReadOnlyList<int> Active, IReadOnlyList<int> Unread, double Days)
{
    public bool WithWords { get; init; }

    public IReadOnlyList<int> Failed { get; init; } = [];
}
#endif
