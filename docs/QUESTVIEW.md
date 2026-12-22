# Shturmap quest view

The quest view approved on 2026-12-12 (owner, 2026-12-12, from the quest view mock-up (v8) kept by the owner, with
raid layout A), after eight rounds of a clickable mock-up from 2026-12-11. It answers what a quest needs, what it
leads to and what is left on the way to an unlock, Kappa or Lightkeeper, and in a raid it shows the quest at hand
beside the map. This document binds for the quest view until each part is built; as a part lands, its text moves into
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

**Built in a raid, layout A, with the briefs and pictures** *(build ruling, 2026-12-18)*: §8's raid layout on the
choice of `RaidDetails` (the rail 440 DIP, the head, NEXT and EXIT, the mode band, the quest strip wrapping into rows, the
quest, Nearest and Pinned, Quest details on the map and the raid card's books, focus, the open, close and quest-change
motions of §12 and the texts of §13), and §9's briefs and §10's pictures in the details out of a raid and in the raid's
rail, with the larger view, the credits and the offline lines; the strip's tabs travelling and the shadow on long moves
(§12); the details' sources line and Sources differ (§7); a pin keeping its last details when the catalogue drops its
quest (§8). The rulings this made stand under *As built* in §7, §8 and §10.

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

**Quest details everywhere** (owner, 2026-12-19, from the quest details mock-up v2, after two rounds that day): one
quest-details element in three sizes, the preview card on hover, a pane at the right of Plan and Quests that a click on
a quest pins, and the raid's rail; Quests' middle only where it adds something (no single-tile web); a quest's pictures all at once in the
middle; optional global hotkeys. §15 to §17 bind, and where they and §§1–12 differ they win; each replaced place is
marked **Replaced by §15** (or §16, §17). **Search with suggestions and story progress from screenshots** (owner,
2026-12-19, specified without a mock-up): §18 and §19. Their texts are in §20.

**Built: one quest's details everywhere, slice A** *(build ruling, 2026-12-19)*: §15's pane in Plan and Quests with its
band, Unpin, splitter and `details.width`, the stacked form below 1100 DIP, click to pin, unpin and replace, the steps
with their breadcrumb, ← Back, Alt+Left and Esc, one pin for Plan and Quests, Quests' middle (the line with nothing
pinned, the web around a linked quest, the widened details), ticks and notes in the pane, `In the quest web →` in Plan's
pane, preview cards on Quests' rows, the pinned row's `Pinned`. Rulings made in building: Plan's rail rows take no
keyboard focus today, so there a click pins (Enter and Space pin on Quests' rows and tiles); a click on any tile, the
web's included, pins or unpins as the goal graph's do; Left on the splitter widens the pane (the splitter moves left),
Right narrows it; an item opened as a step shows its item card in the pane; a question asked in Plan's pane opens Quests
with its answer; in Plan's stacked form the map keeps the room its buttons and floors take, the pane giving way. The preview card
with the element's content followed in slice B.

**Built: the preview card's content and pictures in the middle, slice B** *(build ruling, 2026-12-19)*: §15's preview
card with the details' content in their order (the questions out of a raid, the raid brief, NEEDS, OBJECTIVES with the
pictures' thumbnails, BRING, UNLOCKS, where this comes from, the links, NOTES), and §16 whole but its hotkey (slice C).
§10's larger view in the details' place and in the raid's rail is gone. Rulings made in building: on a card the
thumbnails stand two to a row under the objective's whole row at the raid's small size (64 DIP high), each with its
caption and credit; NEEDS shows the details' chips, and pointing at one opens its card beside the card, as the card's
other quests do; UNLOCKS keeps the card's rows (at most five, then the count of the rest) and adds the trader unlocks
and `No further quests.`; a story chapter's parts stay the pane's. Opening shows all pictures, the thumbnail clicked
being One large's start; a thumbnail of a step's quest in the pane opens that quest's pictures, the pin unchanged. The
line under a caption is the objective's maps as its row says them, none where its text names the map. While pictures
cover the map its keys (F, zoom, 0, Page Up and Page Down) do nothing and its buttons and foot stand hidden under them;
cues, notices and the screenshot taps' plate stay over them. In a raid they also close when the rail's details close;
the compact rail (below 1100 DIP) has no landmarks (§8), so there they open from a card's thumbnail. In One large the
focus stays on the step button pressed while it can still be pressed.

**Built: optional global hotkeys, slice C** *(build ruling, 2026-12-19)*: §17 whole: `RegisterHotKey` in
`src/Shturmap.App/GlobalHotkeys.cs` through a subclass of the main window, the Settings section, the warnings, the
refusal's line and start notice, the key hints, help, the diagnostics and the README's sentences. Rulings made in
building: a combination is kept in shturmap.db and named as the game writes and names keys (`LeftControl+LeftAlt+K`,
shown `Ctrl+Alt+K`, Page Up as `PageUp`), and `{combination}` names the clashing binding so; the clash warning shows only
while the hotkeys are on (the README reads the game's bindings then), the layout's character always; a refused
combination has no key hint; with several refused at a start, the notice names the first and Settings each; while a box
records nothing is registered, a combination without Ctrl or Alt leaves it waiting, Esc or the focus leaving cancels;
out of a raid Pin pins the quest of the last open quest card, or unpins where that is the pinned quest; an action run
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
- **In a raid**, information only, never the web (owner, 2026-12-12): the rail keeps the raid card's head, NEXT and
  EXIT, and becomes the details of the quest nearest to the player, so the brief, the open objectives with distance
  and direction, gear and landmark pictures stand beside a map that keeps all the remaining width. Nothing in it needs
  a click (principle 1); a pin is optional.
- **Quest states come from the logs alone** (principle 7). A quest whose state the logs cannot carry says so and gets
  no guessed state (§3, *Honest states*). A quest the logs have never shown is `Not seen yet` (owner, 2026-12-18): the
  logs never prove that a quest was not started. The view never sets a tick by itself; the player ticks on the quest
  details element in any size, as on today's card (DESIGN.md "Quest cards", *Ticks*; **Replaced by §15**, *Ticks and
  notes*). Story chapters take their state from the player's screenshots of the game's story screen (§19). An ordinary quest with no observation is not
  evidence of availability or a lock: a quest begun before the oldest log is unknown (DESIGN.md §8, *Quest progress*).
  Completion inferred from a later quest remains identified as inferred, rather than a dated log event (§7).

## 2. Entry points

- **QUESTS beside PLAN | DESK** at the rail's head: three words, `PLAN | DESK | QUESTS`, one frame (owner,
  2026-12-11; approved 2026-12-12). Use today's switch: a `LineStrong` frame and dividers, 36 DIP high,
  title-style words; the chosen third on `Raised`, its word and 3 DIP left bar in `Amber`, the others on `Rail`
  with `Muted` words and `Raised` under the pointer (DESIGN.md, "The stash desk", *The switch*).
  The chosen state changes at once, without a travelling bar *(spec ruling, 2026-12-18)*.
  **Departs from DESIGN.md**, §4 principle 3 (two words, two views out of a raid).
- **A quest card's link**: `In the quest web →` after `Wiki page ↗` at the card's foot opens the view with that quest
  chosen (out of a raid). **Departs from DESIGN.md**, "Quest cards" (a link to the wiki page, nothing else).
