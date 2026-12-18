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
name in this document is invented, as in the mock-up.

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
raid (without the brief, the pictures and the sources line), their motions (§12) and texts (§13). The web (§5), the ways
(§6), the raid (§8), the briefs (§9) and the pictures (§10) follow; where the built parts would lead to them, the entry
is left out (no `Show the way`, no way's line or group), not shown doing nothing. This text moves into DESIGN.md
once the view's parts out of a raid have all landed.

**Built out of a raid, slice 2** *(build ruling, 2026-12-18)*: §5's web around one quest, with the details beside it
or under it as §5 places them, its motion (§12) and texts (§13). The ways' web (§6) follows with the ways. Slice 1's
interim placing, the details alone in the web's place, at most 720 DIP from the left, is gone.

## 1. What it is, and why

- **An exception beside §1's three questions** (owner, 2026-12-11; approved 2026-12-12): players plan by quest lines,
  unlocks and long goals (Kappa, Lightkeeper) as much as by map, and the quest card shows one quest at a time with no
  way along its line. **Departs from DESIGN.md**, §1 (the three questions; "When in doubt, leave it out").
- **Out of a raid**, a view of its own in the map's place, beside Plan and the desk: every quest in a list, a search,
  a web around one quest or the way to a goal, and the chosen quest's details.
- **In a raid**, information only, never the web (owner, 2026-12-12): the rail keeps the raid card's head, NEXT and
  EXIT, and becomes the details of the quest nearest to the player, so the brief, the open objectives with distance
  and direction, gear and landmark pictures stand beside a map that keeps all the remaining width. Nothing in it needs
  a click (principle 1); a pin is optional.
- **Quest states come from the logs alone** (principle 7). A quest whose state the logs cannot carry says so and gets
  no guessed state (§3, *Honest states*). The view shows ticks and never sets them: the quest card stays the one place
  to tick an objective (DESIGN.md "Quest cards", *Ticks*). An ordinary quest with no observation is not evidence
  of availability or a lock: a quest begun before the oldest log is unknown (DESIGN.md §8, *Quest progress*).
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
- **View memory** *(build ruling)*: keep selection, search, chips, trader/Story filter, way, Show all and scroll
  positions in memory while this window stays in the same game mode, across Plan/Desk/Quests, screenshots and raids.
  Choosing QUESTS again changes none of them. A restart or mode change starts with the empty filters/search already
  specified, no way, scroll at the start, and the first quest in catalogue order selected; with no catalogue yet,
  leave web and details empty until it arrives. Reconcile retained ids against accepted data, keeping surviving ids;
  if the selected quest disappears, use the first remaining quest. A card link chooses its explicit target, clears
  ordinary filters/search only if they would hide it, and reveals its ordinary group row; choosing it otherwise
  follows §6 and preserves a drawn goal. Opening by that link focuses the row; opening by QUESTS keeps focus on
  QUESTS. A language change reformats the retained view after its data arrives, without saving new preferences.

## 3. The list (the rail)

The rail keeps its 384 DIP width. From the top:

- **Fixed** (does not scroll): `Plan | Desk | Quests`; the trader strip; the state filters; the two goal rows.
- **The trader strip as a filter**: today's strip (one portrait per trader, the figure its active quests' count). A
  click shows only that trader's quests and marks the portrait held; another click, or another portrait, lifts or moves
  it. Tooltip `{trader}: show only this trader's quests`. After the traders, a `Story` button with the book glyph
  (tooltip `Story chapters`) shows only the Story group. In the view the strip filters; it does not hold Plan's focus.
