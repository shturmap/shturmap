using System.Diagnostics;
using Shturmap.Core.Logs;
using Shturmap.Core.Raid;
using Shturmap.Data.Http;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Install;
using Shturmap.Game.Logs;
using Shturmap.Game.Settings;

// Numbers and dates in the language of Shturmap's own texts, as in the app (UiLanguage).
Shturmap.Core.UiLanguage.Apply();

// "--data <folder>" anywhere: that data folder instead of the developer one (%LOCALAPPDATA%\Shturmap-dev); the
// installed release's is "--data %LOCALAPPDATA%\Shturmap" (docs/DESIGN.md §8, "Data folders").
if (Array.IndexOf(args, "--data") is var dataAt and >= 0 && dataAt + 1 < args.Length)
{
    Shturmap.Session.AppPaths.Use(Shturmap.Session.DataFolderKind.Custom, Environment.ExpandEnvironmentVariables(args[dataAt + 1]));
    args = [.. args[..dataAt], .. args[(dataAt + 2)..]];
}

var command = args.FirstOrDefault() ?? "help";
switch (command)
{
    case "locate":
        Locate();
        break;
    case "replay":
        Replay(args.ElementAtOrDefault(1));
        break;
    case "data":
        await Data(args.ElementAtOrDefault(1) ?? "pve", args.ElementAtOrDefault(2) ?? "en");
        break;
    case "render":
        await Render(args.ElementAtOrDefault(1) ?? "streets-of-tarkov", args.ElementAtOrDefault(2) ?? "map.png", args.Skip(3).ToList());
        break;
    case "frames":
        await Shturmap.Cli.Frames.RunAsync(args.Skip(1).ToList());
        break;
    case "grid":
        await Grid();
        break;
    case "watch":
        await Watch(int.TryParse(args.ElementAtOrDefault(1), out var seconds) ? seconds : 20);
        break;
    case "simulate":
        await Simulate();
        break;
    case "quests":
        await Quests(args.ElementAtOrDefault(1) ?? "pve");
        break;
    case "spawns":
        await Spawns(args.ElementAtOrDefault(1) ?? "pve");
        break;
    case "synopses":
        await Synopses(args.ElementAtOrDefault(1) ?? "pve");
        break;
    case "effort":
        await Effort(args.ElementAtOrDefault(1) ?? "pve");
        break;
    case "bring":
        await Bring(args.ElementAtOrDefault(1) ?? "pve");
        break;
    case "handovers":
        await HandoversAudit(args.ElementAtOrDefault(1) ?? "pve");
        break;
    case "stash":
        await Shturmap.Cli.Stash.StashSpike.RunAsync(args.Skip(1).ToList());
        break;
    case "tasks":
        await Shturmap.Cli.Tasks.TasksSpike.RunAsync(args.Skip(1).ToList());
        break;
    case "desk":
        await Shturmap.Cli.Desk.DeskCommand.RunAsync(args.Skip(1).ToList());
        break;
    case "drift":
        await Shturmap.Cli.DriftCommand.RunAsync(args.Skip(1).ToList());
        break;
    case "wiki-check":
        await Shturmap.Cli.WikiCheckCommand.RunAsync(args.Skip(1).ToList());
        break;
    case "quest-run":
        await Shturmap.Cli.QuestRun.QuestRunCommand.RunAsync(args.Skip(1).ToList());
        break;
    case "zones":
        Shturmap.Cli.ZonesCommand.Run(args.Skip(1).ToList());
        break;
    case "ocr-compare":
        await Shturmap.Cli.Ocr.OcrSpike.RunAsync(args.Skip(1).ToList());
        break;
    case "ocr-dump":
        await Shturmap.Cli.Ocr.OcrDump.RunAsync(args.Skip(1).ToList());
        break;
#if DEVTOOLS
    case "study":
        Study(args.ElementAtOrDefault(1));
        break;
#endif
    default:
        Console.WriteLine("""
            shturmap-cli locate              find the game, logs, screenshots and settings on this PC
            shturmap-cli replay [session]    replay a log session (default: newest) through the raid tracker
            shturmap-cli data [mode] [lang]  load tarkov.dev data (mode: pve | regular | seasonal)
            shturmap-cli render <map> <out.png> [screenshot names...] [--focus-item <item id or name>]
                                            draw a map with the positions from screenshot names; --focus-item
                                            draws it as pointing at that item does (a key lights its locks);
                                            --pick <quest name> picks that quest (with the locks of its keys
                                            and the bosses it targets); --point-exit <extract name> draws it as
                                            pointing at that extract does (a gated one lights its switches, with
                                            the guide to the first); --no-grid without the squad grid; --age <minutes>
                                            the last position that old (its tag and the grid's readout); --pointer
                                            <fx> <fy> the mouse over the map at those fractions of the picture (the
                                            grid's square under it lit and how much lighter, its reference read out)
            shturmap-cli frames <map> <out folder> [--scene list-read|whatsnew-extracts|list-callout|plan|colony] [--every <ms>]
                                [--count <n>] [--fix <x> <y> <z>] [--glide [ms] | --notch [ms] | --step <factor> [ms]
                                | --sway [n]] [--toward <name>] [--viewport <W>x<H>] [--grid off] [--quests all]
                                [--pointer] [--bats] [--seed <n>]
                                            draw a map's animations headless, frame by frame: an extract list just
                                            read (list-read: every other extract lit, two "??:??:??", the rest struck
                                            out, at a PMC spawn or --fix; whatsnew-extracts: What's New's preview, no
                                            position), rung out at t0 and drawn every 100 ms 36 times into
                                            frame-000.png..., with frames.json (each symbol's place, size, state and
                                            animation values as drawn) and summary.txt (what changed frame by frame);
                                            --bats has Halloween's bats carry list-callout's icons; --scene colony is
                                            the colony out of the big cue over the map, 100 ms apart to 3 s (--seed
                                            another flight than the approved one);
                                            --glide moves the view from the whole map to 3x on the position, 1200 ms;
                                            --notch turns the wheel 3 notches in at the position, 300 ms apart, as
                                            the window animates them (every 16 ms by default); --step zooms by
                                            <factor> over 0.2 s at the position as + and − (1.5, 0.667), the zoom
                                            buttons and a double-click (2) do, and again [ms] later if given;
                                            list-callout: list-read's list called from the roll call's band, each
                                            extract flown from its row as the view zooms out (every 33 ms, 260 times);
                                            plan: the map as Plan shows it between raids (every extract, no list, a
                                            position only with --fix); --sway goes back and forth n times (4): a glide
                                            in and back out, then 3 notches in and 3 out, 4.5 s each, and the summary
                                            says how far off its place a symbol stood each time; --toward: glide and
                                            turn the wheel at that symbol's place instead of the position;
                                            --viewport: the view's size instead of 1600x1000 (500x481: the map at
                                            the smallest window, 900x560); --grid off: without the squad grid;
                                            --quests all: every quest active; --pointer: the mouse sweeps the view
                                            from its top left to its bottom right, a step a frame, as the map view
                                            tells the scene (the grid's square under it lit); summary.txt ends with
                                            the frames' drawing times
            shturmap-cli grid                every map's squad grid: its A1 as the app fixes it (GridOrigins) and as the data's
                                            bounds would put it, its squares across and down, flagged NEW (no entry: it
                                            starts at its bounds, add one), MOVED (the bounds now start elsewhere), WIDE
                                            (more than 24 columns), TURNED (a rotation not a multiple of 90°)
            shturmap-cli watch [seconds]     run the companion headless and print what it sees
            shturmap-cli simulate            play a scripted Streets raid against a temporary fake game folder
            shturmap-cli quests [mode]       list active quests with every stored observation behind them
            shturmap-cli spawns [mode]       per map, the spawn zone markers and how far each stands from a real spawn point
            shturmap-cli synopses [mode]     every Plan row's synopsis, with fallbacks, lines over two and rule breaks flagged
            shturmap-cli effort [mode]       every Plan row's effort group and complexity, with unknown targets and types flagged
            shturmap-cli bring [mode]        every map's BRING rows (keys, items, weapons, mods, gear, exit items), with gaps flagged,
                                            and the hand-kept switch exits and flare exits against the data, and the
                                            weapons pictured by a default preset (guns without one flagged)
            shturmap-cli handovers [mode]    which hand-overs fold into the objective that gets their thing, with near misses flagged
            shturmap-cli stash <png|folder>  the 2026-10-11 spike: read stash screenshots and say which quest items they show
                                            (--set keys|quest|all, --truth <file>, --dump <folder> for pictures of the grids found)
            shturmap-cli tasks <png|folder>  the 2026-10-19 spike: read the operational tasks' table from Tasks screenshots (rows,
                                            time left, progress, an expanded row's objectives) and when each expires; a folder
                                            is scored against its truth-<picture>.txt files (--bands prints each band's votes)
            shturmap-cli desk <png|folder>   the stash desk's reading: each page's regions and cells (name or "one of N", count,
                                            condition, figure and source, marks), the head line, the page in hand over the
                                            pictures in order, and the tally against truth-<picture>.txt files (footprints-
                                            <picture>.txt: read whole or split); a raid's inventory screen (by recognition, or
                                            --raid as the in-raid glance reads it) with its LOOT regions, never the page in hand,
                                            and with --plate <w>x<h> laid out as the glance's plate in that room (the app log's);
                                            the data from the cache (--online to ask, --quiet tallies only, --why labels,
                                            --lattice the stash's lines, --audit the DESK line)
            shturmap-cli ocr-dump <png|folder> [--out <folder>]  write local JSON of Windows OCR lines, words, boxes and image size
            shturmap-cli ocr-compare <png|folder>  the 2026-10-19 spike: the cells' labels read by Windows' recognition (as the reader
                                            reads them, and on its crops enlarged otherwise) and by PaddleOCR's recognition models
                                            (--paddle <onnx> <dict>, built with -p:OcrSpike=true), scored against truth-<picture>.txt
                                            files (--truths <folder>) and the whole catalogue, with times and confusions
            shturmap-cli drift [mode]        the cache's tarkov.dev data (in English, as the audits load it) against the snapshot the
                                            dev build kept last (the data folder's data-drift\<mode>-kept.json): what changed past
                                            the thresholds, as the dev build's notice reports it (docs/UPDATES.md); --keep makes
                                            the cache's the kept one, --save <file> writes its snapshot to a file
            shturmap-cli drift <old.json> <new.json>  two snapshot files against each other
            shturmap-cli wiki-check --trader <name> | all [--out <folder>]  a trader's (or every trader's) PvE quests in
                                            tarkov.dev's data against their pages on the Escape from Tarkov wiki, fact by
                                            fact (unlocks, loyalty, level, maps, hand-overs, keys, Kappa): claims.jsonl
                                            (each with the wiki revision and the tarkov.dev file it came from, and the rule
                                            that settled it) and summary.txt in the out folder, outside the repository, by
                                            default the data folder's wiki-check\<trader>, which the developer view's
                                            review window reads; pages kept by revision in the shared cache's wiki folder,
                                            and the pictures of pages with open claims listed in its images folder
                                            (their addresses and credits, not the pictures); the quest
                                            history read only
            shturmap-cli quest-run [--offline]  read both modes, the wiki index and changed pages, game zones and both
                                            histories; source provenance, per-run manifest and summary in the data
                                            folder's quest-run folder, outside the repository; --offline uses caches;
                                            report\index.html is the self-contained overview (also with --as-of <run>)
            shturmap-cli quest-run publish [--to <path>]  copy the newest finished run's corrections draft to the
                                            repository's data/quest-corrections.json, or --to; print counts; never runs git
            shturmap-cli quest-run answer <fact> <value>  append one answer to wiki-check\answers.jsonl, shared with
                                            the developer review window; value is tarkovDev, wiki, skip, or a literal
                                            value (stored as fixed); quote fact ids and values; --data selects the folder
            shturmap-cli quest-run judge export [--batch 20] [--type <t>] [--reask]  prompt files for the pending
                                            judgements (name, list, objective, zone, match) and the known questions, in
                                            the data folder's quest-run\judgements\prompts; no model is called;
                                            --reask also asks those answered unsure, for a stronger model; only
                                            answers of a model whose latest judge check passed count
            shturmap-cli quest-run judge import <file> --model <name>  append a model's JSON-line answers to
                                            judgements\answers.jsonl; any invalid line rejects the whole file
            shturmap-cli quest-run judge check <file> --model <name>  score a model's answers to known.txt
            shturmap-cli quest-run story-review <file>  write reviewed maps, or the reasons for none, read in the
                                            wiki's guides, into data/quest-corrections.json (a JSON object a line)
            shturmap-cli quest-run story-check  the story objectives without a map or a reviewed reason, and the wiki
                                            pages changed since the story facts were read from them
            shturmap-cli zones [--verify] [--install <folder>]  the quest zones in the installed game's scene files
                                            (read-only, only while the game is closed) against tarkov.dev's in the
                                            shared cache and the previous run: zones.jsonl, diff.jsonl, manifest.json
                                            and summary.txt in the data folder's zones folder, the previous run's in
                                            zones\runs; files unchanged by size and last write (--verify: and SHA-256)
                                            reuse the previous zones without reading a scene
            shturmap-cli study [on|off]      developer builds: show or set the "Keep a study log" switch (Shturmap closed)

            --data <folder>                  any command: that data folder instead of %LOCALAPPDATA%\Shturmap-dev;
                                            the installed release's is --data %LOCALAPPDATA%\Shturmap
            """);
        break;
}