- **In a raid**: a book button on each quest's head in the raid card pins that quest's details (§8); a click on the
  quest's name holds its quest card, as DESIGN.md "Quest cards" has it *(build ruling)*; the `Quest details` button at the map's top right (16 DIP from the top, 164 DIP
  from the right, clear of the map buttons) reopens closed details. Nothing in the raid needs them.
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
  change starts with the empty filters/search already specified, no answer, scroll at the start, and no quest pinned
  (**Replaced by §15**, *One pin for Plan and Quests*, in place of the first quest in catalogue order); with no catalogue yet, leave web and details empty until it arrives. Reconcile retained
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
  circle. Choosing a chip selects Story and that chapter with its parts; choosing it again clears the chapter.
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
- **Choosing**: a click, Enter or Space on a row chooses the quest: the details follow. **Replaced by §15**: the click
  pins the quest into the pane and on the pinned quest unpins it, and the list's rows open the preview card on hover.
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
  for Story and the quest book, `Location` U+E81D for Nearest, `Pin` U+E718 for the pinned mark/Pin action,
  `Unpin` U+E77A for Unpin, and `Warning` U+E7BA for a failed picture. These glyphs take the surrounding text's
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
  comes by itself. Typing never pins or chooses a quest: the pin changes only on a click, or on Enter or a click on a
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

The web stands beside §15's pinned pane, or above it in the stacked form. Its viewport is the room left after the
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
- **Choosing**: click, Enter or Space pins a tile's quest. On the already pinned tile it does nothing, including
  leaving pane steps and keyboard focus alone. `Unpin` and a second click on the pinned list row still unpin (§15);
  then the middle follows §15 and this web goes away.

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
  Clicking its already pinned tile does nothing. `First steps` scrolls to the top; `Go to goal →` brings the goal's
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

## 7. The details (out of a raid)

The chosen quest, in the details column, padding 12 × 16, scrolling inside. In order (**Replaced by §15** for where it
stands, the pinned pane, the order with Notes last and the steps a chip opens in the pane):

1. **Head** (owner, 2026-12-20): above the name, an `EyebrowText` line, `STORY · {chapter}` for a chapter or
   part, or `{TRADER} · TRADER QUEST` for a trader quest. The chapter label uses the chapter's name; the part's
   title stays as supplied by §19. The book glyph accompanies story heads, the trader portrait trader heads, in
   the pane, preview and raid rail, including its compact form. The portrait is 40 DIP in the pane and raid rail.
   Under the eyebrow, type glyph and name (Bahnschrift
   semi-condensed semibold 17, `TitleText`), `{trader} · from level {n} · loyalty {n}`, then ` · needed for Kappa`
   and ` · needed for Lightkeeper` where they hold; the state line in the quest card's state style: `Active · from
   the game log, {date}`, `Done · from the game log, {date}`, `Could start · start it at {trader}`, `Not seen yet ·
   needs {quest}, {quest}` (the unmet ones) or `Not seen yet · needs level {n}` (owner, 2026-12-18), or the honest
   words. Under the head, `What do I still need?` and `What does it open?` (§6). For a story chapter
   `Story` stands for the trader; a step's too, its trader id left out as in the list *(build ruling, 2026-12-19)*. State provenance remains the quest card's: log completion has its observed day;
   implied completion says `Done · because {quest} needs it` (today's `QuestStateImplied`), with no invented log
   source or date. A failed quest keeps `Failed · from the game log, {date}` (today's `QuestLost` and source text).
   These provenance rules also hold for a pinned quest in a raid.
   Required player level and trader loyalty are separate facts: omit level when absent or one, as on today's card.
   Show required loyalty only when an explicit quest requirement supplies it; sale/barter loyalty is never a quest
   requirement. Today's task data supplies none, so omit that fact and its separator, rather than show zero, `?`
   or a guessed blocker. When explicit blockers exist, list unmet quest conditions in their supplied order, then
   player level, then quest loyalty, using whole localized requirement entries. This formats requirements without
   deriving an unobserved quest's state *(build ruling)*.
2. **The raid brief** where the quest has one (§9): directly under the head, always.
3. **Needs**: while the chosen quest stands as a row in the shown answer, only `Its needs and gates are in the answer
   list.` (`NoteText`): gates stand once (owner, 2026-12-18). Otherwise a chip per needed quest (type glyph, name,
   state mark; 26 DIP high, `Raised`, a 1 DIP `LineStrong` frame; on the longest remaining chain an `Amber` frame;
   done `Muted`), or `Nothing: the first of its line.`; then `Level
   {n} · {trader} loyalty {n}` (`Muted`). A chip chooses its quest.
4. **Objectives**: each with its type glyph, its text, and under it where (`{map} · {place}`) or `Done · ticked by you,
   {date}`; the pictures of its place (§10). A fact the sources disagree on carries the quest card's mark and line
   (DESIGN.md, "Quest cards", *Sources differ*; owner, 2026-12-18): the same words, style and place, `Sources differ ·
   The wiki says 8` in framed status words and `Wiki 8 · tarkov.dev 6 · showing the wiki's` in `Muted` under it. Here, as
   in the raid card, the line is always shown and the mark has no chevron. The mark closes the block of its fact, as
   on the card; a prerequisite's closes Needs, where the details name prerequisites.
5. **Bring**: today's BRING rows for the quest (DESIGN.md, "Quest cards").
6. **Unlocks**: a chip per quest it opens, or `No further quests.`; a row per trader unlock: the item's cell, its name,
   `for sale at {trader}, loyalty {n}` or `barter at {trader}, loyalty {n}`.
7. **Links** (owner, 2026-12-20): `Wiki page ↗`. The generic source heading and paragraph are absent in every
   size of the details. Objective-level `Sources differ` marks and lines retain their existing placement and words.

Objective rows keep the quest card's item cells and item hover/held cards, paired handover marks, optional markers,
and the explanation of multiple possible places (DESIGN.md, "Quest cards"). Pair handovers by the existing ids/count/
found-in-raid rule before displaying rows; a folded handover does not become an extra objective. Full objective
text is used here and in the raid details, rather than the rail's synopsis. Unlock quest chips choose their quest
just as Needs chips do. These details display ticks; the original card remains their editor (§1).

*(Build ruling, 2026-12-18)*: out of a raid, before the corrections file, the details end with `Wiki page ↗` alone,
without `Where this comes from` and its words, which name sources and pictures not yet shown. A need the data cannot
resolve is a chip named by its id that chooses nothing. The quests it opens are all listed, by level, then catalogue
order (the quest card lists five). A need accepting other states than completion reads `{quest}: Started or
Completed`.

A larger picture (§10) takes the details' place while open (**Replaced by §16**: pictures open in the middle). Choosing a different quest starts its details at the top,
with Done objectives folded in a raid; an enlarged picture of the previous quest closes on that change.
If the focused picture/control disappears in that change, focus the stable details scroller; otherwise retain
focus. Explicit picture closing returns focus to its thumbnail when it still exists, otherwise that scroller.
Automatic changes never take focus from another pane. Narrator gets a polite `Quest details: {quest}` announcement
on a quest handoff, not on every distance update *(build ruling)*.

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
don't show stands after the objectives. In a raid only the objectives' marks show, across the row under the distance.

