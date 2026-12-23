# Shturmap quest view

The quest view approved on 2026-12-12 (owner, 2026-12-12, from the quest view mock-up (v8) kept by the owner), after
eight rounds of a clickable mock-up from 2026-12-11. It answers what a quest needs, what it leads to and what is left
on the way to an unlock, Kappa or Lightkeeper, and in a raid it shows the quest at hand beside the map. This document
binds for the quest view until each part is built; as a part lands, its text moves into
docs/DESIGN.md and leaves here. Where this document and DESIGN.md disagree, this one wins for the quest view, and every
such place is marked **Departs from DESIGN.md**, with the section named.

**Where this document is silent, DESIGN.md holds**: use today's look from §4, "Design system" and "Visual language";
behaviour, placement, states and texts not named here stay as DESIGN.md describes them. The mock-up's own colours and
fonts are not a reference. Choices without a direct equivalent in today's look are marked
*(spec ruling, 2026-12-18: today's look)*; they are not owner decisions. The quest view's own motions remain in §12.
What the mock-up fakes is listed at the end (§14); what is still open before building is listed in §11.

**Look values**: DESIGN.md's token values and meanings apply throughout: `Ground` #0B0C0B, `Rail` #101110,
`Panel` #151614, `Raised` #1E1F1B, `Line` #2A2B27, `LineStrong` #45463F, `Ink` #D9D5C4,
`Muted` #8A8778 and `Amber` #C9AD62 (gold). Use Bahnschrift: section labels in `EyebrowText` (11,
semi-condensed semibold, uppercase, 0.14 em spacing), status words in `StatusText` (12, semi-condensed semibold,
uppercase, 0.08 em), titles in `TitleText` (17, semi-condensed semibold), body in the regular body style and
secondary text in `NoteText` (12.5). Quest-view sizes explicitly named below keep their layout roles in this face.
Corners are square throughout, including chips, tiles, search and picture frames. Focus uses `AmberHi` #E2CF9C
with a `Ground` line inside (DESIGN.md, "Design system").

Sizes are DIP at 100 % text size (CSS px in the mock-up). Text and icon glyphs follow DESIGN.md §4, *Text size*:
Windows' setting times the app's step, capped at 225 %, through its text-sizing curve. Spacing, frames, control
boxes, rail and details widths and the 1100 DIP width breakpoint do not scale. The smallest window keeps 900 DIP
width and grows to `560 + 410 × (factor − 1)` DIP high, limited by the monitor's work area, as today. The fixed
sizes below describe the 100 % layout; they do not establish that its contents fit at every text size. Every example
name in this document is invented, as in the mock-up; a quest named as a fact of today's data is the game's own.

**Content fit** *(build ruling)*: the named control and tile heights are minimums at 100 %, not clipping boxes.
Measure the text at the current language and text size, keep the specified padding and widths, and let controls,
rows, tiles and their containing bands grow to their contents. Chips and action rows wrap; tiles in one web use
the greatest required tile height in its capacity and position formulas. Keep the specified two-line name limits
and ellipses, with full names available to accessibility and in tooltips. Other text, including credits and button
labels, wraps without clipping; a word too wide for its line may break within the word. Do not shrink the type.
Fixed regions stay outside the content scrollers while they fit. If their measured height leaves less than one
body-text line for content, put the fixed region in its own vertical scroller, bounded to leave that line; its
controls remain reachable by Tab. The details retain their own scroller. This is the overflow fallback at any
height or text size; it does not change the width breakpoint or the content omissions in §8.

**Built out of a raid, slice 1** *(build ruling, 2026-12-18)*: §2's entry points out of a raid, §3, §4, §7 out of a
raid (without the brief, the pictures and the sources line), their motions (§12) and texts (§13). The web (§5), the
answers (§6), the raid (§8), the briefs (§9) and the pictures (§10) follow; where the built parts would lead to them,
the entry is left out (no question buttons, no answer), not shown doing nothing. This text moves into DESIGN.md once
the view's parts out of a raid have all landed.

**Built out of a raid, slice 2** *(build ruling, 2026-12-18)*: §5's web around one quest, with the details beside it
or under it as §5 places them, its motion (§12) and texts (§13); built and merged. Slice 1's interim placing, the
details alone in the web's place, at most 720 DIP from the left, is gone. Still to build out of a raid: the map
filter, `Not seen yet` and `Could start` (§3), the answers and the goal graph (§6), and the web's fit without sideways
scrolling (§5), which replaces the sideways fallback slice 2 built.

**Built out of a raid, slice 3** *(build ruling, 2026-12-18)*: the map filter, `Not seen yet` and `Could start`, the
names of two quests with one name and Kappa by the 1.0 rule (§3), the search header's count and `Clear search` (§4),
the web's fit without sideways scrolling (§5), the answers and the goal graph (§6) and the details' changes (§7), their
motions (§12) and texts (§13). Lightkeeper's goal row and answer wait for his route in the corrections file (§6), as
before. The rulings this slice made stand under *As built* in §6.

**Lists at the left, the quest at the right** (owner, 2026-12-22, from the raid view mock-up v1, approved the same
day): the left side lists quests and never turns into details; the right side shows one quest, in Plan, in Quests and
in a raid alike; pointing at a quest gives a short look. A click shows a quest and does nothing else; marking for the
raid is a control of its own; *pinning* is gone as a word and as an action. §8, §15 and §17 are written anew for it,
and §§1, 2, 7, 10 to 13, 16, 18 and 20 follow. **As built** *(build ruling, 2026-12-22)*: all of it, the guide line to NEXT,
the marker on every row, the pane with its tabs, × and its strip, Mark for raid, what says a row's quest is
shown, the raid's rail and pane (§8) and the short card in the full card's place. What was built for them and stays, stays by name below.

**Built of the raid's details, the briefs and the pictures** *(build ruling, 2026-12-18)*: §9's briefs and §10's
pictures with their credits and offline lines, the details' Sources differ marks (§7), a shown quest keeping its last
details when the catalogue drops its quest, and the shadow on long moves (§12). The rulings this made stand under *As
built* in §7 and §10.

**Answers and the goal graph** (owner, 2026-12-18, from the quests mock-up v4, after four rounds that day): the list
leads; a question turns it into its complete answer; a goal graph in the middle explains an answer that branches or
joins. They replace the ways of the earlier §6 and their line at the search. There is no overview of the whole quest
network (owner, 2026-12-18): the data's quest links are too sparse for one to read, most quests needing no other
quest, and an answer drawn in it was a knot of lines.

**Up and down, never sideways** (owner, 2026-12-18; DESIGN.md §4, principle 13): a mouse wheel scrolls up and down, so
nothing in the quest view scrolls sideways at any window size, the raid's included. The list, the answer's header,
the details, the web (§5), the goal graph (§6) and the raid's quest strip (§8) fit their width: names wrap, tiles and
columns narrow, steps and tabs wrap into rows, far columns go. A scroller wider than its viewport is a defect; every
state is checked at 1600 × 900 and 1920 × 1080, and the stacked form below 1100 DIP keeps the rule.

**Quest details everywhere** (owner, 2026-12-19, from the quest details mock-up v2, after two rounds that day; its
sizes replaced on 2026-12-22): one quest-details element, the pane at the right of the middle; Quests' middle only
where it adds something (no single-tile web); a quest's pictures all at once in the middle; optional global hotkeys.
§15 to §17 bind, and where they and §§1–12 differ they win; each replaced place is marked **Replaced by §15** (or §16,
§17). **Search with suggestions and story progress from screenshots** (owner, 2026-12-19, specified without a
mock-up): §18 and §19. Their texts are in §20.

**Built: the pane and Quests' middle, slice A** *(build ruling, 2026-12-19)*, as far as 2026-12-22 keeps it: §15's
pane in Plan and Quests with its splitter and `details.width`, the stacked form below 1100 DIP, the steps with their
breadcrumb, ← Back, Alt+Left and Esc, one chosen quest for Plan and Quests, Quests' middle (the line with nothing
chosen, the web around a linked quest, the widened details), ticks and notes in the pane, `In the quest web →` in
Plan's pane. Rulings that stay: Left on the splitter widens the pane (the splitter moves left), Right narrows it; an
item opened as a step shows its item card in the pane; a question asked in Plan's pane opens Quests with its answer;
in Plan's stacked form the map keeps the room its buttons and floors take, the pane giving way.

**Built: pictures in the middle, slice B** *(build ruling, 2026-12-19)*: §16 whole. Rulings that stay: opening shows
all pictures, the thumbnail clicked being One large's start; a thumbnail of a step's quest in the pane opens that
quest's pictures, the shown quest unchanged. The line under a caption is the objective's maps as its row says them,
none where its text names the map. While pictures cover the map its keys (F, zoom, 0, Page Up and Page Down) do
nothing and its buttons and foot stand hidden under them; cues, notices and the screenshot taps' plate stay over them.
In One large the focus stays on the step button pressed while it can still be pressed.

**Built: optional global hotkeys, slice C** *(build ruling, 2026-12-19)*: §17 whole: `RegisterHotKey` in
`src/Shturmap.App/GlobalHotkeys.cs` through a subclass of the main window, the Settings section, the warnings, the
refusal's line and start notice, the key hints, help, the diagnostics and the README's sentences. Rulings made in
building: a combination is kept in shturmap.db and named as the game writes and names keys (`LeftControl+LeftAlt+K`,
shown `Ctrl+Alt+K`, Page Up as `PageUp`), and `{combination}` names the clashing binding so; the clash warning shows only
while the hotkeys are on (the README reads the game's bindings then), the layout's character always; a refused
combination is named in no hint; with several refused at a start, the notice names the first and Settings each; while a box
records nothing is registered, a combination without Ctrl or Alt leaves it waiting, Esc or the focus leaving cancels;
an action run
by a hotkey says what it did as its control's click does, nothing naming the key; zoom acts where the map shows (not
under the desk, under pictures over the map, or in Quests' middle without its map). The layout's character comes from
Windows (`ToUnicodeEx` with a made-up key state), never from a key read.

**Built: search with suggestions, slice D** *(build ruling, 2026-12-19)*: §18 whole: the suggestions under Quests'
field and under Plan's field at the top of its rail, their keys, choosing each kind, the item's token with `NEED {item}`
and `UNLOCK {item}`, free text over briefs, Bring and places with the line of what matched, Plan's choice opening Quests.
Rulings made in building: the typed text always searches all text (§4 with §18's additions), so `Search all text` and
Enter with nothing highlighted close the list and keep the text; a name that starts with the text ranks first, then one
in which each word of the text starts a word, then any other, ties in catalogue order, among items the shorter
name first (the round before its ammo packs); ITEMS are the objectives' items and Bring's (keys, gear, weapons, what is placed
or left at an exit) and the unlocked offers' items, never a sale objective's list of what a trader takes (thousands of
items), which neither makes a quest need an item nor is searched; an item's category is its most specific one, named
as the data names items, none for a quest item; a map's `{n} quests` counts quests with an objective there; the
corrections file's places are its pictures' captions, said as `Objective · {caption}`; `Unlock · {item}` names the
unlocked item; a match line is the first field, in §18's order, that holds a word the name and trader don't, cut to
44 characters around the word with `…`; with a token, typed words narrow its list; a link to a quest that doesn't need
the token's item lifts the token as it lifts other filters (§2); the list stands in the window's own tree over what it
covers (the layout check's deliberate layer), and the highlight is announced as a notification of the field; Plan's
field shows only in Plan (not under the desk), and a choice there empties it.

## 1. What it is, and why

- **An exception beside §1's three questions** (owner, 2026-12-11; approved 2026-12-12): players plan by quest lines,
  unlocks and long goals (Kappa, Lightkeeper) as much as by map, and the quest card shows one quest at a time with no
  way along its line. **Departs from DESIGN.md**, §1 (the three questions; "When in doubt, leave it out").
- **Out of a raid**, a view of its own in the map's place, beside Plan and the desk: every quest in a list, a search,
  a map filter for planning a raid, answers to the player's questions (what a quest still needs, what it opens, what
  is left for Kappa or Lightkeeper) with a goal graph where an answer branches, a web around one quest, and the
  chosen quest's details.
- **In a raid**, information only, never the web (owner, 2026-12-12): the rail keeps its lists and the pane at the
  right shows the quest NEXT names by itself (owner, 2026-12-22; §8), so the brief, the open objectives with distance
  and direction, their pictures and the gear stand beside the map. Nothing in it needs a click (principle 1); a click
  on another quest is optional.
- **Quest states come from the logs alone** (principle 7). A quest whose state the logs cannot carry says so and gets
  no guessed state (§3, *Honest states*). A quest the logs have never shown is `Not seen yet` (owner, 2026-12-18): the
  logs never prove that a quest was not started. The view never sets a tick by itself; the player ticks in the
  details pane (DESIGN.md "Quest cards", *Ticks*; §15, *Ticks and notes*). Story chapters take their state from the
  player's screenshots of the game's story screen (§19). An ordinary quest with no observation is not
  evidence of availability or a lock: a quest begun before the oldest log is unknown (DESIGN.md §8, *Quest progress*).
  Completion inferred from a later quest remains identified as inferred, rather than a dated log event (§7).

## 2. Entry points

- **QUESTS beside PLAN | DESK** at the rail's head: three words, `PLAN | DESK | QUESTS`, one frame (owner,
  2026-12-11; approved 2026-12-12). Use today's switch: a `LineStrong` frame and dividers, 36 DIP high,
  title-style words; the chosen third on `Raised`, its word and 3 DIP left bar in `Amber`, the others on `Rail`
  with `Muted` words and `Raised` under the pointer (DESIGN.md, "The stash desk", *The switch*).
  The chosen state changes at once, without a travelling bar *(spec ruling, 2026-12-18)*.
  **Departs from DESIGN.md**, §4 principle 3 (two words, two views out of a raid).
- **The pane's link** out of a raid: `In the quest web →` after `Wiki page ↗` at the foot of Plan's pane opens the
  view with that quest chosen. **Departs from DESIGN.md**, "Quest cards" (a link to the wiki page, nothing else).
- **From the stash desk** *(build ruling, 2026-12-22)*: a click on a quest named on an item card opens the view with
  that quest chosen: the desk has no pane.
- **In a raid** the view has no entry: the pane shows the quest (§8).
- **Leaving**: PLAN opens Plan; DESK opens the desk; QUESTS opens the quest view. Esc with no card, flyout or
  picture open returns from the quest view to Plan. From a desk opened by a stash screenshot over the quest view,
  Esc with no card open closes the desk and returns to Quests (§11's build ruling); an explicit PLAN or QUESTS
  still opens its named view. These view choices do not clear picks (DESIGN.md, "Keyboard"). Leaving for Plan or
  the desk with the keyboard focus inside the view (its rail or its panel) puts the focus on the rail's MAP list, since
  the map is no focus stop (owner, 2026-12-18); a focus elsewhere stays where it is. A raid
  loading takes the window from the quest view as it does from the desk: the view is replaced by the raid map and
  rail at once, under today's RAID LOADING cue (DESIGN.md §4 principle 3 and "The stash desk",
  *When the desk comes and goes*) *(spec ruling, 2026-12-18)*; the raid's end goes back to Plan, as today.
- **View memory** *(build ruling)*: keep selection, search, chips, trader/Story filter, map, answer (with its
  shown later quests and shown done quests) and scroll positions in memory while this window stays in the same game
  mode, across Plan/Desk/Quests, screenshots and raids. Choosing QUESTS again changes none of them. A restart or mode
  change starts with the empty filters/search already specified, no answer, scroll at the start, and no quest chosen
  (§15, *One chosen quest for Plan and Quests*); with no catalogue yet, leave web and details empty until it arrives.
  Reconcile retained
  ids against accepted data, keeping surviving ids; if the selected quest disappears, use the first remaining quest. A
  card link chooses its explicit target, clears ordinary filters/search only if they would hide it, and reveals its
  ordinary group row; choosing it otherwise follows §6 and keeps a shown answer. Opening by that link focuses the row;
  opening by QUESTS keeps focus on QUESTS. A language change reformats the retained view after its data arrives,
  without saving new preferences.
- **A card link while an answer shows** *(build ruling, 2026-12-19)*: the answer stays, as it does until cleared (§6),
  and the filters under it stay as they are. Where the quest stands as a row in the answer, that row is brought into
  view and focused; otherwise the details' scroller takes the focus.

## 3. The list (the rail)

The rail keeps its 384 DIP width. From the top:

- **Fixed** (does not scroll): `Plan | Desk | Quests`; the trader strip; the map menu; the state filters; the two
  goal rows; the questions; while an answer shows, its header (§6).
- **The trader strip as a filter**: today's strip (one portrait per trader, the figure its active quests' count). A
  click shows only that trader's quests and marks the portrait held; another click, or another portrait, lifts or moves
  it. Tooltip `{trader}: show only this trader's quests`. After the traders, a `Story` button with the book glyph
  (tooltip `Story chapters`) shows only the Story group. In the view the strip filters; it does not hold Plan's focus.
- **Chapter filters** (owner, 2026-12-20): under the Story cell, a wrapping row has one keyboard-reachable chip per
  chapter. Its name accompanies an active mark, a current-reading check, a possibly-out-of-date mark or an unread
  circle; one with a reached ending has no active mark. Choosing a chip selects Story and that chapter with its parts; choosing it again clears the chapter.
  A portrait or the Story cell clears the chapter choice. Clear filters clears it too. No sideways scrolling.
- **Map** (owner, 2026-12-18), for planning a raid: a menu `Map` with `All maps` and every map an objective names, in
  the data's language, under the strip across the rail's width, in today's menu style *(spec ruling, 2026-12-18:
  today's look)*. With a map chosen the list holds the quests that are active or could start (*Could start* below)
  with at least one objective on that map; each such row adds `{n} objectives on this map`. It combines with the
  trader filter, chips and search by AND. The logs show no single objective, so every objective of such a quest
  counts as open; an objective without a map counts for no map; a note under the groups says so. The middle keeps
  the map. `All maps` lifts it; `Clear filters` beside the chips lifts trader, map and chips together.
- **State filters**: chips `Active`, `Could start`, `Done`, `Kappa`, any number at once; a quest shows when it
  matches any chosen chip (Kappa: in Kappa's 1.0 set, §6). Chip 24 DIP high, a 1 DIP `Line` frame, square corners,
  words in status-word style (Bahnschrift semi-condensed semibold 12), `Muted`; chosen: `Raised`, `Amber` words, a 3
  DIP `Amber` bar at its left, taking today's switch as the nearest control *(spec ruling, 2026-12-18: today's look)*.
  Initially no chip or trader is chosen: no chips means all states. Within the chips the test is OR; that result, the
  trader/Story filter and the search are combined with AND for the ordinary groups. Story uses the same single
  trader-filter slot as the portraits: another click clears it; a portrait replaces it, and Story replaces a portrait.
  A quest with honest words instead of a state matches no state chip; it can match Kappa if it is in Kappa's set,
  without entering the goal count. An answer remains complete (§6). `Available` and `Locked` are not offered: the logs
  give no quest either state; `Could start` takes the place of `Available` (owner, 2026-12-18), and `Locked` has no
  rule.
  *(Build ruling, 2026-12-18)*: story chapters and quests known only to the wiki have no data before the corrections
  file (§11): the `Story` button, group and honest words appear only when the data holds such quests. The corrections
  file now adds the story chapters and their steps (2026-12-19); quests known only to the wiki still have none.
  *(Build rulings, 2026-12-19, story)*: a quest the corrections file marks as story is a story quest whatever trader id
  it names, chapter or step: it stands in the Story group only, counts for no trader (no portrait figure, group, head
  count or catalogue trader, in Plan too; a trader only story steps name is none), and the Story button shows only the
  Story group,
  Active included. The button is a strip cell as wide as a portrait's, its book glyph at the portrait's size, held as a
  portrait is; `Story` is its accessible name, `Story chapters` its tooltip. The catalogue's quest count takes every
  quest, story ones included. A story quest the logs haven't shown has the honest words; one they show (or imply done)
  keeps that state. The search finds a step by its shown name and every story quest by `Story`.