// The audit of what BRING lists, after a tarkov.dev or game update: every map's rows with all quests active, in the
// app's own words (classes named from the item categories), with each quest's own count on a row of things to use up
// for several quests ("Humanitarian Supplies ×2"), and what to look at: UNKNOWN ITEM (an id without a name),
// LIST (more than three weapons that aren't one class: shown as "X or N others"), and, over all quests, NO EXIT (an
// extract objective naming an exit no map has). Then the hand-kept tables of what exits take against the data
// (docs/UPDATES.md): SWITCH EXITS (Data.TarkovDev.SwitchExits: STALE where a row's extract or step is gone or its id
// changed, DATA where the data now names switches of its own for a table exit), FLARE EXITS (ExtractRules.FlaresByHand)
// and EXIT FACTS (Data.TarkovDev.ExitFacts: STALE where a row's extract or door lock is gone or its id or key changed,
// DATA where the data now gives a row's faction itself or its extracts carry a field they didn't on 2026-10-17). Last,
// what the general rules for the data's extract defects did as it loaded (Data.TarkovDev.ExtractRepairs), one line each:
// OUTSIDE (copies outside their map dropped; those kept near the edge), FACTION FROM BASE, EXTRACTS FROM BASE, FACTION
// BY HAND, EVENT EXITS (an event's map's only exits, ExitFacts.EventExits); "none" where the data needs it no more. And
// PRESETS: the weapons BRING pictures (a weapon row's first), how many by their default preset (ItemSources.PictureId),
// with GUN WITHOUT PRESET (a gun pictured by its bare receiver) and PRESET NOT AN ITEM (a preset id the items lack, or
// not of type "preset").
static async Task Bring(string mode)
{
    var cache = Shturmap.Session.AppPaths.Default.DataCache;
    var gameMode = GameLogParser.ModeFrom(mode == "seasonal" ? "PvpSeason" : mode);
    var loader = new GameDataLoader(new CachedHttp(CachedHttp.CreateClient(), cache));
    var data = await loader.LoadAsync(gameMode, "en");
    var sources = await loader.LoadSourcesAsync(gameMode, "en");
    var quests = data.Tasks.Values.Select(t => Shturmap.Session.Planning.ToPlan(t, data)).ToList();
    var kinds = new Dictionary<Shturmap.Core.Planning.RequirementKind, int>();
    var flagged = 0;
    var pictured = new SortedSet<string>(StringComparer.Ordinal);
    foreach (var map in Shturmap.Session.Planning.Maps(data).OrderBy(m => m.Name))
    {
        var plan = Shturmap.Core.Planning.RaidPlanner.Plan(quests, map);
        Console.WriteLine($"== {map.Name}");
        foreach (var r in plan.Requirements.OrderBy(r => r.Kind))
        {
            var view = Shturmap.Session.Planning.RequirementText(data, r, sources);
            kinds[r.Kind] = kinds.GetValueOrDefault(r.Kind) + 1;
            if (r.Kind == Shturmap.Core.Planning.RequirementKind.Weapon)
                pictured.Add(view.ItemId);
            var flags = new List<string>();
            if (r.Alternatives.Any(id => data.ItemName(id) == "Unknown item"))
                flags.Add("UNKNOWN ITEM");
            // A weapon list shown as "X or N others": which categories it spans, against each category's size.
            if (r.Kind == Shturmap.Core.Planning.RequirementKind.Weapon && view.Text.EndsWith(" others", StringComparison.Ordinal))
                flags.Add($"LIST {r.Alternatives.Count}: " + string.Join(", ", r.Alternatives
                    .GroupBy(id => sources.Items.GetValueOrDefault(id)?.Categories?.FirstOrDefault())
                    .OrderByDescending(g => g.Count())
                    .Select(g => g.Key is null ? $"? {g.Count()}" : $"{data.ItemName(g.Key)} {g.Count()}/{sources.Members[g.Key].Count()}")));
            flagged += flags.Count > 0 ? 1 : 0;
            // A row of things used up for several quests counts them all; each quest's own number, as the cell beside
            // its name says it, where it needs more than one (Requirement.CountFor; owner, 2026-10-15: a marker per
            // place). An exit's items are the exit's, the same whichever quest names it.
            var each = r.Kind == Shturmap.Core.Planning.RequirementKind.Bring && r.ForQuests.Count > 1
                ? string.Join(", ", r.ForQuests.Where(q => r.CountFor(q) > 1).Select(q => $"{data.Tasks.GetValueOrDefault(q)?.Name ?? q} ×{r.CountFor(q)}"))
                : "";
            Console.WriteLine($"  {r.Kind,-10} {view.Text} | {view.Why}" + (each.Length > 0 ? $" ({each})" : "") +
                              (flags.Count > 0 ? $"  [{string.Join(", ", flags)}]" : ""));
        }
    }
    var noExit = data.Tasks.Values
        .SelectMany(t => (t.Objectives ?? []).Select(o => (Task: t, Facts: data.ObjectiveFacts.GetValueOrDefault(o.Id))))
        // Transits ("STR_TRANSIT_4") are named the same way but aren't extracts; what they take is the transit's text.
        .Where(x => x.Facts?.Exit is { } exit && !exit.Contains("TRANSIT", StringComparison.Ordinal) &&
                    !data.Maps.Values.SelectMany(m => m.Extracts ?? []).Any(e => data.ExtractKeys.GetValueOrDefault(e.Id) == exit))
        .Select(x => $"{x.Task.Name} ({x.Facts!.Exit})").Distinct().ToList();
    Console.WriteLine();
    Console.WriteLine("Rows: " + string.Join(", ", kinds.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}")) + $"; flagged {flagged}");
    Console.WriteLine($"NO EXIT: {(noExit.Count == 0 ? "none" : string.Join("; ", noExit))}");
    string Named(IEnumerable<string> ids) => ids.Any() ? string.Join("; ", ids.Select(data.ItemName).Order(StringComparer.Ordinal)) : "none";
    var byPreset = pictured.Where(id => sources.PictureId(id) != id).ToList();
    var bare = pictured.Except(byPreset).ToList();
    var gunsBare = bare.Where(id => sources.Items.GetValueOrDefault(id)?.Types?.Contains("gun") == true).ToList();
    var notPresets = byPreset.Where(id => sources.Items.GetValueOrDefault(sources.PictureId(id))?.Types?.Contains("preset") != true).ToList();
    Console.WriteLine($"PRESETS: {pictured.Count} weapons pictured, {byPreset.Count} by their default preset; bare: {Named(bare.Except(gunsBare))}");
    Console.WriteLine($"GUN WITHOUT PRESET: {Named(gunsBare)}; PRESET NOT AN ITEM: {Named(notPresets)}");
    var drift = SwitchExits.Drift(data);
    Console.WriteLine($"SWITCH EXITS: {SwitchExits.Table.Count} by hand, " + (drift.Count == 0
        ? "as the data has them"
        : string.Join("; ", drift.Select(d => (d.Stale ? "STALE " : "DATA ") + d.Text))));
    var flares = Shturmap.Session.ExtractRules.FlareDrift(data);
    Console.WriteLine($"FLARE EXITS: {Shturmap.Session.ExtractRules.FlaresByHand.Count} by hand, " + (flares.Count == 0 ? "as the data has them" : "STALE " + string.Join("; ", flares)));
    var facts = ExitFacts.Drift(data);
    Console.WriteLine($"EXIT FACTS: {ExitFacts.Table.Count} by hand, " + (facts.Count == 0
        ? "as the data has them"
        : string.Join("; ", facts.Select(d => (d.Stale ? "STALE " : "DATA ") + d.Text))));
    foreach (var (rule, label) in new[]
             {
                 (ExtractRepairs.Rule.Outside, "OUTSIDE, dropped"), (ExtractRepairs.Rule.OutsideKept, "OUTSIDE, kept"),
                 (ExtractRepairs.Rule.FactionFromBase, "FACTION FROM BASE"), (ExtractRepairs.Rule.ExtractsFromBase, "EXTRACTS FROM BASE"),
                 (ExtractRepairs.Rule.FactionByHand, "FACTION BY HAND"), (ExtractRepairs.Rule.EventExitsFromBase, "EVENT EXITS"),
             })
    {
        var done = data.ExtractRepairs.Where(r => r.Rule == rule).ToList();
        Console.WriteLine($"{label}: " + (done.Count == 0 ? "none" : $"{done.Count}: " + string.Join("; ", done.Select(r => r.Text))));
    }
    // The stash desk's values over the item file (docs/UPDATES.md, "What the rules assume").
    Console.WriteLine(Shturmap.Cli.Desk.DeskCommand.AuditLine(data, sources, Shturmap.Session.AppPaths.Default.DataCache));
}

// The audit to run after a tarkov.dev or game update: every quest row Plan can show (all quests active), in the plan's
// order, with its effort group and complexity (QuestEffort), and what to look at: UNKNOWN TARGET (a kill target the
// rules don't know, counted as a fight) and, over all quests, objective types the rules don't know.
static async Task Effort(string mode)
{
    var cache = Shturmap.Session.AppPaths.Default.DataCache;
    var gameMode = GameLogParser.ModeFrom(mode == "seasonal" ? "PvpSeason" : mode);
    var data = await new GameDataLoader(new CachedHttp(CachedHttp.CreateClient(), cache)).LoadAsync(gameMode, "en");
    var quests = data.Tasks.Values.Select(t => Shturmap.Session.Planning.ToPlan(t, data)).ToList();
    var groups = new Dictionary<Shturmap.Core.Planning.EffortGroup, int>();
    var unknownTargets = new SortedSet<string>(StringComparer.Ordinal);
    var rows = 0;
    foreach (var map in Shturmap.Session.Planning.Maps(data).OrderBy(m => m.Name))
    {
        var plan = Shturmap.Core.Planning.RaidPlanner.Plan(quests, map);
        Console.WriteLine($"== {map.Name}");
        foreach (var (section, list) in new[] { ("COMPLETE", plan.Finish), ("PROGRESS", plan.Progress) })
        {
            Console.WriteLine($"  {section}");
            Shturmap.Core.Planning.EffortGroup? previous = null;
            foreach (var q in list)
            {
                var effort = Shturmap.Core.Planning.QuestEffort.Of(q);
                if (previous is { } p && p != effort.Group)
                    Console.WriteLine("    ----");
                previous = effort.Group;
                rows++;
                groups[effort.Group] = groups.GetValueOrDefault(effort.Group) + 1;
                var unknown = q.Objectives.SelectMany(o => o.Targets ?? []).Where(t => !Shturmap.Core.Planning.QuestEffort.IsKnownTarget(t)).Distinct().ToList();
                unknownTargets.UnionWith(unknown);
                Console.WriteLine($"    {effort.Group,-13} {effort.Steps} {effort.Conditions} {effort.KillBucket}  {q.Quest.Name}" +
                                  (unknown.Count > 0 ? $"  [UNKNOWN TARGET {string.Join(", ", unknown)}]" : ""));
            }
        }
    }
    var unknownTypes = data.Tasks.Values.SelectMany(t => t.Objectives ?? []).Select(o => o.Type)
        .Where(t => !Shturmap.Core.Planning.QuestEffort.IsKnownType(t)).Distinct().ToList();
    Console.WriteLine();
    Console.WriteLine($"{rows} rows: " + string.Join(", ", groups.OrderBy(g => g.Key).Select(g => $"{Shturmap.Core.Planning.QuestEffort.Label(g.Key)} {g.Value}")));
    Console.WriteLine($"Unknown kill targets: {(unknownTargets.Count == 0 ? "none" : string.Join(", ", unknownTargets))}");
    Console.WriteLine($"Unknown objective types: {(unknownTypes.Count == 0 ? "none" : string.Join(", ", unknownTypes.Select(t => t ?? "(none)")))}");
}

// The audit of hand-overs after a tarkov.dev update (Handovers; docs/DESIGN.md, "Quest cards", *Hand-overs*): how many
// fold into the objective that gets their thing, and what to look at: NEAR (a hand-over that shares items with a find
// or pickup of its quest but doesn't fold, and why), and the hand-overs of quest items no objective of the quest picks
// up (normal for a letter from an earlier quest; new ones are worth a look).
static async Task HandoversAudit(string mode)
{
    var cache = Shturmap.Session.AppPaths.Default.DataCache;
    var gameMode = GameLogParser.ModeFrom(mode == "seasonal" ? "PvpSeason" : mode);
    var data = await new GameDataLoader(new CachedHttp(CachedHttp.CreateClient(), cache)).LoadAsync(gameMode, "en");
    int folded = 0, ownLines = 0, near = 0;
    var questItems = new List<string>();
    foreach (var task in data.Tasks.Values.OrderBy(t => t.Name, StringComparer.Ordinal))
    {
        var objectives = task.Objectives ?? [];
        foreach (var handover in objectives.Where(o => Handovers.IsHandover(o.Type)))
        {
            if (Handovers.GetOf(task, handover.Id) is { } get)
            {
                folded++;
                Console.WriteLine($"  FOLDS  {task.Name}: {get.Type} → {handover.Type} ×{Math.Max(1, handover.Count ?? 1)}");
                continue;
            }
            ownLines++;
            IReadOnlyList<string> given = handover.QuestItem is { } q ? [q] : handover.Items ?? [];
            foreach (var other in objectives.Where(o => o.Type is "findItem" or "findQuestItem" && Handovers.HandoverOf(task, o.Id) is null))
            {
                IReadOnlyList<string> got = other.QuestItem is { } oq ? [oq] : other.Items ?? [];
                if (!got.Intersect(given).Any())
                    continue;
                near++;
                var why = new List<string>();
                if (!got.ToHashSet().SetEquals(given))
                    why.Add($"items {got.Count} / {given.Count}");
                if (Math.Max(1, other.Count ?? 1) != Math.Max(1, handover.Count ?? 1))
                    why.Add($"count {other.Count} / {handover.Count}");
                if (other.FoundInRaid != handover.FoundInRaid)
                    why.Add("found in raid differs");
                if ((other.Type, handover.Type) is not (("findItem", "giveItem") or ("findQuestItem", "giveQuestItem")))
                    why.Add($"types {other.Type} / {handover.Type}");
                Console.WriteLine($"  NEAR   {task.Name}: {other.Type} / {handover.Type} [{string.Join(", ", why)}]");
            }
            if (handover.Type == "giveQuestItem")
                questItems.Add($"{task.Name} ({data.ItemName(handover.QuestItem ?? "")})");
        }
    }
    Console.WriteLine();
    Console.WriteLine($"Hand-overs: {folded} fold into the objective that gets the thing, {ownLines} stay lines of their own; {near} NEAR");
    Console.WriteLine($"Quest items handed over with no pickup in their quest: {(questItems.Count == 0 ? "none" : string.Join("; ", questItems))}");
}

#if DEVTOOLS
// Settings' "Keep a study log" switch (developer builds only), in the app's own settings; for setting it without opening
// the app.
static void Study(string? value)
{
    using var store = new Shturmap.Data.Progress.ProgressStore(Shturmap.Session.AppPaths.Default.Database);
    const string key = Shturmap.Session.GameSession.StudySetting;
    if (value is "on" or "off")
        store.SetSetting(key, value);
    else if (value is not null)
        throw new ArgumentException("Use: shturmap-cli study [on|off]");
    Console.WriteLine($"Study log: {store.GetSetting(key) ?? "on (not set)"}");
}
#endif

// The audit to run after a tarkov.dev or game update: every quest row Plan can show (all quests active), its synopsis,
// and what to look at: FALLBACK (a text starting with no known verb, shown as written), LONG (more than the two lines
// the row shows) and BREAK (QuestSynopsis.Problems: a word not in the text, a condition left out, a cut mid-phrase).
static async Task Synopses(string mode)
{
    var cache = Shturmap.Session.AppPaths.Default.DataCache;
    var gameMode = GameLogParser.ModeFrom(mode == "seasonal" ? "PvpSeason" : mode);
    var data = await new GameDataLoader(new CachedHttp(CachedHttp.CreateClient(), cache)).LoadAsync(gameMode, "en");
    var quests = data.Tasks.Values.Select(Shturmap.Session.Planning.ToPlan).ToList();
    // The row's second line: Bahnschrift 12.5 (NoteText) in the Plan row's text column, 221 px less the bring cells
    // (18 px each, 2 apart; past three a "+N").
    using var typeface = SkiaSharp.SKFontManager.Default.MatchFamily("Bahnschrift") ?? SkiaSharp.SKTypeface.Default;
    using var font = new SkiaSharp.SKFont(typeface, 12.5f);
    static double Width(int cells) => 221 - cells switch { 0 => 18, <= 3 => cells * 18 + (cells - 1) * 2, _ => 3 * 18 + 2 * 2 + 4 + 14 };
    int Lines(string text, double width)
    {
        var lines = 0;
        var line = "";
        foreach (var word in text.Split(' '))
        {
            var next = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && font.MeasureText(next) > width)
            {
                lines++;
                line = word;
            }
            else
            {
                line = next;
            }
        }
        return line.Length > 0 ? lines + 1 : lines;
    }

    int rows = 0, fallbacks = 0, longRows = 0, breaks = 0;
    foreach (var map in Shturmap.Session.Planning.Maps(data).OrderBy(m => m.Name))
    {
        var plan = Shturmap.Core.Planning.RaidPlanner.Plan(quests, map);
        Console.WriteLine($"== {map.Name}");
        foreach (var q in plan.Finish.Concat(plan.Progress))
        {
            var line = Shturmap.Session.Planning.Synopsis(data, q, map);
            if (line is null)
                continue;
            rows++;
            var cells = plan.Requirements.Count(r => r.ForQuests.Contains(q.Quest.Id));
            var lines = Lines(line.Text, Width(cells));
            var problems = Shturmap.Core.Quests.QuestSynopsis.Problems(line);
            var flags = new List<string>();
            if (line.HasFallback)
            {
                fallbacks++;
                flags.Add("FALLBACK");
            }
            if (lines > 2)
            {
                longRows++;
                flags.Add($"LONG {lines}");
            }
            if (problems.Count > 0)
            {
                breaks++;
                flags.Add("BREAK");
            }
            Console.WriteLine($"  {q.Quest.Name} | {line.Text}{(flags.Count > 0 ? "  [" + string.Join(", ", flags) + "]" : "")}");
            foreach (var p in problems)
                Console.WriteLine($"      {p}");
        }
    }
    Console.WriteLine($"{rows} rows: {fallbacks} with a fallback, {longRows} longer than two lines, {breaks} breaking a rule");
}

