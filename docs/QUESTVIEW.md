# Shturmap quest view

The quest view approved on 2026-12-12 (owner, 2026-12-12, from the quest view mock-up (v8) kept by the owner, with
raid layout A), after eight rounds of a clickable mock-up from 2026-12-11. It answers what a quest needs, what it
leads to and what is left on the way to an unlock, Kappa or Lightkeeper, and in a raid it shows the quest at hand
beside the map. This document binds for the quest view until each part is built; as a part lands, its text moves into
docs/DESIGN.md and leaves here. Where this document and DESIGN.md disagree, this one wins for the quest view, and every
such place is marked **Departs from DESIGN.md**, with the section named.

**Where this document is silent, DESIGN.md and docs/REDESIGN.md hold**: the look (colours, type, grounds, shapes and
motion rules) is REDESIGN.md's, not the mock-up's older Field kit look; behaviour, placement, states and texts not named
here stay as DESIGN.md describes them. The mock-up's own colours and fonts are not a reference. Look values the
mock-up does not settle for the restyled look are chosen here and marked *(spec ruling)*; they are not owner
decisions. What the mock-up fakes is listed at the end (§14); what is still open before building is listed in §11.

Every size is DIP at 100 % text size (CSS px in the mock-up) and follows the text-size setting (DESIGN.md §4, *Text
size*). Every example name in this document is invented, as in the mock-up.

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
  to tick an objective (DESIGN.md "Quest cards", *Ticks*).

## 2. Entry points

- **QUESTS beside PLAN | DESK** at the rail's head: three words, `Plan | Desk | Quests`, one frame, the chosen word's
  bar travelling as REDESIGN.md §4 and §6 describe for PLAN | DESK (owner, 2026-12-11; approved 2026-12-12).
  **Departs from DESIGN.md**, §4 principle 3 (two words, two views out of a raid). The status bar's mode chip says
  `Quest web` while it shows (REDESIGN.md §9 adds this chip text).
- **A quest card's link**: `In the quest web →` after `Wiki page ↗` at the card's foot opens the view with that quest
  chosen (out of a raid). **Departs from DESIGN.md**, "Quest cards" (a link to the wiki page, nothing else).
- **In a raid**: a book button on each quest's head in the raid card pins that quest's details (§8); a click on the
  quest's name holds its quest card, as DESIGN.md "Quest cards" has it *(build ruling)*; the `Quest details` button at the map's top right (16 DIP from the top, 164 DIP
  from the right, clear of the map buttons) reopens closed details. Nothing in the raid needs them.
- **Leaving**: PLAN or DESK, or Esc while nothing else is open (a picture), goes back to Plan. A raid
  loading takes the window from the quest view as it does from the desk (REDESIGN.md §6, *The desk becomes the raid
  card*: the rail as from Plan, the view fades out over the raid's map, 252 ms out) *(spec ruling)*; the raid's end
  goes back to Plan, as today.

## 3. The list (the rail)

The rail keeps its 384 DIP width. From the top:

- **Fixed** (does not scroll): `Plan | Desk | Quests`; the trader strip; the state filters; the two goal rows.
- **The trader strip as a filter**: today's strip (one portrait per trader, the figure its active quests' count). A
  click shows only that trader's quests and marks the portrait held; another click, or another portrait, lifts or moves
  it. Tooltip `{trader}: show only this trader's quests`. After the traders, a `Story` button with the book glyph
  (tooltip `Story chapters`) shows only the Story group. In the view the strip filters; it does not hold Plan's focus.