- **Could start** (owner, 2026-12-18): a quest the logs have not shown whose quest needs are all met by the states
  the logs show (each need's accepted statuses, §5). Level and loyalty never decide it: Shturmap knows neither the
  player's level nor loyalty and asks for neither (owner, 2026-12-18), so the row names them (`Could start · needs
  level 42`, `Could start · needs {trader} loyalty 2`). It is an estimate from the quest data, never `Available`: the
  logs never say a quest is offered. An active quest is not `Could start`.
- **Goal rows**: `Kappa: {done} of {all} done, {left} to go` and the same for `Lightkeeper`, each on `Panel` with
  `What's left?` at its right, which shows that goal's answer (§6); while it shows, the row has a 3 DIP `Amber` bar
  at its left. Kappa counts the game's 1.0 set (§6), never tarkov.dev's Kappa marks (owner, 2026-12-18); the K mark
  and the `Kappa` chip use the same set. Counts take only quests the logs can follow.
  *(Build ruling, 2026-12-18)*: Lightkeeper's row comes with his route's data (§6). `What's left?` comes with §6.
- **Questions** (owner, 2026-12-18): under the goal rows, `What do I still need?` and `What does it open?` for the
  chosen quest, in today's button style; without a chosen quest they are off. The same two stand at the details'
  head (§7).
- **Scrolling part**, in this order, on the rail's `Rail` ground, with `EyebrowText` heads and today's
  12–18 DIP between groups and 20 DIP above a section label (DESIGN.md, "Design system"):
  1. while a search is typed: one line, `{n} quests and {m} unlocks match "{text}"`, then the `Unlocks` group (§4);
  2. while an answer shows, the answer instead of items 1 and 3–5 (§6); the search, chips, trader and map stay set
     and come back when the answer is cleared;
  3. **`Active`** (owner, 2026-12-12; not in the mock-up): every quest the player has active, from all traders, in
     level order, the same row as elsewhere with the trader's portrait letter visible at its right. A shortcut, not a
     move: the trader groups below stay complete, with active rows still marked there, so a trader's count and line
     read whole. Absent when nothing is active. It follows the filters and the search as every group does *(spec
     ruling)*; the `Active` chip stays;
  4. `Story`: story chapters, which belong to no trader (owner, 2026-12-12; approved from the mock-up);
     **A story step's name** (owner, 2026-12-20, replacing the list-position rule of 2026-12-18):
     `{chapter} · part {number}`, the chapter's name and the step's 1-based place in play order, wherever a step
     shows. Follow the chapter's unlock chain from its first part; roots reached from outside the chapter's main
     line and their following parts come last. Equally available parts keep the data's list order. A requirement
     on the chapter itself does not make its first part an outside root. SPT's texts name 2 of the 189 steps.
     Reader matches and kept progress use part ids, so changed numbers never move a reading to another part.
     A notice or a row outside the view (a quest started or done in the log, a stash mark, BRING's `for`, an item's
     source `after`, an unlock's quest, the Scav raid's loot) names a step so too, never by its empty name in the data
     *(build ruling, 2026-12-19)*.
     *(Build ruling, 2026-12-19)*: each chapter in catalogue order, its steps after it in play order; a step no
     chapter in the data lists comes last, by its own name. Its rows and the Active shortcut show `Story` in the
     trader's place, the book glyph for the portrait. Chapters are folded: one row per chapter with `{n} steps` and
     the honest words once under its name and a chevron at its right (right folded, down open). A click, Enter or
     Space on a chapter's row chooses it and opens it, and on the chosen open chapter closes it; Right opens it, Left
     closes it, Left on a step closes its chapter, the focus on the chapter's row. An open chapter's steps stand under
     it 16 DIP further in, without the honest words again (tooltips and screen readers still say them). A step chosen
     from elsewhere (a search, an answer, a card's link, a tile, the raid) opens its chapter; closing the chapter of
     the chosen step chooses the chapter. While a search, a chip or a map narrows the list, a chapter with a step
     shown opens, and a chapter stands as the head of its shown steps. Opened chapters are part of the view's memory
     (§2) and start folded after a mode change. A story step's need the data lacks is named `an earlier story step`,
     never by its id (the corrections file names none of them);
  5. one group per trader in the strip's order, head `{trader} · {done} of {count} done`, plus ` · {n} can't follow`
     where it has quests the logs can't follow (those stay out of both counts). Rows by level.
     **Level order keeps quest lines together** (owner, 2026-12-18): a row sorts by its quest's level where the data
     gives one above 0, else by the highest sort level among the quests it needs (followed through their needs, each
     quest once), else 0; at one sort level a quest comes after the quests it needs in the same list. The data names no
     level for many quests, and sorting those as 0 split a line across a trader's group. The row still shows the
     data's level. The same order holds in Active and in the details' list of what a quest opens.
  A group with nothing to show after filters and search shows no heading or gap.
- **A row**: type glyph, name (13 semibold `Ink`, wrapping to two lines, then trimmed with "…", the full name in the
  tooltip and the accessible name; owner, 2026-12-18), Kappa and Lightkeeper marks, level (12, `Muted`, tabular),
  state mark; under the name, for a quest the logs can't follow, its words (§3, *Honest states*, 11,
  `Muted`). Rows use 3 DIP above and below and 10 DIP either side, taking the upper end of today's 2–3 DIP
  inside-row spacing (DESIGN.md, "Design system") *(spec ruling, 2026-12-18: today's look)*.
  Marks: `K` and `L`, 9.5 bold in a 1 DIP `LineStrong` frame with square corners. State marks: active a filled 9 DIP square in `Amber`;
  done a check in `Muted`; `Not seen yet` and `Could start` have none (owner, 2026-12-18). Done names are `Muted`.
  Tooltips name the state (`Active`, `Could start`, `Not seen yet`, `Done`, `Failed`) and the marks
  (`Needed for Kappa`, `Needed for Lightkeeper`).
- **Chosen row**: `Raised`. Under the pointer: today's linked fill, `Amber` at 18 %, over the row's base
  (`Raised` when chosen, `Rail` otherwise; DESIGN.md, "Design system", *Colours*).
- **Two quests with one name** (owner, 2026-12-18): the name carries what tells them apart wherever it shows (row,
  tile, chip, details, answer header): another trader, `{quest} · {trader}`; the same trader and different factions,
  `{quest} · BEAR only` / `USEC only`; otherwise one level of what it follows, `{quest} · after {needed quest}`,
  naming the first quest it needs that its twin does not, by its plain name; where that still leaves two equal
  names, its maps follow (`… · after {needed quest} · {map}`). Only where even the maps are equal
  does the next level of what it follows come in, `{quest} · after {needed quest} after {quest before it}` (today the
  two `The Price of Independence` of BTR Driver, both after a `Battery Change`) *(build ruling, 2026-12-18)*.
- **Choosing**: a click, Enter or Space on a row chooses the quest: the pane shows it, and on
  the chosen quest a click does nothing (§15). Resting on a row opens the short card (§15).
  Each displayed row is a Tab stop, in displayed order; Shift+Tab goes back. This does not restore the removed
  arrow-key rail navigation (DESIGN.md, "Keyboard").
  Rows expose a button's Invoke action; their accessible names include the full quest name, trader, level, state
  or honest words, and K / L meanings. Expose `Chosen` as item status for every occurrence of the chosen quest.
  Tab follows the rail's displayed controls and rows, then the search/actions, web viewport and its tiles, then
  details controls; Shift+Tab reverses it. Bring a focused off-screen control into view. Preserve focus on its
  existing instance through updates. If that instance goes, focus the next surviving row in its old group's order,
  otherwise the previous one, otherwise the QUESTS control. Selecting a quest does not move focus into details.
  Static heads remain readable by Narrator; decorative marks add no separate Tab stops or announcements
  *(build ruling)*.
- **Re-orders** (filters, search, a quest becoming active or done) move as §12 *The list re-orders*; the
  rule for lists under the pointer holds (owner, 2026-12-12): one that comes from the logs while the pointer is over
  the list waits until the pointer leaves; the player's own actions (a filter, a search, a chosen way) move at once.
  Re-orders from new data and other non-player changes also wait. **Departs from DESIGN.md**, "Quest cards",
  *The lit row comes into view* (a list never moves under the pointer): the player's own changes are the exception.
  Only list membership, order and positions wait; current row values, state marks, counts, details, web and live
  way update immediately. Resolve activation by quest id against current data, never by the old row index; a quest
  removed from the catalogue has an inert row until the deferred layout is applied. A player action applies the
  latest pending layout immediately. Keyboard focus alone does not defer a change; use the focus recovery above
  when it removes a focused row *(build ruling)*.
- **Honest states** (owner, 2026-12-12; approved from the mock-up): a story chapter says `Story progress isn't in the
  game's log`; a quest known only to the wiki says `Not in the game's log yet`. Wherever a state would stand (row,
  tile, details) these words stand instead: no state mark, no lock, no completion, no level-gate guess. They are in no
  Kappa or Lightkeeper count and in no trader's done count.
- **Counts and ties**: portrait figures are the unfiltered active counts. Trader heads count all that trader's
  trackable quests and completions, regardless of search or chips; Story is outside those totals, and wiki-only
  quests are counted separately as `can't follow`. Kappa's goal row counts the trackable quests of its 1.0 set,
  the reward quest with everything it needs (§6; owner, 2026-12-18); Lightkeeper's, his route's quests (§6); a quest in
  both counts once in each goal. The search count is distinct matching quests after the ordinary filters, not row
  appearances in Active and trader groups; its unlock count is the search's unlock matches. Sort-level ties keep
  catalogue order once needs are placed. The first search match is the first in catalogue order.
- **Unobserved and failed quests** (owner, 2026-12-18): an ordinary quest with no resolved observation says
  `Not seen yet`, without a state mark or invented provenance, in place of today's `Not started`; with its quest
  needs met it is `Could start` instead (above). Keep the existing failed state and its provenance.
  *(Build ruling, 2026-12-18, after §11's 2026-12-13 decision)*: a failed row's mark is the word `Failed` in the
  status words' style, `Muted`, in the state mark's place, its name `Muted`; a row not seen yet has no mark. Tooltips
  and screen readers name the state, `Not seen yet`, `Could start` and `Failed` included.
- **The Active shortcut's extra letter** *(build ruling)*: reserve an auto-sized slot after the state mark, using
  the strip portrait's letter and tooltip; the name takes the remaining width and trims as already specified.
  K / L marks, level and state keep their existing order. The accessible name already names the trader in full.
- **New glyphs** *(build ruling)*: use Segoe Fluent Icons, as for the existing controls: `ReadingMode` U+E736
  for Story and the quest book, `Location` U+E81D for the pane's `Next` tab and its line, and `Warning` U+E7BA for a
  failed picture. These glyphs take the surrounding text's
  existing Ink/Muted colour, without a new status colour; decorative copies are hidden from accessibility, since
  the enclosing control already names its action/state. Quest-failure marks remain undecided, separately.

## 4. Search

§18 adds suggestions while typing, filters by a chosen item, map, quest or trader, and the same search from Plan.

- **One field** at the top of the map's place: 32 DIP high, at most 520 DIP wide, a 1 DIP `LineStrong` frame on
  `Panel`, square corners, the search glyph in `Muted`, placeholder `Search quests, objectives, items, unlocks, maps`
  (accessible name `Search the quests`); focused, a 2 DIP `AmberHi` ring with `Ground` inside
  (DESIGN.md, "Design system", *Colours*).
  It starts empty. The header is on `Rail`, padding 10 above and below, 14 either side, 10 DIP between pieces,
  a 1 DIP `Line` rule at its foot. Search takes the available width up to its maximum; then `Clear search` while
  the field holds text, and at the right the catalogue's count `{quests} quests · {traders} traders` (`Muted`;
  owner, 2026-12-18, from the mock-up v4). Below 1100 DIP the header wraps. Its height follows its contents; §5's
  percentages and web height use the room below it. At every width wrap when the pieces do not fit, rather than
  squeeze or trim their text. The search's minimum width is `min(240 DIP, available inner width)`; each action needs
  its measured label plus its padding; pieces that cannot share a row wrap onto following rows, in reading order. The
  header's actual height, including every wrapped row, is subtracted before laying out web/details; the general
  fixed-region overflow rule applies *(build ruling)*.
- **What it searches**: quest names, traders, objective texts, maps, items and unlocks (what a quest's completion lets
  a trader sell or barter). Trim leading/trailing whitespace, split on runs of whitespace and ignore case; each
  piece must occur as a substring, in any order, in the combined quest name, trader name, objective texts, maps,
  objective items and unlock item names. Words may match different fields. Punctuation stays literal; a string
  without spaces is one piece, with no extra language-specific word segmentation. Unlock matching separately tests
  its item name, trader name and kind (sale or barter), not its prerequisite quest name or loyalty number.
  Sale/barter is the offer kind; ammunition is an item type, not a third offer kind *(build ruling)*.
- **What it does**: matching quests fill the list (with the filters) and light in the web (the linked fill); matching
  unlocks get the `Unlocks` group, one row each: the item's cell, its name, `{trader} · loyalty {n} · after {quest}`
  and `What do I still need?`, which shows the answer `To unlock {item}` (§6) and replaces any answer; no answer
  comes by itself. Typing never chooses a quest: the choice changes only on a click, or on Enter or a click on a
  suggestion or a result row (§15, §18; *build ruling*, 2026-12-19, **replaces** the choice after a search: one unlock's
  quest, else the first match). While an answer shows, the search keeps its text and count and changes neither the answer nor the list
  under it; the answer's header says so (§6).
  Unlock rows come from the existing trader sale offers and barters with a known task unlock. Their displayed
  identity is `(mode, item id, sale/barter, trader id, loyalty level, unlock quest id)`; collapse duplicates of that
  tuple, irrespective of price or barter ingredients, which this view does not show. Different traders, loyalty
  levels or prerequisite quests remain separate matches and keep separate `What do I still need?` actions. Preserve
  source catalogue order for ties. An offer with no resolvable unlock quest supplies no quest-way row. A zero-match
  search uses the existing count sentence with zeroes, omits empty groups and keeps the selected details; it needs no
  additional empty-result message *(build ruling)*.
- *(Build ruling, 2026-12-18)*: notices (DESIGN.md §4, the one-line notices at the map's top centre) keep clear of the
  search header and the details' head while the quest view shows: they stand 8 DIP under the header, at the top centre
  of the view's place, and while one shows the web and the details start 8 DIP under it; when it goes they move back up.
- *(Build ruling, 2026-12-18)*: until the answers are built (§6) an unlock's row has no `What do I still need?` and
  chooses nothing; a single qualifying unlock still chooses its quest. The search's words for an offer's kind are
  texts of their own (`sale`, `barter`), so the search finds them in the language in use.
- Typing keeps the focus and puts the caret at the end after each input change, including insertion, deletion and
  paste in the middle; the list moves as the player's own action (§3).
  Keep one native TextBox alive across result updates. During IME composition leave provisional text, selection
  and caret to the input method; apply matching and the end-caret rule once the composition commits. Escape first
  belongs to composition. Otherwise it clears search and consumes the key, even when the field is empty; it never
  leaves Quests while this TextBox has focus. All other editing keys stay native *(build ruling)*.

## 5. The web

**Stable exploration** (owner, 2026-12-20): the drawn shape stays while the player chooses its quests. A choice
already drawn changes the chosen outline and its needs and opens paths, including their earlier and later links.
Other tiles stay in place at 72 % opacity; unrelated lines keep their quieter frame colour. Tile positions, step
heads and scroll offsets do not change. There is no tile travel or re-centring for that choice; this narrows §12's
*Another quest is chosen* motion to a replacement graph. Only a choice outside the drawn graph gathers another web.
A resize or a text-size change fits the same membership to its new room. A live state update refreshes every drawn
tile, including one outside the new choice's usual gathering range, without gathering a different set.

The web stands beside §15's pane, or above it in the stacked form. Its viewport is the room left after the
rail, search header and pane, including room for the vertical scroll bar.

- **Story chapter or part**: every part of that chapter and every quest requirement between its parts, including
  branches and joins. The chapter itself is also a selectable tile, with only its real requirements; membership
  does not invent a dependency between the chapter and its parts. Quests outside the chapter are named in the tiles'
  relationship text and details, without adding them to the chapter's graph.
- **Trader quest**: gather its needs breadth first up to three links back, then what it opens up to two links on,
  each quest once. The distance limits choose membership, not placement. Once gathered, keep that set while its
  drawn quests are chosen.
- **Top to bottom**: a quest follows its dependencies among the drawn tiles. Each nonempty step has a `Step {n}`
  head, then tiles across in rows, using §6's layout: 18 DIP at the left, 36 at the right, at least one tile per row,
  a tile at most 260 DIP wide, 20 DIP across, 14 DIP between rows and 36 DIP after a step. At a width smaller than
  the insets, the insets shrink too. No distant step or excess tile is hidden, and there is no `+ {n} more` summary.
  Within a step, keep the list's level order, then catalogue order.
- **Lines**: from the needed tile's foot centre to its needer's top centre, bending halfway. A link that would cross
  another tile uses §6's gutter between columns. On the chosen quest's needs or opens paths: `Amber`, 2.5 DIP;
  otherwise `LineStrong`, 1.5 DIP. All links among drawn tiles remain drawn. Cycles end at visited ids; no tile is
  duplicated, and their links and accepted states remain in the relationship text even where a dependency cannot
  stand above its needer.
- **Scrolling**: vertical only. A replacement graph initially brings its chosen quest into view where needed;
  choosing an existing tile leaves the scroll alone. The wheel, native scroller keys and dragging empty space move
  it up and down. A 40 DIP fade of `Ground` at the foot says more lies below. Nothing scrolls sideways.
- **Choosing**: click, Enter or Space chooses a tile's quest. On the chosen tile it does nothing, leaving pane steps and
  keyboard focus alone. Closing the pane leaves nothing chosen (§15); then the middle follows §15 and this web goes
  away.

Requirements keep every accepted status in visible and accessible text; alternatives on one reference are not
several prerequisites, and an absent status list does not mean completion. A missing reference stays a named need,
using its id where no name is supplied, without a fabricated tile or state. Faction and event fields provide no log
evidence. The web never writes a quest's state.

The viewport is a native vertical scroll viewer and a Tab stop. Every tile is a separate Invoke control in step and
row order, with the full row name and state, its chosen status and `Needs: {quests}. Leads to: {quests}.` relationship
text, including references outside the drawing and their conditions. Decorative lines and heads have no focus stops.
If a focused tile disappears, focus the viewport. The list does not scroll to a tile's choice. Map shortcuts leave
the web alone while Quests hides the map; Page Up/Down acts on the focused scroller.

**Tiles**: at least 56 DIP high, measured to fit their words at the current text size, `Panel`,
a 1 DIP `Line` frame, square corners, padding 4 × 8: type glyph; name (12.5 semibold, up to two lines); under it
`{trader} · {level}` (11, `Muted`) or the honest words; at the right the K / L marks over the state mark. Tooltip
`{quest} · {trader} · level {level} · {state}`. A click, Enter or Space chooses it.
- Chosen: `Raised` with a 1.5 DIP `Amber` outline. On an answer's longest remaining chain: a 1 DIP `Amber` frame.
  Active: a 1 DIP `LineStrong` frame. A search match: the linked fill. Done: name and glyph `Muted`; locked: name
  `Muted` *(spec ruling: words step back instead of the mock-up's 55 % opacity)*. Border priority is on-chain over
  active over the plain frame; the chosen outline stands over any of these. Chosen uses `Raised`; search-match fill is
  the linked overlay on that base (or on `Panel` when unchosen), as for rows *(spec ruling, 2026-12-18: today's
  look)*. Muted done/locked words and K / L marks keep their meaning in every combination; the keyboard's 2 DIP focus
  ring is separate from the chosen outline.

All tiles take the tallest tile's measured height, never less than 56 DIP, at the text size in use. Story progress
stands on its own line under the tile's words; states and accepted requirement conditions keep their existing meaning.
The keyboard's focus ring is separate from the chosen outline. Search matches and hover keep the linked fill.

## 6. Answers and the goal graph

A question turns the list into its complete answer (owner, 2026-12-18, the quests mock-up v4). An answer is about
quests; level, loyalty and standing stand on its rows as facts.

- **The questions**: `What do I still need?` and `What does it open?` for the chosen quest (rail, §3, and details,
  §7), `What's left?` on a goal row (Kappa, Lightkeeper) and `What do I still need?` on an unlock's row (§4). Asking
  chooses the quest it is about (for Kappa, the quest that gives the container). A new question replaces the answer.
- **Complete and independent**: the answer holds everything that answers it, whatever the trader, map, chips and
  search; they stay set and come back when it is cleared. It stays until `Clear answer`, Esc (with nothing else to
  close) or another question. Choosing another quest, in the answer or outside it, keeps the answer: the details
  follow the choice and the goal graph marks it.
- **The header**, fixed above the rail's scrolling part, 14 DIP in from the rail's sides: `Panel`, a 1 DIP `Line`
  rule on top, a 3 DIP `Amber` bar at its left, padding 10 × 12: `COMPLETE ANSWER` (`EyebrowText`) with `Clear
  answer` at its right; the title (`TitleText`, wrapping): `Before {quest}`, `What {quest} opens`, `To Kappa`, `To
  Lightkeeper`, `To unlock {item}`; the count (`NoteText`, `Ink`); `Independent of trader, map, state and search
  filters.` (`NoteText`).
- **What a quest still needs**: every quest with an unmet condition on the way back from it, followed through their
  own unmet conditions, across traders; a met condition ends the walk. Shared needs appear once, by quest id. The
  quest asked about stands after them under `The goal`, outside the count. A need for a quest the data lacks stays a
  named need (§5), never a guessed route.
- **Kappa** (owner, 2026-12-18, building on 2026-12-13): the game's 1.0 rule: the quest whose reward is the Kappa
  container, found in the data by that reward, its direct needs and everything they need; the answer is the part of
  that set not done. tarkov.dev's Kappa marks count nowhere (goal row, K mark, chip, answer). The check run compares
  the set with the wiki's page of that quest and marks a difference "Sources differ". Its player level and trader
  standing (a loyalty level with seven traders and a standing with Fence when this was written) stand on that
  quest's row (below), not as lines of their own; the wiki's former per-quest Kappa field described the game before
  1.0 and is not used.
- **Lightkeeper** (owner, 2026-12-13): tarkov.dev marks no quest as needed for Lightkeeper and lacks the eleven
  quests that lead to him, which the wiki has and the game's own quest data has with their ids. Unlocking him needs
  those eleven quests, a step of the Tour story chapter, a loyalty level with six traders and an item the quests
  name; his own line then has ten quests. The answer's quests come from the wiki's route, cross-checked by the check
  run against the game's quest data, and reach players in Shturmap's corrections file with the quests tarkov.dev
  lacks (§11), so this answer is built after that file. The story step, loyalty levels and item stand on the rows
  they belong to; where the wiki and the game's data differ on a link, the answer shows the wiki's and marks it
  "Sources differ".
  *(Build ruling, 2026-12-19)*: a story step a quest needs stands in the answer as a row like any need, by its step's
  name, `Story` in the trader's place and the honest words for its state; it gets no `Could start` line, only the
  quest needs it has unmet.
- **What a quest opens**: the quests that need it, `Direct follow-ups` first, each with what else it still needs
  once the chosen quest is done; the later ones are counted and folded, `Show {n} later quests` / `Hide later
  quests`.
- **Steps**: each quest after everything it needs in the answer; a quest's step is zero with no need in the answer,
  else one plus its greatest need's step. Groups: step zero splits into `Can start now` (its quest needs met; an
  active quest here says `Already active`) and `Needs another state` (a quest kept because another needs it active
  or failed, below); then `After those` (step one) and `Later · step {n}`. In a step: active first, then could
  start, then level, then catalogue order. Level and loyalty never move a row out of `Can start now` (owner,
  2026-12-18).
- **Rows** are the list's rows (§3) with, in order under the name: `{trader} · {level} · {state}` (11, `Muted`);
  `Longest chain` (11 semibold `Amber`) on the longest remaining chain; the gates, once, in one line (11, `Ink`):
  `Needs {list}` with `{quest} {statuses}` for each unmet quest need, `level {n}`, `{trader} loyalty {n}`,
  `{trader} standing at least {n}` (or `at most`, `below`); a row whose quest needs are met says `Could start` and,
  where it has them, `· needs {level and loyalty}`. Under the groups, where rows name them: `Your level isn't known,
  so level gates are listed without a verdict.` and `Shturmap can't see loyalty or standing: check them with the
  trader.` (`NoteText`).
- **Needs the logs can't show** (owner, 2026-12-18): a need for a quest to be active or failed that the logs don't
  show for it (done, or not seen) keeps the whole chain in the answer; both rows are marked with a line of their own,
  a dotted 2 DIP `Amber` rule at its left: `STATE NEED` (`StatusText`, `Amber`) and `Needs {quest} {statuses} · your
  log shows it {state}` on the quest that needs it, `{quest} needs it {statuses} · your log shows it {state}` on the
  other (`your log hasn't seen it yet` for a quest not seen). That need leaves the gates line.
- **One of these** (owner, 2026-12-18): needs that exclude each other (followed back, they ask the same quest to be
  failed on one side and done on the other, with no accepted state in common) are routes, of which the player takes
  one, never both needed. The answer keeps the quests both routes need in its steps and puts each route's own quests
  in a group `One of these`, one sub-head per route named by its deciding condition (`If {quest} is done`, `If
  {quest} failed`), each route in its own steps. The count reads the shorter route (`… · or {count} by the other
  route`); the longest remaining chain is measured on the shorter route (ties: the first). The goal graph draws
  every route; a route's tiles carry its condition on their state line, and the lines into the quest where routes
  join are dashed *(spec ruling, 2026-12-18: the routes' layout is not pictured in the mock-up)*.
- **The longest remaining chain** counts quests not done along the longest line of needs, the goal included; never
  time. Of equal chains the first in step order is marked; the graph's line says `One of the longest chains · quests
  counted, never time.`

**The goal graph** (owner, 2026-12-18), in the middle beside the details, only where the answer branches or joins:

- **When**: if within the answer (done quests folded, below) every quest needs at most one other and leads to at most
  one other, the answer is one straight line and the list shows it all: no graph; the middle says `A straight line:
  the list shows it all` (`One quest: the list shows it all` for one quest), `Each quest needs only the one before it.
  All {count} are in order in the list. Below: the small web around {quest}.`, and shows §5's web around the chosen
  quest. Otherwise the graph. **Changed by §15**, *The middle in Quests* *(build ruling, 2026-12-19)*: where the chosen
  quest has no quest links (a one-quest answer can be such), no small web stands under the words; the details widen
  into the middle under them.
- **Head**: `THE GOAL GRAPH` (`EyebrowText`; `NO GRAPH NEEDED` over a straight line), the title (`TitleText`: `The way
  to your goal`, `To Kappa`, `To Lightkeeper`, `To unlock {item}`, `Direct and later follow-ups`); `Longest remaining
  quest chain · {count} quests` (`Amber`, the status words' size) and its line (`NoteText`); then `{n} done, hidden ·
  Show` / `{n} done · Fold` (a button), `First steps` and `Go to goal →` (`Go to chosen quest →` for what a quest
  opens) as text links.
- **Top to bottom, fitting the width** (owner, 2026-12-18): per step a head (`Step {n}`, the last `Step {n} · The
  goal`; `EyebrowText`, 28 DIP), then its tiles across the width in rows. With `aw` the viewport's width less 18 DIP
  inset at the left and 36 DIP at the right (a scroll bar's room): tiles per row `min(floor((aw + 20) / 200), the
  widest step)`, at least one; tile width `min(260, floor((aw − 20 × (perRow − 1)) / perRow))`; 20 DIP between tiles,
  14 DIP between rows of a step, 36 DIP after a step *(build ruling, 2026-12-18, from the mock-up)*. It scrolls down,
  never sideways. Insets shrink if the viewport is narrower than their combined width, keeping even one tile inside
  the viewport (owner, 2026-12-20). Within a step, the steps' order above.
- **Tiles**: §5's tiles with, under `{trader} · {level}`, the state (`Not seen yet`, `Could start`, `Active`, `Done`,
  `Failed`, with `· state need` where it applies) and at the foot `━ Longest chain` (11, `Amber`) on the chain; all
  tiles of a graph take its tallest tile's measured height (§1's head, *Content fit*). On the longest chain a 1 DIP
  `Amber` frame; chosen `Raised` with the 1.5 DIP `Amber` outline; done as §5.
- **Lines** from a tile's foot centre to the next one's top centre, bending halfway: on the longest chain `Amber`
  2.5 DIP, the rest `LineStrong` 1.5 DIP; a need for an active or failed state dashed (4, 4).
- **Done quests folded** (owner, 2026-12-18): the answer's done quests are left out of the graph and counted in
  `{n} done, hidden · Show`; `Show` draws them in place (`Muted`, §5), `Fold` hides them again. A done quest needed
  in another state stays drawn.
- Choosing a drawn tile updates the selection and dims unrelated paths without moving any tile or changing the
  scroll (owner, 2026-12-20); the details follow and the answer stays. The longest-chain marks retain their meaning.
  Clicking the chosen tile does nothing. `First steps` scrolls to the top; `Go to goal →` brings the goal's
  tile into view. Keyboard and accessibility as §5's tiles, in step and row order.
- **Progress** stays in the goal rows (§3); nothing celebrates.
- **Changing answers** *(build ruling)*: a live update recomputes the answer and counts without changing a surviving
  chosen quest, even if it has just left the answer; scroll keeps the first visible surviving row or tile and its
  offset, clamped to the new extent. An answer with nothing left shows `No unmet quest conditions.` under its header
  and draws no graph.

**As built, answers** *(build ruling, 2026-12-18; slice 3)*: where §6 and §13 are silent:
- *Kappa's set*: the quest whose reward items hold the Kappa container (`5c093ca986f7740a1867ab12`), the first in
  catalogue order if more did, with everything it needs, followed through all its needs whatever states they accept.
  The answer is the walk back from it (below) and every quest of the set not done; its goal counts as a quest left.
  The details' `needed for Kappa` uses the same set.
- *A need met*: the needed quest's state from the logs is one its accepted statuses name (`complete` by done,
  `active` by active, `failed` by failed, `notstarted` by not seen). A need with no status list, or for a quest the
  data lacks, is never met, so its quest is `Not seen yet`, never `Could start`.
- *The walk and the steps*: the walk back follows unmet conditions only; once the answer's quests are known, every
  need among them, met or not, places a quest after what it needs, in the steps and in the graph.
- *Needs another state*: a step-zero quest every one of whose needers in the answer needs it active or failed; a
  need for a quest active or failed is one whose accepted statuses are only those.
- *One of these*: the deciding quest is one the answer's quests need both done (`complete` among the statuses) and
  failed (`failed` without `complete`), with no status in common; the first such quest in catalogue order is split.
  A route is the quests from its needers on that the other route's needers do not lead to; the quests both lead to
  stay in the steps. The group stands before the first group holding a quest that needs a route's quest, else
  before `The goal`. Where the log already shows the deciding quest done or failed, the closed route and what only it
  needed leave the answer, and no routes show.
- *What a quest opens*: every quest that needs it, followed on; `Direct follow-ups` are those needing it directly, the
  rest fold under `Later`. A follow-up's need for the chosen quest done counts as met there: with nothing else unmet
  it says `Could start after this`, with its level or trader gates `Needs {list}`. Its chain starts at the chosen
  quest, which is the graph's first step and `Go to chosen quest →`'s target.
- *Gates*: a row whose only unmet quest needs are state needs shows its level and trader gates as `Needs {list}`, or
  no gates line. A trader requirement compared in a way the texts don't name is left out (today's data has `>=`,
  `<=` and `<` only). Level and loyalty count only above level one and where the quest's own requirements name them.
- *Status words* in gates and state-need lines are lower case: `done`, `active`, `failed`, `not started`.
- *Notes*: the level note where a row not done, failed or active names a level; the loyalty note where one names a
  trader loyalty or standing.
- *Done folded*: the graph's goal (or chosen quest) never folds. Steps in the graph are counted again over the tiles
  it shows.
- *The chain's marks*: the chain counts and marks quests not done; a done quest at its start carries no mark.
- *Done because a later quest shows it*: a quest the log shows active, or hasn't shown, while a quest that needs it
  completed (that state alone) is done or active counts as done in answers and in the trader heads' and goal rows'
  counts, its row and tile saying `Done (a later quest shows it)`; never for a need of an active or failed state. The
  list's own rows keep the log's state.
- *A closed route and the join*: where the log has decided the deciding quest, the closed route's quests count as met
  for the quests that need them, so the joining quest's row no longer names them.
- *A line past other tiles* *(build ruling, 2026-12-19)*: a line whose bend would pass behind a tile between its ends
  (one that skips a step, or crosses a row of its own step) turns square instead: down 7 DIP under its tile, across to
  the nearest gap between columns (at the tiles' left, between two columns, or at their right), down that gap, and
  across 7 DIP above the tile it leads to, with the colour, width and dashes of §6's *Lines*. No line reads as passing
  through a quest it doesn't need.

**As built, the view of slice 3** *(build ruling, 2026-12-18)*: where §3 to §7 and §13 are silent:
- *The rail's fixed part*, from the top: the trader strip; the map menu (`MAP` as a section label at the left of
  today's menu, its first choice `All maps`); the chips with `Clear filters` as a text link after them while a chip,
  a trader or a map is set; the goal rows, `What's left?` an Amber text link at Kappa's row's right; the questions as
  today's buttons (`Panel`, a 1 DIP `LineStrong` frame), wrapping; while an answer shows, its header.
- *List rows*: the name wraps to two lines, then trims. Under it, 11 `Muted`, a quest that could start says `Could
  start` (with `· needs {list}` where it names a level or trader gates: the state has no mark, so the words carry it),
  and with a map chosen `{n} objectives on this map`. The count line names the map while no search is typed; with one
  typed, the search's line stands.
- *Answer rows*: §6's lines under the name; on the longest remaining chain a 3 DIP `Amber` bar at the row's left (the
  switch's bar). A state need's block has a dotted 2 DIP `Amber` rule at its left, `STATE NEED` in status words and
  its sentence in 11 `Ink`. A route's sub-head is in status words, `Ink`, 11. `Show {n} later quests` is today's
  button under the direct follow-ups; the notes stand under the groups in `NoteText`.
- *The middle's head* stands over the graph or the small web, 18 DIP in, 14 down: the eyebrow, the title, for a graph
  the chain's line (12 semibold `Amber`, sentence case) over its note, the state need's note, then the done quests'
  button (today's) and `First steps` and `Go to goal →` as text links; for a straight line its words. With no answer
  there is no head. Step heads are section labels; a graph's tiles are at least 56 DIP high and all as high as the
  tallest measured.
- *The search header*: `Clear search` is today's button after the field while it holds text; the count is in status
  words, 11, `Muted`, at the right, and on a row of its own under the field below 1100 DIP.
- *A search typed while an answer shows* keeps the answer and the chosen quest; it lights the web's or graph's tiles it
  matches.
- *Details*: the questions stand as today's buttons under the head; `needed for Kappa` and the name follow the 1.0 set
  and the names that tell two quests apart.
- *The layout check* reports a scroller wider than its viewport (other than a text box's own) as an overflow.
- *A map chosen* (§3, "the middle keeps the map"): while no answer shows, the middle shows today's map view of that map
  in the middle's room, beside the details and under the search, with the shown quests' objectives drawn as Plan
  draws its quests'; choosing a quest keeps the map. With no map chosen, or while an answer shows, the web or the goal
  graph stands there; the player's own map comes back when the view goes.
- *The middle's head below 1100 DIP* gives the stacked graph room: its eyebrow, the chain's note and the state need's
  note give way; the title, the chain's length and the controls stay.
- *The overflow fallback* (§1, *Content fit*): the rail's fixed part stands whole while it leaves the list at least
  160 DIP (about three rows); where it would leave less, it scrolls in its own bounds, which leave the list that room.
  It still stands down to the two questions' foot while that leaves the list 80 DIP, so both questions stay in view at
  the smallest window and the largest text size *(build ruling, 2026-12-19)*.

## 7. The details

One quest's details, the content of §15's pane in Plan, in Quests and in a raid, scrolling inside. §15 says where they
stand, the order in and out of a raid and the steps a chip opens; this section says what each part holds:

1. **Head** (owner, 2026-12-20): above the name, an `EyebrowText` line, `STORY · {chapter}` for a chapter or
   part, or `{TRADER} · TRADER QUEST` for a trader quest. The chapter label uses the chapter's name; the part's
   title stays as supplied by §19. The book glyph accompanies story heads, the trader portrait trader heads, in
   the pane and on the short card. The portrait is 42 DIP in the pane.
   Under the eyebrow, type glyph and name (Bahnschrift
   semi-condensed semibold 17, `TitleText`), `{trader} · from level {n} · loyalty {n}`, then ` · needed for Kappa`
   and ` · needed for Lightkeeper` where they hold; the state line in the quest card's state style: `Active · from
   the game log, {date}`, `Done · from the game log, {date}`, `Could start · start it at {trader}`, `Not seen yet ·
   needs {quest}, {quest}` (the unmet ones) or `Not seen yet · needs level {n}` (owner, 2026-12-18), or the honest
   words. At the state line's right the `Mark for raid` button (§15, *Marking*). For a story chapter
   `Story` stands for the trader; a step's too, its trader id left out as in the list *(build ruling, 2026-12-19)*. State provenance remains the quest card's: log completion has its observed day;
   implied completion says `Done · because {quest} needs it` (today's `QuestStateImplied`), with no invented log
   source or date. A failed quest keeps `Failed · from the game log, {date}` (today's `QuestLost` and source text).
   These provenance rules also hold in a raid.
   Required player level and trader loyalty are separate facts: omit level when absent or one, as on today's card.
   Show required loyalty only when an explicit quest requirement supplies it; sale/barter loyalty is never a quest
   requirement. Today's task data supplies none, so omit that fact and its separator, rather than show zero, `?`
   or a guessed blocker. When explicit blockers exist, list unmet quest conditions in their supplied order, then
   player level, then quest loyalty, using whole localized requirement entries. This formats requirements without
   deriving an unobserved quest's state *(build ruling)*.
   Under it **Bring** (owner, 2026-12-22; until then under the objectives and their pictures, out of view on a quest with
   many): today's BRING rows for the quest (DESIGN.md, "Quest cards"). With nothing to bring there is no section;
   an active quest whose conditions are all known then says `No special gear needed.` in one `Muted` line without a
   heading under the objectives, a story's says nothing *(build ruling)*. In a raid §8's smaller block stands instead.
2. **The raid brief** where the quest has one (§9): under Bring, always.
3. **Needs**, its head carrying `What do I still need?` (§6) at the right out of a raid (owner, 2026-12-22; until then
   both questions stood under the head): while the chosen quest stands as a row in the shown answer, only `Its needs
   and gates are in the answer
   list.` (`NoteText`): gates stand once (owner, 2026-12-18). Otherwise a chip per needed quest (type glyph, name,
   state mark; 26 DIP high, `Raised`, a 1 DIP `LineStrong` frame; on the longest remaining chain an `Amber` frame;
   done `Muted`), or `Nothing: the first of its line.`; then `Level
   {n} · {trader} loyalty {n}` (`Muted`). A chip chooses its quest.
4. **Objectives**: each with its type glyph, its text, and under it where (`{map} · {place}`) or `Done · ticked by you,
   {date}`; the pictures of its place (§10); under the last objective with pictures the quest's one credit line (§10).
   A fact the sources disagree on carries the quest card's mark and line (DESIGN.md, "Quest cards", *Sources differ*;
   owner, 2026-12-18): its words, style and place, `Sources differ · The wiki says 8` in framed status words and `Wiki
   8 · tarkov.dev 6 · showing the wiki's` in `Muted` under it. The line is always shown and the mark has no chevron,
   in and out of a raid. The mark closes the block of its fact, as
   on the card; a prerequisite's closes Needs, where the details name prerequisites.
5. **Unlocks**, its head carrying `What does it open?` (§6) at the right out of a raid: a chip per quest it opens, or
   `No further quests.`; a row per trader unlock: the item's cell, its name,
   `for sale at {trader}, loyalty {n}` or `barter at {trader}, loyalty {n}`.
6. **Links** (owner, 2026-12-20): `Wiki page ↗`. The generic source heading and paragraph are absent in every
   size of the details. Objective-level `Sources differ` marks and lines retain their existing placement and words.

Objective rows keep the quest card's item cells and item hover/held cards, paired handover marks, optional markers,
and the explanation of multiple possible places (DESIGN.md, "Quest cards"). Pair handovers by the existing ids/count/
found-in-raid rule before displaying rows; a folded handover does not become an extra objective. Full objective
text is used here, in and out of a raid, rather than the rail's synopsis. Unlock quest chips open their quest as
Needs chips do (§15, *Steps inside the pane*).

*(Build ruling, 2026-12-18)*: out of a raid, before the corrections file, the details end with `Wiki page ↗` alone,
without `Where this comes from` and its words, which name sources and pictures not yet shown. A need the data cannot
resolve is a chip named by its id that chooses nothing. The quests it opens are all listed, by level, then catalogue
order (the quest card lists five). A need accepting other states than completion reads `{quest}: Started or
Completed`.

Showing a different quest starts its details at the top, with Done objectives folded; the same quest's updates keep
the scroll. If the focused picture or control disappears in a change, focus the stable details scroller; otherwise
retain focus. Automatic changes never take focus from another pane. Narrator gets a polite `Quest details: {quest}`
announcement when the quest in the pane changes by itself, not on every distance update *(build ruling)*.

*(Build ruling, 2026-12-19, story details)*: the data gives a story step's objectives no words: the wiki's lines may
not reach players (DESIGN.md §3, *Not used*) and SPT's texts are never written. The details word them from the
corrections file's facts (§13: `Find {item} in raid`, `Hand over {item}`, `Complete {quest}`, `Reach loyalty level
{level} with {trader}`, …), the map on the line under them as for any objective; what goes to the trader reads as a
hand-over, a find whose hand-over folds into it too, money as its amount (`Hand over 2,000 Dollars`); up to three items
that will do are named joined with `or`, more read as their count, `Hand over {count} of these {choices} items` (or
`Find …`, with `, found in raid` or `in raid` as above), and their names stand behind `Show the items` under the line,
one to a line, `Hide the items` folding them again (*build ruling*, 2026-12-19: a step's 38 or 172 names made one line
of a screen's height); the check run exports the facts a
condition is worded from (a quest and its accepted states, a trader, a skill, a hideout area, a level or standing). A
condition the game keeps to itself (a game variable) is no row; a step with nothing else says `Its conditions are
tracked by the game out of sight` in their place. A story chapter's Objectives list its parts in its order, each its
chip (name and state mark; a click chooses the part) over its objectives' rows or that line.

**Sources** (owner, 2026-12-20): the details end with their wiki link, without a generic source section, regardless
of whether a corrections file is accepted. Pictures retain their uploader and licence (§10). A Sources differ mark
and line close their objective's block, before its pictures; a prerequisite's,
the level's or the keys' close Needs (not shown while the quest stands in the answer); one whose objective the details
don't show stands after the objectives. In a raid the objectives' marks run across the row under the distance too;
the others stand where their sections stand, folded with them (§8).

**Build order** *(build ruling)*: implement the view over the app's existing task, offer and progress data first.
The corrections-dependent content in §11 ships only with that deliverable and its runtime contract; do not create
a second file, endpoint or guessed wire schema for this view. That deliverable must define the version, address,
mode/language scope, refresh/validation and merge contract before its dependent content is built. No corrections
file means the base view still works, with those sections absent. Once supported, only an accepted snapshot for
the current mode/language may replace those facts; an absent, incompatible or invalid response cannot erase the
last accepted facts or change log state. Continue with the last accepted snapshot while refreshing; without one,
keep the base-data view. §11's source order and prerequisites remain unchanged.

## 8. In a raid: the lists at the left, the quest at the right

(owner, 2026-12-22, from the raid view mock-up v1; it replaces layout A of 2026-12-12, where the rail became the
nearest quest's details, and the raid's pinned pane of 2026-12-20.) The rail is the raid card's lists, always. The
pane at the right is §15's, with a raid's order and readouts. **Nothing here needs a click** (principle 1): with no
hand on the mouse the pane shows the quest NEXT names and changes with it.

**The rail** is 384 DIP, as in Plan, at every window size and in every state, so nothing jumps when a raid starts or a
quest is shown. Outside what scrolls, from the top:

- **The head** *(build ruling, 2026-12-22, the form the head had beside the details)*: the map's name and the side at
  the left; at the right the minutes left (Bahnschrift semi-condensed semibold 44, tabular, `Ink`; `Red` in the last
  ten minutes) and `Min left` beside them. One line; no `Min in` and no rule under it. Where no time left is known,
  and past the raid's length, the figure is the minutes in with today's words (DESIGN.md, *Raid*, *The readout*). The
  held trader's portrait stands above it, as today.
- **NEXT and EXIT**, then **OR** once the extract list was read, as today's glance (measured label column, distances
  22 DIP over their direction), a 1 DIP `LineStrong` rule under them. They stand outside the scroller, so they are in
  view whatever the lists show. NEXT names the objective in a few words and under it its quest, with a small square in
  the mark's colour where the quest is marked. A click on NEXT shows its quest and holds it, as a click on that quest
  does. With nothing left to go to NEXT says `No place left on this map`; before the first position the row is absent,
  as today. EXIT keeps its notes and `All {n} ↓`, which brings the ways out to the scroller's top.
- **The lists**, scrolling under them: `Marked`, `Operational`, `Complete`, `Progress`, `Bring`, `Ways out`, `Any
  map`; then the bosses' line and the MAP list for a look at another map *(build ruling: at the foot, since neither is
  this raid's next step)*. The summary line and the RAID heading go: the lists say it.
- **A quest's row** is Plan's row (DESIGN.md, "Design system"): type glyph, name (14 semibold when shown), a line of
  what is still open here in a few words (12.5 `Muted`, at most two lines), then at the right the nearest open place's
  distance (15, `Amber`) over its direction, and the marker (§15, *Marking*). What the distance is of stands first in the
  words. Without a known place `On this
  map` or `Anywhere` stands for the distance (§11), `On this map` first where both hold. No need cells, portrait, ticks or single objectives in the rail: the pane has
  them. Marked quests first in their own group, each group nearest first; the row that is shown and the rows that are
  marked look as §15 says. A story part that waits for another (§19) says `Waiting for part {number}` as its second line
  and has neither a distance nor `Anywhere`, so it stands last in its group. Rows change place only at a new position,
  a tick, a mark or a log event, and at once, without motion.
- **Required before optional** (owner, 2026-12-22): the words, the distance, NEXT and the tick shortcut go by a quest's
  required objectives open on this map; by its optional ones, marked `(optional)`, only where no required one is open
  here. In the pane and the short card the required ones stand before the optional ones (`RaidRows.ToDo`, `Order`).
- **Operational rows** stay as they are (DESIGN.md, *Operational tasks*): no click, no marker, no card.
- **While the raid loads** the head says the raid's length, CHECK YOUR KIT comes first, and the
  pane stands as in Plan (owner, 2026-12-22), the RAID LOADING cue over the map beside it.

**The pane** is §15's: its width, splitter, tabs, close button, steps, ticks and notes are the same. The map takes
what is left:

  | window | map, the quest shown | map, the pane closed |
  | --- | --- | --- |
  | 1600 × 900 | 770 × 828 | 1198 × 828 |
  | 1920 × 1080 | 1090 × 1008 | 1518 × 1008 |
  | 2560 × 1400 | 1730 × 1328 | 2158 × 1328 |
  | 900 × 560 | 516 wide, the quest under it | 516 × 463, the strip under it |

**Which quest: Next, or the one clicked**

- **Follows NEXT** (owner, 2026-12-22): with nothing clicked the pane shows the quest NEXT names. One decision in the
  session serves NEXT's row, the pane's `Next` tab, and the guide line on the map, so the three never name different
  quests *(build ruling)*. A quest beside the player that isn't marked doesn't come up by itself while a marked one
  has a place here.
- **What NEXT is**: the nearest open objective with a place on this raid's map, among the marked quests; where none of
  them has one, among all of the raid's active quests and active story parts, an optional objective only where its quest
  has no required one open here.
  Operational tasks, unobserved, completed and failed quests, hand-overs and objectives without a place never count.
  Distance is the straight horizontal line from the raid map's last fix to the nearest supplied possible place; zones
  use their supplied position; height is a readout, not a distance. A fix from another map is not used.
- **The 15 m and 15 % rule** (owner, 2026-12-12; since 2026-12-22 for NEXT itself, *build ruling*): the objective that
  is next stays until another of the same set is closer by `max(15 m, 0.15 × its distance)` or more. A tie keeps it; a
  first choice in a tie goes by the rows' order, then the quest's objective order. When it leaves the set (ticked,
  completed, failed, not placed here, or marks begin or cease to decide), the nearest is taken at once, without the
  margin. Another objective of the same quest changes the contents, not the quest.
- **When it is decided again**: a new position, a tick, a mark, a quest starting, completing or failing in the log, an
  accepted change of the data or of the raid's map; never on a timer, and nothing rotates (principle 2). Late data
  from another mode, language or map is rejected.
- **A click holds**: a click on a quest (its row, its marker on the map, its tab, NEXT) shows it and it stays:
  positions and the log change its distances and states, never the quest. So does opening something of the quest that
  is shown, a step or its pictures *(build ruling: what the player opened doesn't change under them)*. Ticking,
  writing a note, folding, scrolling and marking hold nothing. It ends with a click on the `Next` tab or the raid's
  end; every raid starts following, whatever Plan showed.
- **The line under the tabs says which of the two it is** (30 DIP, in a raid only): `Follows NEXT` with `changes to
  the next marked quest as you move`, or `changes to the nearest quest as you move` where no marked quest decides;
  held, on `Raised` with a 4 DIP `Ink` bar at its left, `Stays on this quest` with `until you click Next or the raid
  ends`; before the raid's first position, `Waiting for your position` alone. Tooltip of the first: `Changes only when another place is at least 15 m and 15% nearer`. With global hotkeys
  on, the tooltip ends with the combinations of previous and next (§17).
- **Finished while it is held**: the quest stays, says `Done · from the game log`, offers no ticks and no marker, and
  folds all its objectives; it leaves the lists and the marks. Followed, NEXT's new quest takes its place at once.
- **A quest the catalogue drops while held** keeps its last details without distances until another is shown *(build
  ruling)*.

**Opening and closing**

- **As the player has it** (owner, 2026-12-22, in place of opening by itself at the raid's start): open or closed is §15's
  one choice for Plan, Quests and a raid, from its loading on. Open, it goes on from Plan through the loading into the
  raid at the same place and width, without a slide or a jump. Nothing in a raid opens or closes it but the player: no
  raid's start or end, no position, no place that appears or goes. A Scav has none.
- **Before the first position** (owner, 2026-12-22, in place of the decision of 2026-12-13): the pane shows the first
  marked quest, in the order they were marked, that has work on this map, else the first marked, from the loading on: its brief, objectives and pictures, without
  distances or directions, and the line under the tabs says `Waiting for your position`. That is following, not held:
  the first position hands over to NEXT. With nothing marked the pane says §15's *Nothing to show* under that line, and
  no quest is chosen for the player. A quest's tab or a row's click shows and holds that quest at once, without
  distances.
- **Close** (×): the map takes the room; the pane stays closed, through this raid and after it, until the
  player shows a quest or presses the strip at the right edge (§15), which brings back what was there,
  following or held. Esc doesn't close it (§15).
- **Nothing left to go to** *(build ruling, 2026-12-22)*: a following pane with no quest left stays open, as the player
  has it, and shows the first marked quest, its tab the shown one beside `Next` with `No place left`; without one, §15's
  *Nothing to show*. No line stands under the tabs. It follows again as soon as a place appears. A held quest stays.
- **The raid's end** goes back to Plan with the quest Plan showed before, or none, the pane open or closed as it is; marks stay. A cancelled loading
  returns to Plan at once. **A transit** goes on with the same raid *(build ruling)*: what is held stays held, while the
  next map loads too; NEXT is chosen afresh on
  the new map, and no position of an earlier map supplies a distance.
- **A map looked at during the raid** (DESIGN.md, *The raid's map is not the map on screen*): the rail, NEXT and the
  pane stay the raid's. The other map draws its own marks, and a click on a quest's marker there shows that quest.
- **For a Scav** *(build ruling, 2026-12-22)*: there is no pane and no strip, so a click on a quest opens its card, as it
  did; what the player chose holds for the raid after it.
- **Held before the first position** *(build ruling, 2026-12-22)*: the line under the tabs says `Stays on this quest`, not
  `Waiting for your position`: it says what the pane does, and the row for NEXT is missing as before.

**The quest's contents in a raid**, §7's sections in this order:

1. the head, with the state line and `Mark for raid` or `Marked`; the raid brief;
2. `Keep for this quest` (owner, 2026-12-22): what the quest's open objectives still need, so the player doesn't drop
   it; an item leaves the list when the last objective it is for is done, and the block with the last item. Small: a line
   per item with a 24 DIP cell, the name (13) and what it is for and where (12, `Muted`), counted as BRING counts,
   without prices, sources or having-it marks *(build ruling)*;
3. `Open objectives`, at the head's right `Position {age} ago` (`Muted`, as the status bar's age ticks). First those
   with a place on this map, required before optional, nearest first: glyph, text, `{map} · {place}` as today's line, the distance (22, `Amber`)
   over its direction (relative to the facing for 45 s after a fix, then map directions; height where known; principle
   8), and the tick box. Then the others in the quest's order, `Muted`, with `On this map`, `Anywhere`, another map's name or `After
   raid` where the distance stands. Each with its several-places line, what it takes in today's words where the raid
   card said it (`Bring: …`, `With: …`, `Without: …`, `Use: …`), hand-over mark, item cells and Sources differ line,
   and its pictures under it;
4. the credit line for the pictures (§10);
5. `Done objectives · {n}`, folded; absent at zero;
6. `Needs, unlocks, notes, links`, one fold for what matters between raids, closed at every change of quest. Inside,
   Needs, Unlocks and Notes as in Plan, without the two questions, and `Wiki page ↗`: a raid doesn't lead to another
   view.

What stands in view without scrolling, measured in the mock-up with its invented quests, at 100 % text: at 1600 × 900
every open objective but those of the longest quest, whose nearest three of five show; at 1920 × 1080 and 2560 × 1400
every open objective of every quest. The nearest always comes first, so what is under the edge is farther away.

**A Scav raid** *(build ruling)*: a Scav makes no quest progress, so the rail keeps the Scav's own lists (FIND IN RAID
and the ways out, DESIGN.md, *Scav raid*) under the same head, EXIT and OR; there is no NEXT, no marker, no pane and
no strip for it. An unknown side has the PMC's view; its switch to Scav closes the pane, and back opens it. **Story
parts** (owner, 2026-12-20) are quests here: an active part joins the lists, NEXT and the tabs, one that
waits for another part the lists alone, or a tab where it is marked (§19); its head keeps the screenshot's
age and doubt (§19); one without a supplied place offers no distance and can't be NEXT.

**Floors**: a place on another floor keeps its arrow and floor letter on the map and its height in the objective's
direction line; the floor picker stays at the map's lower right. Showing a quest never
changes the floor or moves the view.

**Focus in a raid** *(build ruling)*: nothing that happens by itself moves the keyboard focus. Everything else as §15.

## 9. The raid brief

- **What**: short lines per quest, where exactly, what to bring and the catch: mostly two or three, up to fourteen where
  the page tells that many places or steps *(build ruling, 2026-12-22, §23)*, written per quest by a model in the developer check from the quest's wiki page, never by the player app (owner, 2026-12-12). Each line
  keeps the wiki section it came from. A quest without one shows no slot, no gap and no message.
- **Where**: under the quest's head, in the planning details and in a raid (owner, 2026-12-12; approved from the
  mock-up's defaults).
- **Look**: on `Panel`, a 3 DIP `LineStrong` bar at its left *(spec ruling)*, padding 8 × 10; head `Raid brief` in
  the section head's style; lines in body type 14, line height 1.4 (owner, 2026-12-22; until then 13); the credit under them, `From the wiki ·
  {licence}` (CC BY-NC-SA for the wiki's text) in the note style.
- **A source mark per line** (owner, 2026-12-12; approved from the mock-up): after each line `[{n}]` in
  `Amber`, 11, underlined under the pointer, at least 26 × 26 DIP to hit; tooltip `Wiki: {section}`;
  accessible name `Source for line {n}: wiki, {section}`. It opens the quest's wiki page at that
  section in the browser (as `Wiki page ↗` does); the app shows no wiki passage of its own *(build ruling: the brief
  is the only wiki-derived text in the app)*.
- **Production checks** *(build ruling)*: the developer check binds accepted lines to quest id, source page/revision,
  section anchor and language in the corrections deliverable. Check each line against that section and retain its
  attribution; no line whose source/section cannot be resolved is published. A changed source is reviewed again in
  the developer check before replacement is shipped; the player app never regenerates or translates it. Missing
  translations and which languages are delivered remain a product decision; do not silently choose an English
  fallback or mix languages on that basis.

## 10. Pictures from the wiki

- **Shown to players** (owner, 2026-12-11): under each objective, in and out of a raid, the wiki's pictures of its
  place at 16 : 9, 8 DIP apart, one or two of them half the width each, three and more at least 90 DIP wide and as
  many to a row as fit *(build ruling, 2026-12-22, from the mock-up)*, each in a 1 DIP `LineStrong` frame with square
  corners on `Raised`, under each its caption (11, `Ink`). A picture whose file page marks it fair use, or carries
  another marker of a non-free or unknown licence, is left out; pictures are fetched only at runtime, never shipped.
- **One credit line per quest** (owner, 2026-12-22, in place of a line under every thumbnail): under the last
  objective with pictures, `Pictures: {uploaders}, Escape from Tarkov Wiki · {licence} ↗` (11, `Muted`, wrapping),
  naming every uploader of the pictures shown in the pane once, in the pictures' order. A click opens the quest's wiki
  page, where the pictures stand; a story part's opens its chapter's. Pictures under several licences get one such
  line per licence; one without a licence in its record is named in a line that ends after the wiki's name *(build
  ruling)*. It stands wherever a thumbnail stands: in the pane, the widened details and with done objectives unfolded.
- **Each picture's own credit** stands in the large view (§16): `Picture: {uploader}, Escape from Tarkov Wiki ·
  {licence}` (without ` · {licence}` where the record carries none), a link to the file's page (note style; owner,
  2026-12-18): the wiki names no author, so the credit names the file's uploader, from its imageinfo.
- **Whose picture it is** *(build ruling)*: a place with no pictures contributes no slot or empty frame. Within a
  supplied objective/place picture set, keep its supplied order. Picture associations are reviewed data in the
  corrections deliverable: quest id, objective id and supplied place id distinguish the sets, including multiple
  possible places. Do not assign a page's pictures to a place by their incidental page order or by whichever possible
  point is nearest. Require a verified file-page link, image reference, uploader and licence before displaying a set
  entry; omit entries without them, without manufacturing credits. For a missing caption use the supplied file title in words, without its ending
  without `File:`, as in the review window. External links use the existing wiki-link validation. The corrections
  delivery contract supplies these records; this does not settle §11's picture transport/storage question.
- **Fetched before a raid** (owner, 2026-12-11; approved 2026-12-12): the pictures of active quests are fetched when a
  quest becomes active and at Shturmap's start, so a raid needs almost no network; one not fetched yet loads in the
  raid like any other. See §11 for what must be counted first.
- **All of them, once, in the background** (owner, 2026-12-19): behind the active quests' pictures, Shturmap downloads
  every picture the corrections file lists, once, into the shared cache, so every quest's pictures open from it
  afterwards. One queue asks for everything, one request at a time: the open quest's pictures first, in objective
  order (a quest opened later goes ahead of the one before), then the active quests', then the rest. The wiki's API
  is asked 50 files a request with at least 1.1 s between its requests, the pictures one at a time with at least
  0.25 s between them, and no request before a Retry-After has passed. While a raid loads or runs the background
  waits; the open quest's pictures still load. A kept picture is not downloaded again; the weekly check whether a file
  changed stays 50 files a request. A refusal (403, 429 or a challenge) stops every request of the run, and without a
  connection the background asks nothing more in that run. Each picture shows as soon as it arrives. The app log has
  one line at the start of the background download and one at its end, with counts and its duration; there is no
  setting and no progress display.
- **States**: loading, the frame with `Loading picture…` in `Muted` and a quiet sweep across it (1.6 s, linear,
  repeating; with effects off a still frame with its words, as §12); failed, the frame with the sign,
  `Picture didn't load.` and `Open on the wiki ↗`;
  offline out of a raid, one line in place of the frames: `Pictures need the internet; everything else here works
  without them.`; offline in a raid with none fetched: `No pictures: they were fetched before the raid only where there
  was a connection.` No empty frames.
- **Never cycling**: pictures change only with the quest or a click.
- **Rendering and availability** *(build ruling)*: contain the complete image in its specified frame, centred on
  `Raised` with unused room left as ground, including the large view; never crop a landmark.
  Display already available images even offline; omit unavailable entries in a partially available set, without
  empty frames. If no picture in the details is available, show the existing out-of-raid/in-raid offline line once
  in place of the frames. When online, each
  pending image uses Loading picture and each failed image uses the failed frame and wiki link. No retry control
  is added. As with existing game art, a failed image is not retried again in the same run; reconnecting alone does
  not restart it. Delivery and prefetching still depend on §11.
- **Late images** *(build ruling)*: reserve the final frame's geometry and metadata space before loading. Captions
  and credits come from the accepted metadata, not from load completion. Swap only the frame's contents, preserving
  the scroller's anchor, offset and focus. Apply a completion only to its matching quest/objective/place/picture
  identity and current pane/data generation; results for a closed/replaced pane cannot change it, reopen it or
  announce themselves. The unchanged reserved frame also applies with effects off.

**As built, the brief and the pictures** *(build ruling, 2026-12-18)*:
- *The brief out of a raid* stands under the head's questions, which belong to the head (§3, §7). A source mark is inline
  after its line's last word.
- *Pictures* stand under their objective's text, across the text's width; where none can be had, the offline line
  stands once under the objectives.
- *Picture associations* (build ruling, 2026-12-20): gallery maps appear among a quest's or story part's pictures,
  with the same uploader, licence and file-page credit as other pictures, as well as supplying map marks. The
  developer check offers every objective, including those without a map, with its type, maps and matched wiki text
  where known. Heading, caption or the depicted place, item or route ties a picture to its objective; a map picture
  belongs to each objective whose place it marks. A picture that serves several objectives can be answered with
  a JSON array of two or more distinct candidate ids. The draft repeats its association under each objective; the app
  downloads the file once and shows it once (below). Picture prompt version 4 keeps unchanged version-3
  answers; only unsure picture answers are listed in the reask queue for another model. Curated picture checks
  remain in `known.txt` even while their questions are pending; their answers do not resolve the queue.
  A combined story guide heading can supply pictures to every part whose matched objective words it covers,
  in any order; ambiguous repeated lines supply no section. Readable SPT
  objective text stays out of the questions and delivered records.
- *An objective shows its own place only* *(build ruling, 2026-12-22)*: a picture is under an objective because its
  section of the page tells of that objective, and an objective whose place the wiki has no free picture of shows none.
  Where the page's sections and a model's answer part, a review names the picture's objectives (`wikiRead`, a picture
  with `objectives`) and stands over the answer while the section stays as it was. What is done at a place on one map
  has its pictures on that map, whatever map their caption or heading names ("transit to Shoreline").
- *A picture several objectives share stands once* *(build ruling, 2026-12-22)*: under the first open one that has it;
  as that one is done and folds away, under the next. One behind an objective's `Other maps` (§23) gives way to one
  that shows it at once.
- *Where a chapter starts* *(build ruling, 2026-12-22)*: a chapter's Requirements on the wiki say where to go to be given
  it, which is no objective's place. Their pictures stand under a heading of their own, `To start this chapter`, over the
  objectives, on the chapter and on its first part, each under its map. Once the part has begun (for the chapter, any
  part) they fold into a row with the same words, closed at first; in a raid that row stands first in the last fold.
  Among all pictures (§16) they come last. Requirements that a part's own section sends the reader to, or that show
  the item its objective wants, are that part's place as any other section. In the file they are the section
  `startPictures`, records as in `pictures` without an objective, which 0.9.0-beta.1 and beta.1.1 read past.

- *A loading frame* is not a button; a failed frame's own link is the way to the wiki. Only a shown picture opens larger.

## 11. Open before building

**Settled elsewhere.** Settled facts reach players in Shturmap's own corrections file, fetched at runtime, under
CC BY-NC-SA 4.0 with the wiki's credit (owner, 2026-12-12); the source order on every kind of fact is the player's own
play history, then the wiki, then tarkov.dev (owner, 2026-12-11), with places read from the game's own files ranking
with play history; every dispute is shown as `Sources differ` with the value shown (owner, 2026-12-11); corrected
places reach players through the same file (DESIGN.md §8). DESIGN.md §3 takes these with the change that builds the
corrections file. `Sources differ`, story chapters and quests known only to the wiki are
built after that file exists. Count progress on an objective (the mock-up's "2 of 6 done") is left out: nothing
Shturmap reads carries it *(build ruling)*. A stash screenshot read while the quest view is on screen opens the desk
as it does from Plan, and closing the desk returns to the quest view *(build ruling)*.

The raid briefs live in the same corrections file, under CC BY-NC-SA 4.0 with the wiki's credit, and reach players
with it (owner, 2026-12-12): the one place in the repository that holds wiki-derived text.

**Settled on 2026-12-13** (owner, 2026-12-13, from the open questions listed here before):
- Quests the logs have never shown say `Not seen yet`; `Could start` marks one whose quest needs the logs show as
  met, an estimate that never claims a quest is offered (owner, 2026-12-18, in place of 2026-12-13's `Not started`
  and the withheld `Available` / `Locked`).
- A failed quest shows the word `Failed` in the full list and among Kappa's quests; it is in none of `Active`,
  `Could start` or `Done`, and an answer shows it only where a need names it (`Failed in your log`, §6).
- An answer that depends on a need the logs can't show keeps its whole chain and marks it; needs that exclude each
  other are `One of these` routes; a missing quest stays a named need, never an invented route (owner, 2026-12-18,
  §6, in place of 2026-12-13's withheld way).
- Before the raid's first position fix the pane shows the first marked quest with work on this map, without distances,
  over `Waiting for your position`; without one, that line alone (owner, 2026-12-22, in place of 2026-12-13's no quest
  chosen; §8).
- The pane's tabs wrap to a second row when they don't fit; nothing scrolls sideways (owner, 2026-12-18, in
  place of 2026-12-13's one row scrolling sideways; §15).
- A raid's details show every open objective, labelled: this map's with distance and direction, another map by its name,
  and hand-overs `After the raid`. One of this map without a known place says `Anywhere` only where the spot doesn't
  matter: a kill (also one that counts on this map alone), a raid survived, an item found on any map; whatever has its
  spot here says `On this map`: to visit, to pick up, to leave or plant, a note or tape to read, an item to find that
  names this map (owner, 2026-12-22, in place of 2026-12-13's `Anywhere` for all of them). Rows, the pane and what a
  screen reader says are alike.
- Where the app's language has no reviewed raid brief, the English brief shows, with its credit.
- Pictures are fetched at the address the wiki's API gives for them 1,600 px wide (owner, 2026-12-18, in place of
  640 px thumbnails), the request naming the wiki page the picture belongs to and Shturmap by its own name, once per
  file and kept until the file changes (its timestamp or SHA-1); about 21 requests and 5 MB for eight active quests
  (1,600 px pictures averaged 256 KB in the check run's study), nothing for an unchanged picture. They are never bundled: most are
  in-game screenshots. Fetching stops if the wiki's operator objects.

## 12. Motion

The quest view uses two easings, **out** `cubic-bezier(0.2, 0.7, 0.2, 1)` and **in-out** `cubic-bezier(0.45,
0, 0.2, 1)`; nothing with text in it is ever scaled; a change during a motion starts from what is drawn and goes to the
newest state, which takes the pointer and the keyboard at once. **With Windows' animation effects off, and in
`--snapshot` runs and a developer script's `snapshot`, every change below is instant and drawn in its end state.**

| motion | trigger | what moves | time, easing |
| --- | --- | --- | --- |
| **The view comes over the map** | QUESTS, or the pane's link | the quest view slides in from the map column's right edge; its rail body fades in as the old one fades out. Back: the quest view slides out to the right. The switch's chosen state changes at once | in 300 ms in-out; out 300 ms out; old rail body 105 ms out; new rail body 165 ms out after 75 ms |
| **The pane opens or closes** (owner, 2026-12-20) | a quest shown, ×, the strip | the pane slides out of its strip or back into it while its map or middle gives up or recovers room, a map shown whole staying whole through it (§15) | 220 ms in-out; instant with effects off and in snapshots |
| **Another quest is chosen** | a row, tile, chip, search or goal | tiles that stay travel to their new places; new tiles fade in from 6 DIP below; tiles that go fade where they were; the lines wait, hidden, and fade in once the tiles have landed; the details' new contents fade in from 6 DIP below, the old fade where they were | travel 280 ms in-out; in 180 ms out after 60 ms; out 150 ms out; lines hidden 280 ms, then fade 120 ms out |
| **An answer comes, unfolds or goes** | a question, `What's left?`, `Show {n} later quests`, `{n} done, hidden · Show` / `Fold`, `Clear answer` | the list's rows as *The list re-orders*; the middle's tiles as *Another quest is chosen*, every tile of the old and new graph or web; the answer's header fades in from 6 DIP below and out where it stands | as above; the header in 180 ms out after 60 ms, out 150 ms out |
| **The list re-orders** | filters, search, the strip's filter, a state from the log, new data | surviving row instances travel from their drawn places to the new ones, neighbouring rows making room or closing gaps; new rows and heads fade in from 6 DIP below; departing rows fade where they stand. The pointer rule below and §3 apply | travel 280 ms in-out; in 180 ms out after 60 ms; out 150 ms out |
| **A quest's pictures open** | a click or Enter on a picture | the pictures fade in over the middle; closing is instant | 180 ms out |
| **The quest in the pane changes, in a raid** *(build ruling, 2026-12-22)* | NEXT names another quest, or a click | the new contents fade in where they stand, from 15 %; no rise, no travelling tabs or rows, so nothing pulls at the eye | 180 ms out |
| **A picture loads** | a picture still loading | a quiet sweep across its frame, repeating; with effects off the frame stands still with its words | 1.6 s linear |

A row or tile travelling more than 8 DIP draws above those travelling less. Beyond 60 DIP it casts a black shadow
at 40 %, offset (0, 6 DIP), blur 10 DIP, for the travel only. At the end of every move, including a cancelled one,
each stands at its own place with no transform or raised drawing order left. A new position updates distances and
directions at once, without motion.

**Under the pointer**: player actions apply the newest list layout immediately, even under the pointer; log events,
new data and other automatic re-orders wait until the pointer leaves the list (§3). Current values update at once.
**Departs from DESIGN.md**, "Quest cards", *The lit row comes into view* (no list movement under the pointer).

**Interruption and groups**: interrupted motion continues from the currently drawn positions toward the latest
layout; departing instances fade from there. A section head moves with its group; its ground follows its rows,
and an empty group's head and ground fade with its last departing row. Cells and glyphs travel with their row.
A raid loading finishes running quest-view motions at their end states and replaces the view with today's raid
map and rail under the RAID LOADING cue, without travelling Plan rows or a view fade
(DESIGN.md §4 principle 3) *(spec ruling, 2026-12-18)*.

The quest view's own entrance, exit and rail-body fades above remain approved.
*As built out of a raid (2026-12-18)*: the entrance and exit slides with the rail bodies' fades, another quest's
details and the list's re-orders (travel, entry from 6 DIP below, leaving rows fading where they stood, a row
travelling more than 8 DIP drawn above). *As built in slice 2*: another quest in the web (tiles, heads and `+ n more`
that stay travel from where they were drawn, the scroll's change included; new ones come in from 6 DIP below; leaving
ones fade where they stood; the lines wait hidden for the travel and fade in). A live update and a new size of the
web's place stand at once. *As built* (2026-12-18): the shadow beyond 60 DIP for rows and tiles (a sprite of the
element's own ground under its contents, for the travel only). Rows outside the
list's viewport and the screens beside it stand at once. Plan and Desk keep today's immediate
replacement of map/desk and rail contents (DESIGN.md, "The stash desk", *When the desk comes and goes*), and their
switch changes at once *(spec ruling, 2026-12-18)*.

**Row identity with shortcuts** *(build ruling)*: within this view key a rendered row by `(group id, quest id)`, with
stable group ids for Active, the answer's groups, Story and each trader, independent of translated headings. Selection
remains one quest id, shared by every occurrence. Only the same instance travels; an instance that leaves fades in its
own group, and an instance newly appearing elsewhere enters there. Never move a duplicate from another group to fill
its place. Keep keyboard focus on its surviving instance and use §3's recovery when it leaves.

## 13. Texts

New English texts for the player. Each goes into its `<Name>Texts.resx` and every supported and in-translation
language (docs/LANGUAGES.md), with whole sentences, named placeholders and plurals in the text; while German is paused,
new texts are English only (owner, 2026-12-18). Texts named as today's are reused.

| where | text |
| --- | --- |
| the view's word | Quests |
| the pane's link, out of a raid | In the quest web → |
| trader strip, a portrait's tooltip | {trader}: show only this trader's quests |
| trader strip, Story | Story · tooltip: Story chapters |
| filters | Active · Could start · Done · Kappa · Clear filters |
| map menu | Map · All maps |
| raid planning, count | {count, plural, one {# quest} other {# quests}} active or could start with objectives on {map} |
| raid planning, a row | {count, plural, one {# objective on this map} other {# objectives on this map}} |
| raid planning, note | Every objective of these quests counts as open: the log doesn't show single objectives. Objectives without a map are left out. |
| states | Not seen yet · Could start · No level (a row's or tile's level where the data gives none) |
| questions | What do I still need? · What does it open? |
| catalogue count | {quests, plural, one {# quest} other {# quests}} · {traders, plural, one {# trader} other {# traders}} |
| search, clearing | Clear search · No quests match. Clear search or filters to return. |
| two quests with one name | {quest} · {trader} · {quest} · BEAR only · {quest} · USEC only · {quest} · after {neededQuest} · {quest} · after {neededQuest} · {maps} · {quest} · after {neededQuest} after {earlierQuest} |
| goal rows | Kappa: {done} of {all} done, {left} to go · Lightkeeper: {done} of {all} done, {left} to go |
| goal rows' action | What's left? |
| search, placeholder | Search quests, objectives, items, unlocks, maps |
| search, accessible name | Search the quests |
| search, count | {quests} quests and {unlocks} unlocks match "{text}" (plurals: 1 quest, 1 unlock) |
| quest occurrence, item status | Chosen |
| web tile, relationships | Needs: {quests}. Leads to: {quests}. · use localized None for an empty list |
| a conditional need | {quest}: {statuses} · statuses use localized Started / Completed / Failed / Not started; alternatives use a localized list |
| an automatic quest handoff | Quest details: {quest} |
| list, groups | Unlocks · Active · Story |
| list, a trader's group | {trader} · {done} of {count} done · with some not followed: {trader} · {done} of {count} done · {n} can't follow |
| an unlock's row | {trader} · loyalty {level} · after {quest} |
| state marks' tooltips | Active · Could start · Not seen yet · Done · Failed |
| marks' tooltips | Needed for Kappa · Needed for Lightkeeper |
| honest states | Story progress isn't in the game's log · Not in the game's log yet |
| web, heads | Needs · and before · This quest · Leads to · and after |
| web, more | + {n} more |
| web, a tile | {trader} · {level} · tooltip: {quest} · {trader} · level {level} · {state} |
| web, accessible name | The quest web: scroll, or drag to move it |
| answer header | COMPLETE ANSWER · Clear answer · Independent of trader, map, state and search filters. |
| answer titles | Before {quest} · What {quest} opens · To Kappa · To Lightkeeper · To unlock {item} |
| answer counts | {count, plural, one {# quest with unmet conditions} other {# quests with unmet conditions}} · {count, plural, one {# quest left} other {# quests left}} · {count, plural, one {# follow-up} other {# follow-ups}} · {direct} direct, {later} later · or {count} by the other route |
| answer groups | Can start now · Needs another state · After those · Later · step {n} · The goal · Direct follow-ups · Later · One of these · If {quest} is done · If {quest} failed |
| answer, later quests | Show {count, plural, one {# later quest} other {# later quests}} · Hide later quests |
| answer rows | Longest chain · Needs {list} · {quest} {statuses} · level {playerLevel} · {trader} loyalty {loyaltyLevel} · {trader} standing at least {value} · {trader} standing at most {value} · {trader} standing below {value} · Could start · Could start · needs {list} · Could start after this · Already active · Failed in your log · Done |
| answer, state needs | STATE NEED · Needs {quest} {statuses} · your log shows it {state} · Needs {quest} {statuses} · your log hasn't seen it yet · {quest} needs it {statuses} · your log shows it {state} · {quest} needs it {statuses} · your log hasn't seen it yet |
| answer, notes | Your level isn't known, so level gates are listed without a verdict. · Shturmap can't see loyalty or standing: check them with the trader. · No unmet quest conditions. |
| goal graph, heads | THE GOAL GRAPH · NO GRAPH NEEDED · The way to your goal · Direct and later follow-ups · A straight line: the list shows it all · One quest: the list shows it all |
| goal graph, lines | Longest remaining quest chain · {count, plural, one {# quest} other {# quests}} · One of the longest chains · quests counted, never time. · A quest here needs another to be active or failed, which your log doesn't show. The whole chain is still listed; the list marks it. · Each quest needs only the one before it. All {count} are in order in the list. Below: the small web around {quest}. · The answer is one quest. Below: the small web around {quest}. |
| goal graph, controls | {count} done, hidden · Show · {count} done · Fold · First steps · Go to goal → · Go to chosen quest → |
| goal graph, steps and tiles | Step {n} · Step {n} · The goal · state need · ━ Longest chain |
| details, above the name (owner, 2026-12-20; shown in capitals) | Story · {chapter} (story); {trader} · Trader quest (trader quest) |
| details, under the name | {trader} · from level {playerLevel} · loyalty {loyaltyLevel} · needed for Kappa · needed for Lightkeeper |
| details, state lines | Active · from the game log, {date} (today's) · Done · from the game log, {date} · Done · because {quest} needs it (reuse today's implied source) · Failed · from the game log, {date} (reuse today's failure/source) · Could start · start it at {trader} · Not seen yet · needs {quests} · Not seen yet · needs level {playerLevel} |
| details, a story chapter's trader | Story |
| a story step's name (`QuestViewStoryPart`; English only while German is paused) | {chapter} · part {number} |
| a story chapter's steps, a missing story step *(build ruling, 2026-12-19)* | {count, plural, one {# step} other {# steps}} · an earlier story step |
| a story step's objectives, worded from the data's facts *(build ruling, 2026-12-19; English only while German is paused)* | Visit the place · Find {item} · Find {item} in raid · Hand over {item} · Hand over {item}, found in raid · Hand over {amount} {money} · Hand over {count} of these {choices} items · Hand over {count} of these {choices} items, found in raid · Find {count} of these {choices} items · Find {count} of these {choices} items in raid · Show the items · Hide the items · Leave {item} at the place · Use {item} · Fire a signal flare · {count, plural, one {Eliminate an enemy} other {Eliminate # enemies}} · {count, plural, one {Survive and extract} other {Survive and extract # times}} · Get {item} · Complete {quest} · Start {quest} · Fail {quest} · Complete or fail {quest} · Reach loyalty level {level} with {trader} · Reach standing {standing} with {trader} · Raise your standing with {trader} above {standing} · Raise {skill} to level {level} · Build a hideout module to level {level} · Its conditions are tracked by the game out of sight |
| details, sections | Bring (today's) · Needs · Objectives · Unlocks (today's) · No special gear needed. |
| details, needs | Nothing: the first of its line. · Level {playerLevel} · {trader} loyalty {loyaltyLevel} · Its needs and gates are in the answer list. |
| details, unlocks | No further quests. · for sale at {trader}, loyalty {level} · barter at {trader}, loyalty {level} |
| details, sources | as the quest card (DESIGN.md, "Quest cards", *Sources differ*): Sources differ · The wiki says {value} · Wiki {value} · tarkov.dev {value} · showing the wiki's · Wiki: {value} · tarkov.dev: {value} · showing tarkov.dev's |
| a ticked objective | Done · ticked by you, {date} (today's) |
| raid brief | Raid brief · From the wiki · {licence} |
| a source mark | [{n}] · tooltip: Wiki: {section} · accessible name: Source for line {n}: wiki, {section} |
| a picture's own credit, in the large view | Picture: {uploader}, Escape from Tarkov Wiki · {licence} · without a licence: Picture: {uploader}, Escape from Tarkov Wiki |
| a quest's picture credit | Pictures: {uploaders}, Escape from Tarkov Wiki · {licence} ↗ · without a licence: Pictures: {uploaders}, Escape from Tarkov Wiki ↗ · tooltip: Open the quest's wiki page |
| where a chapter starts *(build ruling, 2026-12-22; English only while German is paused)* | To start this chapter (in capitals as a heading; as written on its row once the chapter has begun) |
| a picture | Loading picture… · Picture didn't load. · Open on the wiki ↗ |
| pictures offline | Pictures need the internet; everything else here works without them. · in a raid: No pictures: they were fetched before the raid only where there was a connection. |

| objective location | {map} · {place} (map alone when no place is named) |

| raid, NEXT with nothing left | No place left on this map |
| the pane's tabs | Next · under it the quest, or No place left · a tab's small word: Not marked · Done · tooltip of Next: Show the next quest and change with it as you move · accessible names: Next: {quest} · {quest}, marked · {quest}, not marked · {quest}, done · the row's: Quests to show here |
| the line under the tabs, in a raid | Waiting for your position · Follows NEXT · changes to the next marked quest as you move · or: changes to the nearest quest as you move · tooltip: Changes only when another place is at least 15 m and 15% nearer · Stays on this quest · until you click Next or the raid ends |
| the pane's strip and × | QUEST DETAILS · Close the quest details |
| the pane, nothing to show | Choose a quest · Click a quest in the list to see where to go, what to bring and what the place looks like. |
| marking | Mark for raid · Marked · tooltips: Gives it a colour, a tab here and the top of the list · Click to take the mark off · on a row: Mark for raid · Marked for the raid. Click to take the mark off. · accessible names: Mark for raid: {quest} · Marked for raid: {quest} · item statuses: Shown · Marked |
| the marked quests' group | Marked · Unmark all · tooltip: Takes the mark off every quest on this map · Nothing marked. The marker on a quest's row marks it for the raid. |
| the quest in a raid | Open objectives · Position {age} ago · Anywhere · On this map · After raid · Keep for this quest · Done objectives · {n} · Needs, unlocks, notes, links · Other maps · {here} (other maps: {others}) · Waiting for your position |
| the short card | and {count} more · {count, plural, one {# picture} other {# pictures}} |

`{date}` as today's texts write it ("1 Jan"); `{age}` as the status bar's last fix says it.
Reuse `AppTexts.ClockMinLeft` / `ClockMinIn` for the clock's words, `ViewTexts.QuestCardWikiPage` and
`QuestCardWikiTip` for the wiki link and tooltip, and `QuestCards.TickedText` for dated or undated ticks. The implied
source is `SessionTexts.QuestStateImplied`, failure `QuestLost`, log source `QuestStateFromLog`; the new view's
completion label is `Done` as specified here. `{playerLevel}` and `{loyaltyLevel}` are distinct values, never two
arguments named `{level}` in the same text.

Answer counts and lines are whole sentence templates, not fragments to concatenate. `{list}` is formatted by the
list formatter below; `{statuses}` with its alternatives separator; `{state}` is the state word in lower case
*(spec ruling: named formatter boundary)*.
Words the game or data name (traders, quests, items, maps, places) come from the data in its language, as today.

**Formatter contract** *(build ruling)*: join list entries with a localized list-separator resource (English `, `);
use the same formatter for quest/status relationship lists and gates, with a separate alternatives separator
(English ` or `) for acceptable statuses. Zero remaining quests shows `No unmet quest conditions.`; there is no
success message. `Not seen yet` and `Could start` are new texts of this view (owner, 2026-12-18), in place of
today's `SessionTexts.QuestNotStarted` here.

Sources differ uses the quest card's whole templates (DESIGN.md, "Quest cards", *Sources differ*; owner,
2026-12-18): the mark `Sources differ · The wiki says {value}`, and the line `Wiki {value} · tarkov.dev {value} ·
showing the wiki's` for a number or `Wiki: {value} · tarkov.dev: {value} · showing the wiki's` for words, each also
ending `· showing tarkov.dev's`. Comparisons naming the player's games or the game's files wait for their own design.
Values are typed counts, item/quest/map/place references,
positions or text, formatted by the same value formatter as the displayed fact; ids are resolved to names in the
current data language and numbers/units use its formats. The corrections deliverable supplies source identities
and typed values, never English disagreement sentences to splice or unlocalized model prose. Its contract must
name supported fact types before that section ships (§7). All texts in this paragraph and the accessibility rows
above are resource entries under the same translation/review rule as the rest of §13.

**The texts files, for the change of 2026-12-22** *(build ruling)*. English only while German is paused: a changed or
removed key keeps no English twin, and its German line goes with it only where the key goes; `TranslationTests` ask a
German line for the current English text again once German is back in `UiLanguage.Supported`. `ViewTexts` unless named.

| | keys and texts |
| --- | --- |
| add | the rows of the table above from `raid, NEXT with nothing left` to `the short card`, and `a quest's picture credit` |
| change | `RaidDetailsFixAge` Position {age} ago · `CardPicked` MARKED · `PlanClearPicks` UNMARK ALL, `PlanClearPicksTip` Takes the mark off every quest on this map · `HotkeyPin` Mark or unmark |
| change, help | `HelpNextRaid` Between raids: where to go, what you can complete, what to bring. In a raid: the same lists, with distances and directions; the quest NEXT names stands at the right by itself. · `HelpPointAtQuest` Point at a quest: a small card says what is open and what to bring, and the quest lights up everywhere. Move onto the card to tick an objective. Click the quest to see all of it at the right. · `HelpPicks` Mark a quest for the coming raid with the marker on its row, or with Mark for raid at the right; as many as you like. Marked quests come first, each in its own colour, with a line from you to the nearest, until done or unmarked. · `HelpTicks` Done an objective? Tick its box at the right (the logs can't tell): the map, NEXT and the plan skip it. An item followed by → and a trader's portrait: hand it to that trader after the raid. · `HelpNotes` A quest at the right ends in NOTES: your own words on it, each with the time you wrote it; add or delete, no editing. Any time, also in a raid, but nothing needs them; they stay on this PC. |
| change, `AppTexts` | `HelpKeyMouseAction` Drag to pan, double-click to zoom in. Click a quest to see it at the right; its marker marks it for the raid · `WhatsNewPaneExample` A QUEST'S DETAILS, WITH AN EXAMPLE QUEST · `WhatsNewNotesExample` A QUEST'S NOTES, WITH EXAMPLES |
| change, `MapTexts` | `LegendKeptQuest` A marked quest: ringed, in its mark's colour. · `LegendGuide` To the next marked place: dashed line in the mark's colour, with the distance. · `LegendOutOfView` Marked places out of view: chevron in the mark's colour, with a count. · `LegendKeptLock` A door a marked quest needs a key for: padlock in its colour, with the key's name. · new: The quest shown at the right: square brackets around its places. |
| change, `SessionTexts` | `SettingsFileSetAside`, `SettingsFileNotKept`: "marks" for "picks" |
| change, so "marks" means one thing | `SettingsForgetMarks` FORGET STASH MARKS, `SettingsForgetMarksTip` Takes back every mark for something seen in your stash, from screenshots and the game's log; the next screenshot marks again · `SessionTexts.StashForgotten` Forgot {count, plural, one {# stash mark} other {# stash marks}}. The next menu screenshot or log message marks again. |
| remove | `RaidDetailsOpen` (the strip says `PaneName`), `RaidDetailsNearest`, `NearestTip`, `Pinned`, `PinnedTip`, `Pin`, `PinTip`, `Unpin`, `UnpinTip`, `Close`, `TabShown`, `TabAfter`, `TabPicked`, `TabTip`, `StripName`, `BookTip`, `BookName`, `LineActive`, `LineDone`, `Landmarks`, `Empty`, `EmptyNote` (all `RaidDetails…`) · `PaneEyebrow`, `PaneUnpin` · `QuestsPinned`, `QuestsDetailsCardTip` · `AppTexts.PickTip`, `PickPickedTip` (their places take the marking row's texts) |
| keep | `RaidDetailsOpenObjectives`, `AfterRaid`, `Anywhere`, `OnThisMap`, `NoGear`, `Done`, `Waiting`, `Handoff`, `Hotkeys` · `PaneBack`, `PaneName`, `PaneWidthName` · `AppTexts.CueGroupPicked` (the game's group picking a map) · the desk's own pins (`DeskPinTip`, `DeskUnpinTip`, `DeskRailHint`), which keep their word |

## 14. What the mock-up fakes

The quest view mock-up (v8) kept by the owner is a single page with invented data, in the older Field kit look. It
fakes:

- all data: 150 generated quests and two added examples from six invented traders, objectives, items, ammo and barter
  unlocks, levels, Kappa and Lightkeeper marks, the player's progress, and the "sources differ" examples; no real
  quest, trader, name or text;
- the raid: an invented map, five quests and positions; review buttons stand in for a position screenshot, a tick, a
  completed quest in the log, the raid's end and a new raid; an objective's tick is the only per-objective event, and no
  objective's completion is read from a log;
- the raid briefs: four handwritten samples with invented wiki sections and passages; no model, developer check or
  wiki connection runs; the source marks open local previews;
- pictures: drawn placeholders with invented authors; fetching, the cache, loading, failures and offline are simulated;
- the web's lines: simple curves between columns, not routed around tiles;
- the `Active` group (owner, 2026-12-12): not shown in the mock-up;
- the look: Field kit's colours and fonts, replaced here by today's DESIGN.md look;
- its own review switches (raid layouts B, C and v7, opening only when chosen, Story under a trader, the brief off or
  under the objectives, one credit line, picture states, window size, text size, contrast theme, effects, slow ×4),
  which are not part of the app; only layout A and the switches' defaults bind;
- only Plan, the raid and the quest view work; other controls show their tooltips.

The fitting measurements hold for the default contents at 100 % text with done objectives folded, in Linux Chromium;
Windows rendering, real data lengths and other languages are unmeasured.

The quests mock-up v4 (2026-12-18), approved for §§3–6, used the local PvE cache's quest metadata (names, links,
levels, traders, factions, maps, loyalty numbers) and a made-up player; it fakes the map (a drawn placeholder),
objective progress (none), menus for trader and map (the app keeps the strip), and a level field for review (the app
has none). Its visual contract lists where the view follows this text instead of its pictures.

The quest details mock-up v2 (2026-12-19), approved for §15 to §17, used the local PvE cache's quest names, links,
traders and maps and a made-up level-28 player; it fakes objective texts, briefs, positions and distances, the map (a
drawn schematic), the pictures (drawn placeholders with made-up credits), the raid (Customs, two quests, a fixed nearest
order), Windows' registration and refusal of hotkeys (no system call), Plan's rail (a simplified one), a settings
dialog of its own and its review switches. Its visual contract lists where the app follows this text instead of its
pictures. §18 and §19 had no mock-up.

The raid view mock-up v1 (2026-12-22), approved for §8, §15 and §17, is all invented: quests, traders, items, briefs,
the map and the pictures. It fakes the raid (nine fixed steps of the player, directions from the walk), draws a guide
line with nothing marked, sorts any-map quests into Progress, and leaves out the start and end of a raid, the wait for
the first position, floors, Scav raids, story parts, the trader strip, item cards, steps, Sources differ marks, the
desk and the quest view. Its visual contract lists where the app follows this text instead of its pictures.

## 15. The quest at the right

**What binds** (owner, 2026-12-22, from the raid view mock-up v1; it replaces 2026-12-19's preview card and pin and
keeps that day's pane): **the left side lists quests, the right side shows the quest, pointing at a quest gives a
short look**, the same in Plan and in a raid. A quest's details are one element with one place, the pane at the right
of the middle: Plan's map, a raid's map, Quests' middle. The mock-up's visual contract is the look's reference; where
it and this text differ, this text wins.

- **A click shows** (owner, 2026-12-22): a click on a quest shows it in the pane, whether it is a row in Plan's, a
  raid's or Quests' list, a marker on the map, a tab, a tile, or NEXT; in Quests Enter and Space do the same. It does
  nothing else: it marks nothing, holds no card and moves no map. On the quest already shown it does nothing, so a
  double click never closes what it opened. **Departs from DESIGN.md**, "Quest cards", item 2 (a click on the quest
  holds its card).
- **Marking** (owner, 2026-12-22) is the other thing one can do with a quest, and has one control in two places. *On a
  row* in Plan and in a raid, the marker at the row's right end, always there: the highlighter glyph (a slanted pen
  over its line, our own drawing) in `Muted`, `Ink` on `Raised` under the pointer, and filled in the quest's mark colour
  once marked; its target is 34 DIP wide and the row high, at least 28. *In the pane's head*, a labelled button, 32 DIP high, the glyph and `Mark
  for raid` on `Panel` in a `LineStrong` frame (`Amber` under the pointer); marked, `Marked` in a frame of the mark's
  colour on 14 % of it. A click marks or takes the mark off. Only an active quest with something left to do on the map
  planned, or the raid's, can be marked (DESIGN.md, "Picks"); others have no button. Marking changes neither the quest
  shown nor, in a raid, whether the pane follows or holds. No other control marks; the short card carries none.
  Quests' list and its pane have no marker: marks belong to a map (DESIGN.md, "Picks") and that view has none *(build
  ruling)*. *(Build rulings, 2026-12-22)*: something to do on any map counts, so a quest under ANY MAP has a marker too;
  marked, it stands in Plan under MARKED, last, and leaves ANY MAP. MARKED has its line on every open card that has a
  quest to mark, those under ANY MAP included.
- **Shown and marked never look alike** (owner, 2026-12-22). *Shown* is always `Ink`: the row on `Raised` in a 1 DIP
  `LineStrong` frame with a 4 DIP bar at its left, its name semibold, in a raid a small nub at the rail's edge towards
  the pane; the tab with a 3 DIP line at its foot; on the map square brackets around each of its places and its name
  in `Ink`. *Marked* is always the mark's colour: the row's tint (11 %), its marker, the bar of its tab, the ring on
  the map. A quest can be both: its row then keeps the mark's tint, on `Raised`. Pointing keeps today's amber fill, 18 %.
- **The tabs** stand at the pane's top, on `Rail`: in a raid `Next` first, with its glyph, the quest it follows under
  it in `Muted` and that quest's colour as its bar; then one tab per marked quest of the map, in the order they were
  marked, a 3 DIP bar in its colour and its name (12.5; the small line under it 11); last, where the quest shown isn't marked, its own tab with a hollow
  amber bar and `Not marked`, or `Done`, which goes when another quest is shown. The shown tab is on `Raised` with the
  `Ink` line. Tabs that all fit in one row are as wide as their names. Otherwise a tab is at most 190 DIP wide (`Next`
  150), its name on up to two lines, a number at its end never alone on the second, and tabs that still don't fit wrap into
  another row. A tab is at least 42 high. They are the only switch between marked quests besides the list. × at their right,
  40 DIP wide, closes the pane. In Plan there is no `Next`. **In Quests** the row holds only `Quest details`
  (`EyebrowText`) and × *(build ruling)*.
- **Its content, in order** (owner, 2026-12-19; 2026-12-22): §7's head (portrait or book, story/chapter or trader
  eyebrow above the name, glyph, name, facts, state line with the marking button); Bring (owner, 2026-12-22); the raid brief (§9); Objectives,
  each with its tick box and its pictures; the pictures' credit line (§10); Needs, with `What do I still need?`
  at its head's right; Unlocks, with `What does it open?`; Notes; `Wiki page ↗` and, in Plan, `In the quest web →`. In
  a raid §8's order: the same sections, those for between raids in one fold. In Plan too, done objectives are folded
  under `Done objectives · {n}` after the open ones; a chapter's parts keep all of theirs in their order, and
  `No special gear needed.` stands under the objectives only for an active quest, not a story's *(build rulings, 2026-12-22)*. No generic source section. **Departs from DESIGN.md**, "Quest
  cards" (still no rewards and no guides).
- **Ticks and notes** (owner, 2026-12-19) are the pane's, in and out of a raid: an active quest's objectives carry
  today's tick box (DESIGN.md, "Quest cards", *Ticks*), NOTES lists the notes and holds the field. The view never sets
  a tick by itself.
- **Pointing: the short card** (owner, 2026-12-22, in place of the full card with every picture): resting the pointer
  on a quest for 0.4 s, wherever a quest or an objective of one stands, in Plan and in a raid alike (the lists, NEXT,
  the map's marks, a name on an item's card), opens a small card beside it: portrait, name, trader, `Marked` in the
  mark's colour, `{n} pictures` as words; for a quest that isn't active its state line; up to five open objectives in a
  few words (six or more: four and `and {count} more`); where the game's data doesn't have it, `From the wiki · {licence}`
  under the trader, if there is room; in a raid each with its distance and direction or what the pane
  says in their place (§8); what to bring as cells, one or two with their names, more with their counts alone, in a raid
  what is still needed (§8, *Keep for this quest*). A story chapter shows its current part's. Pointing at one
  objective, its row or its place, puts that one among those shown, never under `and {count} more`; another place of
  the same quest makes the card anew. 330 DIP wide, at most 260 high: with longer words or larger text the wiki line goes, then the names of what to
  bring, then whole objectives into `and {count} more`; an objective is never cut short, and only a single one that needs more makes the card taller.
  **Ticks** (owner, 2026-12-22): each objective has the pane's tick box and does what that does. Ticked, it stays where it
  is, struck through, and another click takes the tick off; no objective moves up in its place until the card closes.
  **It can be entered** (owner, 2026-12-22): the pointer may go onto it, by the rules item cards have (DESIGN.md,
  `CardAim`), and it stays while the pointer is on it or on what opened it. It has no pictures, brief, notes, marks or
  links, a click beside a box does nothing, and nothing holds it. It goes as the pointer leaves both, and at once on a
  click on the quest. The quest shown in the pane opens none: its rows, places and names light up as always. The rest was
  0.65 s in lists and on the map until 2026-12-22; an item's card keeps that (owner, 2026-12-22). *(Build ruling)*: the
  card is placed as cards are today (DESIGN.md, `Rules.CardPlace`), beside the whole of the lists for a row and clear of
  the mark for a place on the map, never over what it belongs to. Nothing on it takes the keyboard's focus: the
  keyboard ticks in the pane.
- **Item cards stay as they are** (DESIGN.md, "Quest cards", items 1 to 3: the rests, `CardAim`, a click holding,
  `CardReach`, nested cards): on BRING rows, cells and the desk. A quest named on one opens the short card when
  pointed at; a click on it shows that quest in the pane and closes the cards *(build ruling)*, on the desk in Quests
  (§2).
- **One chosen quest for Plan and Quests** *(build ruling)*: the quest in Plan's pane is Quests' chosen quest (§3,
  *Choosing*): the list marks it, the questions ask about it, the graph marks it. Closing the pane leaves nothing
  chosen and the questions off (§3), but the last quest is remembered for the strip. The choice is part of the
  view memory (§2), kept across Plan, Desk, Quests and raids; a restart or a mode change starts with none, and Plan then
  shows its first marked quest (*Open or closed*). A raid has
  its own (§8) and never changes this one.
- **The pane** (owner, 2026-12-19): at the right of the middle, from the middle's top (in Quests under its search
  header) to the status bar, on `Ground` with a 1 DIP `Line` rule at its left; under the tabs the content scrolls,
  padding 12 × 14.
- **The strip** (owner, 2026-12-22, in place of a button on the map): while the pane is closed, a strip stands at the
  right edge over the middle's whole height, in Plan, in Quests (under its search header) and in a PMC's raid, whether or
  not a quest was shown before: at least 18 DIP wide, wider with larger text, on `Panel`, a step lighter than
  the rails, with the splitter's 1 DIP `Line`
  rule at its left; a chevron, 10 px, where the pane's × stands, and under it `QUEST DETAILS` (`EyebrowText`) turned a
  quarter to the right, the chevron `Ink` and the words `MutedOnMark`, so a closed pane is found at the first start.
  Under the pointer the ground is `Raised`, the rule `LineStrong`, chevron and words `Ink`. It has its own column, so it covers no map, control, floor list or grid strip. In a narrow window it is one line
  along the bottom edge, its chevron up, a `Line` rule above it. A click anywhere on it, or Enter or Space, opens the
  pane: on the quest shown last, else on Plan's first marked one, else on *Nothing to show*; in a raid as §8 says. Not on
  the desk or for a Scav, where there is no pane, nor before the game data stands. Where it stands is one rule
  (`Rules.PanePlaces`), asked at every change of view, so it goes and comes with the click. While the tour is up in a
  narrow window there is neither: the map has the room, and the pane is back as it was when the tour ends. Under the
  keyboard's focus the strip has the app's focus ring, inside its edge.
- **Open or closed** (owner, 2026-12-22): one choice of the player's for Plan, Quests and a raid (§8), kept over a restart
  in `details.open` in shturmap.db; open until they first close it. × or the hotkey closes it; the strip, the hotkey and
  showing a quest open it, and nothing else does either. At a start it stands as it was left, without a slide, once
  the game data stands. Open and the chosen quest are two things (`Session.QuestPaneState`):
  with nothing chosen Plan's open pane chooses the map's first marked quest, which then stays as a clicked one does, its
  mark taken off or not *(build ruling)*; a chosen quest the data drops, or a mode change, leaves the pane open. Which
  quest a raid shows is its own (§8) and leaves Plan's as it was.
- **Nothing to show** (owner, 2026-12-22): the open pane keeps its frame, its top row and ×, and says under them `Choose a
  quest` (`TitleText`) and `Click a quest in the list to see where to go, what to bring and what the place looks like.`
  (`NoteText`). In Quests the middle keeps its own line.
- **The map keeps what it shows** (owner, 2026-12-22): a map shown whole stays whole as the pane opens, closes or is
  made wider, smaller or larger with the room it gets, without its middle leaving. A map the player zoomed or moved
  keeps its zoom and the point at its middle. Whole means as `0` or the map's button last fitted it, or as it came up;
  a drag, a zoom, a glide to the player or a screenshot tap ends that, `0` and three taps begin it again. Following
  the player's position goes on as before.
- **The splitter** (owner, 2026-12-19): 6 DIP wide between the middle and the pane, `Rail`, with a 1 DIP `Line` rule
  at its left and a 2 × 44 DIP `LineStrong` grip at its middle (`Amber` under the pointer and while dragged), Windows'
  left-right size pointer. Dragging sets the pane's width; the splitter is a Tab stop (accessible name `Quest details
  width`), Left and Right change the width by 16 DIP, Home and End to the least and the most, a double-click back to
  440. **Width** *(spec ruling, 2026-12-19)*: 440 DIP at first, at least 360, at most `min(720, room − 400)` with
  `room` the width right of the rail, so the map or graph keeps 400 DIP; kept in `details.width` in shturmap.db, one
  width for Plan, Quests and a raid, applied at once and clamped to each window's room without being rewritten.
- **A narrow window** *(build ruling, from §5's stacked form)*: below 1100 DIP of width the pane stands under the
  middle, in a raid too: the middle the upper 44 %, the pane the lower 56 %, with a 1 DIP `Line` rule between and no
  splitter; the remembered width is left as it is. There the floors stand beside the map's buttons, not above them, and
  the pane keeps the room its tabs take *(build ruling, 2026-12-22)*. The raid needs no compact form of its own any more. The smallest
  window must not break; it is not designed for (DESIGN.md §4, *Text size*).
- **Larger text** *(build ruling)*: names, tabs and the head wrap and grow; a row's distance keeps its column and the
  name takes the lines it needs; where the raid's distances would leave an objective fewer than eight of its own ems,
  the distance stands under the text at the right. The raid's head, NEXT and EXIT stay outside the scroller while the
  lists keep at least three rows of room; below that the whole rail scrolls (the *Content fit* rule).
- **Steps inside the pane** (owner, 2026-12-19): a click on a quest chip (Needs, Unlocks, a chapter's part) or on an
  item (Bring, an item cell) in the pane opens that quest's or item's element there as a step. Under the tabs a line
  holds `← Back` and a breadcrumb, `{quest} › {step} › {step}` (`NoteText`, earlier parts `Amber` links, the last
  `Ink`); the tabs still show whose steps they are. Back, Alt+Left or Esc goes one step back, a breadcrumb part to its
  step; showing another quest clears the steps. Steps change neither the chosen quest nor its marks *(build ruling)*;
  in a raid opening one holds the quest (§8). An item's step is its item card's content with its buttons. A question
  asked in a step's section asks about that step's quest and chooses it (§6). Resting on a chip or an item opens its
  card at the pane's left.
- **The middle in Quests** (owner, 2026-12-19): it shows something only where it adds something, the first that holds:
  pictures open (§16); an answer that branches or joins, its goal graph (§6); a map chosen (§3), that map; nothing
  chosen, one line at its top left, 18 DIP in and 14 down, `Choose a quest in the list, or search above, to see its
  details here.` (`NoteText`, `Muted`) *(build ruling)*; a chosen quest with quest links (it needs a quest or leads to
  one), or a story chapter or part with known chapter membership, §5's stable web, under §6's words where a straight
  answer shows *(build ruling, 2026-12-19: the single-tile web is what goes)*; for a story chapter with several endings
  and its parts, §21's endings in its place (owner, 2026-12-22). Otherwise, a chosen quest with no quest
  links, the details widen into the middle: the pane takes the middle's room and its own, without the splitter, its
  head row across the whole width, its content in one column at most 900 DIP wide, centred *(spec ruling)*, picture
  thumbnails in rows of up to three. The middle changes at once between these.
- **On the map** *(from the mock-up)*: every open place of the quest shown wears the brackets; marked places keep
  their ring, and both keep chevrons at the map's edge when out of view. The guide line leads to NEXT's place in its
  mark's colour, and there is none while nothing is marked (DESIGN.md, "Picks"). In Plan every place of the shown
  quest is drawn as today.
- **Motion** (owner, 2026-12-20): the pane slides out of its strip and back into it over 220 ms with §12's in-out easing;
  the map or middle resizes with it; in the stacked form it rises from the strip at the bottom. Text is never scaled. An
  interrupted slide continues from its current position; closing retains the contents until the pane leaves. Another
  quest changes only the contents: in Plan and Quests as §12's *Another quest is chosen*, in a raid as its raid row,
  with no pane slide. A step enters the same way. In Plan a row that changes its group when it is marked travels there
  as §12's list rows do; in a raid it stands there at once. With Windows' effects off and in snapshots, everything
  changes at once.
- **Esc** never closes the pane, in a raid either: it closes, in this order, open cards, the pictures (§16), a step;
  then what it did before (DESIGN.md, "Keyboard").
- **Keyboard and focus** *(build ruling)*: each list of quest rows is one Tab stop; Up and Down go through its rows,
  Right to a row's marker and Left back, Enter or Space presses what has the focus. (The window-wide row keys removed
  on 2026-10-09 don't come back: these work only inside a focused list. Quests' list keeps §3's stops.) The tab row is
  one stop with Left and Right between tabs, Enter or Space showing one; then ×, the head's button, and the content in
  reading order; Shift+Tab reverses. Showing a quest leaves the focus where it was; × puts it on the strip, which
  is a Tab stop named `Quest details`, the strip on the pane's scroller, or on × where the pane has nothing to show; a focus lost with what it stood on goes to the scroller. On the map markers are
  no Tab stops, as today.
- **For Narrator** *(build ruling)*: the pane is a landmark named `Quest details`. A row's name is its quest, trader,
  what is open and, in a raid, distance and direction; its item status `Shown`, `Marked` or both. The marker and the
  head's button are toggle buttons named `Mark for raid: {quest}`. Tabs are tab items with their selected state, named
  as §13 lists. The line under the tabs is read as one sentence. The quest changing by itself is announced politely as
  §7 says; positions are not.
- **The study log** *(build ruling)*: `pane.show` (quest; from `row`, `marker`, `tab`, `next`, `chip`, `card`,
  `search`, `link`, `hotkey`; the view), `pane.follow` (back to `Next`), `pane.next` (NEXT named another quest while
  following), `pane.close`, `pane.open`, `pane.step`, `pane.back`, `pane.width`. They replace `pane.pin`, `pane.unpin`
  and `raid.details.*`. `pick`, `unpick` and `picks.clear` keep their names, so older logs stay comparable, with `how`
  as `row`, `pane` or `hotkey` beside today's; `card.open` says whether it was a quest's short card or an item's;
  `card.hold` and `card.release` remain for item cards; `card.questview` goes.

## 16. Pictures in the middle

**Replaces** §10's larger view in the details' place and its motion in §12 (owner, 2026-12-19, from the mock-up v2;
the balanced grid chosen the same day over one row).

- **Opening**: a click or Enter on any picture thumbnail in the pane or the widened details (tooltip `Show the
  pictures (Enter)`), or the pictures hotkey (§17). The pictures stand over the middle: Plan's map, Quests' middle
  (graph, web or map; widened details step back into the pane at its width while pictures show), the raid's map. The
  pane and the rail stay. The thumbnail clicked is the one large picture's start.
- **Head**, 22 DIP in: the quest's name (`EyebrowText`), the title (`TitleText`) `All {n} pictures` or `Picture {k} of
  {n}`; at the right a button back to what it covers, `← Back to map`, `← Back to the goal graph`, `← Back to the
  web` or `← Back to the details`, with `Esc` after it in `Muted`. Under it the two views, `All pictures | One large`, in today's switch
  (chosen: `Raised`, `Amber` word and 1 DIP `Amber` frame), and at the right `Choose a picture to see it large` or
  `Left and right arrows: previous and next` (`NoteText`, `Muted`).
- **All pictures** (the owner's choice: balanced): every picture of the quest at once, in objective order and each
  set's order, a file once, sized to fit the room below the head without scrolling. Layout *(build ruling, from the
  mock-up's three)*: for each count of columns `c` from 1 to `n`, `r = ceil(n / c)` rows and `s = c × r − n` empty
  cells; when `0 < s < r` the first picture spans `s + 1` rows of the first column, so no cell stays empty; a `c` with
  `s ≥ r` is skipped; each cell holds a 16 : 9 frame contained in it over its caption block; the `c` that makes the
  smallest frame largest wins, fewer rows on a tie. Cells 14 DIP apart. Where the smallest frame would be under 200 DIP
  wide, rows take that width and the view scrolls down, never sideways (principle 13). A caption is measured at its
  frame's own width. In a raid at 900 × 560 two pictures fall under the floor (their credits wrap), so they scroll down:
  accepted, the floor stays *(build ruling, 2026-12-19)*.
- **A picture's frame** as §10: a 1 DIP `LineStrong` frame, square corners, the image contained and centred on
  `Raised`, never cropped; under it on `Panel`, padding 10, a 1 DIP `Line` rule on top: `{k} · {caption}` (12.5
  semibold `Ink`), where the picture was taken, else the objective's maps (§23; `NoteText`, `Muted`) and the credit with its file-page link (§10, note
  style). A click or Enter on a picture opens it in One large. Accessible name `Picture {k} of {n}: {caption}`.
- **One large**: the picture in its frame with its caption block (caption, maps, credit and `Open on the wiki ↗`),
  taking the room above a centred row of today's buttons `← Previous` and `Next →` with `{k} / {n}` between them (no
  wrap round; disabled at the ends). Left and Right step; `All pictures` goes back to the grid.
- **Closing**: the back button, Esc (from either view, once) or the pictures hotkey; the middle comes back as it was,
  with the map's zoom and place or the graph's scroll, and the focus goes back to the thumbnail it came from, else to
  the pane's scroller. They close by themselves when another quest is shown or the pane is closed, when the view changes
  (Plan, Desk, Quests), when a raid starts to load or ends, and on screenshot taps, which ask for the map (DESIGN.md
  §4, *Screenshot taps*) *(build ruling)*. Opening puts the focus on the back button.
- **In a raid** (owner, 2026-12-19): the same view over the raid's map; `← Back to map` stays at the head's right at
  every size; the map goes on under it and is back as it stands now. Opening the pictures holds the quest (§8), so
  they don't close under the player as they walk. Pictures are opened on purpose only; nothing opens them by itself
  (principle 1).
- **States** as §10's (loading sweep, failed frame with its wiki link, offline line once in place of the grid);
  captions and credits come from the accepted metadata.
- **Motion**: the view fades in over the middle in 180 ms (out); closing, a change of view and a step to the next
  picture are instant; with effects off and in snapshots at once.

## 17. Global hotkeys, optional

(owner, 2026-12-19; DESIGN.md §2, *Optional global hotkeys*.)

- **What**: eight key combinations Shturmap asks Windows for with `RegisterHotKey`, for actions that change only
  what Shturmap itself shows and keeps. Never a keyboard hook, never reading other keys, never sending a key or input anywhere, no other
  fallback. **Off by default**: nothing is registered until the player switches them on in Settings; switched off, or
  as Shturmap exits, every combination is unregistered.
- **The actions and their defaults** (owner, 2026-12-19; free in the owner's game bindings; zoom's below):

  | action | default | in a raid | out of a raid |
  | --- | --- | --- | --- |
  | Previous quest | Ctrl+Alt+K | shows the tab before the shown one (§15's tabs) | nothing |
  | Next quest | Ctrl+Alt+J | shows the tab after it | nothing |
  | Mark or unmark | Ctrl+Alt+P | marks the quest shown, or takes its mark off (§15, *Marking*) | the same for the quest in Plan's pane |
  | Tick the nearest objective | Ctrl+Alt+T | ticks the objective NEXT names, or takes that tick off again (below) | nothing |
  | Pictures | Ctrl+Alt+O | opens the shown quest's pictures (§16), or closes them | the same in Plan and Quests |
  | Details | Ctrl+Alt+D | closes the pane, or opens it as the strip does (§8) | the same in Plan and Quests |
  | Zoom in | Ctrl+Alt+Page Up | the map's + (DESIGN.md, *Keyboard*) | the same where a map shows |
  | Zoom out | Ctrl+Alt+Page Down | the map's − | the same where a map shows |

  *Zoom's defaults* *(build ruling, 2026-12-19)*: Page Up and Page Down in place of the mock-up's = and −, because
  Ctrl+Alt+= is AltGr with the + key on German layouts, which types `~`. The warning for a combination that types a
  character (below) still holds for any combination a player picks.

  *Tick the nearest objective* (owner, 2026-12-22): the open objective NEXT names (§8, *Which quest*) is ticked through
  the code of its tick box, so all that a tick changes follows and NEXT moves on; it exists in Shturmap alone. The same
  keys within 5 s take that tick off, whatever NEXT names by then; later they tick the one now nearest, so two at one
  spot can both be ticked. A tick gone in between (its quest completed, its box clicked) makes that press do nothing. A
  notice says it, for the 5 s it can be undone: `Ticked: {objective} · {quest}. {combination} again undoes it.`, after
  it `Open again: {objective} · {quest}.` Without a NEXT nothing happens. *(build ruling, 2026-12-22)*: the 5 s and the
  default key, which types no character on German or US layouts and which the game binds only alone or with other
  modifiers.

  *Previous and next* go through the tabs as they stand, from left to right and round at the ends *(build ruling,
  2026-12-22, in place of the nearest order)*: the tabs don't change places while the player walks, so the same
  presses lead to the same quest. `Next` is one of them: stepping onto it follows again, stepping onto a quest's tab
  holds that quest, as clicks do. A quest without a mark has its own last tab only while shown, so a step away leaves
  it. With the pane closed the first press opens it as it was. *Mark or unmark* takes the place and the combination of
  pinning, which is gone (owner, 2026-12-22); it keeps the setting's name `hotkeys.pin`, so a combination the player
  set stays *(build ruling, 2026-12-22)*. Where an action has nothing to act on it does nothing, without a sound or notice.
- **Settings** (owner, 2026-12-19): a section `GLOBAL HOTKEYS` in Settings' PREFERENCES, before `Close-up`:
  - a tick `Shortcuts that work while the game has the focus` (off unless ticked, `hotkeys.on` in shturmap.db,
    applying at once), with the note `Shturmap asks Windows for these key combinations only: it never sees your other
    keys and never presses keys in the game. The game may still react to a combination as well.`;
  - one row per action: its name, its combination in a box and `Reset` (to the default); a click or Enter on the box,
    then a combination pressed in Shturmap's window (Ctrl, Alt or both, Shift if wanted, and one other key) sets it; Esc
    cancels. Kept as `hotkeys.<action>`. A combination another action has is refused in place: `Already used for
    {action}.`; at the row's right its state in status words: `Off`, `Registered` or `Windows refused it`;
  - **a clash with the game** (owner, 2026-12-19; narrowed to the exact combination by a *build ruling*): from
    `Control.ini`, read-only as today, under a row whose exact combination the game binds (the same key with the same
    modifiers, either side's): `The game uses {combination} too. Check your game's controls.` (`NoteText`, a dotted
    2 DIP `Amber` rule at its left, as §6's state need). The game's binding of the key alone, or with other modifiers,
    is no clash: Windows takes the whole registered combination before the game sees its key;
  - **the modifiers** *(build ruling)*: a second note under the tick's: `The game still sees Ctrl and Alt being pressed. In
    its default controls Alt alone is Hold breath, so a shortcut briefly holds your breath.` Windows keeps only the
    combination's last key from the game; the game's default controls bind Alt alone to Hold breath (and Alt with the
    wheel to the scope's zoom), Ctrl alone to nothing;
  - **a character the combination types** *(build ruling)*: where the current keyboard layout types a character with
    that combination (Ctrl+Alt stands for AltGr on many layouts), under the row: `On your keyboard this combination
    types {character}. While it's registered, {character} can't be typed in any program.`;
  - **a refusal** (owner, 2026-12-19): where `RegisterHotKey` fails, the row says `Windows refused it`, under it `Another
    program uses this combination. Choose another; the other shortcuts still work.`; at a start with hotkeys on, a
    refused combination brings one notice (DESIGN.md §4, the notices) `Windows refused {combination} for {action}.
    Choose another in Settings.`
  *Prototype differs*: the mock-up's dialog of its own, its menu of two combinations, `Try again` and the line naming
  RegisterHotKey are not built; Settings holds the section, the box records any combination, and the README names the
  mechanism.
- **The shortcuts at the top** (owner, 2026-12-22, in place of the key hints under the controls and beside the raid's
  tabs): while the hotkeys are on, one line in the status bar between its words and the lights names them: the modifiers
  once (`Ctrl+Alt +`; one such head per set where they differ, never before a key it doesn't belong to), then a keycap
  with a short word each: `K ‹ Quest › J`, `P Mark`, `T Tick`, `O Pictures`, `D Details`, `PgUp + Zoom − PgDn`. A pair that is
  split (one refused, or other modifiers) says each on its own. The player's own combinations, never the defaults.
  - *Only what does something in the view on screen*: previous and next in a raid with the pane open and another tab to
    go to; Mark with a quest shown in Plan or a raid; Tick while NEXT names an objective; Pictures where the quest shown has some, or while they are open;
    Details with a pane to close or to open; zoom where a map shows. A combination Windows refused is left out.
  - *Its place is measured*: the bar holds the line where the longest it says (the longest map's name, a two-digit
    minute, the last fix, the lights' words) leaves room for every shortcut that works, whatever the view, so nothing
    moves as a raid begins or runs. Else the line stands under the bar, at the right, at least 26 DIP high; there it keeps its
    place while the view has no shortcut, and wraps between shortcuts where even that is too narrow. The status words
    are never cut for it; `· Reading` has its room free before the lights. *(build ruling, 2026-12-22)*: where the
    longest status, `· Reading` and the shortcuts meet in a bar just wide enough, the lights' words step back meanwhile,
    as they do in a narrow window.
  - 12 semibold: words `Muted` on `Rail`, keys `Ink` in a `LineStrong` frame. It takes no click and no Tab stop, doesn't
    move, and a screen reader reads it as one text: `Shortcuts you can use now: {shortcuts}.`
  - **Settings**: a second tick under the first and its notes, `Show the shortcuts at the top of the window`, on unless
    unticked (`hotkeys.labels`), greyed while the hotkeys are off, applying at once; under it `Only the ones you can use
    at that moment.` Unticked, the main screen names no keys.
  - The tooltips of the strip, the pictures' back button, +, −, ×, the marking button and the line under a raid's
    tabs end with their combinations while the hotkeys are on.
- **Help** lists them while they are on, under a heading of their own after KEYS, `GLOBAL HOTKEYS · WHILE THE GAME HAS
  THE FOCUS`, each with its combination; off, one line under KEYS: `Global hotkeys are off; Settings can switch them
  on.`
- **What is kept and told**: the diagnostics carry on/off and each combination with its state; the app log a line per
  registration and refusal. No key press is logged or counted.
- **Where in the code** *(build ruling)*: `RegisterHotKey` and `UnregisterHotKey` in one file,
  `src/Shturmap.App/GlobalHotkeys.cs`, which takes `WM_HOTKEY` through a subclass of the main window
  (`SetWindowSubclass`); no `PostMessage`, `SendMessage` or hook. `SafetyTests` allows `RegisterHotKey` in that file
  alone and keeps forbidding it everywhere else, with every hook and input-sending API everywhere.
- **The README** says it with the build (it describes what Shturmap does; until then it says no global hotkeys),
  in "It never": `sends keystrokes or mouse input, or watches your keyboard (no keyboard hook). Its shortcuts work only
  in its own window, unless you switch on global hotkeys in settings (off unless you do): then it asks Windows for
  those eight key combinations alone (RegisterHotKey), which change only what Shturmap itself shows and keeps;`, in
  `Control.ini`'s line
  `your screenshot key, the game language, and, with global hotkeys on, the game's key bindings to warn of a clash`,
  and in "Check it yourself": `hooking, registering hotkeys outside the one file that registers the optional global
  hotkeys`.

## 18. Search with suggestions

(owner, 2026-12-19, specified without a mock-up.) It builds on §4, which holds where this is silent.

- **Suggestions while typing**: from the first character, a list under the field, as wide as the field and at least
  360 DIP, on `Panel` with a 1 DIP `LineStrong` frame, square corners, at most 60 % of the window's height, scrolling
  down. Groups in this order, each under its head (`EyebrowText`), empty groups left out:
  1. `ITEMS`: items the quests name (objective items, Bring's keys and gear, unlock offers' items), at most five: the
     item's cell (today's, 28 DIP), its name, and in `NoteText` `Muted` its category in the data's language;
  2. `MAPS`, at most three: the name and `{n} quests`;
  3. `QUESTS`, at most five: the trader's portrait letter or the book glyph for a story quest, the name (§3's names
     for two quests with one name), and `{trader} · {state}` or the honest words;
  4. `TRADERS`, at most three: the portrait letter, the name and `{n} quests`;
  5. `Search all text for "{text}"`, always last.
  A suggestion matches when each word of the text is in its name, ignoring case; names that start with the text come
  first, then catalogue order *(build ruling)*. Rows 28 DIP high, padding 4 × 10; under the pointer or the keyboard's
  highlight the linked fill.
- **Keys**: Down and Up move the highlight through the rows (the focus stays in the field, the highlight announced as
  the list's selection); Enter chooses the highlighted row, and with none highlighted searches all text; Esc clears
  the field and closes the list (§4); Tab or a click elsewhere closes the list and keeps the text.
- **Choosing** (owner, 2026-12-19):
  - **an item** filters by it: the field shows it as a token (its cell, its name and ×) and the list holds two groups,
    `Need {item}`: every quest an objective of which hands it over, finds it or places it, or whose Bring names it,
    and `Unlock {item}`: §4's unlock rows for its offers, each with `What do I still need?`; the trader, map and chips
    apply as to any search;
  - **a map** sets the map menu (§3) to it and clears the text *(build ruling: one map filter, not two)*;
  - **a quest** shows it (§15), clears the text and brings its row into view, lifting filters that would hide it as a
    card's link does (§2);
  - **a trader** sets the trader filter (§3) to that trader and clears the text;
  - **all text** searches as §4, and also the raid briefs in the language shown (§9), Bring's keys and gear, and place
    names where the corrections file gives them; the data has no quest flavour texts. Each matching row says under
    its name what matched, in `NoteText` `Muted`: `Objective · {text}`, `Raid brief · {text}`, `Item · {item}`, `Map ·
    {map}`, `Unlock · {kind}` (the first that matches in that order; the matched words' context trimmed to one line).
  The token goes with its ×, Backspace at the field's start, Esc or `Clear search`.
- **From Plan** (owner, 2026-12-19; its place a *build ruling* of the same day): a search field at the top of Plan's
  rail, under `PLAN | DESK | QUESTS`, the rail's width less its padding, §4's look and placeholder; the map keeps its
  height. Typing there shows the same suggestions under it, the list at least 360 DIP wide and reaching over the map
  where the rail is narrower. Choosing a suggestion, or Enter for all text, opens Quests with that choice made there
  (the token, the map menu, the chosen quest, the trader filter or the text), the focus in Quests' field; Esc clears
  Plan's field. Plan's map and marks stay as they were. **Departs from DESIGN.md**, "Screen anatomy", *Rail*
  (the field joins Plan's rail). A raid has no search.
- **While an answer shows**, as §4: the answer stays; a token or text lights the graph's tiles it matches.
- **Accessibility** *(build ruling)*: the field is a combo box with the list as its popup; each row's accessible name
  is its group, name and info (`Item: {item}, {category}`).

## 19. Story progress from screenshots

(owner, 2026-12-19, specified without a mock-up; the picture reading approved 2026-12-12:
DESIGN.md §2, *The story chapter screen*.) The logs don't carry story progress. The player
opens a chapter in the game's story screen and takes a screenshot with the game's own key; Shturmap reads the file
the game wrote and updates that chapter. It never shows a story state as certain that it can't vouch for.

- **Active work and local words** (owner, 2026-12-20): parts read active or probably started remain active work even
  when their reading is possibly out of date. A probably-started part counts as possibly active, never done. Log
  states and inferred completions take precedence. Unknown and not-started parts contribute no active work. Plan
  counts and lists, map marks, NEXT, the pane and the short card share this rule.
- **Waiting for another part** (owner, 2026-12-22): some parts start by themselves when another part of the chapter ends,
  often a wait for a trader. While that other part is active such a part isn't hidden: it stays in every list a
  probably-started part is in and says `Waiting for part {number}`, the other part's number, in place of `Probably
  started · not on the screen`; possibly out of date, with the chapter's age as any other part.
  - *Which parts* *(build ruling, 2026-12-22)*: a part read as probably started, while a part of its chapter read as active
    has one objective only, that this part starts (or has started or failed). A waiting part with other objectives,
    or one that waits for a completion, makes no part wait. It is told from the kept record and the catalogue
    whenever the states are resolved and is stored nowhere, so older readings gain it. Once the other part is done or
    failed, or the logs show this one started, it goes on as any other part.
  - *No work yet* *(build ruling, 2026-12-22)*: it is never NEXT, has no guide line, counts in no `Complete` or
    `Progress`, suggests no map, has no glyph on a map's row and brings nothing into `Bring`. Plan and a raid list it last under `Progress`, or
    in its place among the marked quests or under `Any map`, with the words where a row says what to do; on a map with
    nothing else of yours the card's summary says them. Its places are drawn on the map only while its details are open.
- **Local words** (owner, 2026-12-20): successful current-part matches retain the screenshot's objective lines by
  objective id in the mode's local story record, including Undo. Those words supply the objectives and the
  part title after its chapter name; typed words remain the fallback and appear on a second muted objective line when different. Details add a small provenance note. No text is retained from a failed match, flavour text or
  unrelated regions. Diagnostics report counts; these local words never enter logs, reports or shipped data.
- **What is kept** *(build ruling)*: per game mode, `story.<mode>` in shturmap.db: per chapter the screenshot file's
  time, matched objective words and each part's state as read: `done`, `active`, `probably started`, `not started`,
  `failed` or `unread` (a part the reading couldn't make out). A failed part *(build ruling, 2026-12-22)* says `Failed`,
  is no active work, starts nothing that needs it done, and stays failed off the screen until the game shows it active or done. What a part on the screen needs
  failed is read as failed too, no longer as done: read as done, it opened the parts of the other way. The previous record is kept for Undo until the next reading of that chapter.
- **A part's state, in this order**: done when the logs imply it (a quest that needs the part strictly done is active
  or done, §6's *Done because a later quest shows it*), shown `Done (a later quest shows it)`; else as read; else
  unknown. A part read as done stays done.
- **Freshness of a chapter** (owner, 2026-12-19; N *spec ruling*): `fresh` while, since its screenshot, no raid has
  ended, no story-related log event came (a quest start, completion or failure of a quest that one of the chapter's
  parts needs, or that needs one of them) and fewer than 7 days passed; `possibly out of date` once any of these
  happened; `not read yet` without a reading. 7 days: story parts move with play, which the raid and log rules catch;
  the days catch progress made where the logs say nothing, such as a long break or play on another PC.
- **What the player sees, wherever a chapter or part stands** (its list row, the details' head, an answer's row, a
  tile): instead of today's honest words `Story progress isn't in the game's log`:
  - fresh: `From your screenshot · {age}` (`Muted`), each part's state word as read (`Done`, `Active`,
    `Probably started · not on the screen`, `Waiting for part {number}`, `Not started`);
  - possibly out of date: `From your screenshot · {age} · {raids} raids since`, in a block with a dotted 2 DIP `Amber`
    rule at its left and `POSSIBLY OUT OF DATE` (`StatusText`, `Amber`) as §6's state need; a part read as active or
    not started then says `Probably active · last seen {age} ago` or `Probably not started · last seen {age} ago`; done
    parts stay `Done`. A probably-started part keeps `Probably started · not on the screen`, with the chapter's age and
    freshness;
  - not read yet: `Not read yet` (`Muted`), no state mark; how to take a screenshot is said once, in the Story group's
    head (*The overview*) *(build ruling, 2026-12-19, in place of the how-to sentence on every row)*.
  A part's row and tile carry its chapter's line once; the chapter row folded carries it under its name.
- **Drift** (owner, 2026-12-19): where the logs imply a part done that the reading has as active, probably started or
  not started, the chapter is possibly out of date and its block says `The game shows progress your last screenshot doesn't: take a new
  one.`; the implied parts show `Done (a later quest shows it)`.
- **After a reading** (owner, 2026-12-19; build ruling, 2026-12-20): a notice (DESIGN.md §4, the notices)
  with `UNDO` for 8 s, as CLEAR THE DESK's: `{chapter}: {changes}`, the changes as `parts {first}–{last} done`,
  `part {n} done`, `part {n} now active`, joined by the list formatter. When nothing changed, the notice names the
  identified current part: `{chapter}: on part {n}`; several visible parts use the same list formatter. Parts absent
  from the chapter screen are not read failures and never produce per-part failure notices. Undo puts back the
  chapter's previous record. A chapter screen that couldn't be read at all:
  `Couldn't read the story chapter in your screenshot. Take it again with the whole chapter in view.`, and nothing
  changes. An unknown chapter is told the same way. When the chapter and banner state are recognised but its current
  part is uncertain, one line says `{chapter}: the current part couldn't be identified; its parts keep their last state.`
  The reading carries that chapter and state, no current part and all parts unread; previous progress and its
  screenshot time stay unchanged.
- **The overview** (owner, 2026-12-19): the Story group's head in Quests says `Story · {fresh} up to date · {stale}
  possibly out of date · {unread} not read yet` (counts of chapters, zero parts left out), and under it, `NoteText`
  `Muted`: `To update a chapter, open it in the game's story screen and take a screenshot.`; a chapter's details list
  its parts with their states (§7, *story details*).
- **Answers, goal rows and Plan** (owner, 2026-12-19): a story part counts as met or done only when done (read or
  implied); a part possibly out of date or unknown is never counted done, and its row or tile carries its line above.
  The Kappa and Lightkeeper counts follow.
- **The reader's seam**: `StoryChapterReader` implements `IStoryChapterReader` beside `TasksReader`, registered with
  the current catalogue when English Windows OCR is available. The menu pipeline checks TASKS, the CHAPTER banner
  label and Main objectives before the desk; the highlighted STORY sub-tab need not be recognised. A picture without
  these three labels continues through the existing readers; a recognised chapter never reaches the desk
  or stash, including when its reading fails. Its output names a catalogue chapter and each part by id, in play order;
  the pipeline supplies the screenshot time. It also exposes the recognised state, visible part numbers and box states
  for local checks, retaining only successfully matched objective text locally. ACTIVE is the only supported banner state evidenced so far;
  other words fail honestly. The screen shows current objectives, not a list of every part. Once the current part
  is identified, its predecessors in the unlock chain, followed transitively by part id, are done, including
  Started or Completed links; visible parts keep their box-based states. Where the first visible main-line part
  has no links in the catalogue, earlier ids in the main play-order sequence retain the earlier-parts inference;
  a root reached from outside the chapter never completes that main sequence (build ruling, 2026-12-20).
  An unseen part with at least one prerequisite, all satisfied by this reading's done or active parts, is
  `Probably started · not on the screen` (owner, 2026-12-20). Completed needs require done; Started or Completed
  needs accept active or done. Unmet or outside-chapter needs stay not started. Probably-started parts supply
  no evidence for starting further parts, never count done, and keep their own text even while stale.
  The current part is active (all required objectives ticked completes it; so do all its visible ones where another
  visible part needs it completed, *build ruling, 2026-12-22*). Numbers follow §3's play
  order; inference is kept by part id. Where several parts have visible
  objectives, each keeps its box-based state. Word-hash fingerprints match the objective rows under DESIGN.md
  §3's threshold and uniqueness rule, with typed facts as a second signal. Missing
  matching evidence, ties or an unread required box carry chapter and state as a partial reading through the failed-read
  notice and preserve the previous record and time. No flavour text or picture is kept.
  The developer script's `story words <chapter> <part>` injects made-up matched objective words; `quests chapter <chapter>`
  chooses its chapter chip. `story read <chapter> done <n>… [active <n>] [unread <n>]` and `story fail` still exercise the
  same state, freshness, notices, Undo and answers. Local fixture checks consume `ocr-dump` JSON; other banner states
  still need samples.
- Part numbers remain available through chapter order; matched game words supply part titles (owner, 2026-12-20).

**As built, the story's state** *(build rulings, 2026-12-19; reader added in slice E2)*:
- *Kept*: `story.<mode>` is a setting in shturmap.db, per chapter the screenshot's time (UTC) and each part's state by
  its step's id, with the record before it for Undo. A reading is applied by part id; numbers use play order.
  Parts it lacks are unread. A part kept from the record before (unread now) is dated by the new reading: a chapter has one time.
- *The logs first*: a story quest the logs show (started, completed, failed, or done because a later quest shows it)
  keeps the logs' state and carries no screenshot line; the chapter's details say `Done (a later quest shows it)` beside
  such a part's chip. A part read as done is done everywhere, the Done mark and every count included; one read active
  or probably started joins the Active state and group with its screenshot provenance and its own state text
  (owner, 2026-12-20). A not-started or unknown part contributes no active work.
- *Story sources* (build ruling, 2026-12-20): every chapter and part's details offer `Wiki page ↗` from the corrections
  file's chapter page, with its matched section anchor where available. An objective without a known map says
  `Map: not in the data · see the wiki` on its map line. *(build ruling, 2026-12-22)* A run reads maps from the wiki's
  objective list, the game's conditions and its zones, so a place only the guide names was missing. Those are read in a
  review, outside the run, and kept as the objective's `review` in the corrections file: `page` and `rev` read, `by`
  (`wiki`, `game`), and without a map a `reason`. The map line then says how the thing is got (owner, 2026-12-22):
  `made` `Made in the hideout`, `given` `From a trader`; `anywhere` `any map`; and `unknown` the line above. *(build
  ruling, 2026-12-22)* Where neither would be true: `story` `Given in the story` (from someone who is no trader) and
  `unpacked` `Unpacked from another item`. What is done nowhere on a map has no map line (owner, 2026-12-22): a
  condition such as a level, a loyalty, a standing, another quest or one the game keeps to itself, and a hand-over
  (build ruling, 2026-12-22). It is told by the condition's kind, never by a missing map: a note or tape to get and read
  (`CompletableItem`) lies somewhere, so without a map it says so, and on a map it is a pick-up like any other: in the
  map's lists and in Plan, with the hand, marked and ticked as one *(build ruling, 2026-12-22)*. One that waits for
  another quest or part stays out of them whatever map its words name. A condition that belongs to a map keeps it. Every
  objective done at a place has a map or a reason (docs/UPDATES.md, step 1). In a raid the details keep every objective
  of the part shown; one without a map says nothing where the distance stands, unless any map will do or it waits for
  after the raid. Item spawn alternatives use the existing possible-location marks.
- *Parts only the wiki tells of* (owner, 2026-12-22): tasks of a chapter the game's data lacks are added from the wiki and
  marked. The Survivor and Fallen endings of The Ticket had none of theirs. *(build ruling, 2026-12-22)* They stand in the
  corrections file's own section, `wikiParts`, one part a line in the form of `quests`, so a build that doesn't know the
  section shows none of them rather than all of them unmarked. Their ids start with `wiki:`, which no game id can. Each
  carries its `modes` where it is one mode's, the ending's way in as `unlockedBy`, the page, revision and section read, the
  licence, and its raid brief under §9's rules. The mark is the credit's own text, `From the wiki · {licence}`, under the
  part's name in its details, on its card and under its chip in the chapter. What the wiki calls optional is `optional`; a
  line the screen lists as optional that a part of the game's says too stays that part's, whatever the game's data calls
  it. A line that only sums up a part or waits
  (`Told`) stands as no row; one that sends to a trader (`Talk`) reads `Talk to {trader}`. They stand after all of
  the game's parts, which so keep their numbers.
- *Which ending* *(build ruling, 2026-12-22)*: as for the game's own parts, one not read is `Not read yet`: not active,
  not in Plan or Bring, and not counted done. A wiki part also marks nothing to keep on the desk until it is read as active.
  Neither the logs nor a game id tells its state; the screenshot does, by word hashes of the wiki's objective list. A line
  that a part of the game's fits as well is that part's. A wiki part never counts as probably started from its need alone.
  A tick takes an active part, as everywhere.
- *Replaced by the game's own* *(build ruling, 2026-12-22)*: a run that finds a part the published file didn't have takes
  the wiki part's objectives away that it says too, by word hashes or by type, items and count, and the part with its last
  one; what needed it then needs the game's. The run's diff names each. One that fits several wiki parts alike replaces none.
- *The endings* *(build ruling, 2026-12-22)*: a chapter with several endings has one record in the corrections file's section
  `storyEndings`, read by hand from the wiki; a build that doesn't know the section ignores it. It holds ids, names and
  states, and in `words` what they say (§21), our own words and no sentence of the wiki's.
  - `endings`: id, name and `last`, the part whose end it is; `mayNeed`, items of parts on no way of its own that it may take
    all the same, with a `note` where the wiki contradicts itself (The Ticket's Survivor and the activated keycard).
  - `forks`: where the choice is made (`at`) and its `sides`, each with what shows it taken (`when`: any one of these parts or
    quests, `completed` or `failed`) and the `endings` it leaves open. A fork that closes none decides only the way or the
    price. The one between two trader quests names those quests.
  - `parts`: every part of the chapter in play order with the `endings` it lies on the way to; the `modes` whose way it is on;
    `on`, the side of a fork it is taken on alone; `after`, the parts it follows by the wiki's order where its needs don't
    say so; `aside` for one that is no step (it comes up only sometimes, or after the end); and `unsure` for one the game can
    show on another way too, which therefore proves nothing.
- *Which endings are closed* *(build ruling, 2026-12-22)*: only the player's own story screenshots tell. A part read as
  active or done leaves open the endings on whose way it lies; a choice read as done or failed, those its side names. It counts only
  where a line of the part was read, never a state worked out from other parts or *Probably started*, and only by words
  no part of another way says too. Readings that contradict each other close nothing. The logs close one ending alone, by
  Skier's quest `Choose Your Friends Wisely` done, which closes Savior (owner, 2026-12-22); where the readings leave
  Savior alone, nothing is closed. The desk then keeps nothing for what only closed endings need (owner, 2026-12-22;
  docs/DESIGN.md §2, *For the stash desk*).
- *Freshness*: a story-related log event includes a start, completion or failure of the chapter's own parts and of the
  chapter itself. The raids are those whose end the logs show, live or read back at start, a load cancelled before its
  raid not. With no raid since, the line possibly out of date is `From your screenshot · {age}`. `{age}` is the status
  bar's form (`12 s`, `4 min`, `2 h`) and from a day on `{days} days`, since a reading stays up to 7 days.
- *Where the line stands*: a chapter's row, folded or open, carries its line under its name; a part under its open
  chapter only its state word. Elsewhere (an answer's row, a tile, the details' head) the part's word comes first: fresh,
  the chapter's line under it in `Muted`; possibly out of date, the line in its block. An answer's meta names the part's
  word, else the line, else `Possibly out of date`. A tile shows `POSSIBLY OUT OF DATE` behind its dotted rule over the
  part's word or the line. The details' state line is the part's word or, fresh or not read, the chapter's line; a
  chapter possibly out of date has its block alone. A chapter's parts each say their word under their chip.
- *The notice*: one sentence per part that couldn't be read, on its second line. A recognised story chapter goes to
  the story reader before the desk and Tasks check; its task-item grids go to no other reader, even on a failed reading.
  An OPERATIONAL table continues to `TasksReader`. The seam is `IStoryChapterReader` in `StoryChapterReader.cs`.
- *Not settled here*: the Kappa and Lightkeeper counts keep §3's honest rule (a story part not done stays out of both),
  so a part read as done joins a count; whether an unknown part should count as not done instead is the owner's.

## 20. Texts of §15 to §19

New English texts for the player, under §13's rules (English only while German is paused). Texts named as today's
are reused.

| where | text |
| --- | --- |
| the pane | ← Back · accessible name: Quest details · splitter: Quest details width (its other texts: §13) |
| Quests, nothing chosen | Choose a quest in the list, or search above, to see its details here. |
| a thumbnail | tooltip: Show the pictures (Enter) |
| pictures | All {count, plural, one {# picture} other {# pictures}} · Picture {k} of {n} · ← Back to map · ← Back to the goal graph · ← Back to the web · ← Back to the details · Esc · All pictures · One large · Choose a picture to see it large · Left and right arrows: previous and next · ← Previous · {k} / {n} · Next → · {k} · {caption} · accessible name: Picture {k} of {n}: {caption} |
| Plan, search field | the placeholder and accessible name of §4 |
| Settings, hotkeys | GLOBAL HOTKEYS · Shortcuts that work while the game has the focus · Shturmap asks Windows for these key combinations only: it never sees your other keys and never presses keys in the game. The game may still react to a combination as well. · The game still sees Ctrl and Alt being pressed. In its default controls Alt alone is Hold breath, so a shortcut briefly holds your breath. · Show the shortcuts at the top of the window · Only the ones you can use at that moment. · Reset · Off · Registered · Windows refused it · Already used for {action}. · Press a combination with Ctrl or Alt (box, while recording) |
| hotkey actions | Previous quest · Next quest · Mark or unmark · Tick the nearest objective · Pictures · Details · Zoom in · Zoom out |
| the tick's notice | Ticked: {objective} · {quest}. {combination} again undoes it. · Open again: {objective} · {quest}. |
| the shortcuts at the top | {modifiers} + · ‹ Quest › · + Zoom − · Mark · Tick · PgUp · PgDn · and the actions' names · screen reader: Shortcuts you can use now: {shortcuts}. |
| hotkey warnings | The game uses {combination} too. Check your game's controls. · On your keyboard this combination types {character}. While it's registered, {character} can't be typed in any program. · Another program uses this combination. Choose another; the other shortcuts still work. · notice: Windows refused {combination} for {action}. Choose another in Settings. |
| help | GLOBAL HOTKEYS · WHILE THE GAME HAS THE FOCUS · Global hotkeys are off; Settings can switch them on. |
| search suggestions | ITEMS · MAPS · QUESTS · TRADERS · Search all text for "{text}" · {count, plural, one {# quest} other {# quests}} · Need {item} · Unlock {item} · Objective · {text} · Raid brief · {text} · Item · {item} · Map · {map} · Unlock · {kind} · accessible name: {group}: {name}, {info} |
| story, a chapter's line | From your screenshot · {age} · From your screenshot · {age} · {count, plural, one {# raid since} other {# raids since}} · POSSIBLY OUT OF DATE · Not read yet · The game shows progress your last screenshot doesn't: take a new one. |
| story, a part | Done · Active · Not started · Probably active · last seen {age} ago · Probably not started · last seen {age} ago · Done (a later quest shows it) (today's) |
| story, after a reading | {chapter}: {changes} · parts {first}–{last} done · part {number} done · part {number} now active · on part {number} · {chapter}: the current part couldn't be identified; its parts keep their last state. · Couldn't read the story chapter in your screenshot. Take it again with the whole chapter in view. · UNDO (today's) |
| story, overview | Story · {fresh} up to date · {stale} possibly out of date · {unread} not read yet · To update a chapter, open it in the game's story screen and take a screenshot. |

`{age}` as the status bar's last fix says it; `{combination}` as the game names keys today (`GameKey.Name`).

## 21. A story chapter's endings

(owner, 2026-12-22, from the endings mock-up (v2) kept by the owner.) A story chapter with several endings (today The
Ticket alone) shows them in Quests: what each ending is, the way there, and the decisions that close the others. The
mock-up's visual contract is the look's reference; where it and this text differ, this text wins. The endings show at
once, read or not: nothing is asked first and nothing is hidden (owner, 2026-12-22, in place of the mock-up's
question). Every other chapter stays as it is; one that gets a `storyEndings` record with its words (*What the
corrections file adds*) gets this view.

**Changes** in the sections before:

- §5, *Story chapter or part*: for such a chapter and each of its parts the endings graph below stands in place of the web
  of the chapter's parts.
- §6: *The way to an ending* is one more complete answer in the list.
- §9: the raid brief is no longer the only text in the app drawn from the wiki.
- §19, *The endings*: the record now also holds the words. They are Shturmap's own, but the facts are the wiki's, so
  they live in the corrections file with their page, revision and credit, as raid briefs do. A text says only what a page
  states (owner, 2026-12-22).
- §19, *Which endings are closed*: the logs close one ending, by Skier's quest (*What is known of the player's way*).

### When it shows

- **What binds** (owner, 2026-12-22): the endings stand above the graph; what lies between two decisions is one box that
  unfolds; and an ending that can't be reached any more leaves the graph.
- **Where**: the middle of Quests, in §15's order (*The middle in Quests*) at the place of §5's web: after open pictures,
  an answer that branches and a chosen map. In Plan and in a raid nothing changes.

### What is known of the player's way

- **Endings**: `StoryWays.Known` says which are open (§19, *Which endings are closed*). State words: none while nothing of
  the chapter is read; `Open`; `Your ending` for the only one left; `Closed`; `Reached` once its last part is done.
- **An answer given** *(spec ruling, 2026-12-22)*: a side of a fork counts as taken where §19 reads it (`when`). A
  side of a fork that closes endings also counts where every ending still open needs it: a later part was read then.
  Not so for the two trader quests, which come at any time: there the BTR Driver's side counts once his quest or part
  24 is done, or Savior's last raid was read. A side of the armored case or of Prapor's 72 hours also counts where a
  part that lies on it alone (`on`) was read as active or done. Otherwise the fork is open and both sides stand.
- **Done is only what is certain** *(QA, 2026-12-22)*: a part is done where a reading or the log says so, or where it lies
  before the furthest part read on every way still possible. A part of another chapter is no exception: while its fork is
  undecided, neither side is ticked, counted or folded, even with this chapter far along. What a reading only worked out
  from a later part counts where every ending still open needs it.
- **What lies before the furthest part read is behind the player**: by what each part needs, by the order of play where
  nothing waits for a part (but not one done beside others or at any time), and before an ending's last raid all of its
  way. It isn't the next step, not under `After that` and in no count of what is ahead. Of an undecided
  fork that holds for both sides' parts: neither done nor ahead, they say nothing.
- **A fork behind the player whose answer isn't known** stays in the graph as undecided, both sides under it, with one
  `Muted` line: `A screenshot of {chapter} settles it.` (none for a time limit). Its state is `Not known yet`; it is no
  next decision and counts as none. What it still changes further on (a price, a part) stands there in play order under
  its heads (`If you kept the case`), and the count names both numbers without a condition.
- **Skier's quest** (owner, 2026-12-22): of the fork between the two trader quests the log is certain. His quest done
  in the log closes Savior, here and on the desk; no other log event closes an ending. Where the readings leave Savior
  alone, the wiki doesn't say what is still open: nothing is closed, and the box below says so in words of its own.
- **Contradictory readings**: §19 then closes nothing. All endings stand as `Open`, no fork that closes endings counts as
  answered, and the next-step boxes give way to one box: `Your screenshots don't agree` · `They show parts of different
  endings, so none is left out. A new screenshot of {chapter} settles it.`
- **Possibly out of date** (§19): decisions and closed endings stay, since they can't be undone. The active part says
  §19's words (`Probably active · last seen {age} ago`) in the graph, the list and the next-step box.
- **Nothing read**: all endings and both sides of every fork; no state words on the endings; parts say `Not read yet`.
- **PvE and PvP**: the record for the mode in play: its ways, rewards and costs, and that mode's readings. A mode change
  leaves no ending chosen (§15).

### Above the graph

Fixed over the scrolling graph, padding 10 at the top and the foot, 18 at the left, 36 at the right, a 1 DIP `Line` rule
under it. If it leaves the graph less than 200 DIP, it scrolls with the graph *(spec ruling)*.

- **Head**: `{chapter} · Show the way to` (`EyebrowText`; `{chapter} · Not read yet · Show the way to` while nothing is
  read) and the button `All`, chosen while no ending is.
- **The endings** (owner, 2026-12-22): one card each, side by side in the order of the graph's ways: Savior, Debtor,
  Fallen, Survivor. That order keeps lines from crossing. Equal widths, 14 DIP apart, the row at most 1520 DIP times the
  text factor; under 450 DIP of room two by two. On a card: the name (semi-condensed semibold 16) with its state at the
  right (11); what the ending is, in a few words (13, `Ink`); the reward in short (11.5, `Muted`). Tooltip: how to get
  there, and for a closed one what closed it.
  - Chosen: `Raised`, a 1 DIP `Amber` frame, a 3 DIP `Amber` bar at the left, the name in `Amber`. Closed: no ground,
    name, state and words `Muted`. Closed and chosen: a `LineStrong` frame and a `Muted` bar.
  - A click, Enter or Space chooses the ending: its way lights up, the list shows it and the details open it. On the
    chosen one while its details stand: all three end. On the chosen one with other details open: its details again.
- **Your next step** and **Next decision**: two boxes side by side on `Rail` in a `Line` frame. The first names the
  active part on the way to the chosen ending, or without one to the first open ending; the second the next open decision
  and how many parts lie before it. A click shows that part or decision in the details and brings it into view.
  Nothing read: how to take the screenshot, and the first decision. No decision left: `None left on this way.` Reached:
  one box, `Finished`.
- **Decide now**: while an open fork's part is active one box takes the place of the two, on `Raised` with a `LineStrong`
  frame and a 4 DIP `Amber` bar, its head in `Amber`: the question; what each answer closes for good; and with an open
  ending chosen which answer it needs, `For {ending}: {answer}.` At Prapor's tasks it says that 72 hours are running and
  what being late costs.
- **The decision nobody announces**: once something is read, while Savior and another ending are open and neither trader
  quest is done, one line under the boxes says that Skier's quest closes Savior. A click shows that decision.

### The graph

A graph of decisions, not of parts, from the first part at the top to the endings at the foot. It scrolls down only.

- **Ways**: one column per ending shown, in the cards' order. A deciding fork gives each answer the width of the endings
  behind it; a fork that changes only the price gives both sides the same width and joins them again.
  With `aw` the viewport less 18 DIP at the left and 36 at the right, `n` endings shown and `t` the text factor, the graph
  is `min(aw, n × 380 × t)` wide, `min(aw, 560 × t)` for one, at the left edge. 14 DIP between columns. Boxes fill their
  column up to `420 × t` and stand at its middle.
- **Too narrow**: where a column would be narrower than `140 × max(1, 0.95 t)`, the sides stand under each other, each
  way 12 DIP in under its answer, without cross lines.
- **A decision**: a box as wide as its column allows: its mark, the question, and `Part {number} · {what it decides}`.
  *Decides the ending*: `Raised`, a `LineStrong` frame, second line in `Amber`, a filled `Amber` diamond whose line
  splits. *Changes only the price*: `Panel`, a `Line` frame, an outlined `Muted` diamond whose line comes together again.
  Both marks are our own drawings, 24 DIP. Its answers stand under it in the columns: the answer (semibold 13.5), what
  follows from it (`Muted`), and `Closes {endings} for good.` in `Ink` behind a short dash. A fork that no way splits at
  (Prapor's 72 hours, BTR Driver or Skier) is one box with its two answers inside, side by side from 360 DIP of width.
  With an ending chosen, the answer it needs has a 3 DIP `Amber` bar and `For {ending}`.
- **A stretch** (owner, 2026-12-22): the parts between two decisions as one box on `Panel`: chevron, title, then `{count}
  parts · {what it costs}`; `{done} of {all} done` once begun. A click, Enter or Space unfolds it where it stands, its
  parts in play order, each with type glyph (what the player goes out to do, not the hand-over that closes the part),
  title, `Part {number}` and its state word; parts for one answer of an open
  fork under a head that says which. Folded, it still shows its active part. A stretch of one part is that part's box.
- **An ending**: the last raid's part and the ending in one box on `Raised` at the foot, all at one height: the exit
  glyph, the name (17), its state, the reward in short. The free length of a way is one line.
- **Lines**: 2 DIP `LineStrong`, square, no slants, 12 DIP between boxes; at a split 9 DIP down, the cross line, 9 DIP
  down. No line crosses another or runs through a box.
- **The chosen way**: its frames and its lines (3 DIP) in `Amber`, but `Done so far` and the answers keep theirs; all
  else steps back, boxes to 72 % opacity and lines to 42 % (38 % across): off the way, main words keep at least 4.5:1
  and `Muted` ones about 3:1 *(QA, 2026-12-22)*. Back to full under the pointer and with keyboard focus. For a closed
  ending the way is `Muted` instead of `Amber`. **Choosing an ending, a decision or a part moves no box and no scroll**,
  except choosing a closed ending (below).
- **You are here**: the active part or decision has a 4 DIP `Amber` bar and §5's square. The first time the graph shows,
  and after a reading, it is brought into view, 12 % down.
- **What is done folds** into one box at the top, `Done so far`, `{count} parts`, with the decisions made and what each
  closed; `Show` lists every part in place, `Fold it` puts them back. A single done part doesn't fold. A fork behind the
  player whose answer isn't known stands before the box, in its place.
- **Closed endings leave the graph** (owner, 2026-12-22): only the answer taken stays, as `Done so far` or a one-line
  box. Choosing a closed ending above brings every way back while it is chosen, the answers given marked `Your choice`.
- **Parts of another chapter** on the way (Falling Skies, parts 13 and 14) say the chapter's name with their number.
  Choosing one keeps this graph, as for every drawn tile (§5).

### The list

- The chapter open in the list shows its parts under the stretches' titles, decisions between them, in play order. With
  an ending known as closed its own parts are left out. A search finds a part by its short title and a decision by its
  question too; a list narrowed by filters or a search keeps only what they find.
- **The way to an ending** is a complete answer (§6): title `The way to {ending}`; the count `{parts} parts to go,
  {decisions} decisions ahead` (while the armored case is open: the smaller number, and the larger `if you give the case
  to Prapor`; once that decision is behind the player with its answer not known, `{least} or {most} parts to go`). Then
  `{n} done · Show`, `Your next step`, `After that`, `The ending`. For a closed ending what closed it, and all its parts
  under `In order`. For a reached one `You reached this ending.`, what is done and the ending.
- It replaces another answer and another answer replaces it. `Clear answer`, `All` and Esc end it.
- `Show` there and `Show` in the graph's `Done so far` unfold each their own *(build ruling, 2026-12-22)*.

### The details

Endings and decisions are steps of the chapter in the pane (§15, *Steps inside the pane*): `← Back` and the breadcrumb
`{chapter} › {ending} › {decision}`. The chosen quest stays the chapter. A part clicked in the list or the graph is chosen
as any quest; one opened from a chip in the pane is a step. They are the details in Quests; Plan's pane shows a chapter
and its parts as before *(build ruling, 2026-12-22)*.

- **An ending** (owner, 2026-12-22): it says what it is and what it implies before what it pays. Head: `Story ·
  {chapter} · Ending`, name, how to get there, state. For a closed one what closed it. Then, each under its section head:
  1. `What happens`: two or three sentences.
  2. `What it means for you`: what is particular to this ending, then under `With every ending` what holds for all. A line
     that holds for one answer only (`on`) stands while that answer is given or still open; one with `modes` in its mode.
  3. `What you get`: money (`Amber`), EXP, the items; then in `Muted` what comes only from this ending.
  4. `Decisions on the way`: each with the answer this ending needs, or the one given.
  5. `For the way out`: what lets you into the last raid, what to do if it is lost, and when it can be started.
  6. The parts during or after the last raid, as chips, where there are any.
- **A decision**: head with its mark and state (`Still ahead`, `Decide now`, `Running now`, `Not known yet` or the
  answer given); what it decides, in a box; `Your two answers`, each with what follows, `Leads to` with every ending it
  leaves, its few words and state, and what it closes for good; notes; the part it is made in. A click on an ending
  there chooses it.
- **The chapter**: `Four ways to end it` before its parts: each ending's name, state, what it is, how to get there and
  the reward (money, EXP, the number of cases). For nothing else §7 changes.
- **A part**: its short title in place of `{chapter} · part {number}`, which stands under it; `Decision here` where one is
  made; after Objectives `On the way to` with the endings that need it. What is peculiar about a part (`note`) stands
  over its objectives: part 10 says that the game always ends it as failed.
- **Credit** at the end, once: `Endings and decisions from the Escape from Tarkov Wiki · {licence}`, beside `Wiki page ↗`.
- **Short part titles** *(spec ruling)* stand only in the details (its chips name a part by it, the number in `Muted`
  behind it), the chapter's list rows and this graph. Search,
  Plan, a raid, the short card, item cards and other chapters keep `{chapter} · part {number}`.

### Keyboard and screen reader

- Tab stops: `All`, the cards, the boxes under them, the line on Skier's quest, the graph's scroller, then every box in
  reading order: down each way, the left way before the right one. Enter and Space do what a click does. Page Up and Page
  Down scroll. A box that goes away hands the focus to the graph's scroller. The web the endings stand in place of takes
  no focus and isn't read out.
- **Esc** goes one step back in the details (§15). At an ending's details it ends the chosen way too, since one click
  brought both. With no step left and a way still lit it ends the way.
- Names: card `{ending}. {what it is}. {state}. {reward}.`, a toggle button that says pressed or not; the group `Show
  the way to`. Decision `{question} Part {number}. {what it decides}. {state}.`; answer `{answer}. {what follows}
  Closes {endings} for good.` with `Your choice.` or `Needed for {ending}.`; stretch `{title}. {count}. {cost}`,
  expanded or collapsed; part as §5's tile, with `On the way to {endings}.`; ending box `{ending}. {state}. {reward}.
  Last raid: {part}.` Marks and lines are decoration.
- A polite announcement when an ending is chosen: `The way to {ending}. {count}.` and when a reading closes
  one: `{ending} is closed for good.` Nothing announces scrolling.

### Motion

§12's rules and easings. Lighting a way: frames, lines and opacity 180 ms out. A stretch that unfolds or folds, a
reading that changes the graph, and a closed ending chosen or left: as *An answer comes, unfolds or goes*. With
Windows' animation effects off, and in snapshots, all of it is instant, bringing into view included.

### Missing data

- No `storyEndings` record for a chapter, or one without words or with words the app can't use: the chapter as today.
  The record's other facts go on serving the desk.
- A part in the chapter that the record doesn't name: under the last head of the list, never in the graph. The check run
  reports it (`Unplaced`).
- A stretch whose parts are all missing in the mode isn't drawn. An ending without rewards says nothing of them.
- A part the logs imply done (§19) counts as done in counts and folds; it closes no ending.

### What the corrections file adds

One object `words` in the chapter's `storyEndings` record, optional, format 1 as before; an older build ignores it:

| field | content | from |
| --- | --- | --- |
| `lang`, `licence` | `en`, `CC BY-NC-SA` | |
| `order` | the endings' order from left to right | |
| `every[]` | lines that hold for every ending | text |
| `endings[]` | `id`; `short` (what it is), `how`, `happens`, `means[]` (each with `modes` and `on` where it needs them), `wayOut`; `rewards`: `exp`, `money` (currency, amount per mode), `items[]` (id, count), `keepsakes[]`, `cases`, `summary` | each text, and the rewards |
| `wayOutHours` | when the last raid can be started | text |
| `forks[]` | `id` as in the record; `question`, `kind` (`ending` or `price`), `tag`, `anyTime` (it can come up at any time), `timed` (no answer but a time limit), `part` (where it stands, if not the record's `at`), `note`, `about`; `sides[]`: `id`, `word`, `text`, `done`, `closed`, `details[]`; `cost`: what each side costs each ending's way | fork |
| `stretches[]` | `id`, `title`, `parts[]` in play order (`continued`, `optional`, a `title` of its own), `costs[]` with the `modes` and answers (`on`, `undecided` for none yet) they hold for | stretch |
| `heads[]` | the heads over parts that hold for one answer (`on`) or come up only sometimes (`part`) | |
| `titles[]` | short title per part id, those of another chapter's parts on the way too; `first`, its title before the decision after which it goes on; `note`, what is peculiar about it | each title |

- Beside `words`, `kinds[]` (`part`, `kind`) says what the player goes out to do in a part whose objectives name something
  else first: part 10 looks for a card writer, part 17 collects evidence. It stands outside `words` because
  0.9.0-beta.1.1 refuses words with a field it doesn't know. Every other part's glyph follows from its objectives. The part
  has the same glyph in the lists, on its card and in Plan.
- `from` is a list of `{page, rev, anchor}`. Every page joins the record's `sources`, so the check run names a text whose
  page changed. A changed page is read again before its text ships.
- The review (`QuestRunStoryEndings.Problem`) refuses words that leave out an ending, a fork, a side or a part of the
  chapter, name an unknown id, put a part in two stretches (but where it goes on, or comes up only sometimes), or lack
  `from`. Part numbers are the app's, never the file's.
- How the forks and stretches nest follows from the record: `parts[].endings` and `on`, `forks[].sides[].endings`.

### What the mock-up fakes

All progress and its times; Plan, Desk, search, filters, wiki links,
notes and other chapters; the items' pictures. The wiki's pages, the parts, their order and the endings are real.

## 22. Texts of §21

New English texts for the player, under §13's rules (English only while German is paused). These are the app's own; the
texts about endings, decisions, stretches and parts come from the corrections file.

| where | text |
| --- | --- |
| above the graph | {chapter} · Show the way to · {chapter} · Not read yet · Show the way to · All |
| an ending's state | Open · Closed · Your ending · Reached · Not read yet |
| a card's reward | {money}, {count, plural, one {# case} other {# cases}} · Keepsakes only |
| next step | Your next step · Not read yet. Open {chapter} in the game's story screen and take a screenshot. · Part {number} · {state} · Finished · You escaped. Another ending needs a profile reset or Prestige. |
| next decision | First decision · Next decision · {count, plural, one {# part} other {# parts}} from here · {tag} · In {chapter}, part {number} · {tag} · None left on this way. |
| decide now | Decide now · it can't be undone · {answer}: closes {endings} for good. · For {ending}: {answer}. · This changes the price, not the ending. · 72 hours are running · Finish Prapor's tasks in time · Too late, and Prapor wants your Kappa container. Survivor stays open either way. |
| readings that disagree | Your screenshots and your log don't agree · The log shows {trader}'s quest {quest} done, which closes {ending}. The way you were on leads there alone, and the wiki doesn't say what is left, so no ending is left out. · Your screenshots don't agree · They show parts of different endings, so none is left out. A new screenshot of {chapter} settles it. |
| the trader quest | Want {ending}? {trader}'s quest {quest} closes it, and you can be offered it at any time. |
| graph | Done so far · {count, plural, one {# part} other {# parts}} · {least} or {most} parts · {done} of {all} done · {count} parts, done · Show · Everything done is shown · Fold it · {count} done · Show · Closes {endings} for good. · {endings, plural, one {# is} other {# are}} closed for good. (by name) · For {ending} · Your choice · Decide now · Running now · Part {number}, continued · Optional · From the wiki · A screenshot of {chapter} settles it. |
| list | The way to {ending} · {parts} parts to go, {decisions} decisions ahead · {parts} parts, {decisions} decisions · {least} parts, or {most} if you give the case to Prapor · {least} or {most} parts to go, {decisions} decisions ahead · Not known yet · no decisions left · You reached this ending. · {what closed it} This is what its way would be. · Your next step · After that · In order · The ending · Either way works · For {ending}: {answer} · In time, you keep your Kappa · In both cases |
| details, an ending | Story · {chapter} · Ending · What happens · What it means for you · With every ending · What you get · {count} EXP · Only from this ending: dogtag and achievement {ending}, armband and poster {band}, a hideout look and the menu background {menu}. · Only from this ending: {keepsakes}. · {ending} needs the other answer. · Do {quest}, not {other}. · {answer}: {cost} · Decisions on the way · For the way out · During the last raid · During and after the last raid · Closed {when}. Another ending needs a profile reset or Prestige. |
| details, a decision | Story · {chapter} · Decision · Decided in {chapter}, part {number} · Still ahead · Not known yet · Your two answers · How it can go · Leads to · In part · Your choice · Every ending that is open stays open. · Each answer closes at least one ending for good. This can't be undone. |
| details, the chapter | Four ways to end it · {parts} parts, {count, plural, one {# ending} other {# endings}} · You get out of Tarkov in all four. They differ in what you leave behind. · The ending is final. Another one needs a profile reset or Prestige. |
| details, a part | Decision here · On the way to · No ending needs it. · The game always ends this part as failed. That is how the story goes on. · You only get this part if you lost your access to Lightkeeper. |
| credit | Endings and decisions from the Escape from Tarkov Wiki · {licence} |
| screen reader | the names under *Keyboard and screen reader*, with these words |

## 23. Everything the wiki tells of a place

The wiki's page is the reference for where and how a quest's or story part's objective is done, so nothing it tells of
that may be missing here without a reason *(build ruling, 2026-12-22)*.

- **The wiki is the origin of truth** (owner, 2026-12-22): for where and how an objective is done, what the wiki
  doesn't have, Shturmap doesn't have. That the wiki says nothing is a reason that closes an entry; no other source is
  searched for it. Known coordinates (tarkov.dev's, the game's own boxes) only pin on the map a place the wiki names.
  Where they contradict it, the wiki's place counts, and the run's summary names the spots left out.
- **The accounting** *(build ruling, 2026-12-22)*: `shturmap-cli quest-run wiki-left-out` goes through the wiki page of
  every current quest of both modes and of every story chapter. Each section with words, each bullet naming a place,
  each picture, each needed key and each row of an item table is used or left out for a reason. From the other side,
  each objective done at a place, or with something to find, has a brief, a picture or a spot, or a reason. What has
  neither is OPEN, is printed, and fails the check (docs/UPDATES.md, step 1).
- **The reasons are a closed list** (`WikiLeftOut`): `rewards`, `trivia`, `dialogue`, `build` (a weapon's parts, gear no objective asks for),
  `links` (a list of links, told in the chapters linked), `icon`, `licence` (§10: not free to show), `condition` (who gets the
  quest), `objective` (says what the objective already says), `repeats`, `pictured` (told by its picture), `outside`
  (done in a menu, nothing to know), `source` (where an item is bought), `mode`, `old` (not in the game now) and
  `nothing`. For an objective: `anywhere`, `trader`, `wiki` (the page doesn't say) and `other`. A rule gives most of
  them; one that takes judgement stands in the corrections file under `wikiRead` with the page, its revision and the section's fingerprint,
  so a changed section is open again. A craft, a level or a quest that gets an objective done is a way to do it, never
  `outside`.
- **Against the page as readers see it**: the accounting reads the page's source, so a form it doesn't know goes unseen.
  Its pictures and sections are compared with the rendered page as well (docs/UPDATES.md, step 1).
- **Keys per objective**: the keys an objective needs are the ones its page's text and tables tie to it. Where
  tarkov.dev has others, the file's section `objectiveKeys` corrects them. It is a section of its own because
  0.9.0-beta.1 refuses the whole file for a kind of fact it doesn't know.
- **Installed apps read the file from `main`**: a new kind of record goes into a new section, never among those an
  installed version reads, and the last release's own tests run against the new file before it is pushed.

**In the app** *(build rulings, 2026-12-22)*:

- *Several places*: the brief names each with its map. An objective's pictures stand in groups by map and place, in the
  page's order; over each group its place (`{map} · {place}`, or the one of them that tells the groups apart). An
  objective with one place has no such line.
- *In a raid* the raid's map comes first, in the brief and among the pictures; the variants of a map (Factory by
  night, Ground Zero from level 21) count as that map.
- *Other maps folded in a raid* *(build ruling, 2026-12-22)*: the brief's lines that name only other maps stand behind
  one row at its end, `Other maps`, and so do an objective's pictures of other maps, under its own of this one. The row
  works as `Done objectives` (§8): closed at first, a click or Enter opens it, and it stays as set while the quest shows.
  A line or picture without a map is general and never folded; a line that goes on about the map before it carries that
  map, and one naming what to carry in for a later map of the same raid carries the maps it is taken along on too.
  Where the brief has no line of this map, or the objective no picture of it, nothing is folded. The brief's source marks count on through the fold, and the pictures' credit names
  only those that show. Out of a raid there is no fold.
- *Keys in a raid* *(build ruling, 2026-12-22)*: of keys any of which will do, an objective's line and `Keep for this
  quest` name those of this map first and count only them (`{key} or {n} others`), then, quieter, those that would do on
  other maps. In `Keep for this quest` a key needed on other maps only stands last. A key is of the map whose locks it opens, by
  tarkov.dev's lock list; one that no lock there names may be needed here and stays with this map's. Out of a raid keys
  read as the quest lists them.
- *The large view* (§16) says under the caption where the picture was taken; where the page doesn't say, the objective's maps.
- *Spots*: a place gets a spot on the map only from a known coordinate: the objective's own box in the game, the lock
  of the key it needs, or another objective's one known place that the same picture shows, at most 15 m apart. Only on
  maps the wiki names for it. None is ever estimated from a text or a picture.
- *An objective without a map* takes it from its pictures where they all show one map.