static async Task Quests(string mode)
{
    var cache = Shturmap.Session.AppPaths.Default.DataCache;
    var gameMode = GameLogParser.ModeFrom(mode == "seasonal" ? "PvpSeason" : mode);
    var data = await new GameDataLoader(new CachedHttp(CachedHttp.CreateClient(), cache)).LoadAsync(gameMode, "en");
    using var store = new Shturmap.Data.Progress.ProgressStore(Shturmap.Session.AppPaths.Default.Database);
    var stored = store.Load(gameMode);
    // As the app does: only the game's log counts; rows of older sources (scans, imports, states set by hand) are ignored.
    var observations = stored.Where(o => o.Source is Shturmap.Core.Quests.ObservationSource.Log).ToList();
    var statuses = Shturmap.Core.Quests.QuestProgress.Resolve(observations,
        id => data.Tasks.GetValueOrDefault(id)?.TaskRequirements?.Select(r => new Shturmap.Core.Quests.QuestRequirement(r.Task, r.Status ?? [])) ?? [],
        id => data.Tasks.GetValueOrDefault(id)?.Name ?? id);
    var bySource = stored.GroupBy(o => o.Source).Select(g => $"{g.Key} {g.Count()}");
    Console.WriteLine($"{stored.Count} stored observations ({string.Join(", ", bySource)}); {observations.Count} used");
    foreach (var status in statuses.Values.Where(s => s.State == Shturmap.Core.Quests.QuestState.Active && data.Tasks.ContainsKey(s.QuestId))
                 .OrderBy(s => data.Tasks[s.QuestId].Name))
    {
        Console.WriteLine($"{data.Tasks[status.QuestId].Name}");
        foreach (var o in observations.Where(o => o.QuestId == status.QuestId).OrderBy(o => o.At))
            Console.WriteLine($"    {o.At:yyyy-MM-dd HH:mm} {o.State,-9} {o.Source,-9} {o.Evidence}");
    }
}