**Build order** *(build ruling)*: implement the view over the app's existing task, offer and progress data first.
The corrections-dependent content in §11 ships only with that deliverable and its runtime contract; do not create
a second file, endpoint or guessed wire schema for this view. That deliverable must define the version, address,
mode/language scope, refresh/validation and merge contract before its dependent content is built. No corrections
file means the base view still works, with those sections absent. Once supported, only an accepted snapshot for
the current mode/language may replace those facts; an absent, incompatible or invalid response cannot erase the
last accepted facts or change log state. Continue with the last accepted snapshot while refreshing; without one,
keep the base-data view. §11's source order and prerequisites remain unchanged.

## 8. In a raid: layout A

**The rail becomes the details** (owner, 2026-12-12, layout A of four compared). **Departs from DESIGN.md**, "Screen
anatomy", *Rail* (384 DIP) and *Raid* (the raid card's lists in the rail throughout the raid).

- **Story parts** (owner, 2026-12-20): an active part joins Nearest, NEXT, the strip and the same details as an active
  quest. Screenshot evidence retains its age and possible staleness in the state line. A map mark needs a supplied
  place with coordinates; an objective without one offers no distance and cannot become Nearest.

- **The rail is 440 DIP in a raid**, open or closed, at every window size; the map takes all the remaining width and
  keeps it whether the details are open or closed, so opening never reframes it. Measured in the mock-up:

  | window | map, details open or closed |
  | --- | --- |
  | 1600 × 900 | 1160 × 828 |
  | 1920 × 1080 | 1480 × 1008 |
  | 900 × 560 | 460 × 488 |

- **While open**, from the top, outside what scrolls: the raid card's head (map name and side at its left, the clock
  at its right: minutes in Bahnschrift semi-condensed semibold 44, tabular, `Ink`, `Red` in the last ten
  minutes, `Min left` beside them; no `Min in` and no rule while the details are open); NEXT and EXIT as today's glance
  pair (measured label column, rows 6 DIP above and below, distances 22), without `All {n} ↓`; then a 1 DIP `LineStrong`
  rule and the details: the mode band, the quest strip and the quest. The MAP list, THIS RAID, the summary, the bosses
  and the lists (PICKED, OPERATIONAL, COMPLETE, PROGRESS, BRING, ANY MAP, the ways out under `All {n} ↓`) give way
  while the details are open; the map still draws every way out. Padding 8 DIP above, 14 either side.
  Measure the label column in the current language/text size: the longest NEXT/EXIT label plus 10 DIP, minimum
  48 DIP, as for the existing glance. If label and figures would leave the name less than eight of its own ems,
  put the label above the name, keeping figures at the right. Names and direction parts wrap; rows grow. The
  compact pair still starts side by side, with the same rule inside each column. The general fixed-region overflow
  fallback applies if navigation, band and strip exhaust the height; no further content is silently omitted
  *(build ruling)*.
- **While closed**: the ordinary raid card in the 440 DIP rail, its lists and their quest names and book buttons
  back, and `Quest details` on the map.