- **State filters**: chips `Active`, `Available`, `Locked`, `Done`, `Kappa`, any number at once; a quest shows when it
  matches any chosen chip (Kappa: needed for Kappa). Chip 24 DIP high, a 1 DIP `Line` frame, square corners, words in
  status-word style (Bahnschrift semi-condensed semibold 12), `Muted`; chosen: `Raised`, `Amber` words,
  a 3 DIP `Amber` bar at its left, taking today's switch as the nearest control
  *(spec ruling, 2026-12-18: today's look)*.
  Initially no chip or trader is chosen: no chips means all states. Within the chips the test is OR; that result,
  the trader/Story filter and the search are combined with AND for the ordinary groups. Story uses the same single
  trader-filter slot as the portraits: another click clears it; a portrait replaces it, and Story replaces a portrait.
  A quest with honest words instead of a state matches no state chip; it can match Kappa if its data marks it for
  Kappa, without entering the goal count. The way's own group remains complete (§6).
  *(Build ruling, 2026-12-18)*: `Available` and `Locked` are not offered: the logs give no quest either state (§11,
  2026-12-13), so they would never match. They come back with a rule that gives evidence for them.
  *(Build ruling, 2026-12-18)*: story chapters and quests known only to the wiki have no data before the corrections
  file (§11): the `Story` button, group and honest words appear only when the data holds such quests, none yet.
- **Goal rows**: `Kappa: {done} of {all} done, {left} to go` and the same for `Lightkeeper`, each on `Panel` with
  `Show the way` at its right (`Clear the way` while that goal is drawn, its row then with a 3 DIP `Amber` bar
  at its left). Counts take only quests the logs can follow.
  *(Build ruling, 2026-12-18)*: a goal's row shows only where the data marks a quest for that goal; tarkov.dev marks
  none for Lightkeeper, so his row comes with his way (§6). `Show the way` and `Clear the way` come with §6.
- **Scrolling part**, in this order, on the rail's `Rail` ground, with `EyebrowText` heads and today's
  12–18 DIP between groups and 20 DIP above a section label (DESIGN.md, "Design system"):
  1. while a search is typed: one line, `{n} quests and {m} unlocks match "{text}"`, then the `Unlocks` group (§4);
  2. while a way is drawn: `The way, in order`, every quest on the way in its order (§6);
  3. **`Active`** (owner, 2026-12-12; not in the mock-up): every quest the player has active, from all traders, in
     level order, the same row as elsewhere with the trader's portrait letter visible at its right. A shortcut, not a
     move: the trader groups below stay complete, with active rows still marked there, so a trader's count and line
     read whole. Absent when nothing is active. It follows the filters and the search as every group does *(spec
     ruling)*; the `Active` chip stays;
  4. `Story`: story chapters, which belong to no trader (owner, 2026-12-12; approved from the mock-up);
     **A story step's name** (owner, 2026-12-18): `{chapter} · part {number}`, the chapter's name and the step's
     1-based place in the chapter's list of steps, wherever a step shows: SPT's texts name 2 of the 189 steps. Nothing
     shows a step yet;
  5. one group per trader in the strip's order, head `{trader} · {done} of {count} done`, plus ` · {n} can't follow`
     where it has quests the logs can't follow (those stay out of both counts). Rows by level.
     **Level order keeps quest lines together** (owner, 2026-12-18): a row sorts by its quest's level where the data
     gives one above 0, else by the highest sort level among the quests it needs (followed through their needs, each
     quest once), else 0; at one sort level a quest comes after the quests it needs in the same list. The data names no
     level for many quests, and sorting those as 0 split a line across a trader's group. The row still shows the
     data's level. The same order holds in Active and in the details' list of what a quest opens.
  A group with nothing to show after filters and search shows no heading or gap.
- **A row**: type glyph, name (13 semibold `Ink`, trimmed with "…"), Kappa and Lightkeeper marks, level (12, `Muted`,
  tabular), state mark; under the name, for a quest the logs can't follow, its words (§3, *Honest states*, 11,
  `Muted`). Rows use 3 DIP above and below and 10 DIP either side, taking the upper end of today's 2–3 DIP
  inside-row spacing (DESIGN.md, "Design system") *(spec ruling, 2026-12-18: today's look)*.
  Marks: `K` and `L`, 9.5 bold in a 1 DIP `LineStrong` frame with square corners. State marks: active a filled 9 DIP square in `Amber`;
  available an open 7 DIP square with a 1.5 DIP `Ink` edge; done a check in `Muted`; locked a padlock in `Muted`. Done
  and locked names are `Muted`. Tooltips name the state (`Active`, `Available`, `Locked`, `Done`) and the marks
  (`Needed for Kappa`, `Needed for Lightkeeper`).
- **Chosen row**: `Raised`. Under the pointer: today's linked fill, `Amber` at 18 %, over the row's base
  (`Raised` when chosen, `Rail` otherwise; DESIGN.md, "Design system", *Colours*).
  A quest on the drawn way outside the way's own group: its name underlined in `Amber`, 3 DIP below the baseline.
- **Choosing**: a click, Enter or Space on a row chooses the quest: the web and the details follow. The list holds no
  hover card; the details are the quest's card here *(as the mock-up)*.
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
  quests are counted separately as `can't follow`. Goal rows count the trackable quests marked for that goal in
  the data, not their prerequisite closure; a quest marked for both counts once in each goal. The search count is
  distinct matching quests after the ordinary filters, not row appearances in Active, the way and trader groups;
  its unlock count is the search's unlock matches. Sort-level ties keep catalogue order once needs are placed; equal
  trader totals in the way summary keep strip order. The first search match is the first in catalogue order.
- **Unobserved and failed quests** *(build ruling)*: retain today's `Not started` text for an ordinary quest with
  no resolved observation, without a state mark or invented provenance. This does not establish Available/Locked
  membership: their eligibility rule remains a product decision. Keep the existing failed state and its provenance;
  its filter/way membership and new row/tile mark also remain a product decision.
  *(Build ruling, 2026-12-18, after §11's 2026-12-13 decision)*: a failed row's mark is the word `Failed` in the
  status words' style, `Muted`, in the state mark's place, its name `Muted`; a not-started row has no mark. Tooltips and
  screen readers name the state, `Not started` and `Failed` included.
- **The Active shortcut's extra letter** *(build ruling)*: reserve an auto-sized slot after the state mark, using
  the strip portrait's letter and tooltip; the name takes the remaining width and trims as already specified.
  K / L marks, level and state keep their existing order. The accessible name already names the trader in full.
- **New glyphs** *(build ruling)*: use Segoe Fluent Icons, as for the existing controls: `ReadingMode` U+E736
  for Story and the quest book, `Location` U+E81D for Nearest, `Pin` U+E718 for the pinned mark/Pin action,
  `Unpin` U+E77A for Unpin, and `Warning` U+E7BA for a failed picture. These glyphs take the surrounding text's
  existing Ink/Muted colour, without a new status colour; decorative copies are hidden from accessibility, since
  the enclosing control already names its action/state. Quest-failure marks remain undecided, separately.

## 4. Search

- **One field** at the top of the map's place: 32 DIP high, at most 520 DIP wide, a 1 DIP `LineStrong` frame on
  `Panel`, square corners, the search glyph in `Muted`, placeholder `Search quests, objectives, items, unlocks, maps`
  (accessible name `Search the quests`); focused, a 2 DIP `AmberHi` ring with `Ground` inside
  (DESIGN.md, "Design system", *Colours*).
  It starts empty. The header is on `Rail`, padding 10 above and below, 14 either side, 10 DIP between pieces,
  a 1 DIP `Line` rule at its foot. Search takes the available width up to its maximum; then the way's line,
  Show all / Show the next steps and Clear the way. Below 1100 DIP the header wraps, with the way's line last on
  a full-width row. Its height follows its contents; §5's percentages and web height use the room below it.
  At every width wrap when the pieces do not fit, rather than squeeze or trim their text. The search's minimum
  width is `min(240 DIP, available inner width)`; each action needs its measured label plus its padding. Give the
  way's line a full-width row when it cannot share; action buttons then wrap onto following rows, in reading order.
  The trader breakdown wraps with that line. The header's actual height, including every wrapped row, is subtracted
  before laying out web/details; the general fixed-region overflow rule applies *(build ruling)*.
- **What it searches**: quest names, traders, objective texts, maps, items and unlocks (what a quest's completion lets
  a trader sell or barter). Trim leading/trailing whitespace, split on runs of whitespace and ignore case; each
  piece must occur as a substring, in any order, in the combined quest name, trader name, objective texts, maps,
  objective items and unlock item names. Words may match different fields. Punctuation stays literal; a string
  without spaces is one piece, with no extra language-specific word segmentation. Unlock matching separately tests
  its item name, trader name and kind (sale or barter), not its prerequisite quest name or loyalty number.
  Sale/barter is the offer kind; ammunition is an item type, not a third offer kind *(build ruling)*.
- **What it does**: matching quests fill the list (with the filters) and light in the web (the linked fill); matching
  unlocks get the `Unlocks` group, one row each: the item's cell, its name, `{trader} · loyalty {n} · after {quest}`
  and `Show the way`. When exactly one unlock matches and the text holds a word of three characters or more, its way
  is drawn at once and its quest chosen. When no unlock matches, a drawn unlock's way is cleared (Kappa's and
  Lightkeeper's stay). A single qualifying unlock replaces any existing way, including Kappa or Lightkeeper;
  several matching unlocks leave the existing way. An unlock's quest stays chosen while its way is drawn.
  Otherwise, if the chosen quest doesn't match, the first quest match is chosen; with no quest match the selection
  stays. Clearing the field clears an unlock's way and restores the ordinary list, while Kappa/Lightkeeper's way
  stays. Choosing a goal does not clear the search, chips or trader filter; its complete way remains visible (§6).
  Unlock rows come from the existing trader sale offers and barters with a known task unlock. Their displayed
  identity is `(mode, item id, sale/barter, trader id, loyalty level, unlock quest id)`; collapse duplicates of that
  tuple, irrespective of price or barter ingredients, which this view does not show. Different traders, loyalty
  levels or prerequisite quests remain separate matches and keep separate Show the way actions. Preserve source
  catalogue order for ties. An offer with no resolvable unlock quest supplies no quest-way row. A zero-match search
  uses the existing count sentence with zeroes, omits empty groups and keeps the selected details; it needs no
  additional empty-result message *(build ruling)*.
- *(Build ruling, 2026-12-18)*: notices (DESIGN.md §4, the one-line notices at the map's top centre) keep clear of the
  search header and the details' head while the quest view shows: they stand 8 DIP under the header, at the top centre
  of the view's place, and while one shows the web and the details start 8 DIP under it; when it goes they move back up.
- *(Build ruling, 2026-12-18)*: until the ways are built (§6) an unlock's row has no `Show the way` and chooses
  nothing; a single qualifying unlock still chooses its quest. The search's words for an offer's kind are texts of
  their own (`sale`, `barter`), so the search finds them in the language in use.
- Typing keeps the focus and puts the caret at the end after each input change, including insertion, deletion and
  paste in the middle; the list moves as the player's own action (§3).
  Keep one native TextBox alive across result updates. During IME composition leave provisional text, selection
  and caret to the input method; apply matching and the end-caret rule once the composition commits. Escape first
  belongs to composition. Otherwise it clears search and consumes the key, even when the field is empty; it never
  leaves Quests while this TextBox has focus. All other editing keys stay native *(build ruling)*.

## 5. The web

The map's place, under the search, holds the web and the details: side by side, the details a column 440 DIP wide
at its right (a 1 DIP `Line` rule between); in a window narrower than 1100 DIP, stacked: the web the upper 44 %,
the details the lower 56 % (a `Line` rule between). Ground `Ground`. `width` and `height` in the formulas below
mean the web's actual viewport after the rail, search header and details have taken their room, not the whole
window or map-replacement area.

Prerequisites carry the acceptable statuses in the data (`ApiTaskRequirement.Status`); a need is not necessarily
completion. Keep those conditions with their references. Only a requirement accepting strictly `complete` can
imply completion from a later observed quest (DESIGN.md §8, *Quest progress*); the web never writes a quest state.

Traversal uses visited quest ids, so cycles and repeated references cannot loop or duplicate tiles. Preserve each
need's acceptable statuses in its visible and accessible text; several statuses on one reference are alternatives,
not several prerequisites. An absent status list does not mean `complete`. Keep missing references as named needs
(using the id when no name is supplied), without fabricating a tile or a state. Faction/event fields never provide
log evidence. These are graph integrity rules, not a policy for choosing a route through conditional, unknown or
untrackable steps: that route policy remains a product decision *(build ruling)*.

**Around one quest** (no way drawn): columns left to right, each with its head 8 DIP from the top:

| column | holds | head |
| --- | --- | --- |
| −3, −2 | what the needs need, up to three steps back | `and before` |
| −1 | what it needs | `Needs` |
| 0 | the chosen quest | `This quest` |
| 1 | what it leads to | `Leads to` |
| 2 | what those lead to | `and after` |

- **What fits**: only as many columns as stand side by side, at least 3, `floor((width − 20) / 200)`; the farthest go
  first (the farther of the two ends; at equal distance the far left). No tile is cut by its layout container.
  Use `max(3, floor((width − 20) / 200))` as the column budget, capped at the number of nonempty columns. When the
  viewport cannot hold that budget, keep the columns and allow horizontal scrolling: the content extent is at
  least `20 + columns × 200` DIP. The viewport can show part of that extent while panning; the chosen tile is
  initially brought fully into view. The minimum does not invent empty columns. This scrolling fallback takes
  priority over fitting three whole columns simultaneously in the viewport *(build ruling)*.
  A quest appears once: breadth-first needs traversal gives its shortest distance back from the chosen quest;
  descendants use their shortest forward distance, up to two, and do not duplicate a quest already placed. Empty
  depths have no column. Within a depth the initial order is level, then catalogue order.
- **Columns**: width `clamp(200, (width − 20) / columns, 240)` DIP; tiles 30 DIP narrower than their column,
  the columns centred. In a column, tiles 8 DIP apart, the column centred in height, its top at least 32 DIP down,
  in level order. Capacity is `max(3, floor((height − 40) / (tile + 8)))` slots; if the column exceeds it, show
  `capacity − 1` quest tiles and a `+ {n} more` tile for every omitted quest. That summary occupies the last slot
  (28 DIP high, a 1 DIP dashed `LineStrong` frame, `Muted`); it is not an action or a focus stop. The list still
  gives access to the omitted quests; choosing one makes it the centre quest. This cap is for the around-one-quest
  web, not ways. Short ways keep all their steps and scroll horizontally rather than drop far columns.
- **Scrolling**: when the web is wider than its place, the chosen quest stands in the middle; when it sits below the
  fold, it is scrolled to the middle. The wheel scrolls; a drag on empty space moves it (a grab pointer). A fade of
  `Ground` at the right (48 DIP) or foot (40 DIP) says more lies there, while it does.
  The web viewport is focusable, and each quest tile is a separate Tab stop; Enter/Space chooses the focused tile.
  The viewport is a native two-axis scroll viewer: while it has focus, arrows, Page Up/Down and Home/End scroll
  using its normal keyboard behavior. On a tile, Enter/Space activates and Tab continues through tiles in column/
  step order, then row order; rail arrows remain unchanged. Expose tiles as Invoke controls with the same full
  names/status as rows, and accessible relationship text `Needs: {quests}. Leads to: {quests}.`, including the
  actual status conditions and immediate references, even when their tiles are outside the viewport. Decorative
  curves are not focus stops. If a focused tile disappears, focus the web viewport. While Quests hides the map,
  map shortcuts leave it alone, as in Desk; Page Up/Down goes to the focused scroller *(build ruling)*.

**Tiles**: 56 DIP high (104 DIP for all of a web that holds a quest the logs can't follow, so its words fit), `Panel`,
a 1 DIP `Line` frame, square corners, padding 4 × 8: type glyph; name (12.5 semibold, up to two lines); under it
`{trader} · {level}` (11, `Muted`) or the honest words; at the right the K / L marks over the state mark. Tooltip
`{quest} · {trader} · level {level} · {state}`. A click, Enter or Space chooses it.
- Chosen: `Raised` with a 1.5 DIP `Amber` outline. On the drawn way: a 1 DIP `Amber` frame. Active:
  a 1 DIP `LineStrong` frame. A search match: the linked fill. Done: name and glyph `Muted`; locked: name `Muted`
  *(spec ruling: words step back instead of the mock-up's 55 % opacity)*.
  Border priority is on-way over active over the plain frame; the chosen outline stands over any of these. Chosen
  uses `Raised`; search-match fill is the linked overlay on that base (or on `Panel` when unchosen), as for rows
  *(spec ruling, 2026-12-18: today's look)*. Muted done/locked words and K / L marks keep their meaning in every
  combination; the keyboard's 2 DIP focus ring is separate from the chosen outline.

**Lines**: from what is needed (the tile's right middle) to what needs it (the left middle), a curve whose bends sit
halfway, at least 12 DIP out. A line to or from the chosen quest, or any line on a drawn way: `Amber`,
2.5 DIP; the rest `LineStrong`, 1.5 DIP. Lines are drawn only between tiles shown.

**As built, around one quest** *(build ruling, 2026-12-18; slice 2)*: where §5 and §13 are silent:
- *Order in a column*: the list's level order (§3, owner, 2026-12-18: a quest's sort level, a quest after the quests it
  needs at one level, then the catalogue's order), so a column reads as its line does in the list.
- *Heads*: section labels in `EyebrowText`, in capitals, 8 DIP from the top over their tiles' left edge, trimmed with
  "…" to the tile's width. `and before` stands over both −3 and −2.
- *Height of the web*: columns are centred in the viewport's height; where one is taller, the content ends 16 DIP
  under the lowest column and scrolls.
- *Lines not drawn*: a need between two tiles of one column, or from a tile to one at its left (possible where the
  shortest distances back and on meet), has no line; the tile's relationship text and the details still name it.
- *A tile*: the K and L marks side by side over the state mark (a row's marks: a filled `Amber` square, a `Muted`
  check, the word `Failed`, none for `Not started`); `{trader}` alone where the data names no level, and the tooltip
  and the screen reader's name without its level then, as a row's name (no "level 0"). Under the pointer the linked
  fill, as a row; the keyboard's ring is the app's focus visual. A web's tiles all take the height its tallest needs
  (§1, *Content fit*), never less than 56 DIP, measured at the text size in use, a new tile as one already shown, and
  measured again when the text size changes.
- *Honest words*: none yet, as in the list (§3's build ruling): the data holds no story chapter or wiki-only quest
  before the corrections file, so tiles are 56 DIP and the 104 DIP height comes with those quests.
- *`+ {n} more`*: its words 12 DIP `Muted`, 8 DIP in from the left, in a 4 + 3 DIP dash.
- *Scrolling*: another quest, or a new size of the web's place, centres the chosen quest as §5 says; a live update
  (states from the log, the search lighting tiles) keeps where the web stood, within its new extent. The grab pointer
  is Windows' move pointer over the web's empty space (Windows has no grab hand); a tile keeps the arrow. The fades
  show and go at once. A drag moves the web with a mouse or a pen; touch pans the scroller itself.
- *Choosing a tile* chooses its quest as a row does: the list marks it where it shows, the details follow; the list
  does not scroll to it, as for a chip in the details.

## 6. Kappa, Lightkeeper and the way to an unlock

- **The way**: every unfinished quest the goal still needs, all the way back across traders (for Kappa or
  Lightkeeper, every unfinished quest needed for it, with everything they need); done quests are not on it.
  The target set for each long goal is its data flag, distinct from the unfinished prerequisites added to reach it.
  Shared prerequisites appear once, by quest id; a marked quest needed by another marked quest counts as a goal
  quest, not again among `they need`. Traversal stops at done quests. A chosen way is independent of the ordinary
  list's trader, state and search filters: the full way appears in its own list group and in the web.
- **Its order**: each quest after everything it needs; at the same step, what is open now (active or available)
  first, then by level, then catalogue order. A quest's step is zero when it has no unfinished prerequisite on the
  way, otherwise one plus the greatest prerequisite step. Each quest appears once at this longest dependency
  depth; no empty step is drawn. The list's `The way, in order` follows that order. The web starts with it, then
  applies the two sweeps below within each step; the list does not take the web's crossing-reduction order.
- **Its line**, at the search's right: `To {what}: {count} ({trader} {n}, …; {open} open now)`, traders most first;
  `{what}` is `finish Kappa`, `finish Lightkeeper`, `unlock {item}` or `reach {quest}`; `{count}` is `{n} quests to
  go`, or for a goal `{g} Kappa quests and {o} they need, {n} in all`. With `Clear the way` beside it.
- **Choosing a goal** chooses its first quest that isn't locked (Kappa, Lightkeeper) or the unlock's quest, and
  resets Show all to the initial form. Choosing another quest, on the way or outside it, keeps the same goal and
  way; only choosing/clearing a goal or the search rule (§4) replaces it.
- **A way of up to 12 quests is drawn whole**: one column per step, left to right, heads `Open now`, then none, the
  last `The goal` (an unlock) or `Last on the way` (Kappa, Lightkeeper). A single-step way has `Open now` only.
  The whole short way may scroll horizontally; it does not use §5's far-column dropping or tile cap. If progress
  reduces a Show all way to 12 quests or fewer, use this whole short form and remove the Show all/back button.
- **A longer way starts with its next steps** (owner, 2026-12-11; approved 2026-12-12): what is open now, and each
  quest that needs only those (or nothing else on the way), as two columns `Open now` and `Then`; `Show all {n}`
  (the whole way's count) beside the line, and `Show the next steps` back.
- **Show all** lays the way out top to bottom so it always fits the width: per step a head (`Open now`, then
  `Step {n}`) and its quests across the width in rows, tiles 176 DIP wide, 14 DIP apart, the rows centred, 18 DIP
  between steps; it scrolls down. Within a step the quests follow the order of what they need (two sweeps, each tile
  at the mean place of its needs in the steps above, needs elsewhere last). Each sweep runs from the first step
  towards the last, sorting a step by the mean zero-based row indices of its prerequisites in all earlier steps;
  rows are numbered afresh within each earlier step. No such prerequisite sorts last; equal means keep the incoming
  order. The second sweep uses the first sweep's result. These sweeps take priority over the initial level/open-first
  order in the web only. Lines run downward from a tile's foot to the next one's top; a line to the next step is
  `Amber` 2.5 DIP, one that skips steps `LineStrong` 1 DIP at
  60 %, so the near ones read first. Columns of the shorter forms get the same two sweeps.
- **Kappa's requirements beyond quests** (owner, 2026-12-13): since game 1.0 the quest that gives Kappa needs four
  quests directly, ten with what they need, and also a player level and trader standing (level 40, a loyalty level
  with seven traders and a standing with Fence when this was written); the game's own quest data and the wiki's page
  of that quest agree. The way's quests are tarkov.dev's Kappa marks with their prerequisites, as above; the check run
  compares them with that wiki page and marks a difference "Sources differ". The other requirements are lines of their
  own under the way's quests, in the details and in the list's way group: `Level {n}` with the player's level, and
  `{trader}: loyalty level {n}` and `Fence: standing {n}` without progress, since Shturmap reads neither; they count
  in no quest total. The wiki's former per-quest Kappa field described the game before 1.0 and is not used.
- **Lightkeeper's way** (owner, 2026-12-13): tarkov.dev marks no quest as needed for Lightkeeper and lacks the eleven
  quests that lead to him, which the wiki has and the game's own quest data has with their ids. Unlocking him needs those
  eleven quests, a step of the Tour story chapter, a loyalty level with six traders and an item the quests name; his own
  line then has ten quests. The way's quests come from the wiki's route, cross-checked by the check run against the
  game's quest data, and reach players in Shturmap's corrections file with the quests tarkov.dev lacks (§11), so this
  way is built after that file. The story step, the loyalty levels and the item are lines of their own without
  progress, as for Kappa; where the wiki and the game's data differ on a link, the way shows the wiki's and marks it
  "Sources differ".
- **Progress** stays in the goal rows (§3); nothing celebrates or counts beyond them.
- **Empty and changing ways** *(build ruling)*: goal actions stay available and turn into Clear the way as usual.
  With no remaining quest, draw no steps and use the same zero-count summary; retain the selected details. If no
  step qualifies for the selection rule, retain the current selection rather than invent an open step. A completed
  unlock quest can still be selected, but it contributes no remaining step. A live update recomputes the way and
  counts without changing a surviving selected quest, even if it has just left the way. Preserve scroll by the
  first visible surviving tile/row and its offset, clamped to the new extent; a deliberate goal action instead
  reveals its chosen step. `reach {quest}` is the generic single-quest formatter, not an additional entry point or
  control. Unknown/untrackable and conditional-path membership remains subject to the route decision in §5.

## 7. The details (out of a raid)

The chosen quest, in the details column, padding 12 × 16, scrolling inside. In order:

1. **Head**: the trader portrait (40 DIP; the book glyph for a story chapter), type glyph and name (Bahnschrift
   semi-condensed semibold 17, `TitleText`), `{trader} · from level {n} · loyalty {n}`, then ` · needed for Kappa`
   and ` · needed for Lightkeeper` where they hold; the state line in the quest card's state style: `Active · from
   the game log, {date}`, `Done · from the game log, {date}`, `Available · start it at {trader}`, `Locked · needs
   {quest}, {quest}` (the unfinished ones) or `Locked · from level {n}`, or the honest words. For a story chapter
   `Story` stands for the trader. State provenance remains the quest card's: log completion has its observed day;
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
3. **Needs**: a chip per needed quest (type glyph, name, state mark; 26 DIP high, `Raised`, a 1 DIP `LineStrong`
   frame; on a drawn way an `Amber` frame; done `Muted`), or `Nothing: the first of its line.`; then `Level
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
7. **Where this comes from**: `Muted` words (§13) and `Wiki page ↗`.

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

A larger picture (§10) takes the details' place while open. Choosing a different quest starts its details at the top,
with Done objectives folded in a raid; an enlarged picture of the previous quest closes on that change.
If the focused picture/control disappears in that change, focus the stable details scroller; otherwise retain
focus. Explicit picture closing returns focus to its thumbnail when it still exists, otherwise that scroller.
Automatic changes never take focus from another pane. Narrator gets a polite `Quest details: {quest}` announcement
on a quest handoff, not on every distance update *(build ruling)*.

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
  another objective is at least 15 m and 15% nearer; handovers excluded`), or the pin mark and `Pinned` (tooltip
  `Stays until unpinned or raid end`); at the right `Pin` (tooltip `Keep this quest until unpinned or raid end`) or
  `Unpin` (tooltip `Return to Nearest at your current position`), then `Close details`. Pinned, the band stands on
  `Raised` with a 3 DIP `Ink` bar at its left and the quest's name turns bold (700). No mode colour.
- **The quest strip** (`Rail`, a 1 DIP `Line` rule under it, padding 0 × 12, tabs 10 DIP apart sharing the width):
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
- **No map objective left**, across the raid, with no pin: `No map objectives left` over `Your map and the way out
  stay in view.` replaces the quest content scroller, not the mode band, strip or map. A pin keeps that quest's
  details even with no remaining map work. A log-completed pinned quest says `Done`, has no open objectives and
  folds all its objectives under Done objectives; cleared ticks are not reported as fresh player ticks. Omit the
  Done objectives group when its count is zero.
  Omit Open objectives when it is empty, including for a pinned completed quest. With neither a pin nor a shown
  quest, Pin is disabled; it cannot pin a stale planning selection. Valid strip tabs remain available to pin their
  own quest even when Nearest has no candidate; an empty strip contributes no tabs. Strip overflow remains a
  product decision *(build ruling)*.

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
- **Pinned**: a quest's book in the raid card, a strip tab or `Pin` pins that quest. Its name holds the original
  tickable card (§2's build ruling); a quest marker on the map still opens that card while the details are open.
  Positions, ticks and the log leave it shown, also when it completes (it then says `Done`). `Unpin` returns to
  Nearest at once, decided afresh
  at the current position, without the margin. **A pin lasts until Unpin or the raid's end**, whichever comes first;
  every raid starts in Nearest.
- **Opening and closing**: the details open by themselves as soon as the raid has a map objective (at the raid's start,
  or later when one appears). `Close details` or Esc (with no card, flyout or picture open) closes them,
  and they stay closed through every later event of that raid; a pin is kept. `Quest details` reopens them on the
  pinned or nearest quest; a quest's book in the restored lists reopens them pinned to that quest. The next raid
  opens them by itself again. A cancelled loading returns to Plan at once, as today's automatic return from Raid
  (DESIGN.md §4 principle 3) *(spec ruling, 2026-12-18)*.
- **Nothing needs input**: the details change by themselves; pin, unpin and close are optional (principle 1).

**Transit** *(build ruling)*: a map transit without a raid-end event keeps the pin and manual-close flag: their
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
  `Raised`; under each its caption (11.5, `Ink`) and `Picture: {author} · {licence} · from the wiki` (the wiki's
  CC BY-NC-SA or the file's own licence; note style). In a raid as §8 says.
- **A larger view**: a click or Enter on a picture (tooltip `Show larger (Enter)`) shows it in the details' place: head
  `{quest} · picture {k} of {n}` (`k` and `n` within that objective/place's picture set, not the whole quest) with
  `Close` (which takes the focus), the picture at 16 : 9 across the width, its
  caption and credit with `Open on the wiki ↗`, and `{objective} · {map} · {place}`. Esc, `Close` or a click outside
  closes it and returns the focus to the picture. Accessible name `Picture: {caption}`. This is a width-fitted
  larger view with no zoom control. A place with no pictures contributes no picture slot or empty frame.
  Within a supplied objective/place picture set, keep its supplied order.
  Picture associations are reviewed data in the corrections deliverable: quest id, objective id and supplied
  place id distinguish the sets, including multiple possible places. Do not assign a page's pictures to a place by
  their incidental page order or by whichever possible point is nearest. Require a verified file-page link, image
  reference, author and licence before displaying a set entry; omit entries without them, without manufacturing
  credits. For a missing caption use the supplied file title without `File:`, as in the review window. `Open on
  the wiki` targets that file's page; the quest's Wiki page still targets its quest page. External links use the
  existing wiki-link validation. The corrections delivery contract supplies these records; this does not settle
  §11's picture transport/storage question *(build ruling)*.
- **Fetched before a raid** (owner, 2026-12-11; approved 2026-12-12): the pictures of active quests are fetched when a
  quest becomes active and at Shturmap's start, so a raid needs almost no network; one not fetched yet loads in the
  raid like any other. See §11 for what must be counted first.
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

## 11. Open before building

**Settled elsewhere.** Settled facts reach players in Shturmap's own corrections file, fetched at runtime, under
CC BY-NC-SA 4.0 with the wiki's credit (owner, 2026-12-12); the source order on every kind of fact is the player's own
play history, then the wiki, then tarkov.dev (owner, 2026-12-11), with places read from the game's own files ranking
with play history; every dispute is shown as `Sources differ` with the value shown (owner, 2026-12-11); corrected
places reach players through the same file (DESIGN.md §8). DESIGN.md §3 takes these with the change that builds the
corrections file. The details' sources line, `Sources differ`, story chapters and quests known only to the wiki are
built after that file exists. Count progress on an objective (the mock-up's "2 of 6 done") is left out: nothing
Shturmap reads carries it *(build ruling)*. A stash screenshot read while the quest view is on screen opens the desk
as it does from Plan, and closing the desk returns to the quest view *(build ruling)*.

The raid briefs live in the same corrections file, under CC BY-NC-SA 4.0 with the wiki's credit, and reach players
with it (owner, 2026-12-12): the one place in the repository that holds wiki-derived text.

**Settled on 2026-12-13** (owner, 2026-12-13, from the open questions listed here before):
- Quests the logs have never shown keep `Not started` and stay outside the `Available` and `Locked` filters until
  there is evidence; no availability is claimed.
- A failed quest shows the word `Failed` in the full list and among Kappa's quests; it is in none of `Active`,
  `Available`, `Locked` or `Done`, and on no ordinary way.
- A way that depends on an unresolved step (a missing quest, an unknown condition, a step the logs can't follow) is
  withheld; its requirement is shown as a fact, never as an invented route.
- Before the raid's first position fix the details say `Waiting for your position`, with no quest chosen and no
  distances.
- The raid strip is one row that scrolls sideways; the shown tab is always scrolled into view.
- Notes and ticks stay on the quest card: the details' quest name opens the card.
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
| **Another quest is chosen** | a row, tile, chip, search or goal | tiles that stay travel to their new places; new tiles fade in from 6 DIP below; tiles that go fade where they were; the lines wait, hidden, and fade in once the tiles have landed; the details' new contents fade in from 6 DIP below, the old fade where they were | travel 280 ms in-out; in 180 ms out after 60 ms; out 150 ms out; lines hidden 280 ms, then fade 120 ms out |
| **The way is drawn, widened or cleared** | Show the way, Show all, Show the next steps, Clear the way | the same, every tile of the old and new web | as above (Show all moves every tile at once) |
| **The list re-orders** | filters, search, the strip's filter, a state from the log, new data | surviving row instances travel from their drawn places to the new ones, neighbouring rows making room or closing gaps; new rows and heads fade in from 6 DIP below; departing rows fade where they stand. The pointer rule below and §3 apply | travel 280 ms in-out; in 180 ms out after 60 ms; out 150 ms out |
| **A larger picture opens** | a click or Enter on a picture | fades in over the details' place; closing is instant | 180 ms out |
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
web's place stand at once. Not yet built: the travelling row's and tile's shadow beyond 60 DIP. Rows outside the
list's viewport and the screens beside it stand at once. Plan and Desk keep today's immediate
replacement of map/desk and rail contents (DESIGN.md, "The stash desk", *When the desk comes and goes*), and their
switch changes at once *(spec ruling, 2026-12-18)*.

**Row identity with shortcuts** *(build ruling)*: within this view key a rendered row by `(group id, quest id)`, with
stable group ids for Active, The way, Story and each trader, independent of translated headings. Selection remains
one quest id, shared by every occurrence. Only the same instance travels; an instance that leaves fades in its own
group, and an instance newly appearing elsewhere enters there. Never move a duplicate from another group to fill
its place. Keep keyboard focus on its surviving instance and use §3's recovery when it leaves.

## 13. Texts

New English texts for the player. Each goes into its `<Name>Texts.resx` and every supported and in-translation
language (docs/LANGUAGES.md), with whole sentences, named placeholders and plurals in the text. Texts named as
today's are reused.

| where | text |
| --- | --- |
| the view's word | Quests |
| quest card, link | In the quest web → |
| trader strip, a portrait's tooltip | {trader}: show only this trader's quests |
| trader strip, Story | Story · tooltip: Story chapters |
| filters | Active · Available · Locked · Done · Kappa |
| goal rows | Kappa: {done} of {all} done, {left} to go · Lightkeeper: {done} of {all} done, {left} to go |
| goal buttons | Show the way · Clear the way |
| search, placeholder | Search quests, objectives, items, unlocks, maps |
| search, accessible name | Search the quests |
| search, count | {quests} quests and {unlocks} unlocks match "{text}" (plurals: 1 quest, 1 unlock) |
| quest occurrence, item status | Chosen |
| web tile, relationships | Needs: {quests}. Leads to: {quests}. · use localized None for an empty list |
| a conditional need | {quest}: {statuses} · statuses use localized Started / Completed / Failed / Not started; alternatives use a localized list |
| an automatic quest handoff | Quest details: {quest} |
| list, groups | Unlocks · The way, in order · Active · Story |
| list, a trader's group | {trader} · {done} of {count} done · with some not followed: {trader} · {done} of {count} done · {n} can't follow |
| an unlock's row | {trader} · loyalty {level} · after {quest} |
| state marks' tooltips | Active · Available · Locked · Done |
| marks' tooltips | Needed for Kappa · Needed for Lightkeeper |
| honest states | Story progress isn't in the game's log · Not in the game's log yet |
| web, heads | Needs · and before · This quest · Leads to · and after |
| web, the way's heads | Open now · Then · The goal · Last on the way · Step {n} |
| web, more | + {n} more |
| web, a tile | {trader} · {level} · tooltip: {quest} · {trader} · level {level} · {state} |
| web, accessible name | The quest web: scroll, or drag to move it |
| the way's line, Kappa | To finish Kappa: {goalQuests, plural, one {# Kappa quest} other {# Kappa quests}} and {otherQuests} they need, {total} in all ({byTrader}; {open} open now) |
| the way's line, Lightkeeper | To finish Lightkeeper: {goalQuests, plural, one {# Lightkeeper quest} other {# Lightkeeper quests}} and {otherQuests} they need, {total} in all ({byTrader}; {open} open now) |
| the way's line, unlock | To unlock {item}: {remaining, plural, one {# quest to go} other {# quests to go}} ({byTrader}; {open} open now) |
| the way's line, quest | To reach {quest}: {remaining, plural, one {# quest to go} other {# quests to go}} ({byTrader}; {open} open now) |
| the way's trader-count entry | {trader} {count} |
| the way's buttons | Show all {n} · Show the next steps · Clear the way |
| details, under the name | {trader} · from level {playerLevel} · loyalty {loyaltyLevel} · needed for Kappa · needed for Lightkeeper |
| details, state lines | Active · from the game log, {date} (today's) · Done · from the game log, {date} · Done · because {quest} needs it (reuse today's implied source) · Failed · from the game log, {date} (reuse today's failure/source) · Available · start it at {trader} · Locked · needs {quests} · Locked · from level {playerLevel} |
| details, a story chapter's trader | Story |
| a story step's name (planned, `QuestViewStoryPart`; English only while German is paused) | {chapter} · part {number} |
| details, sections | Needs · Objectives · Bring (today's) · Unlocks (today's) · Where this comes from |
| details, needs | Nothing: the first of its line. · Level {playerLevel} · {trader} loyalty {loyaltyLevel} |
| details, unlocks | No further quests. · for sale at {trader}, loyalty {level} · barter at {trader}, loyalty {level} |
| details, sources | as the quest card (DESIGN.md, "Quest cards", *Sources differ*): Sources differ · The wiki says {value} · Wiki {value} · tarkov.dev {value} · showing the wiki's · Wiki: {value} · tarkov.dev: {value} · showing tarkov.dev's |
| details, where facts come from | Your own games first, then the wiki, then tarkov.dev; places from the game's own files count as your games do. Where they disagree, it says Sources differ and which is shown. Pictures from the wiki, each with its author and licence. (§11) |
| a ticked objective | Done · ticked by you, {date} (today's) |
| raid brief | Raid brief · From the wiki · {licence} |
| a source mark | [{n}] · tooltip: Wiki: {section} · accessible name: Source for line {n}: wiki, {section} |
| a picture's credit | Picture: {author} · {licence} · from the wiki |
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

The way's four lines are whole sentence templates, not fragments to concatenate. `{goalQuests}` counts remaining
flagged quests, `{otherQuests}` the additional prerequisites, `{total}` their distinct union, `{remaining}` an
unlock/quest way's count, and `{open}` its active/available count. A trader-count entry is its own `{trader} {count}`
text; the ordered entries form the `{byTrader}` list in each whole sentence *(spec ruling: named formatter boundary)*.
Words the game or data name (traders, quests, items, maps, places) come from the data in its language, as today.

**Formatter contract** *(build ruling)*: format each trader/count entry first, then join entries with a localized
list-separator resource (English `, `), in the order specified in §3. Supply the resulting list as `{byTrader}`;
use whole-sentence variants without that placeholder and its separator when the list is empty, retaining the
`{open} open now` part. Zero remaining quests uses the existing plural templates; there is no success or blocked
message. Use the same localized list formatter for quest/status relationship lists, with a separate alternatives
separator (English ` or `) for acceptable statuses. The ordinary `Not started` state reuses today's
`SessionTexts.QuestNotStarted`; no new guessed-state text is introduced.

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