static async Task Simulate()
{
    // A fake game: a Logs session the script appends to, and a Screenshots folder it drops files into.
    var root = Directory.CreateTempSubdirectory("shturmap-sim-").FullName;
    var start = DateTime.Now;
    var session = $"log_{start:yyyy.MM.dd_HH-mm-ss}_1.1.5.1.47510";
    var logs = Path.Combine(root, "Logs");
    Directory.CreateDirectory(Path.Combine(logs, session));
    var appLog = Path.Combine(logs, session, $"{start:yyyy.MM.dd_HH-mm-ss}_1.1.5.1.47510 application_000.log");
    var shots = Path.Combine(root, "Screenshots");
    Directory.CreateDirectory(shots);
    void Log(string message) => File.AppendAllText(appLog, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}|1.1.5.1.47510|Info|application|{message}\r\n");
    void Shot(double x, double y, double z, string quaternion) =>
        File.WriteAllText(Path.Combine(shots, FormattableString.Invariant($"{DateTime.Now:yyyy-MM-dd[HH-mm]}_{x:0.00}, {y:0.00}, {z:0.00}_{quaternion}_14.13 (0).png")), "");

    var install = new InstallCandidate(InstallKind.Manual, root, logs, start, "simulation", null);
    var settingsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Battlestate Games", "Escape from Tarkov", "Settings");
    var locations = new GameLocations(install, [install], shots, settingsFolder);
    var paths = new Shturmap.Session.AppPaths(Path.Combine(root, "app"), Shturmap.Session.AppPaths.Default.CacheRoot);

    Log("Session mode: Pve");
    Log("PrepareSelectedProfileLocally ProfileId:000000000000000000000003 AccountId:0");
    await using var game = new Shturmap.Session.GameSession(paths, locations);
    game.Notice += m => Console.WriteLine($"  notice: {m.Text}");
    await game.StartAsync();
    for (var i = 0; i < 50 && game.Snapshot.Data is null; i++)
        await Task.Delay(200);

    void Print(string step)
    {
        var s = game.Snapshot;
        Console.WriteLine($"[{step}] {s.Raid.Phase} on {s.Map?.Name} as {s.Raid.Side}; fix {(s.Fix is null ? "none" : s.Fix.Position + $" facing {s.Fix.YawDegrees:0}°")}; floor {s.Floor?.Name ?? "ground"}; trail {s.Trail.Count}");
        foreach (var o in s.Objectives.Where(o => o.HasPlace).Take(5))
            Console.WriteLine($"      {o.Distance,6:0} m {(o.Direction is { } d ? Shturmap.Core.Navigation.Bearing.Describe(d) : ""),-12} {o.QuestName}: {o.Text}");
        foreach (var e in step == "raid started" ? s.Extracts : s.Extracts.Take(3))
            Console.WriteLine($"      {e.Distance,6:0} m {(e.Direction is { } d ? Shturmap.Core.Navigation.Bearing.Describe(d) : ""),-12} {e.Name} ({e.Kind}){(e.Needs.Length > 0 ? "  — " + e.Needs : "")}");
    }

    Print("menu");
    Log("scene preset path:maps/city_preset.bundle rcid:city.scenespreset.asset");
    Log("TRACE-NetworkGameCreate profileStatus: 'Profileid: 000000000000000000000003, Status: Busy, RaidMode: Online, Location: TarkovStreets, shortId: SIMRAD'");
    Log("GameStarting:80.26(1.7) real:95.46(2.73) diff:15.19");
    await Task.Delay(1500);
    Log("GameStarted:90.6(10.33) real:107.49(12.02) diff:16.89");
    await Task.Delay(2500);
    Print("raid started");

    Shot(-60.00, 3.50, 300.00, "-0.02500, 0.23500, -0.00500, -0.97150");
    await Task.Delay(1500);
    Print("first screenshot");
    Shot(40.00, 2.50, 120.00, "0.01000, 0.99900, -0.04000, 0.02000");
    await Task.Delay(1500);
    Print("second screenshot");
    Shot(40.00, 12.4, 120.00, "0.01000, 0.99900, -0.04000, 0.02000");
    await Task.Delay(1500);
    Print("upstairs");

    Log("PrepareSelectedProfileLocally ProfileId:000000000000000000000003 AccountId:0");
    await Task.Delay(2500);
    Print("raid over");
    try
    {
        Directory.Delete(root, true);
    }
    catch (IOException)
    {
    }
}