- **The mode band** (36 DIP high, padding 4 × 12, `Rail`, a 1 DIP `Line` rule under it): the mode at the left, a
  15 DIP mark and its word in the status word's style: the proximity mark and `Nearest` (tooltip `Changes only when
  another objective is at least 15 m and 15% nearer; handovers excluded`); at the right `Pin` (tooltip `Open this
  quest in the pane at the right until unpinned or raid end`), then `Close details`. The rail always shows Nearest
  (owner, 2026-12-20): a pin never changes it, and the rail has no Unpin, the pane's `Unpin` closing the pin. No mode
  colour.
- **The quest strip** (`Rail`, a 1 DIP `Line` rule under it, padding 0 × 12, tabs 10 DIP apart sharing the width;
  when they don't fit, a second row and more, never scrolling sideways; owner, 2026-12-18):
  every picked quest not yet complete, also one with no map objective left; the shown quest first if it isn't picked;
  `After` (the next other quest in NEXT's picked-first order) if it isn't picked. After orders open placed objectives
  by distance among picks first, then by distance among the rest, takes distinct quests and skips the shown quest;
  it uses no Nearest hysteresis and predicts no route.
  Deduplicate by quest id; After excludes every objective of the shown quest. Order: shown, after, then the picks
  in pick order. One tab's label uses the first applicable of Pinned, Shown, After, Picked. Each tab: a 3 × 22 DIP
  bar in its pick colour (`Amber` for an unpicked quest), its name (12, wrapping to two lines), and under it
  a small label (9 semibold): `Pinned` with the pin mark,
  `Shown`, `After` or `Picked`. The shown tab: `Ink` words and a 3 DIP `Ink` line along its foot; the others `Muted`.
  Padding 6 above and below. Tooltip `Pin {quest} until unpinned or raid end`; accessible name of the strip `Raid
  quests; choose a quest to pin it`. A click, Enter or Space pins.
- **The quest** (padding 10 × 14, scrolling inside only past what fits, below):
  1. head: portrait, glyph and name (Bahnschrift semi-condensed semibold 17, `TitleText`), `{trader} · Active · from the game log`
     (`Done` once the log says so);
  2. the raid brief (§9), under the head;
  3. `Open objectives`, with the position's age at the head's right (`Fix {age} ago`, `Muted`): each open objective
     with glyph, text, `{map} · {place}`, and at the right the distance (Bahnschrift semi-condensed semibold 22,
     tabular, `Amber`) over its direction (11) as the quest card gives them in a raid (direction relative to
     the facing for 45 s after a fix, then map directions; height where known; principle 8). An objective with no
     place on this map (a handover, a trader's) is `Muted` with `After raid` where the distance stands. Rows 6 × 10.
  4. `Bring`: the raid's own BRING rows for the quest, without the planning prices, or `No special gear needed.`;
  5. `Landmarks`: the pictures of the open objectives' places, one set per place (two objectives at one place show it
     once), as 64 DIP high thumbnails two to a row, each with its caption (11) and credit (9.5);
  6. `Done objectives · {n}`, folded (a 28 DIP summary row); unfolded, each done objective with its done line.
  Groups 8 DIP apart; the brief 10 DIP above and below.
- **No map objective left**, across the raid: `No map objectives left` over `Your map and the way out
  stay in view.` replaces the quest content scroller, not the mode band, strip or map. A pinned quest's details stay
  in the pane even with no remaining map work. A log-completed pinned quest says `Done`, has no open objectives and
  folds all its objectives under Done objectives; cleared ticks are not reported as fresh player ticks. Omit the
  Done objectives group when its count is zero.
  Omit Open objectives when it is empty, including for a pinned completed quest. With neither a pin nor a shown
  quest, Pin is disabled; it cannot pin a stale planning selection. Valid strip tabs remain available to pin their
  own quest even when Nearest has no candidate; an empty strip contributes no tabs. A tab is never narrower than
  its longest word allows; tabs that don't fit wrap to the next row in the strip's order, each row's tabs sharing
  its width *(build ruling, 2026-12-18)*.

**Which quest: Nearest and Pinned** (owner, 2026-12-12):

- **Nearest is the default.** The details show the quest of the nearest open objective with a place on this raid's
  map, across all the raid's active regular quests, picked or not, including optional objectives with a place.
  Operational tasks and unobserved, completed or failed quests are not candidates; an any-map objective with no
  fixed place is not a candidate. Use the existing raid-map objective set, including shared map variants, rather
  than objectives of a different map being browsed. A Scav has no PMC quest candidates and does not auto-open
  these details; an unknown side uses the PMC view as today (DESIGN.md, "Raid").
  Distance is the unrounded horizontal X/Z straight-line distance from the raid-map fix to the nearest supplied
  possible place. Zones use their supplied position, not the boundary; height is separate, as in today's
  `GameSession`/`MapContentBuilder`. Changing the nearest possible place of the same objective changes its readouts,
  not its identity for the margin. A fix from another map is not used.
  Handovers and other objectives without a place never count. NEXT keeps its own rule (the nearest among the picks,
  DESIGN.md "Picks"), so the two can name different quests; the strip's `After` is NEXT's order.
- **The 15 m and 15 % rule**: the shown objective stays until another is closer by at least 15 m **and** 15 %, that is
  by `max(15 m, 0.15 × the shown objective's distance)` or more. An exact tie keeps the shown one. With none shown yet
  (the raid's first choice), a tie goes to the raid card's quest order, then the quest's objective order. When the
  shown objective leaves the candidate set (ticked, completed, failed or no longer placed on this map), the nearest
  remaining one is taken at once, without the margin. Another objective of the same quest updates the contents
  without changing the quest.
- **When it is decided again**: at a new position, a tick, and a quest starting, completing or failing in the log;
  never on a timer, and nothing rotates (principle 2).
  An accepted change of task/corrections data or of the raid map also reevaluates candidates immediately. Invalidate
  a removed or relocated incumbent before applying the margin; if it is no longer a valid candidate, choose afresh
  without the margin. A pin keeps its last accepted quest details if the catalogue removes its id; only still-valid
  map objectives receive live readouts. Its lifetime remains Unpin or raid end. Reject late data from another
  mode/language or map lifetime *(build ruling)*.
- **Pinned** (owner, 2026-12-20): a quest's book in the raid card, a strip tab or `Pin` pins that quest into the
  right-hand pane, the one Plan uses for a pinned quest (§15: resizable splitter, slide-in, `Unpin`, the same
  sections). The rail stays as it is (head, NEXT, EXIT, Nearest's details, the strip, Landmarks). With nothing pinned
  there is no pane in a raid and the map keeps its width. A pin replaces the quest in the pane; `Unpin` in the pane
  closes it. The pane's objective rows show no distance or direction (the live readouts are the rail's).
  Positions, ticks and the log leave the quest shown, also when it completes. **A pin lasts until Unpin or the raid's
  end**, whichever comes first; every raid starts with none. `Close details` closes the rail only; the pane stays.
- **Opening and closing**: the details open by themselves as soon as the raid has a map objective (at the raid's start,
  or later when one appears). `Close details` or Esc (with no card, flyout or picture open) closes them,
  and they stay closed through every later event of that raid; a pin and its pane are kept. `Quest details` reopens them
  on the nearest quest; a quest's book in the restored lists pins that quest into the pane. The next raid
  opens them by itself again. A cancelled loading returns to Plan at once, as today's automatic return from Raid
  (DESIGN.md §4 principle 3) *(spec ruling, 2026-12-18)*.
- **Nothing needs input**: the details change by themselves; pin, unpin and close are optional (principle 1).

**Transit** *(build ruling)*: a map transit without a raid-end event keeps the pin (and its pane) and manual-close flag: their
lifetime is the continuing raid, not the map. Rebuild map candidates and reset the Nearest incumbent for the new
map. Loading clears the old fix even on a return to the same map; no previous raid/map fix supplies distances,
directions or Fix age. A pinned quest with no work on the new map remains shown, subject to the objective-content
choice still pending. A real raid end or cancelled loading clears this raid lifetime; the next raid starts afresh.
Before a first valid fix, automatic selection/opening remains a product decision rather than fabricated distance.

**Focus in a raid** *(build ruling)*: explicit opening focuses the stable details scroller; automatic opening does
not move keyboard focus. Tab follows the displayed navigation controls, mode actions, strip tabs and details
controls. Tabs expose Invoke to pin, with Shown/Pinned/Picked/After as item status; Pin/Unpin exposes its current
action and disabled state. Explicit closing returns focus to Quest details on the map. If an automatic handoff
removes focus inside details or a larger picture, recover to the details scroller as in §7; no focus change elsewhere.

**What fits without scrolling**, measured in the mock-up with 100 % text, the default contents and done objectives
folded, every raid quest of the sample (five) fitting its space exactly (content height = visible height):

| window | details' height | what shows |
| --- | --- | --- |
| 1600 × 900 | 571 | everything above: the whole brief, every open objective, Bring with its explanations, both landmark thumbnails with captions and credits, the done count |
| 1920 × 1080 | 751 | the same, with room to spare |
| 900 × 560 | 295 | the clock, NEXT, EXIT, the mode band and strip, the brief's first line and its credit, every open objective with distance and direction, Bring's names and quantities, the done count |

**What gives way below 1100 DIP of width** (900 × 560), so navigation and the current instructions stay whole and the
type keeps its size: the brief's later lines (each kept line keeps its source marker; the credit line stays, as
its licence requires attribution wherever the text is shown *(build ruling)*); the
landmark pictures and their credits; the portrait; the trader / log line under the name; each objective's `{map} ·
{place}` line (the brief names the place); `Bring`'s heading and explanations (names, cells and quantities stay);
NEXT's and EXIT's sublines. NEXT and EXIT stand side by side in two columns (figures 22, NEXT's objective 12); the
map name 17. Spacing tightens: summary padding 5 × 12, details 6 × 12, groups 4 apart, objective rows 4 × 8, the
brief 6 DIP above and below with 4 × 8 padding. These omissions depend on window width, not height; a short
wide window retains the wide form and uses its details scroller. A quest without a brief has no replacement brief
slot or substitute place line in the compact form. No page or picture ever rotates by itself; larger text, unfolded done
objectives or a larger picture scroll inside the details.

**As built, the raid** *(build ruling, 2026-12-18)*: where §8, §12 and §13 are silent:
- *The head while open*: the map's name and side at its left, the clock at its right, on a plain `Panel` band without the
  card's frame, as the visual contract draws it; the RAID heading, the hint, the MAP list and the trader strip give way
  with the lists. Section heads and the mode word stay in capitals, as §8 and DESIGN.md's type roles decide. The lists stay under the details while they slide in and are hidden
  once they stand; a closing shows them before the details slide out.
- *Where*: the data names an objective's maps, not a place's name, so the line under an objective is the quest card's
  (its maps, or nothing where its text names them). Without a place on this map an objective says `After raid` for a
  trader's hand-over, `Anywhere` for one of this map or of any map, and another map's name otherwise (§11, 2026-12-13).
  Placed objectives come first, nearest first, then the others in the card's order.
- *Bring*: the quest card's rows for the quest without their sources' prices; the compact form keeps cells and names.
- *Fix {age} ago* follows the status bar's age as it ticks; a new position changes the readouts at once, without motion.
- *Done objectives* unfold and fold with a click on their row, kept while the quest stays shown.
- *The strip* names each quest by the data's name; a tab's least width is its longest word, so a long name wraps within
  its tab and tabs wrap into rows.
- *A pin's last details*: where the catalogue drops the pinned quest, its last details stay, without distances, until
  Unpin or the raid's end.
- *The quest changing*: the new contents rise from 6 DIP below over 220 ms (in-out) while the old fade over them in 132 ms
  (out); with effects off and in a still both stand at once.

## 9. The raid brief

- **What**: two or three short lines per quest, where exactly, what to bring and the catch, written per quest by a
  model in the developer check from the quest's wiki page, never by the player app (owner, 2026-12-12). Each line
  keeps the wiki section it came from. A quest without one shows no slot, no gap and no message.
- **Where**: under the quest's head, in the planning details and in a raid (owner, 2026-12-12; approved from the
  mock-up's defaults).
- **Look**: on `Panel`, a 3 DIP `LineStrong` bar at its left *(spec ruling)*, padding 8 × 10; head `Raid brief` in
  the section head's style; lines in body type 13, line height 1.4; the credit under them, `From the wiki ·
  {licence}` (CC BY-NC-SA for the wiki's text) in the note style.
- **A source mark per line** (owner, 2026-12-12; approved from the mock-up): after each line `[{n}]` in
  `Amber`, 11, underlined under the pointer, at least 26 × 26 DIP to hit (22 × 20 in a raid); tooltip `Wiki: {section}`;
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

- **Shown to players** (owner, 2026-12-11): under each objective with a place, the wiki's pictures of that place, in
  the planning details two to a row at 16 : 9, 8 DIP apart, each in a 1 DIP `LineStrong` frame with square corners on
  `Raised`; under each its caption (11.5, `Ink`) and `Picture: {uploader}, Escape from Tarkov Wiki · {licence}` (without
  ` · {licence}` where the record carries none), a link to the file's page (note style; owner, 2026-12-18, in place
  of `Picture: {author} · {licence} · from the wiki`: the wiki
  names no author, so the credit names the file's uploader, from its imageinfo). A picture whose file page marks it
  fair use, or carries another marker of a non-free or unknown licence, is left out; pictures are fetched only at
  runtime, never shipped. In a raid as §8 says.
- **A larger view** (**Replaced by §16**: all of a quest's pictures open in the middle): a click or Enter on a picture (tooltip `Show larger (Enter)`) shows it in the details' place: head
  `{quest} · picture {k} of {n}` (`k` and `n` within that objective/place's picture set, not the whole quest) with
  `Close` (which takes the focus), the picture at 16 : 9 across the width, its
  caption and credit with `Open on the wiki ↗`, and `{objective} · {map} · {place}`. Esc, `Close` or a click outside
  closes it and returns the focus to the picture. Accessible name `Picture: {caption}`. This is a width-fitted
  larger view with no zoom control. A place with no pictures contributes no picture slot or empty frame.
  Within a supplied objective/place picture set, keep its supplied order.
  Picture associations are reviewed data in the corrections deliverable: quest id, objective id and supplied
  place id distinguish the sets, including multiple possible places. Do not assign a page's pictures to a place by
  their incidental page order or by whichever possible point is nearest. Require a verified file-page link, image
  reference, uploader and licence before displaying a set entry; omit entries without them, without manufacturing
  credits. For a missing caption use the supplied file title without `File:`, as in the review window. `Open on
  the wiki` targets that file's page; the quest's Wiki page still targets its quest page. External links use the
  existing wiki-link validation. The corrections delivery contract supplies these records; this does not settle
  §11's picture transport/storage question *(build ruling)*.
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
  `Raised` with unused room left as ground, including raid thumbnails and the larger view; never crop a landmark.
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
- *Pictures out of a raid* stand under their objective's text, each set two to a row across the text's width; where
  none can be had, the offline line stands once under the objectives. *In a raid*, the landmarks are the open
  objectives' sets, one per place (a set without a place is its objective's own), two to a row.
- *Picture associations* (build ruling, 2026-12-20): gallery maps appear among a quest's or story part's pictures,
  with the same uploader, licence and file-page credit as other pictures, as well as supplying map marks. The
  developer check offers every objective, including those without a map, with its type, maps and matched wiki text
  where known. Heading, caption or the depicted place, item or route ties a picture to its objective; a map picture
  belongs to each objective whose place it marks. A picture that serves several objectives can be answered with
  a JSON array of two or more distinct candidate ids. The draft repeats its association under each objective, and
  the app shows it under each, with one download per file. Picture prompt version 4 keeps unchanged version-3
  answers; only unsure picture answers are listed in the reask queue for another model. Curated picture checks
  remain in `known.txt` even while their questions are pending; their answers do not resolve the queue.
  A combined story guide heading can supply pictures to every part whose matched objective words it covers,
  in any order; ambiguous repeated lines supply no section. Readable SPT
  objective text stays out of the questions and delivered records.
- *The larger view* names its objective and the objective's maps (the data has no place names); a click outside it, Esc
  or Close closes it, the focus back on its picture, else on the details' scroller.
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
- Before the raid's first position fix the details say `Waiting for your position`, with no quest chosen and no
  distances.
- The raid strip wraps to a second row when its tabs don't fit; nothing scrolls sideways (owner, 2026-12-18, in
  place of 2026-12-13's one row scrolling sideways; §8).
- Notes and ticks stay on the quest card: the details' quest name opens the card. (**Replaced by §15**, *Ticks and
  notes*: they are the details element's, in every size.)
- A raid's details show every open objective, labelled: this map's with distance and direction, `Anywhere`, another
  map by its name, and hand-overs `After the raid`.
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
| **The view comes over the map** | QUESTS, or a quest card's link | the quest view slides in from the map column's right edge; its rail body fades in as the old one fades out. Back: the quest view slides out to the right. The switch's chosen state changes at once | in 300 ms in-out; out 300 ms out; old rail body 105 ms out; new rail body 165 ms out after 75 ms |
| **The pinned pane opens or closes** (owner, 2026-12-20) | pin or unpin | the pane slides from or to the right while its map or middle gives up or recovers room; replacement changes the contents only | 220 ms in-out; instant with effects off and in snapshots |
| **Another quest is chosen** | a row, tile, chip, search or goal | tiles that stay travel to their new places; new tiles fade in from 6 DIP below; tiles that go fade where they were; the lines wait, hidden, and fade in once the tiles have landed; the details' new contents fade in from 6 DIP below, the old fade where they were | travel 280 ms in-out; in 180 ms out after 60 ms; out 150 ms out; lines hidden 280 ms, then fade 120 ms out |
| **An answer comes, unfolds or goes** | a question, `What's left?`, `Show {n} later quests`, `{n} done, hidden · Show` / `Fold`, `Clear answer` | the list's rows as *The list re-orders*; the middle's tiles as *Another quest is chosen*, every tile of the old and new graph or web; the answer's header fades in from 6 DIP below and out where it stands | as above; the header in 180 ms out after 60 ms, out 150 ms out |
| **The list re-orders** | filters, search, the strip's filter, a state from the log, new data | surviving row instances travel from their drawn places to the new ones, neighbouring rows making room or closing gaps; new rows and heads fade in from 6 DIP below; departing rows fade where they stand. The pointer rule below and §3 apply | travel 280 ms in-out; in 180 ms out after 60 ms; out 150 ms out |
| **A larger picture opens** (**Replaced by §16**) | a click or Enter on a picture | the pictures fade in over the middle; closing is instant | 180 ms out |
| **The raid details open** (layout A) | by themselves, `Quest details`, a quest book | the details slide in from the rail's left edge over the lists | 300 ms in-out |
| **The raid details close** | `Close details`, Esc | they slide out to the rail's left edge, uncovering the lists | 300 ms out |
| **The quest in a raid changes** | Nearest decides another quest, a pin, Unpin | the new contents rise in from 6 DIP below and fade in; a copy of the old contents fades over them; strip tabs travel to their new places | 220 ms in-out; the old contents 132 ms out; tabs 280 ms in-out |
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
web's place stand at once. *As built in a raid* (2026-12-18): the raid details' open and close slides, the quest's
change, the strip's tabs travelling, and the shadow beyond 60 DIP for rows, tiles and tabs (a sprite of the element's own
ground under its contents, for the travel only). Rows outside the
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
| quest card, link | In the quest web → |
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
| details, sections | Needs · Objectives · Bring (today's) · Unlocks (today's) |
| details, needs | Nothing: the first of its line. · Level {playerLevel} · {trader} loyalty {loyaltyLevel} · Its needs and gates are in the answer list. |
| details, unlocks | No further quests. · for sale at {trader}, loyalty {level} · barter at {trader}, loyalty {level} |
| details, sources | as the quest card (DESIGN.md, "Quest cards", *Sources differ*): Sources differ · The wiki says {value} · Wiki {value} · tarkov.dev {value} · showing the wiki's · Wiki: {value} · tarkov.dev: {value} · showing tarkov.dev's |
| a ticked objective | Done · ticked by you, {date} (today's) |
| raid brief | Raid brief · From the wiki · {licence} |
| a source mark | [{n}] · tooltip: Wiki: {section} · accessible name: Source for line {n}: wiki, {section} |
| a picture's credit | Picture: {uploader}, Escape from Tarkov Wiki · {licence} · without a licence: Picture: {uploader}, Escape from Tarkov Wiki |
| a picture | tooltip: Show larger (Enter) · Loading picture… · Picture didn't load. · Open on the wiki ↗ |
| pictures offline | Pictures need the internet; everything else here works without them. · in a raid: No pictures: they were fetched before the raid only where there was a connection. |
| larger picture | {quest} · picture {k} of {n} · Close · accessible name: Picture: {caption} |
| objective location | {map} · {place} (map alone when no place is named) |
| larger picture, context | {objective} · {map} · {place} (omit the absent place with its separator) |
| raid, the mode | Nearest · tooltip: Changes only when another objective is at least 15 m and 15% nearer; handovers excluded · Pinned · tooltip: Stays until unpinned or raid end |
| raid, buttons | Pin · tooltip: Keep this quest until unpinned or raid end · Unpin · tooltip: Return to Nearest at your current position · Close details · Quest details |
| raid, the strip | Pinned · Shown · After · Picked · a tab's tooltip: Pin {quest} until unpinned or raid end · accessible name: Raid quests; choose a quest to pin it |
| raid, the raid card's quests | the book's tooltip: Pin quest details · accessible name: Pin {quest} details |
| raid, the details | accessible name: Quest details · {trader} · Active · from the game log · Open objectives · Fix {age} ago · After raid · Bring · No special gear needed. · Landmarks · Done objectives · {n} |
| raid, nothing left | No map objectives left · Your map and the way out stay in view. |

`{date}` as the quest card writes it today ("1 Jan"); `{age}` as the status bar's last fix says it.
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

## 15. One quest's details, everywhere

**What binds** (owner, 2026-12-19, concept A of the quest details mock-up v1, made the only concept in v2 and approved
the same day): a quest's details are one element, with the same content in the same order wherever they stand, in
three sizes: the preview card on hover, the pane at the right of Plan and of Quests once a quest is pinned, and the
raid's rail (§8, layout A, as built). The mock-up v2 kept by the owner and its visual contract are the
look's reference; where they and this text differ, this text wins. Where §§2–12 say otherwise, this section and §16 to
§19 win; the places they replace are marked **Replaced** there.

- **Its content, in order** (owner, 2026-12-19; head and source section updated 2026-12-20): §7's head (portrait
  or book, story/chapter or trader eyebrow above the name, glyph, name, facts and state line) with the questions under
  it (out of a raid); the raid brief (§9); Needs; Objectives, each with its tick box and its pictures' thumbnails;
  Bring; Unlocks; `Wiki page ↗` and, outside Quests, `In the quest web →`; Notes. There is no generic source section;
  objective-level `Sources differ` marks and lines stay. In a raid the rail keeps §8's content and order as built
  (open objectives with distance, Bring, Landmarks, Done objectives folded), the questions, Needs and Unlocks left
  out *(build ruling)*.
  **Departs from DESIGN.md**, "Quest cards" (the card's content: the brief, Needs and the pictures join it; still no
  rewards and no guides).