- **State filters**: chips `Active`, `Available`, `Locked`, `Done`, `Kappa`, any number at once; a quest shows when it
  matches any chosen chip (Kappa: needed for Kappa). Chip 24 DIP high, a 1 DIP `Line` frame, 2 DIP corners, words in
  button style (Segoe UI Variable Text semibold 11), `Muted`; chosen: `Raised`, `Ink`, a 3 DIP neutral `Amber` bar
  along its foot *(spec ruling: PLAN | DESK's chosen look)*.
- **Goal rows**: `Kappa: {done} of {all} done, {left} to go` and the same for `Lightkeeper`, each on `Panel` with
  `Show the way` at its right (`Clear the way` while that goal is drawn, its row then with a 3 DIP neutral `Amber` bar
  at its left). Counts take only quests the logs can follow.
- **Scrolling part**, in this order, each group on its own ground with a plain ruled head (REDESIGN.md §4):
  1. while a search is typed: one line, `{n} quests and {m} unlocks match "{text}"`, then the `Unlocks` group (§4);
  2. while a way is drawn: `The way, in order`, every quest on the way in its order (§6);
  3. **`Active`** (owner, 2026-12-12; not in the mock-up): every quest the player has active, from all traders, in
     level order, the same row as elsewhere with the trader's portrait letter visible at its right. A shortcut, not a
     move: the trader groups below stay complete, with active rows still marked there, so a trader's count and line
     read whole. Absent when nothing is active. It follows the filters and the search as every group does *(spec
     ruling)*; the `Active` chip stays;
  4. `Story`: story chapters, which belong to no trader (owner, 2026-12-12; approved from the mock-up);
  5. one group per trader in the strip's order, head `{trader} · {done} of {count} done`, plus ` · {n} can't follow`
     where it has quests the logs can't follow (those stay out of both counts). Rows by level.
  A group with nothing to show after filters and search shows no ground.
- **A row**: type glyph, name (13 semibold `Ink`, trimmed with "…"), Kappa and Lightkeeper marks, level (12, `Muted`,
  tabular), state mark; under the name, for a quest the logs can't follow, its words (§3, *Honest states*, 11,
  `Muted`). Rows 7 DIP above and below and 10 DIP either side, as REDESIGN.md §4. Marks: `K` and `L`, 9.5 bold in a
  1 DIP `LineStrong` frame with 2 DIP corners. State marks: active a filled 9 DIP square in neutral `Amber`;
  available an open 7 DIP square with a 1.5 DIP `Ink` edge; done a check in `Muted`; locked a padlock in `Muted`. Done
  and locked names are `Muted`. Tooltips name the state (`Active`, `Available`, `Locked`, `Done`) and the marks
  (`Needed for Kappa`, `Needed for Lightkeeper`).
- **Chosen row**: `Raised`. Under the pointer: the linked fill, neutral `Amber` at 8 % (REDESIGN.md §2). A quest on the
  drawn way outside the way's own group: its name underlined in neutral `Amber`, 3 DIP below the baseline.
- **Choosing**: a click, Enter or Space on a row chooses the quest: the web and the details follow. The list holds no
  hover card; the details are the quest's card here *(as the mock-up)*.
- **Re-orders** (filters, search, a quest becoming active or done) move as REDESIGN.md §6 *A list re-orders*; the
  rule for lists under the pointer holds (owner, 2026-12-12): one that comes from the logs while the pointer is over
  the list waits until the pointer leaves; the player's own actions (a filter, a search, a chosen way) move at once.
- **Honest states** (owner, 2026-12-12; approved from the mock-up): a story chapter says `Story progress isn't in the
  game's log`; a quest known only to the wiki says `Not in the game's log yet`. Wherever a state would stand (row,
  tile, details) these words stand instead: no state mark, no lock, no completion, no level-gate guess. They are in no
  Kappa or Lightkeeper count and in no trader's done count.

## 4. Search

- **One field** at the top of the map's place: 32 DIP high, at most 520 DIP wide, a 1 DIP `LineStrong` frame on
  `Panel`, 2 DIP corners, the search glyph in `Muted`, placeholder `Search quests, objectives, items, unlocks, maps`
  (accessible name `Search the quests`); focused, the 2 DIP focus ring (REDESIGN.md §2).
- **What it searches**: quest names, traders, objective texts, maps, items and unlocks (what a quest's completion lets
  a trader sell or barter). Every typed word must appear, in any order, case ignored.
- **What it does**: matching quests fill the list (with the filters) and light in the web (the linked fill); matching
  unlocks get the `Unlocks` group, one row each: the item's cell, its name, `{trader} · loyalty {n} · after {quest}`
  and `Show the way`. When exactly one unlock matches and the text holds a word of three characters or more, its way
  is drawn at once and its quest chosen. When no unlock matches, a drawn unlock's way is cleared (Kappa's and
  Lightkeeper's stay). Otherwise, if the chosen quest doesn't match, the first match is chosen.
- Typing keeps the focus and the caret at the end; the list moves as the player's own action (§3).

## 5. The web

The map's place, under the search, holds the web and the details: side by side, the details a column 440 DIP wide
at its right (a 1 DIP `Line` rule between); in a window narrower than 1100 DIP, stacked: the web the upper 44 %,
the details the lower 56 % (a `Line` rule between). Ground `Ground`.

**Around one quest** (no way drawn): columns left to right, each with its head 8 DIP from the top:

| column | holds | head |
| --- | --- | --- |
| −3, −2 | what the needs need, up to three steps back | `and before` |
| −1 | what it needs | `Needs` |
| 0 | the chosen quest | `This quest` |
| 1 | what it leads to | `Leads to` |
| 2 | what those lead to | `and after` |

- **What fits**: only as many columns as stand side by side, at least 3, `floor((width − 20) / 200)`; the farthest go
  first (the farther of the two ends; at equal distance the far left). Nothing stands cut at an edge.
- **Columns**: width between 200 and 240 DIP, `(width − 20) / columns`; tiles 30 DIP narrower than their column,
  the columns centred. In a column, tiles 8 DIP apart, the column centred in height, its top at least 32 DIP down,
  in level order; a column holds at most `max(3, floor((height − 40) / (tile + 8)))`, and one more than that ends in a
  `+ {n} more` tile (28 DIP high, a 1 DIP dashed `LineStrong` frame, `Muted`).
- **Scrolling**: when the web is wider than its place, the chosen quest stands in the middle; when it sits below the
  fold, it is scrolled to the middle. The wheel scrolls; a drag on empty space moves it (a grab pointer). A fade of
  `Ground` at the right (48 DIP) or foot (40 DIP) says more lies there, while it does.

**Tiles**: 56 DIP high (104 DIP for all of a web that holds a quest the logs can't follow, so its words fit), `Panel`,
a 1 DIP `Line` frame, 2 DIP corners, padding 4 × 8: type glyph; name (12.5 semibold, up to two lines); under it
`{trader} · {level}` (11, `Muted`) or the honest words; at the right the K / L marks over the state mark. Tooltip
`{quest} · {trader} · level {level} · {state}`. A click, Enter or Space chooses it.
- Chosen: `Raised` with a 1.5 DIP neutral `Amber` outline. On the drawn way: a 1 DIP neutral `Amber` frame. Active:
  a 1 DIP `LineStrong` frame. A search match: the linked fill. Done: name and glyph `Muted`; locked: name `Muted`
  *(spec ruling: words step back instead of the mock-up's 55 % opacity)*.

**Lines**: from what is needed (the tile's right middle) to what needs it (the left middle), a curve whose bends sit
halfway, at least 12 DIP out. A line to or from the chosen quest, or any line on a drawn way: neutral `Amber`,
2.5 DIP; the rest `LineStrong`, 1.5 DIP. Lines are drawn only between tiles shown.

## 6. Kappa, Lightkeeper and the way to an unlock

- **The way**: every unfinished quest the goal still needs, all the way back across traders (for Kappa or
  Lightkeeper, every unfinished quest needed for it, with everything they need); done quests are not on it.
- **Its order**: each quest after everything it needs; at the same step, what is open now (active or available)
  first, then by level. The list's `The way, in order` and the web follow it.
- **Its line**, at the search's right: `To {what}: {count} ({trader} {n}, …; {open} open now)`, traders most first;
  `{what}` is `finish Kappa`, `finish Lightkeeper`, `unlock {item}` or `reach {quest}`; `{count}` is `{n} quests to
  go`, or for a goal `{g} Kappa quests and {o} they need, {n} in all`. With `Clear the way` beside it.
- **Choosing a goal** chooses its first quest that isn't locked (Kappa, Lightkeeper) or the unlock's quest.
- **A way of up to 12 quests is drawn whole**: one column per step, left to right, heads `Open now`, then none, the
  last `The goal` (an unlock) or `Last on the way` (Kappa, Lightkeeper).
- **A longer way starts with its next steps** (owner, 2026-12-11; approved 2026-12-12): what is open now, and each
  quest that needs only those (or nothing else on the way), as two columns `Open now` and `Then`; `Show all {n}`
  (the whole way's count) beside the line, and `Show the next steps` back.
- **Show all** lays the way out top to bottom so it always fits the width: per step a head (`Open now`, then
  `Step {n}`) and its quests across the width in rows, tiles 176 DIP wide, 14 DIP apart, the rows centred, 18 DIP
  between steps; it scrolls down. Within a step the quests follow the order of what they need (two sweeps, each tile
  at the mean place of its needs in the steps above, needs elsewhere last). Lines run downward from a tile's foot to
  the next one's top; a line to the next step is neutral `Amber` 2.5 DIP, one that skips steps `LineStrong` 1 DIP at
  60 %, so the near ones read first. Columns of the shorter forms get the same two sweeps.
- **Progress** stays in the goal rows (§3); nothing celebrates or counts beyond them.

## 7. The details (out of a raid)

The chosen quest, in the details column, padding 12 × 16, scrolling inside. In order:

1. **Head**: the trader portrait (40 DIP; the book glyph for a story chapter), type glyph and name (Segoe UI Variable
   Display semibold 16, the card name's role), `{trader} · from level {n} · loyalty {n}`, then ` · needed for Kappa`
   and ` · needed for Lightkeeper` where they hold; the state line in the quest card's state style: `Active · from
   the game log, {date}`, `Done · from the game log, {date}`, `Available · start it at {trader}`, `Locked · needs
   {quest}, {quest}` (the unfinished ones) or `Locked · from level {n}`, or the honest words. For a story chapter
   `Story` stands for the trader.
2. **The raid brief** where the quest has one (§9): directly under the head, always.
3. **Needs**: a chip per needed quest (type glyph, name, state mark; 26 DIP high, `Raised`, a 1 DIP `LineStrong`
   frame; on a drawn way a neutral `Amber` frame; done `Muted`), or `Nothing: the first of its line.`; then `Level
   {n} · {trader} loyalty {n}` (`Muted`). A chip chooses its quest.
4. **Objectives**: each with its type glyph, its text, and under it where (`{map} · {place}`) or `Done · ticked by you,
   {date}`; the pictures of its place (§10). A fact the sources disagree on carries a `Sources differ` badge (9.5
   semibold, `Ink`, a 1 DIP `LineStrong` frame, 2 DIP corners) and a line under it in `Muted`: what each source says
   and `Shown: {value}.` (example: "The wiki says 8, tarkov.dev 6. Shown: the wiki's 8.").
5. **Bring**: today's BRING rows for the quest (DESIGN.md, "Quest cards").
6. **Unlocks**: a chip per quest it opens, or `No further quests.`; a row per trader unlock: the item's cell, its name,
   `for sale at {trader}, loyalty {n}` or `barter at {trader}, loyalty {n}`.
7. **Where this comes from**: `Muted` words (§13) and `Wiki page ↗`.

A larger picture (§10) takes the details' place while open.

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
  at its right: minutes in Segoe UI Variable Display semibold 30, tabular, neutral `Amber`, `Red` in the last ten
  minutes, `Min left` beside them; no `Min in` and no rule while the details are open); NEXT and EXIT as today's glance
  pair (label column 34 DIP, rows 6 DIP above and below, distances 26), without `All {n} ↓`; then a 1 DIP `LineStrong`
  rule and the details: the mode band, the quest strip and the quest. The MAP list, THIS RAID, the summary, the bosses
  and the lists (PICKED, OPERATIONAL, COMPLETE, PROGRESS, BRING, ANY MAP, the ways out under `All {n} ↓`) give way
  while the details are open; the map still draws every way out. Padding 8 DIP above, 14 either side.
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
  the quest Nearest would show next (`After`, the next other quest in NEXT's picked-first order) if it isn't picked.
  Order: shown, after, then the picks. Each tab: a 3 × 22 DIP bar in its pick colour (neutral `Amber` for an unpicked
  quest), its name (12, wrapping to two lines), and under it a small label (9 semibold): `Pinned` with the pin mark,
  `Shown`, `After` or `Picked`. The shown tab: `Ink` words and a 3 DIP `Ink` line along its foot; the others `Muted`.
  Padding 6 above and below. Tooltip `Pin {quest} until unpinned or raid end`; accessible name of the strip `Raid
  quests; choose a quest to pin it`. A click, Enter or Space pins.
- **The quest** (padding 10 × 14, scrolling inside only past what fits, below):
  1. head: portrait, glyph and name (Segoe UI Variable Display semibold 20), `{trader} · Active · from the game log`
     (`Done` once the log says so);
  2. the raid brief (§9), under the head;
  3. `Open objectives`, with the position's age at the head's right (`Fix {age} ago`, `Muted`): each open objective
     with glyph, text, `{map} · {place}`, and at the right the distance (Segoe UI Variable Display semibold 22,
     tabular, neutral `Amber`) over its direction (11) as the quest card gives them in a raid (direction relative to
     the facing for 45 s after a fix, then map directions; height where known; principle 8). An objective with no
     place on this map (a handover, a trader's) is `Muted` with `After raid` where the distance stands. Rows 6 × 10.
  4. `Bring`: the raid's own BRING rows for the quest, without the planning prices, or `No special gear needed.`;
  5. `Landmarks`: the pictures of the open objectives' places, one set per place (two objectives at one place show it
     once), as 64 DIP high thumbnails two to a row, each with its caption (11) and credit (9.5);
  6. `Done objectives · {n}`, folded (a 28 DIP summary row); unfolded, each done objective with its done line.
  Groups 8 DIP apart; the brief 10 DIP above and below.
- **No map objective left**: `No map objectives left` over `Your map and the way out stay in view.`; the map stays.

**Which quest: Nearest and Pinned** (owner, 2026-12-12):

- **Nearest is the default.** The details show the quest of the nearest open objective with a place on this raid's
  map, across all the raid's quests, picked or not, by straight-line distance from the latest position, unrounded.
  Handovers and other objectives without a place never count. NEXT keeps its own rule (the nearest among the picks,
  DESIGN.md "Picks"), so the two can name different quests; the strip's `After` is NEXT's order.
- **The 15 m and 15 % rule**: the shown objective stays until another is closer by at least 15 m **and** 15 %, that is
  by `max(15 m, 0.15 × the shown objective's distance)` or more. An exact tie keeps the shown one. With none shown yet
  (the raid's first choice), a tie goes to the raid card's quest order, then the quest's objective order. When the
  shown objective is done (ticked) or its quest complete, the nearest remaining one is taken at once, without the
  margin. Another objective of the same quest updates the contents without changing the quest.
- **When it is decided again**: at a new position, a tick, and a quest starting, completing or failing in the log;
  never on a timer, and nothing rotates (principle 2).
- **Pinned**: a quest's name or book in the raid card, a strip tab or `Pin` pins that quest. Positions, ticks and the
  log leave it shown, also when it completes (it then says `Done`). `Unpin` returns to Nearest at once, decided afresh
  at the current position, without the margin. **A pin lasts until Unpin or the raid's end**, whichever comes first;
  every raid starts in Nearest.
- **Opening and closing**: the details open by themselves as soon as the raid has a map objective (at the raid's start,
  or later when one appears). `Close details` or Esc (with no card, flyout or picture open) closes them,
  and they stay closed through every later event of that raid; a pin is kept. `Quest details` reopens them on the
  pinned or nearest quest; a quest's name or book in the restored lists reopens them pinned to that quest. The next raid
  opens them by itself again.
- **Nothing needs input**: the details change by themselves; pin, unpin and close are optional (principle 1).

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
brief 6 DIP above and below with 4 × 8 padding. No page or picture ever rotates by itself; larger text, unfolded done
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
- **A source mark per line** (owner, 2026-12-12; approved from the mock-up): after each line `[{n}]` in neutral
  `Amber`, 11, underlined under the pointer, at least 26 × 26 DIP to hit (22 × 20 in a raid); tooltip `Wiki: {section}`;
  accessible name `Source for line {n}: wiki, {section}`. It opens the quest's wiki page at that
  section in the browser (as `Wiki page ↗` does); the app shows no wiki passage of its own *(build ruling: the brief
  is the only wiki-derived text in the app)*.

## 10. Pictures from the wiki

- **Shown to players** (owner, 2026-12-11): under each objective with a place, the wiki's pictures of that place, in
  the planning details two to a row at 16 : 9, 8 DIP apart, each in a 1 DIP `LineStrong` frame with 2 DIP corners on
  `Raised`; under each its caption (11.5, `Ink`) and `Picture: {author} · {licence} · from the wiki` (the wiki's
  CC BY-NC-SA or the file's own licence; note style). In a raid as §8 says.
- **A larger view**: a click or Enter on a picture (tooltip `Show larger (Enter)`) shows it in the details' place: head
  `{quest} · picture {k} of {n}` with `Close` (which takes the focus), the picture at 16 : 9 across the width, its
  caption and credit with `Open on the wiki ↗`, and `{objective} · {map} · {place}`. Esc, `Close` or a click outside
  closes it and returns the focus to the picture. Accessible name `Picture: {caption}`.
- **Fetched before a raid** (owner, 2026-12-11; approved 2026-12-12): the pictures of active quests are fetched when a
  quest becomes active and at Shturmap's start, so a raid needs almost no network; one not fetched yet loads in the
  raid like any other. See §11 for what must be counted first.
- **States**: loading, the frame with `Loading picture…` in `Muted` and a quiet sweep across it (1.6 s, linear,
  repeating; still with effects off); failed, the frame with the sign, `Picture didn't load.` and `Open on the wiki ↗`;
  offline out of a raid, one line in place of the frames: `Pictures need the internet; everything else here works
  without them.`; offline in a raid with none fetched: `No pictures: they were fetched before the raid only where there
  was a connection.` No empty frames.
- **Never cycling**: pictures change only with the quest or a click.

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

**Still open** (not an owner decision yet; a builder does not settle it):
- How pictures are fetched and kept (the wiki's image host refuses non-browser clients; the review window loads them
  in a browser view and writes no picture file), and the requests and bytes per player of fetching before a raid
  (DESIGN.md §3, the rule before anything that downloads more).

## 12. Motion

REDESIGN.md §6's rules hold: two easings, **out** `cubic-bezier(0.2, 0.7, 0.2, 1)` and **in-out** `cubic-bezier(0.45,
0, 0.2, 1)`; nothing with text in it is ever scaled; a change during a motion starts from what is drawn and goes to the
newest state, which takes the pointer and the keyboard at once. **With Windows' animation effects off, and in
`--snapshot` runs and a developer script's `snapshot`, every change below is instant and drawn in its end state.**

| motion | trigger | what moves | time, easing |
| --- | --- | --- | --- |
| **The view comes over the map** | QUESTS, or a quest card's link | as the desk: the view slides in from the map column's right edge; the rail changes its body; the three words' bar travels. Back: it slides out to the right | in 300 ms in-out; out 300 ms out; the rail's fades as REDESIGN.md's desk row; the bar 300 ms in-out |
| **Another quest is chosen** | a row, tile, chip, search or goal | tiles that stay travel to their new places; new tiles fade in from 6 DIP below; tiles that go fade where they were; the lines wait, hidden, and fade in once the tiles have landed; the details' new contents fade in from 6 DIP below, the old fade where they were | travel 280 ms in-out; in 180 ms out after 60 ms; out 150 ms out; lines hidden 280 ms, then fade 120 ms out |
| **The way is drawn, widened or cleared** | Show the way, Show all, Show the next steps, Clear the way | the same, every tile of the old and new web | as above (Show all moves every tile at once) |
| **The list re-orders** | filters, search, the strip's filter, a state from the log | REDESIGN.md §6 *A list re-orders*, the pointer rule of §3 | as there |
| **A larger picture opens** | a click or Enter on a picture | fades in over the details' place; closing is instant | 180 ms out |
| **The raid details open** (layout A) | by themselves, `Quest details`, a quest name or book | the details slide in from the rail's left edge over the lists | 300 ms in-out |
| **The raid details close** | `Close details`, Esc | they slide out to the rail's left edge, uncovering the lists | 300 ms out |
| **The quest in a raid changes** | Nearest decides another quest, a pin, Unpin | the new contents rise in from 6 DIP below and fade in; a copy of the old contents fades over them; strip tabs travel to their new places | 220 ms in-out; the old contents 132 ms out; tabs 280 ms in-out |
| **A picture loads** | a picture still loading | a quiet sweep across its frame, repeating; with effects off the frame stands still with its words | 1.6 s linear |

A tile that travels more than 8 DIP is drawn above those that travel less, one more than 60 DIP casts REDESIGN.md §6's
travelling shadow; at the end of every move, also a cancelled one, every tile stands at its own place, untransformed,
with nothing left raised (the mock-up's v4 found tiles left out of place after a lift). A new position changes
distances and directions at once, without motion (REDESIGN.md §6).

## 13. Texts

New English texts for the player. Each goes into its `<Name>Texts.resx` and every supported and in-translation
language (docs/LANGUAGES.md), with whole sentences, named placeholders and plurals in the text. Texts named as
today's are reused.

| where | text |
| --- | --- |
| the view's word | Quests |
| mode chip, the quest view | Quest web |
| quest card, link | In the quest web → |
| trader strip, a portrait's tooltip | {trader}: show only this trader's quests |
| trader strip, Story | Story · tooltip: Story chapters |
| filters | Active · Available · Locked · Done · Kappa |
| goal rows | Kappa: {done} of {all} done, {left} to go · Lightkeeper: {done} of {all} done, {left} to go |
| goal buttons | Show the way · Clear the way |
| search, placeholder | Search quests, objectives, items, unlocks, maps |
| search, accessible name | Search the quests |
| search, count | {quests} quests and {unlocks} unlocks match "{text}" (plurals: 1 quest, 1 unlock) |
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
| the way's line | To {what}: {count} ({by trader}; {open} open now) |
| its parts | finish Kappa · finish Lightkeeper · unlock {item} · reach {quest} · {n} quests to go · {g} Kappa quests and {o} they need, {n} in all (and the same for Lightkeeper); plurals |
| the way's buttons | Show all {n} · Show the next steps · Clear the way |
| details, under the name | {trader} · from level {level} · loyalty {level} · needed for Kappa · needed for Lightkeeper |
| details, state lines | Active · from the game log, {date} (today's) · Done · from the game log, {date} · Available · start it at {trader} · Locked · needs {quests} · Locked · from level {level} |
| details, a story chapter's trader | Story |
| details, sections | Needs · Objectives · Bring (today's) · Unlocks (today's) · Where this comes from |
| details, needs | Nothing: the first of its line. · Level {level} · {trader} loyalty {level} |
| details, unlocks | No further quests. · for sale at {trader}, loyalty {level} · barter at {trader}, loyalty {level} |
| details, sources | Sources differ · {what each source says} Shown: {value}. |
| details, where facts come from | Your own games first, then the wiki, then tarkov.dev; places from the game's own files count as your games do. Where they disagree, it says Sources differ and which is shown. Pictures from the wiki, each with its author and licence. (§11) |
| a ticked objective | Done · ticked by you, {date} (today's) |
| raid brief | Raid brief · From the wiki · {licence} |
| a source mark | [{n}] · tooltip: Wiki: {section} · accessible name: Source for line {n}: wiki, {section} |
| a picture's credit | Picture: {author} · {licence} · from the wiki |
| a picture | tooltip: Show larger (Enter) · Loading picture… · Picture didn't load. · Open on the wiki ↗ |
| pictures offline | Pictures need the internet; everything else here works without them. · in a raid: No pictures: they were fetched before the raid only where there was a connection. |
| larger picture | {quest} · picture {k} of {n} · Close · accessible name: Picture: {caption} |
| raid, the mode | Nearest · tooltip: Changes only when another objective is at least 15 m and 15% nearer; handovers excluded · Pinned · tooltip: Stays until unpinned or raid end |
| raid, buttons | Pin · tooltip: Keep this quest until unpinned or raid end · Unpin · tooltip: Return to Nearest at your current position · Close details · Quest details |
| raid, the strip | Pinned · Shown · After · Picked · a tab's tooltip: Pin {quest} until unpinned or raid end · accessible name: Raid quests; choose a quest to pin it |
| raid, the raid card's quests | the book's tooltip: Pin quest details · accessible name: Pin {quest} details |
| raid, the details | accessible name: Quest details · {trader} · Active · from the game log · Open objectives · Fix {age} ago · After raid · Bring · No special gear needed. · Landmarks · Done objectives · {n} |
| raid, nothing left | No map objectives left · Your map and the way out stay in view. |

`{date}` as the quest card writes it today ("1 Jan"); `{age}` as the status bar's last fix says it. Words the game
or data name (traders, quests, items, maps, places) come from the data in its language, as today.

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
- the look: Field kit's colours and fonts, replaced here by REDESIGN.md's;
- its own review switches (raid layouts B, C and v7, opening only when chosen, Story under a trader, the brief off or
  under the objectives, one credit line, picture states, window size, text size, contrast theme, effects, slow ×4),
  which are not part of the app; only layout A and the switches' defaults bind;
- only Plan, the raid and the quest view work; other controls show their tooltips.

The fitting measurements hold for the default contents at 100 % text with done objectives folded, in Linux Chromium;
Windows rendering, real data lengths and other languages are unmeasured.