static async Task Watch(int seconds)
{
    await using var session = new Shturmap.Session.GameSession(Shturmap.Session.AppPaths.Default);
    var last = "";
    session.Notice += notice => Console.WriteLine($"{DateTime.Now:HH:mm:ss} NOTICE {notice.Text}");
    session.Changed += s =>
    {
        var line = $"{s.Mode} | {s.Raid.Phase} {s.Map?.Name} side={s.Raid.Side} | fix={(s.Fix is null ? "-" : s.Fix.Position.ToString())} floor={s.Floor?.Name ?? "base"} | " +
                   $"active quests={s.ActiveQuestCount} objectives here={s.Objectives.Count} extracts={s.Extracts.Count} | {s.Logs.Text}, {s.Screenshots.Text}, {s.DataHealth.Text}";
        if (line != last)
            Console.WriteLine($"{DateTime.Now:HH:mm:ss} {line}");
        last = line;
    };
    var sw = Stopwatch.StartNew();
    await session.StartAsync();
    Console.WriteLine($"started in {sw.ElapsedMilliseconds} ms");
    await Task.Delay(TimeSpan.FromSeconds(seconds));
    var snap = session.Snapshot;
    Console.WriteLine($"--- after {seconds}s: {snap.Quests.Values.Count(q => q.State == Shturmap.Core.Quests.QuestState.Active)} active, " +
                      $"{snap.Quests.Values.Count(q => q.State == Shturmap.Core.Quests.QuestState.Completed && !q.IsImplied)} completed, " +
                      $"{snap.Quests.Values.Count(q => q.IsImplied)} implied complete");
    foreach (var q in snap.Quests.Values.Where(q => q.State == Shturmap.Core.Quests.QuestState.Active).Take(40))
        Console.WriteLine($"  active: {snap.Data?.Tasks.GetValueOrDefault(q.QuestId)?.Name ?? q.QuestId} ({q.Source}, {q.At:dd.MM HH:mm})");
    foreach (var o in snap.Objectives.Take(8))
        Console.WriteLine($"  here: [{o.Kind}] {o.QuestName}: {o.Text} {(o.Distance is { } d ? $"{d:0} m" : "")}{(o.Needs is { } n ? "  — " + n : "")}");
    Console.WriteLine($"--- next raid (last: {snap.LastRaid?.MapName} {snap.LastRaid?.Duration:mm\\:ss} {snap.LastRaid?.Side}); any map: {string.Join("; ", snap.AnyMap.Select(q => $"[{q.Kind}] {q.Name}"))}");
    foreach (var p in snap.Plan)
    {
        Console.WriteLine($"  {p.MapName}: finish {p.Finish.Count}, progress {p.Progress.Count}, {p.RaidMinutes} min raid; bosses {string.Join(", ", p.Bosses)}");
        Console.WriteLine($"     finish:   {string.Join("; ", p.Finish.Select(q => $"[{q.Kind}] {q.Name}"))}");
        Console.WriteLine($"     progress: {string.Join("; ", p.Progress.Select(q => $"[{q.Kind}] {q.Name}"))}");
        foreach (var r in p.Requirements)
            Console.WriteLine($"     {r.Kind}: {r.Text}  (for {r.ForQuests})");
    }
}

// Spawn markers stand at the centroid of a group of real spawn points; this shows how far each is from the nearest
// point of its kind, so a data change that leaves a marker where nothing spawns is seen.
static async Task Spawns(string mode)
{
    var cache = Shturmap.Session.AppPaths.Default.DataCache;
    var gameMode = GameLogParser.ModeFrom(mode == "seasonal" ? "PvpSeason" : mode);
    var data = await new GameDataLoader(new CachedHttp(CachedHttp.CreateClient(), cache)).LoadAsync(gameMode, "en");
    foreach (var map in data.Maps.Values.OrderBy(m => m.Name))
    {
        var scav = (map.Spawns ?? []).Where(s => s.Position is not null && s.Sides?.Contains("scav") == true).ToList();
        var points = new Dictionary<Shturmap.Map.MarkerKind, List<Shturmap.Core.WorldPoint>>
        {
            [Shturmap.Map.MarkerKind.ScavSpawn] = scav.Where(s => s.Categories?.Any(c => c is "bot" or "all") == true && s.Categories?.Contains("sniper") != true)
                .Select(s => s.Position!.ToWorld()).ToList(),
            [Shturmap.Map.MarkerKind.SniperSpawn] = scav.Where(s => s.Categories?.Contains("bot") == true && s.Categories?.Contains("sniper") == true)
                .Select(s => s.Position!.ToWorld()).ToList(),
            [Shturmap.Map.MarkerKind.BossSpawn] = (map.Bosses ?? []).Where(b => b.Mob is not ("pmcUSEC" or "pmcBEAR") && !GameData.IsInfectedCrowd(b.Mob))
                .SelectMany(b => b.SpawnLocations ?? []).SelectMany(l => l.Positions ?? []).Select(p => p.ToWorld()).ToList(),
        };
        var markers = Shturmap.Map.MapContentBuilder.SpawnZones(data, map);
        if (markers.Count == 0)
            continue;
        var far = markers.Select(m => (m, p: points[m.Kind].MinBy(p => p.HorizontalDistanceTo(m.Position) + Math.Abs(p.Y - m.Position.Y))))
            .Select(x => (x.m, d: x.p.HorizontalDistanceTo(x.m.Position), dy: x.p.Y - x.m.Position.Y)).ToList();
        var zones = scav.Select(s => (s.Categories?.Contains("sniper") == true, s.ZoneName)).Distinct().Count();
        Console.WriteLine($"{map.Name} ({map.NormalizedName}): {zones} Scav and sniper zones; {markers.Count(m => m.Kind == Shturmap.Map.MarkerKind.ScavSpawn)} Scav, " +
                          $"{markers.Count(m => m.Kind == Shturmap.Map.MarkerKind.SniperSpawn)} sniper, {markers.Count(m => m.Kind == Shturmap.Map.MarkerKind.BossSpawn)} boss; " +
                          $"farthest {far.Max(x => x.d):0} m across, {far.Max(x => Math.Abs(x.dy)):0.0} m up or down");
        foreach (var (m, d, dy) in far.Where(x => x.d > 20 || Math.Abs(x.dy) > 3))
            Console.WriteLine($"    {m.Id}: {d:0} m from the nearest point, {dy:+0.0;-0.0;0.0} m in height");
    }
}