- **Ticks and notes are the element's** (owner, 2026-12-19, from the mock-up v2): an active quest's objectives carry
  today's tick box in every size, as on today's card (DESIGN.md, "Quest cards", *Ticks*); NOTES lists the notes in
  every size and holds the field where today's held card does and in the pane *(build ruling)*; the raid's rail lists
  them without the field. The view still never sets a tick by itself. **Replaces** §1's "the view shows ticks and never
  sets them" and §11's "Notes and ticks stay on the quest card".
- **Hover: the preview card** (owner, 2026-12-19): today's card behaviour stays whole (DESIGN.md, "Quest cards", items
  1 to 3: the rests, `CardAim`, nested cards, a click on a card holding it, `CardReach`, where a card opens). It opens
  where today's cards open and also on Quests' list rows (**Replaces** §3's "The list holds no hover card"). The quest
  that is pinned opens no preview: the pane shows it. *Prototype differs*: the mock-up's band on a preview card
  (`QUEST PREVIEW`, `Read quest →`, ×) is not built; the card keeps today's frame. F2, Alt+Right and right-click as
  preview keys are not built: Enter pins (below), which reaches the same details by keyboard *(build ruling)*.
- **A click pins** (owner, 2026-12-19): out of a raid, a click, Enter or Space on a quest (a row in Plan's rail, a
  quest's marker on the map, a row in Quests' list, a graph tile) pins it into the pane; on another quest it replaces
  the pin. A second click on the pinned row or marker unpins. In either graph, clicking the pinned node does nothing
  (owner, 2026-12-20), so exploring a stable shape cannot dismiss it. A preview card open from that quest closes. `Unpin` at the pane's head
  does the same for the keyboard. Esc never unpins. **Departs from DESIGN.md**, "Quest cards", item 2 (a click on the
  quest holds its card): out of a raid the click on the quest pins; a click on a card itself still holds it, and in a
  raid a click on a quest's name or marker still holds its card (§2, §8). **In a raid** (owner, 2026-12-20) the same
  pane opens at the map's right for a quest pinned there (§8, *Pinned*): the rail's `Pin`, a quest's book in the raid
  card and a strip tab pin into it, `Unpin` closes it, nothing pinned means no pane; the pin is the raid's own, not
  Quests' chosen quest, and ends with the raid. The pen's click picks, as today.
- **One pin for Plan and Quests** *(build ruling)*: the pinned quest is Quests' chosen quest (§3, *Choosing*): the
  list marks it, the questions ask about it, the graph marks it. With none pinned nothing is chosen and the questions
  are off (§3). The pin is part of the view memory (§2) and kept across Plan, Desk, Quests and raids; a restart or a
  mode change starts with none. **Replaces** §2's "the first quest in catalogue order selected" at a restart.
- **The pane** (owner, 2026-12-19): at the right of the middle, from the middle's top (in Quests under its search
  header) to the status bar,
  on `Ground` with a 1 DIP `Line` rule at its left, scrolling inside. Its band, 42 DIP high on `Rail`, padding 9 × 14:
  the pin glyph (`Pin` U+E718) and `PINNED QUEST` (`EyebrowText`) at the left, `Unpin` (today's button) at the right.
  The content's padding is §7's (12 × 16). In Plan the map narrows as the pane opens and widens as it goes,
  following the pane's 220 ms motion (owner, 2026-12-20), keeping its zoom and the point at its centre;
  following the player's position goes on as before.
- **The splitter** (owner, 2026-12-19): 6 DIP wide between the middle and the pane, `Rail`, with a 1 DIP `Line` rule at
  its left and a 2 × 44 DIP `LineStrong` grip at its middle (`Amber` under the pointer and while dragged), Windows'
  left-right size pointer. Dragging sets the pane's width; the splitter is a Tab stop (accessible name `Quest details
  width`), Left and Right change the width by 16 DIP, Home and End to the least and the most, a double-click back to
  440. **Width** *(spec ruling, 2026-12-19)*: 440 DIP at first (the details' and the raid rail's width), at least 360,
  at most `min(720, room − 400)` with `room` the width right of the rail, so the map or graph keeps 400 DIP; kept in
  `details.width` in shturmap.db, one width for Plan and Quests, applied at once and clamped to each window's room
  without being rewritten. The mock-up's 330 to 700 DIP were a review range, not a decision.
- **A narrow window** *(build ruling, from §5's stacked form)*: below 1100 DIP of width the pane stands under the
  middle, the middle the upper 44 %, the pane the lower 56 %, with a 1 DIP `Line` rule between and no splitter; the
  remembered width is left as it is. The smallest window must not break; it is not designed for (DESIGN.md §4,
  *Text size*).
- **Steps inside the pane** (owner, 2026-12-19): a click on a quest chip (Needs, Unlocks), a key or an item (Bring,
  an item cell) in the pane opens that quest's or item's element in the pane as a step. Under the band a breadcrumb,
  `{pinned quest} › {step} › {step}` (`NoteText`, earlier parts `Amber` links, the last `Ink`), and `← Back` in the band
  before `Unpin`. Back, Alt+Left or Esc goes one step back, a breadcrumb part to its step; pinning or unpinning clears
  the steps. Steps change neither the pin nor the chosen quest *(build ruling)*. A question asked in a step's head
  pins that step's quest (§6: asking chooses the quest it is about). Resting on a chip, key or item in the pane opens
  its card at the pane's left, as nested cards open beside a card. **Replaces** §7's "A chip chooses its quest" in the
  pane.
- **The middle in Quests** (owner, 2026-12-19): it shows something only where it adds something, the first that
  holds: pictures open (§16); an answer that branches or joins, its goal graph (§6); a map chosen (§3), that map;
  nothing pinned, one line at its top left, 18 DIP in and 14 down, `Choose a quest in the list, or search above, to see
  its details here.` (`NoteText`, `Muted`) *(build ruling; the mock-up's examples are not built)*; a pinned quest with
  quest links (it needs a quest or leads to one), or a story chapter or part with known chapter membership, §5's
  stable web, under §6's words where a straight answer shows
  *(build ruling, 2026-12-19: the single-tile web is what goes)*. Otherwise, a pinned quest with no quest links, the
  details widen into the middle: the pane takes the middle's room and its own, without the splitter, its band across
  the whole width, its content in one column at most 900 DIP wide, centred *(spec ruling, from the mock-up's 908)*,
  picture thumbnails in rows of up to three (**Changes** §5's web and §6 *When*'s small web for such a quest). The
  middle changes at once between these.
- **Motion** (owner, 2026-12-20): pinning slides the pane in from the right, unpinning slides it out to the right,
  over 220 ms with §12's in-out easing. The map or middle resizes with it; in the stacked form its height changes
  with the slide. Text is never scaled. An interrupted slide continues from its current position; closing retains
  the contents until the pane leaves. Replacing the pin changes only the contents, as §12's *Another quest is chosen*
  has the details' (from 6 DIP below, 180 ms out after 60 ms), with no pane slide. A step enters the same way.
  With Windows' effects off and in snapshots, the pane and its layout change at once.
- **Accessibility** *(build ruling)*: the pane is a landmark named `Quest details`; pinning moves no focus; unpinning
  with the focus inside the pane puts it on the quest's row, marker's map or tile it came from, else on the list. The
  pinned quest's row exposes `Pinned` as its item status, in place of `Chosen`.

## 16. Pictures in the middle

**Replaces** §10's larger view in the details' place and its motion in §12 (owner, 2026-12-19, from the mock-up v2;
the balanced grid chosen the same day over one row).

- **Opening**: a click or Enter on any picture thumbnail (the pane, a preview card, the widened details, the raid's
  Landmarks; tooltip `Show the pictures (Enter)`), or the pictures hotkey (§17). Out of a raid a thumbnail outside the
  pane pins its quest first *(build ruling, from the mock-up)*. The pictures stand over the middle: Plan's map, Quests'
  middle (graph, web or map; widened details step back into the pane at its width while pictures show), in a raid the map's
  room right of the rail. The pane and the rail stay. The thumbnail clicked is the one large picture's start.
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
  semibold `Ink`), the objective's maps (`NoteText`, `Muted`) and the credit with its file-page link (§10, note
  style). A click or Enter on a picture opens it in One large. Accessible name `Picture {k} of {n}: {caption}`.
- **One large**: the picture in its frame with its caption block (caption, maps, credit and `Open on the wiki ↗`),
  taking the room above a centred row of today's buttons `← Previous` and `Next →` with `{k} / {n}` between them (no
  wrap round; disabled at the ends). Left and Right step; `All pictures` goes back to the grid.
- **Closing**: the back button, Esc (from either view, once) or the pictures hotkey; the middle comes back as it was,
  with the map's zoom and place or the graph's scroll, and the focus goes back to the thumbnail it came from, else to
  the pane's scroller. They close by themselves when the pinned quest changes or is unpinned, when the view changes
  (Plan, Desk, Quests), when a raid starts to load or ends, in a raid when the rail's quest changes (Nearest, a hotkey;
  a pin changes only the pane, owner, 2026-12-20) and on screenshot taps, which ask for the map (DESIGN.md §4, *Screenshot taps*) *(build ruling)*.
  Opening puts the focus on the back button.
- **In a raid** (owner, 2026-12-19): the same view in the map's room, the rail at its 440 DIP; `← Back to map` stays
  at the head's right at every size; the map goes on under it and is back as it stands now. Pictures are opened on
  purpose only; nothing opens them by itself (principle 1).
- **States** as §10's (loading sweep, failed frame with its wiki link, offline line once in place of the grid);
  captions and credits come from the accepted metadata.
- **Motion**: the view fades in over the middle in 180 ms (out); closing, a change of view and a step to the next
  picture are instant; with effects off and in snapshots at once.

## 17. Global hotkeys, optional

(owner, 2026-12-19; DESIGN.md §2, *Optional global hotkeys*.)

- **What**: seven key combinations Shturmap asks Windows for with `RegisterHotKey`, for actions that change only
  Shturmap's own view. Never a keyboard hook, never reading other keys, never sending a key or input anywhere, no other
  fallback. **Off by default**: nothing is registered until the player switches them on in Settings; switched off, or
  as Shturmap exits, every combination is unregistered.
- **The actions and their defaults** (owner, 2026-12-19; free in the owner's game bindings; zoom's below):

  | action | default | in a raid | out of a raid |
  | --- | --- | --- | --- |
  | Previous quest | Ctrl+Alt+K | the quest before the pinned (else the shown) one in nearest order, pinned into the pane (§8's Pinned) | nothing |
  | Next quest | Ctrl+Alt+J | the one after it, likewise | nothing |
  | Pin or unpin | Ctrl+Alt+P | `Pin` the shown quest, or `Unpin` (§8) | pins the quest whose preview card is open, else unpins the pinned quest |
  | Pictures | Ctrl+Alt+O | opens the shown quest's pictures (§16), or closes them | the pinned quest's, or closes them |
  | Details | Ctrl+Alt+D | `Close details` or `Quest details` (§8) | unpins, and again pins the quest last unpinned |
  | Zoom in | Ctrl+Alt+Page Up | the map's + (DESIGN.md, *Keyboard*) | the same where a map shows |
  | Zoom out | Ctrl+Alt+Page Down | the map's − | the same where a map shows |

  *Zoom's defaults* *(build ruling, 2026-12-19)*: Page Up and Page Down in place of the mock-up's = and −, because
  Ctrl+Alt+= is AltGr with the + key on German layouts, which types `~`. The warning for a combination that types a
  character (below) still holds for any combination a player picks.

  *Nearest order* *(build ruling)*: the raid's quests that the strip offers (§8), each by its nearest open placed
  objective's distance from the last fix, as Nearest measures it; quests without one after them in the strip's order;
  before a first fix the strip's order alone; it wraps round at the ends. Where an action has nothing to act on it does
  nothing, without a sound or notice.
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
- **Key hints** (owner, 2026-12-19: only while hotkeys are on): the action's combination under its control's word,
  11 `Muted` *(spec ruling: the mock-up's 9 px is below the type roles)*: the pane's `Unpin`; the raid's `Pin` / `Unpin`
  and `Close details` / `Quest details`; the pictures' back button; the map's + and − buttons; in the raid's mode band
  after the mode's word `{previous} / {next}`. Off, there are none.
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
  those seven key combinations alone (RegisterHotKey), which change only Shturmap's own view;`, in `Control.ini`'s line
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
  - **a quest** pins it (§15), clears the text and brings its row into view, lifting filters that would hide it as a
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
  (the token, the map menu, the pinned quest, the trader filter or the text), the focus in Quests' field; Esc clears
  Plan's field. Plan's map, picks and pin stay as they were. **Departs from DESIGN.md**, "Screen anatomy", *Rail*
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
  states and inferred completions take precedence. Unknown and not-started parts contribute no active work. Plan counts and lists, map marks, raid navigation, pinned details and previews share this rule.
  Successful current-part matches retain the screenshot's objective lines by objective id in the mode's local story
  record, including Undo. Those words supply the objectives and the part title after its chapter name; typed words
  remain the fallback and appear on a second muted objective line when different. Details add a small provenance note. No text is retained from a failed match, flavour text or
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
    `Probably started · not on the screen`, `Not started`);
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
  (`CompletableItem`) lies somewhere, so without a map it says so. A condition that belongs to a map keeps it. Every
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
  states, no sentence of the wiki's; the app words the forks itself.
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
  no part of another way says too. Readings that contradict each other close nothing. The logs close nothing. The desk then
  keeps nothing for what only closed endings need (owner, 2026-12-22; docs/DESIGN.md §2, *For the stash desk*).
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
| the pane | PINNED QUEST · Unpin · ← Back · accessible name: Quest details · splitter: Quest details width · a row's item status: Pinned |
| Quests, nothing pinned | Choose a quest in the list, or search above, to see its details here. |
| a thumbnail | tooltip: Show the pictures (Enter) |
| pictures | All {count, plural, one {# picture} other {# pictures}} · Picture {k} of {n} · ← Back to map · ← Back to the goal graph · ← Back to the web · ← Back to the details · Esc · All pictures · One large · Choose a picture to see it large · Left and right arrows: previous and next · ← Previous · {k} / {n} · Next → · {k} · {caption} · accessible name: Picture {k} of {n}: {caption} |
| Plan, search field | the placeholder and accessible name of §4 |
| Settings, hotkeys | GLOBAL HOTKEYS · Shortcuts that work while the game has the focus · Shturmap asks Windows for these key combinations only: it never sees your other keys and never presses keys in the game. The game may still react to a combination as well. · The game still sees Ctrl and Alt being pressed. In its default controls Alt alone is Hold breath, so a shortcut briefly holds your breath. · Reset · Off · Registered · Windows refused it · Already used for {action}. · Press a combination with Ctrl or Alt (box, while recording) |
| hotkey actions | Previous quest · Next quest · Pin or unpin · Pictures · Details · Zoom in · Zoom out |
| hotkey warnings | The game uses {combination} too. Check your game's controls. · On your keyboard this combination types {character}. While it's registered, {character} can't be typed in any program. · Another program uses this combination. Choose another; the other shortcuts still work. · notice: Windows refused {combination} for {action}. Choose another in Settings. |
| help | GLOBAL HOTKEYS · WHILE THE GAME HAS THE FOCUS · Global hotkeys are off; Settings can switch them on. |
| search suggestions | ITEMS · MAPS · QUESTS · TRADERS · Search all text for "{text}" · {count, plural, one {# quest} other {# quests}} · Need {item} · Unlock {item} · Objective · {text} · Raid brief · {text} · Item · {item} · Map · {map} · Unlock · {kind} · accessible name: {group}: {name}, {info} |
| story, a chapter's line | From your screenshot · {age} · From your screenshot · {age} · {count, plural, one {# raid since} other {# raids since}} · POSSIBLY OUT OF DATE · Not read yet · The game shows progress your last screenshot doesn't: take a new one. |
| story, a part | Done · Active · Not started · Probably active · last seen {age} ago · Probably not started · last seen {age} ago · Done (a later quest shows it) (today's) |
| story, after a reading | {chapter}: {changes} · parts {first}–{last} done · part {number} done · part {number} now active · on part {number} · {chapter}: the current part couldn't be identified; its parts keep their last state. · Couldn't read the story chapter in your screenshot. Take it again with the whole chapter in view. · UNDO (today's) |
| story, overview | Story · {fresh} up to date · {stale} possibly out of date · {unread} not read yet · To update a chapter, open it in the game's story screen and take a screenshot. |

`{age}` as the status bar's last fix says it; `{combination}` as the game names keys today (`GameKey.Name`).