static async Task Render(string mapName, string output, List<string> screenshots)
{
    // "--focus-item <id or name>": as if the pointer were on that item somewhere in the window.
    string? focusItem = null;
    if (screenshots.IndexOf("--focus-item") is var f and >= 0 && f + 1 < screenshots.Count)
    {
        focusItem = screenshots[f + 1];
        screenshots.RemoveRange(f, 2);
    }
    // "--pick <quest name>": that quest picked instead of the first one with a place (it joins the active quests).
    string? pickName = null;
    if (screenshots.IndexOf("--pick") is var pi and >= 0 && pi + 1 < screenshots.Count)
    {
        pickName = screenshots[pi + 1];
        screenshots.RemoveRange(pi, 2);
    }
    // "--point-exit <extract name>": as if the pointer were on that extract (its symbol, its row): it and what it links.
    string? pointExit = null;
    if (screenshots.IndexOf("--point-exit") is var pe and >= 0 && pe + 1 < screenshots.Count)
    {
        pointExit = screenshots[pe + 1];
        screenshots.RemoveRange(pe, 2);
    }
    // "--pointer <fx> <fy>": the mouse over the map at those fractions of the picture's size, as the map view tells the
    // scene: with the grid, the square under it lit, its letter and number stronger, its reference in the readout.
    SkiaSharp.SKPoint? pointerAt = null;
    if (screenshots.IndexOf("--pointer") is var po and >= 0 && po + 2 < screenshots.Count)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        pointerAt = new SkiaSharp.SKPoint(float.Parse(screenshots[po + 1], inv), float.Parse(screenshots[po + 2], inv));
        screenshots.RemoveRange(po, 3);
    }
    var paths = Shturmap.Session.AppPaths.Default;
    var http = new CachedHttp(CachedHttp.CreateClient(), paths.DataCache);
    var data = await new GameDataLoader(http).LoadAsync(GameMode.Pve, "en");
    var map = data.MapByNormalizedName(mapName) ?? throw new ArgumentException("Unknown map " + mapName);
    var definition = data.DefinitionFor(map.NormalizedName) ?? throw new InvalidOperationException("No map definition for " + mapName);

    // Maps without an SVG (The Lab, Labyrinth, Icebreaker) render as the schematic sheet.
    var sw = Stopwatch.StartNew();
    Shturmap.Map.MapArtwork? artwork = null;
    if (definition.SvgPath is { } svgUrl)
    {
        var svg = await new Shturmap.Data.Maps.ArtworkCache(new CachedHttp(CachedHttp.CreateClient(), paths.ArtworkCache)).GetSvgAsync(svgUrl);
        artwork = Shturmap.Map.MapArtwork.Load(svg, definition, paths.PictureCache);
        Console.WriteLine($"Artwork parsed in {sw.ElapsedMilliseconds} ms (viewBox {artwork.ViewBox.Width:0}×{artwork.ViewBox.Height:0})");
    }
    using var artworkScope = artwork;
    // Maps tarkov.dev only publishes as tiles: its render, through the same disk cache as the app ("--sheet" draws
    // the grid sheet that stands in when no tile can be had).
    Shturmap.Map.MapTiles? tiles = null;
    if (artwork is null && definition.TilePath is not null && !screenshots.Remove("--sheet"))
    {
        var tileHttp = new CachedHttp(CachedHttp.CreateClient(), paths.MapTileCache);
        tiles = new Shturmap.Map.MapTiles(definition, (tile, ct) => Shturmap.Session.ArtworkProvider.FetchTileAsync(tileHttp, definition.Key, tile, ct));
        Console.WriteLine($"No SVG for this map: drawing tarkov.dev's tile render (tile size {tiles.TileSize}, zoom {definition.MinZoom}–{definition.MaxZoom}, map: {definition.Author})");
    }
    else if (artwork is null)
    {
        Console.WriteLine("No artwork for this map: drawing the schematic sheet");
    }
    using var tilesScope = tiles;

    // Quests from the Tasks screenshots, as an example of active quests; on maps where none of them has anything,
    // every quest with something on the map.
    var active = data.Tasks.Values.Where(t => new[] { "audit", "dandies", "secret-message", "road-closed", "ballet-lover", "glory-to-cpsu", "revision-streets-of-tarkov" }
        .Contains(t.NormalizedName)).Select(t => t.Id).ToList();
    var picked = pickName is null ? null
        : data.Tasks.Values.FirstOrDefault(t => t.Name.Equals(pickName, StringComparison.OrdinalIgnoreCase))?.Id ?? throw new ArgumentException("Unknown quest " + pickName);
    if (picked is not null && !active.Contains(picked))
        active.Add(picked);
    var content = Shturmap.Map.MapContentBuilder.Build(data, map.Id, active, new HashSet<string>());
    if (content.Objectives.All(o => o.Places.Count == 0))
        content = Shturmap.Map.MapContentBuilder.Build(data, map.Id, data.Tasks.Keys.ToList(), new HashSet<string>());
    var scene = new Shturmap.Map.MapScene(definition, artwork, tiles) { Markers = content.Markers, Zones = content.Zones, Containers = content.Containers };

    // The squad grid as the app starts, on ("--no-grid": the setting unticked).
    scene.ShowGrid = !screenshots.Remove("--no-grid");
    // "--age <minutes>": the last position that old when drawn (its tag and the grid's readout say it), not the
    // screenshot name's own time.
    double? ageMinutes = null;
    if (screenshots.IndexOf("--age") is var ag and >= 0 && ag + 1 < screenshots.Count)
    {
        ageMinutes = double.Parse(screenshots[ag + 1], System.Globalization.CultureInfo.InvariantCulture);
        screenshots.RemoveRange(ag, 2);
    }
    var fixes = screenshots.Select(s => Shturmap.Core.Screenshots.ScreenshotName.TryParse(s, out var info) ? info : null)
        .Where(i => i?.Position is not null).ToList();
    if (fixes.Count > 0)
    {
        var last = fixes[^1]!;
        scene.Player = new Shturmap.Map.PlayerFix(last.Position!.Value, last.YawDegrees, ageMinutes is { } minutes ? DateTime.Now - TimeSpan.FromMinutes(minutes) : last.TakenAt);
        if (scene.ShowGrid && scene.Grid.At(last.Position.Value) is { } reference)
            Console.WriteLine($"Position ({last.Position.Value.X:0.#}, {last.Position.Value.Z:0.#}): grid {reference}");
        scene.Trail = fixes.SkipLast(1).Select(f => f!.Position!.Value).ToList();
        scene.Floor = Shturmap.Core.Maps.FloorResolver.LayerFor(definition, last.Position.Value);
    }
    // The first quest with a place, picked: shows the picks' look and the guide line ("--no-pick": none, e.g. to see a
    // map's artwork under a quest zone that covers it).
    var pick = !screenshots.Remove("--no-pick");
    scene.QuestKeys = content.QuestKeys;
    scene.QuestBosses = content.QuestBosses;
    scene.Kept = !pick ? new HashSet<string>()
        : picked is not null ? new HashSet<string> { picked }
        : content.Objectives.FirstOrDefault(o => o.Places.Count > 0)?.Quest.Id is { } first ? new HashSet<string> { first } : new HashSet<string>();
    // As NEXT in a raid without a change behind it: the pick's nearest open objective.
    scene.Next = scene.Player is not { } me ? null
        : content.Objectives.Where(o => !o.Done && o.Places.Count > 0 && scene.Kept.Contains(o.Quest.Id))
            .MinBy(o => o.Places.Min(p => me.Position.HorizontalDistanceTo(p)))?.Objective.Id;
    if (focusItem is not null)
    {
        var item = data.ItemNames.ContainsKey(focusItem) ? focusItem
            : data.ItemNames.FirstOrDefault(n => n.Value.Equals(focusItem, StringComparison.OrdinalIgnoreCase)).Key
              ?? data.ItemShortNames.FirstOrDefault(n => n.Value.Equals(focusItem, StringComparison.OrdinalIgnoreCase)).Key
              ?? throw new ArgumentException("Unknown item " + focusItem);
        Console.WriteLine($"Pointing at {data.ItemName(item)} ({item})");
        scene.Focus = new HashSet<string> { Shturmap.Map.MapContentBuilder.KeyGroup(item) };
        scene.Dim = 1;
    }
    if (pointExit is not null)
    {
        // By its English name or its name in the data; the app's MapFocus adds what it links (MapContent.Links).
        var exit = content.Markers.FirstOrDefault(m => m.Id.StartsWith("extract:", StringComparison.Ordinal)
                       && (Shturmap.Map.MapContentBuilder.EnglishName(data, m).Equals(pointExit, StringComparison.OrdinalIgnoreCase) || m.Label.Equals(pointExit, StringComparison.OrdinalIgnoreCase)))
                   ?? throw new ArgumentException("No extract " + pointExit + " on " + mapName);
        var focus = new HashSet<string> { exit.Id };
        if (content.Links.TryGetValue(exit.Id, out var linked))
            focus.UnionWith(linked);
        Console.WriteLine($"Pointing at {exit.Label} ({exit.Id}): " + (exit.SwitchSteps is { } steps
            ? "steps " + string.Join(" → ", steps.Select(s => content.Markers.FirstOrDefault(m => m.Id == s)?.Label ?? s))
            : "no switch gates it"));
        scene.Focus = focus;
        scene.Dim = 1;
    }

    // "-ping": a new position pinging, 0.6 s in; "-edge": the same with the player out of view (the edge arrow).
    foreach (var (suffix, zoomIn, ping, away) in new[] { ("", 1.0, false, 0f), ("-close", 3.0, false, 0f), ("-ping", 3.0, true, 0f), ("-edge", 3.0, true, 1100f) })
    {
        // The whole map inside the grid's strips, as the app fits it (Camera.Inset).
        var camera = new Shturmap.Map.Camera { Inset = Shturmap.Map.MapRenderer.GridInset(scene, 1) };
        camera.Resize(new SkiaSharp.SKSize(1600, 1000));
        camera.Fit(scene.Projection.WorldRect, 24, Shturmap.Map.Camera.LabelRoom);
        if (zoomIn > 1 && scene.Player is { } p)
        {
            camera.CenterOn(scene.Projection.ToMap(p.Position));
            camera.ZoomAt(new SkiaSharp.SKPoint(800, 500), zoomIn);
            camera.Pan(-away, -away * 0.3f);
        }
        scene.PingSince = ping ? DateTime.Now - TimeSpan.FromSeconds(0.6) : null;
        scene.Pointer = pointerAt is { } fraction ? new SkiaSharp.SKPoint(fraction.X * 1600, fraction.Y * 1000) : null;
        if (tiles is not null && definition.TilePath is { } basePath)
        {
            sw.Restart();
            var a = camera.ToMap(new SkiaSharp.SKPoint(0, 0));
            var b = camera.ToMap(new SkiaSharp.SKPoint(1600, 1000));
            var view = new Shturmap.Core.Maps.MapRect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
            await tiles.LoadAsync(basePath, view, scene.Projection.WorldRect, camera.Zoom);
            if (scene.Floor?.TilePath is { } floorPath)
                await tiles.LoadAsync(floorPath, view, scene.Projection.WorldRect, camera.Zoom);
            Console.WriteLine($"  tiles for zoom {tiles.ZoomFor(camera.Zoom)} ready in {sw.ElapsedMilliseconds} ms ({tiles.Cached} in memory, {tiles.Status})");
        }
        sw.Restart();
        using var surface = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(1600, 1000));
        Shturmap.Map.MapRenderer.Render(surface.Canvas, camera, scene);
        var drawMs = sw.Elapsed.TotalMilliseconds;
        // A second draw of the same view: what a frame costs while panning, once the tiles are in memory.
        sw.Restart();
        Shturmap.Map.MapRenderer.Render(surface.Canvas, camera, scene);
        drawMs = Math.Min(drawMs, sw.Elapsed.TotalMilliseconds);
        var path = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output))!, Path.GetFileNameWithoutExtension(output) + suffix + ".png");
        using var image = surface.Snapshot();
        using var png = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 90);
        await File.WriteAllBytesAsync(path, png.ToArray());
        Console.WriteLine($"{path}: drawn in {drawMs:0.0} ms (CPU raster)");
        if (scene.GridShown is { } grid)
        {
            GridContrast(camera, scene, grid, image);
            if (Shturmap.Map.MapRenderer.PointerOf(camera, scene, 1) is { } pointer)
                PointerContrast(camera, scene, grid, pointer, image);
        }
    }
    Console.WriteLine($"{content.Markers.Count} markers, {content.Zones.Count} zones; objectives here: " +
                      string.Join("; ", content.Objectives.Select(o => $"{o.Quest.Name}: {o.Objective.Description} ({o.Places.Count} places)")));
}

// The squad grid's lines against the same view without them: how much lighter (CIE L*) each kind's pixels are inside the
// strips, over the map's artwork or sheet (pixels the plain picture has at L* 8 or less, the ground around the map, left
// out), in all and on dark and light ground, and how many references the frame placed and left out. The panel's E
// measured a median ΔL* of about 21 for the 100 m lines on Streets at its view 3 (docs/DESIGN.md "Map drawing", *The grid*).
static void GridContrast(Shturmap.Map.Camera camera, Shturmap.Map.MapScene scene, Shturmap.Map.MapRenderer.GridLayout grid, SkiaSharp.SKImage withGrid)
{
    var (w, h) = ((int)camera.Viewport.Width, (int)camera.Viewport.Height);
    using var plainSurface = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(w, h));
    scene.ShowGrid = false;
    Shturmap.Map.MapRenderer.Render(plainSurface.Canvas, camera, scene);
    using var plainImage = plainSurface.Snapshot();
    scene.ShowGrid = true;
    using var plain = SkiaSharp.SKBitmap.FromImage(plainImage);
    using var lit = SkiaSharp.SKBitmap.FromImage(withGrid);
    static double Lstar(SkiaSharp.SKColor c)
    {
        static double Lin(byte v) { var s = v / 255.0; return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        var y = 0.2126 * Lin(c.Red) + 0.7152 * Lin(c.Green) + 0.0722 * Lin(c.Blue);
        return y > 216.0 / 24389 ? 116 * Math.Cbrt(y) - 16 : y * 24389.0 / 27;
    }
    var inner = grid.Inner;
    // Each kind's median also on dark ground (L* over 8 to 32) and on light (over 40), where the overlay steps a line up
    // least and most (UI QA pass of the squad grid, F6: the keypad's lines on Factory's dark ground).
    static string Median(List<double> steps) => steps.Count == 0 ? "none" : FormattableString.Invariant($"{steps.Order().ElementAt(steps.Count / 2):0.0}");
    string Measure(IEnumerable<float> xs, IEnumerable<float> ys)
    {
        var steps = new List<double>();
        var (dark, light) = (new List<double>(), new List<double>());
        void At(int x, int y)
        {
            if (x < inner.Left + 2 || x > inner.Right - 3 || y < inner.Top + 2 || y > inner.Bottom - 3)
                return;
            var before = Lstar(plain.GetPixel(x, y));
            if (before <= 8)
                return;
            var step = Lstar(lit.GetPixel(x, y)) - before;
            steps.Add(step);
            if (before <= 32)
                dark.Add(step);
            else if (before > 40)
                light.Add(step);
        }
        foreach (var x in xs)
        {
            for (var y = (int)Math.Max(grid.Extent.Top, 0); y < Math.Min(grid.Extent.Bottom, h); y += 2)
                At((int)x, y);
        }
        foreach (var y in ys)
        {
            for (var x = (int)Math.Max(grid.Extent.Left, 0); x < Math.Min(grid.Extent.Right, w); x += 2)
                At(x, (int)y);
        }
        if (steps.Count == 0)
            return "none in view";
        steps.Sort();
        return FormattableString.Invariant($"median ΔL* {steps[steps.Count / 2]:0.0} (10–90 % {steps[steps.Count / 10]:0.0} to {steps[steps.Count * 9 / 10]:0.0}, {steps.Count} px; ") +
               FormattableString.Invariant($"dark ground {Median(dark)} of {dark.Count} px, light {Median(light)} of {light.Count} px)");
    }
    Console.WriteLine($"  grid: 100 m lines {Measure(grid.Verticals, grid.Horizontals)}; keypad lines at {grid.Keypad:0.00} {Measure(grid.ThirdVerticals, grid.ThirdHorizontals)}" +
                      $"; {grid.References.Count} references, {grid.LeftOut} left out; squares {(grid.Verticals.Length > 1 ? grid.Verticals[1] - grid.Verticals[0] : grid.Extent.Width):0} px wide");
}

// The square under the pointer and its ninth against the same view without the pointer: how much lighter (CIE L*) their
// pixels are inside the strips, the ninth's apart from the rest of the square, over the map's artwork or sheet (the ground
// around the map, L* 8 or less, left out, as GridContrast leaves it), in all and on dark and light ground; then what the
// strips and the readout say (docs/DESIGN.md "Map drawing", *The grid*, *Under the pointer*).
static void PointerContrast(Shturmap.Map.Camera camera, Shturmap.Map.MapScene scene, Shturmap.Map.MapRenderer.GridLayout grid,
    Shturmap.Map.MapRenderer.GridPointer pointer, SkiaSharp.SKImage withPointer)
{
    var (w, h) = ((int)camera.Viewport.Width, (int)camera.Viewport.Height);
    using var plainSurface = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(w, h));
    var at = scene.Pointer;
    scene.Pointer = null;
    Shturmap.Map.MapRenderer.Render(plainSurface.Canvas, camera, scene);
    scene.Pointer = at;
    using var plainImage = plainSurface.Snapshot();
    using var plain = SkiaSharp.SKBitmap.FromImage(plainImage);
    using var lit = SkiaSharp.SKBitmap.FromImage(withPointer);
    static double Lstar(SkiaSharp.SKColor c)
    {
        static double Lin(byte v) { var s = v / 255.0; return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        var y = 0.2126 * Lin(c.Red) + 0.7152 * Lin(c.Green) + 0.0722 * Lin(c.Blue);
        return y > 216.0 / 24389 ? 116 * Math.Cbrt(y) - 16 : y * 24389.0 / 27;
    }
    static string Median(List<double> steps) => steps.Count == 0 ? "none" : FormattableString.Invariant($"{steps.Order().ElementAt(steps.Count / 2):0.0}");
    var inner = grid.Inner;
    string Measure(SkiaSharp.SKRect area, SkiaSharp.SKRect? without)
    {
        var (all, dark, light) = (new List<double>(), new List<double>(), new List<double>());
        for (var y = (int)Math.Max(area.Top + 2, inner.Top + 2); y < Math.Min(area.Bottom - 2, inner.Bottom - 2); y += 2)
        {
            for (var x = (int)Math.Max(area.Left + 2, inner.Left + 2); x < Math.Min(area.Right - 2, inner.Right - 2); x += 2)
            {
                if (without is { } hole && hole.Contains(x, y) || pointer.Line.Contains(x, y) || grid.You?.Box.Contains(x, y) == true)
                    continue;
                var before = Lstar(plain.GetPixel(x, y));
                if (before <= 8)
                    continue;
                var step = Lstar(lit.GetPixel(x, y)) - before;
                all.Add(step);
                if (before <= 32)
                    dark.Add(step);
                else if (before > 40)
                    light.Add(step);
            }
        }
        return all.Count == 0 ? "none on the map"
            : FormattableString.Invariant($"median ΔL* {Median(all)} ({all.Count} px; dark ground {Median(dark)} of {dark.Count} px, light {Median(light)} of {light.Count} px)");
    }
    Console.WriteLine($"  pointer: {pointer.Reference} under ({at!.Value.X:0}, {at.Value.Y:0}) px; the square {Measure(pointer.Square, pointer.Ninth)}; " +
                      $"its ninth {Measure(pointer.Ninth, null)}; the readout's line {(pointer.LineShown ? "at " + pointer.Line : "not drawn")}");
}

// The squad grid's audit (docs/UPDATES.md): each map's A1 as the app fixes it and as the data's bounds would put it, so a
// new map or bounds that moved are seen after a tarkov.dev update. A new map gets its entry in GridOrigins (the corner
// printed here) and in GridOriginsTests.
static async Task Grid()
{
    var http = new CachedHttp(CachedHttp.CreateClient(), Shturmap.Session.AppPaths.Default.DataCache);
    var data = await new GameDataLoader(http).LoadAsync(GameMode.Pve, "en");
    var inv = System.Globalization.CultureInfo.InvariantCulture;
    foreach (var definition in data.MapDefinitions.OrderBy(d => d.Key, StringComparer.Ordinal))
    {
        var grid = Shturmap.Core.Maps.SquadGrid.For(definition);
        var bounds = Shturmap.Core.Maps.SquadGrid.FromBounds(definition);
        var flags = new List<string>();
        if (!grid.Fixed)
            flags.Add("NEW");
        else if (grid.Corner != bounds.Corner)
            flags.Add("MOVED");
        if (grid.Columns > Shturmap.Core.Maps.SquadGrid.Letters.Length)
            flags.Add("WIDE");
        if (definition.CoordinateRotation % 90 != 0)
            flags.Add("TURNED");
        var kind = definition.SvgPath is not null ? "svg" : definition.TilePath is not null ? "tiles" : "sheet";
        var also = definition.AltKeys.Count > 0 ? "; also " + string.Join(", ", definition.AltKeys) : "";
        var flagged = flags.Count > 0 ? "  " + string.Join(" ", flags) : "";
        var last = Shturmap.Core.Maps.SquadGrid.Letter(grid.Columns - 1);
        Console.WriteLine(string.Create(inv,
            $"{definition.Key,-22} rot {definition.CoordinateRotation,3} {kind,-5} A1 at x {grid.Corner.X,6:0}, z {grid.Corner.Z,6:0} (bounds: x {bounds.Corner.X,6:0}, z {bounds.Corner.Z,6:0}); {grid.Columns} x {grid.Rows} squares, A to {last}, 1 to {grid.Rows}{also}{flagged}"));
    }
}

static async Task Data(string mode, string language)
{
    var cache = Shturmap.Session.AppPaths.Default.DataCache;
    var loader = new GameDataLoader(new CachedHttp(CachedHttp.CreateClient(), cache));
    var gameMode = GameLogParser.ModeFrom(mode == "seasonal" ? "PvpSeason" : mode);
    var sw = Stopwatch.StartNew();
    var data = await loader.LoadAsync(gameMode, language);
    Console.WriteLine($"Loaded {gameMode} ({data.Language}) in {sw.ElapsedMilliseconds} ms{(data.Offline ? " from cache (offline)" : "")}: " +
                      $"{data.Tasks.Count} tasks, {data.Maps.Count} maps, {data.Traders.Count} traders, {data.MapDefinitions.Count} map definitions");
    foreach (var map in data.Maps.Values.OrderBy(m => m.Name))
    {
        var definition = data.DefinitionFor(map.NormalizedName);
        Console.WriteLine($"  {map.Name,-22} {map.ScenePath,-36} extracts={map.Extracts?.Count ?? 0,-3} artwork={(definition?.SvgPath is not null ? "svg" : definition?.TilePath is not null ? "tiles" : "NONE")}");
    }
    if (data.Tasks.Values.FirstOrDefault(t => t.NormalizedName == "audit") is { } audit)
    {
        Console.WriteLine($"Example: {audit.Name} ({data.TraderName(audit.Trader)}), level {audit.MinPlayerLevel}");
        foreach (var o in audit.Objectives ?? [])
            Console.WriteLine($"  - {o.Description} [{o.Type}] {string.Join("; ", (o.PossibleLocations ?? []).SelectMany(l => l.Positions ?? []).Select(p => $"({p.X:0.#}, {p.Y:0.#}, {p.Z:0.#})"))}");
    }
}

static GameLocations Locate()
{
    var env = new WindowsGameEnvironment();
    var found = new InstallLocator(env).Locate();
    Console.WriteLine("Candidates:");
    foreach (var c in found.Candidates)
        Console.WriteLine($"  [{(c.IsValid ? "ok" : "--")}] {c.Kind,-11} {c.Root}  ({c.Found}){(c.Rejected is null ? "" : " - " + c.Rejected)}");
    Console.WriteLine($"Chosen:      {found.Install?.Kind} {found.Install?.Root}");
    Console.WriteLine($"Logs:        {found.LogsFolder} (newest session {found.Install?.NewestSession:yyyy-MM-dd HH:mm})");
    Console.WriteLine($"Screenshots: {found.ScreenshotsFolder} (exists: {Directory.Exists(found.ScreenshotsFolder)})");
    var settings = new GameSettingsReader(env).Read(found.SettingsFolder);
    Console.WriteLine($"Settings:    screenshot key {(settings.ScreenshotKeys.Count == 0 ? "NOT BOUND" : string.Join(" or ", settings.ScreenshotKeys))}, language {settings.Language}");
    return found;
}

static void Replay(string? session)
{
    var found = new InstallLocator(new WindowsGameEnvironment()).Locate();
    if (found.LogsFolder is null)
    {
        Console.WriteLine("No logs folder found.");
        return;
    }
    session ??= LogTailer.NewestSession(found.LogsFolder);
    var tracker = new RaidTracker();
    foreach (var e in LogTailer.ReadSession(Path.Combine(found.LogsFolder, session!)))
    {
        switch (tracker.Apply(e))
        {
            case ModeChanged m:
                Console.WriteLine($"{e.At:HH:mm:ss} mode {m.State.Mode}");
                break;
            case RaidLoading l:
                Console.WriteLine($"{e.At:HH:mm:ss} loading {l.State.ScenePath}");
                break;
            case RaidStarted s:
                Console.WriteLine($"{e.At:HH:mm:ss} raid started on {s.State.LocationId ?? s.State.ScenePath} as {s.State.Side}");
                break;
            case RaidEnded r:
                Console.WriteLine($"{e.At:HH:mm:ss} back in menu{(r.Previous.RaidStartedAt is { } st ? $" after {(r.At - st):mm\\:ss}" : " (load abandoned)")}");
                break;
        }
        if (e is QuestEvent q)
            Console.WriteLine($"{e.At:HH:mm:ss} quest {q.QuestId} {q.Status}");
    }
}
