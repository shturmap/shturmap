# Shturmap redesign: Field kit

The redesign approved on 2026-12-11 (owner, 2026-12-11, after three rounds of a clickable mock-up). This document
binds for the redesign until each part is built; as a part lands, its text moves into docs/DESIGN.md §4 and leaves
here. Where this document and DESIGN.md disagree, this one wins for the redesign, and every such place is marked
**Departs from DESIGN.md**, with the section named.

**Where this document is silent, DESIGN.md holds**: today's behaviour, placement, states, texts, sizes and colours
(read through §2's new token values) stay as DESIGN.md describes them. That covers the layout, what each screen shows,
the principles, the cue of principle 11, the linked highlight's rules, the cards' behaviour, the map's symbols, their
meanings and placement rules, the squad grid, and every section and its order.

The visual reference is the v3 mock-up kept by the owner. It is a reference for the look, not for behaviour: what it
fakes is listed at the end. A guide-level choice made while settling this spec for building is marked *(build
ruling)*; it is not an owner decision.

## 1. What changes, in short

- The look: Field kit, an olive and canvas palette with one signal colour, chem-light yellow, for quests (§2);
  Bahnschrift for labels, titles and figures, Segoe UI Variable for running text (§3).
- Grouping: no box around every row; each group stands on a ground of its own under a tape head (§4).
- The map artwork is tinted into the olive ground; quest markers become square tags (§5).
- Motion where today a change jumps from one frame to the next: lists re-order by moving, the quest card unrolls
  beside its row, the Plan card becomes the raid card, the stash desk slides over the map (§6).
- Cards open earlier on a rest, so they are readable when today's wait is up (§7).
- The status bar's inputs stand aside while all three are found and say what to do when one is missing (§8).
- A mode chip in the status bar names the window's state (§9).
- Dark only: there is no light theme (owner, 2026-12-11; dropped in the second round).
- Reach: the app first. The website, the README, the logo and the release notes keep today's palette until a later
  decision. **Departs from DESIGN.md**, "Design system" (one set of colours for the app, the map, the README, the
  website and the release notes).

## 2. Colours

Each colour keeps one meaning. The token names stay; their values change. **Departs from DESIGN.md**, "Design system",
*Colours* (the values) and "Visual language" (gold as the one accent).

| token | hex | role (unchanged unless said) |
| --- | --- | --- |
| `Ground` | `#191B15` | the page and the map behind everything; dark collars and halos |
| `Rail` | `#1E2119` | the rail and the status bar; the gaps between and inside groups (§4) |
| `Panel` | `#252920` | the ground of a group (§4), cards, flyouts, tooltips |
| `Raised` | `#2E3328` | the selected or expanded thing (the open NEXT RAID row, PLAN \| DESK's chosen half); the raid card's head |
| `Line` | `#363B2E` | hairlines |
| `LineStrong` | `#535A45` | the stronger hairline; frames; a mode chip's frame outside a raid |
| `Cell` | `#2E3328` | the inventory cell behind item icons (the same value as `Raised`) |
| `Ink` | `#E6E1CC` | text; map labels; spawn rings, locks, switches, loose spots; the squad grid as DESIGN.md draws it |
| `Muted` | `#99977F` | secondary text; what happens after the raid or at a trader; done objectives |
| `Amber` | `#F2D737` | the one accent, now chem-light yellow: quests, objectives, distances, "on"; the desk's keep notch |
| `AmberInk` (new) | `#1A1700` | glyphs and text on the accent (a quest marker's glyph, a ticked box's check) |
| `AmberHover` | `#F6E26A` | the accent under the pointer |
| `AmberHi` | `#FAEB9C` | focus rings (a `Ground` line inside) |
| `AmberDeep` | `#D4BB1E` | the accent pressed |
| `Green` | `#7CC35A` | PMC extracts, success, an input that works |
| `Teal` | `#55B9B0` | Scav extracts |
| `Khaki` | `#C9C08A` | extracts for both sides (the split triangle) |
| `Violet` | `#B18FE0` | transits |
| `Red` | `#F0603A` | bosses, danger, the raid's last ten minutes; a missing input (§8) |
| `Sand` | `#FFFFFF` | the player: marker, trail, ping, edge badge, the player's reference, and nothing else |
| `Tape` (new) | `#E3DCC0` | the tape behind a group's head (§4), and nothing else |
| `TapeInk` (new) | `#1E2119` | a head's words on the tape |
| `SheetPanel` | `#22261C` | the map sheet's panel (maps without artwork) |
| `SheetMinor` | `#2B3023` | the map sheet's 10 m lines |
| `Pick1`–`Pick8` | unchanged | the picks: today's eight (§10) |
| `Kept`, `Pumpkin` | unchanged | the dev build's icon plate; Halloween |

The brand, logo, light-logo and website tokens (`LightGround` … `WebTealText`) stay as they are.

**Tests** *(build ruling)*: `DesignTokenTests` read one app table, DESIGN.md's table with this section's values in
place of the listed ones, and check App.xaml, every XAML and code colour literal and `Palette` against it as today;
the website's CSS and `brand\build.cs` stay checked against DESIGN.md's table. Black and white at an alpha for the
canvas weave and the two shadows (below, §4, §6) are allowed primitives, not tokens.

**Alphas** (DESIGN.md's lower-alpha rule stands): the linked highlight is the accent at 18 % behind the very thing
pointed at and 9 % behind what belongs to it; a picked row's tint is its pick colour at 12 % with a 3 DIP bar of it at
the row's left; a missing input's fill is `Red` at 14 % (24 % under the pointer, 34 % pressed).

**What lies over what** *(build ruling)*: a row's base is its group's ground (`Panel`), or `Raised` for the open NEXT
RAID row; a pick's tint lies over the base, and the linked highlight's tint over the pick's, so both read; the pick's
bar stays at the row's left in every state.

**The canvas.** The rail and the status bar carry a faint canvas weave over `Rail`: two sets of diagonal lines, 2 DIP
wide every 5 DIP, at 45° in white at 1.2 % and at −45° in black at 5 %. Nothing else is textured.

**Light and dark.** Dark only. **Contrast themes** are not part of this change. The mock-up checked that no meaning
rests on colour alone: every coloured thing also has its own shape or words.

## 3. Type

**Departs from DESIGN.md**, "Design system", *Type*, and "Visual language", *Type* (Bahnschrift everywhere; the role
sizes). Bahnschrift stays for everything set in capitals, for titles and for figures; running text, tooltips and text
fields move to Segoe UI Variable Text. Both ship with Windows. Sizes are DIP at 100 % and follow the text size as today
(DESIGN.md §4, *Text size*). Sizes on the map stay as DESIGN.md has them; only their families follow this table.

| role (today's style) | family, stretch, weight | size | case, tracking |
| --- | --- | --- | --- |
| body: the implicit text style, objective lines, card text, tooltips, text fields | Segoe UI Variable Text, regular | 13 | as written |
| names in rows and on cards (quests, items, maps in lists) | Segoe UI Variable Text, semibold | 13 | as written |
| note, secondary (`NoteText`: synopses, facts, hints) | Segoe UI Variable Text, regular, `Muted` | 12 | as written |
| section head (`EyebrowText`; on the tape, §4) | Bahnschrift, normal, bold, `TapeInk` | 10.5 | uppercase, 0.10 em |
| status word (`StatusText`, `StatusBarText`) | Bahnschrift, normal, semibold | 11.5 | uppercase, 0.10 em |
| small capitals (directions, AT THE END, a card's state line, WIKI PAGE ↗, buttons' words) | Bahnschrift, normal, semibold | 10.5 | uppercase, 0.10 em |
| title (`TitleText`: the open card's map name, the raid card's map name) | Bahnschrift, condensed (75 %), bold | 17 | uppercase, 0.05 em |
| a quest card's or item card's name | Bahnschrift, condensed, bold | 16 | as written |
| a NEXT RAID row's map name | Bahnschrift, condensed, bold | 15 | uppercase, 0.06 em |
| PLAN \| DESK | Bahnschrift, condensed, bold | 14 | uppercase, 0.16 em |
| figure (`FigureText`: counts, distances in rows) | Bahnschrift, normal, bold, `Amber`, tabular figures | 14 | — |
| the glance's distances (NEXT, EXIT) | Bahnschrift, condensed, bold, tabular | 26 | — |
| the raid clock's minutes | Bahnschrift, condensed, bold; `Ink`, `Red` in the last ten minutes as today | 54 | — |
| an item card's price | Bahnschrift, normal, bold, `Amber` | 26 | — |
| the brand in the status bar | Bahnschrift, condensed, bold | 11 | uppercase, 0.22 em |

The clock's MIN LEFT, MIN IN and its other words keep their sizes and colours. The cue's sizes (13 / 48 / 15) and the
tour's band stay; their titles are Bahnschrift condensed bold.

## 4. Shapes, grounds and grouping

**Departs from DESIGN.md**, "Design system", *Shape and spacing*, and "Visual language", *Shape* (square corners
everywhere; boxes around cards and rows). Today's density, with a box around every card and a hairline between rows,
gives way to grounds: one surface per group, which keeps what belongs together together with fewer lines (owner,
2026-12-11, chosen from three ways of grouping beside today's look).

- **Corners**: controls 2 DIP (buttons, cells, the PLAN | DESK frame, the MAP list, map buttons, floor list); cards and
  flyouts 3 DIP. No pills, no Mica.
- **Shadows**: only two: a tape's (below) and a travelling row's (§6). Nothing else in the window casts one.
- **Groups**, every section in its order and with its content as today, each on its own ground: in Plan, NEXT RAID's
  rows, PICKED, OPERATIONAL, COMPLETE, PROGRESS, BRING and ANY MAP; while a raid loads, CHECK YOUR KIT and BRING; in a
  raid, the NEXT and EXIT pair, the ways out under ALL n ↓, PICKED, OPERATIONAL, COMPLETE, PROGRESS (FIND IN RAID for a
  Scav), BRING and ANY MAP; on the desk each region (LOADOUT, POCKETS, STASH, …) and PINNED in its rail. A section
  that shows nothing today shows no ground.
- **A group's ground**: `Panel` behind every part of the group, no frame. Groups stand 20 DIP apart on `Rail`; that gap
  replaces the section head's top margin (`EyebrowText`'s), it doesn't add to it. Rows inside a group have 7 DIP above
  and below and 10 DIP either side; the group's last row has 10 DIP below in all. Pieces inside a group are cut by a
  3 DIP band of `Rail`: one quest's block from the next in the raid card (a quest's block is its head and its objective
  lines, one ground), NEXT from EXIT, and where a later effort group starts in COMPLETE (today's hairline).
- **A group's head**: the head's words on a strip of `Tape`, 1 DIP above, 7 DIP either side, none below; strip and words
  together turned −0.6° about their centre; a sharp shadow (no blur) 1 DIP right and 1 DIP down in black at 35 %. The
  ground starts at the tape's vertical middle, and the group's first row follows the tape directly. An action at the
  head's right (CLEAR PICKS) stays words in the accent, off the tape.
- **The open map's card in Plan**: its head (the map's name, the summary, raid length and bosses) stands on the rail,
  without a ground; its groups follow.
- **The raid card**: its head (the map's name, the side, the clock and the rule) on `Raised`, 12 DIP top, 14 DIP either
  side, 10 DIP at its foot; the summary and bosses under it on the rail; then its groups.
- **Cards and flyouts** (quest, item, the input help): `Panel`, a 1 DIP `LineStrong` frame, 3 DIP corners; a held or
  pinned card keeps its 1.5 DIP accent frame.
- **PLAN | DESK**: a 1 DIP `LineStrong` frame; the chosen half on `Raised`, its word in `Amber` as today, the other in
  `Muted`; a 4 DIP accent bar along the chosen half's foot (§6 moves it).
- **The open NEXT RAID row**: `Raised`, with the 3 DIP accent bar at its left, as today.
- **Item cells, need cells**: `Cell`, 1 DIP `LineStrong`, 2 DIP corners; a key's cell keeps its 2 DIP ink bar at its
  foot. In rows the cells' frames are left out.
- **Trader portraits**: grey (no colour), in their thin frame.

## 5. The map

- **The artwork is tinted into the olive ground** (owner, 2026-12-11, from two ways: tinted, or receded as today with
  only Shturmap's own drawing changed). **Departs from DESIGN.md**, "Visual language", *Map artwork recedes*: the 38 %
  colour, 85 % brightness and the amber-clearing filter (`ArtworkColors`) give way to one tint. Each artwork pixel's
  lightness `y = 0.33 R + 0.50 G + 0.17 B` (sRGB values 0–1, alpha kept) becomes `R = 0.06 + 0.72 y`,
  `G = 0.07 + 0.75 y`, `B = 0.05 + 0.55 y`: black becomes `#0F120D`, white `#C7D199`. No hue of the artwork is left to
  compete with a symbol, so the amber-clearing step goes.
- **Maps without artwork** (sheets) draw on `SheetPanel` with `SheetMinor` lines.
- **The squad grid** stays as DESIGN.md draws it ("Map drawing", *The grid*: lines, keypad, strips, the reference in
  every square with its halo and omissions, the player's reference), in `Ink` as today.
- **Quest markers are square tags** (**departs from DESIGN.md**, "Map drawing": quest markers are discs). Every quest
  objective's marker takes the square, joined and tabbed ones and places it may be among them: a 26 DIP square of the
  accent, the type glyph 16 DIP in `AmberInk` at its centre, on a 34 DIP square collar of `Ground` at 75 %. A picked
  quest's tag takes its pick colour, with a 1.5 DIP ring of it as a 32 DIP square (3 DIP outside the tag's edge, on the
  collar), and its name in the pick colour on the labels' usual halo. A done objective's marker is a 16 DIP square in
  `Muted` with its check, where today's small disc is. The visible square is the hit area and the layout bound (repel,
  labels, leaders); badges keep their places at the square's corners (floor upper right, count lower right, OPT upper
  left) and their sizes; overlap priority is unchanged. Extracts, transits, bosses, spawns, locks, the "?" plate and
  the floor badges keep their shapes; their colours follow §2.
- **The player** is `Sand`, now white; the pointed-at objective's rings are the accent, as today.

## 6. Motion

Motion shows where a thing went when the window changes, instead of a jump from one frame to the next (owner,
2026-12-11). Within principle 2's "what helps the eye follow a change", these join the motions DESIGN.md "Design
system", *Motion* lists (**departs from DESIGN.md** there, which lists the app's motions).

- **Nothing with text in it is ever scaled** (principle 11). Things move, uncover or fade.
- **Two easings**: **out** `cubic-bezier(0.2, 0.7, 0.2, 1)` for what arrives, leaves or fades; **in-out**
  `cubic-bezier(0.45, 0, 0.2, 1)` for what travels from one place to another. Every motion below names one; there is no
  third.
- **Effects off and snapshots**: with Windows' animation effects off every change below is instant, as for today's
  motions; waits (§7) stay as they are. In a `--snapshot` run and a developer script's `snapshot`, the window is drawn
  in its end state, as with the effects off.
- **Interrupted motion**: a change that comes while a motion runs starts from what is drawn at that moment and goes to
  the newest state; what the newer state no longer holds fades out from where it stands. The newest state takes the
  pointer and the keyboard at once. A card's open and close reverse from where they stand. A raid loading ends every
  running motion at its end state, then plays its own.
- **Identity**: a quest is one row wherever it stands, so a quest moving from COMPLETE to PICKED travels; a section head
  travels with its group; a group's ground follows its rows; an emptied group's ground and head fade out as its last
  row goes. A row's cells, pen and glyph travel with it. On the map, only a marker that leaves the scene fades; one
  hidden by overlap or out of view simply isn't drawn, as today. A marker's label and badges fade with it.
- **Under the pointer** *(build ruling)*: a re-order the player made (a pick, an unpick, a tick, an untick) moves at
  once, also under the pointer. A re-order from anything else (new data, the effort order, NEXT RAID's ranking) waits
  until the pointer has left the list, then moves. **Departs from DESIGN.md**, "Quest cards", *The lit row comes into
  view* ("a list never moves under the pointer"): the player's own changes are the exception.
- **A new fix** changes distances and directions at once, without motion, as today; only a change of the objective
  NEXT names moves (below).

| motion | trigger | what moves | time, easing |
| --- | --- | --- | --- |
| **A list re-orders** | a pick, an unpick, a tick, an untick; a quest leaving (completed, failed, nothing left on the map); new data; the effort order; NEXT RAID's ranking (see *Under the pointer*) | every row that keeps its identity travels from its old place to its new one; the rows around it make room and close the gap. A row travelling more than 8 DIP is drawn above those travelling less; one travelling more than 60 DIP casts a shadow (0, 6 DIP, blur 10, black at 40 %) while it travels. A new row or head fades in from 6 DIP below its place; a row that goes fades where it was. A marker that leaves the map fades; a newly picked marker's fill fades in from 25 % | travel 280 ms in-out; in 180 ms out after 60 ms; out 150 ms out; a marker's fade 300 ms out; a pick's fill 280 ms out |
| **A card opens** (quest or item) | a rest (§7) or a click | from a rail row: the card stands in its column (left edge 10 DIP right of the rail) and begins as a strip as tall as the row, level with the row's top; it unrolls downward to its full height and moves to its place (today's `CardPlace`: 10 DIP above the row, clamped to the room). From a map marker: the same, beside the marker where today's card stands, the strip as tall as the marker's collar and level with its top. A nested card: the same, from the row on the parent card that opened it, where today's nested card stands. It fades in over the first 66 ms. One movement: the switch's, with the row in place of the previous card (owner, 2026-12-11) | 220 ms in-out; the fade 66 ms out |
| **A card switches** | another row's or marker's card replaces it (§7), quest or item, either way | the card moves from its old place to the new one and takes the new card's height, uncovered or covered from its foot; the new contents are there from the start, under a copy of the old contents that travels with the card and fades; the new card takes the pointer and the keyboard at once | 220 ms in-out; the old contents' fade 132 ms out |
| **A card closes** | leaving it (§7), Esc, a click on nothing, a click on its quest | the mirror of the open: it rolls up into a strip as tall as its row (or marker's collar), level with it, fading over the last 66 ms. If the row has gone, scrolled out of view or moved, it rolls up where it stands and fades. A nested card's children close with it, each the same way. Closes at a step into a raid and when the pointer goes past `CardReach` are instant | 220 ms in-out; the fade 66 ms out |
| **An objective is ticked or unticked** | a click on its box (only a change of the tick, not the pointer passing) | ticked: the check draws in along its stroke, the line steps to `Muted`, and "Done · ticked by you, …" stands at once. Unticked: the check draws back out, the line returns to its colour, the done words go at once. A lit done row keeps DESIGN.md's full-strength rule | check 200 ms out; colour 180 ms out |
| **The Plan card becomes the raid card** | a raid loading takes the window from Plan; back to Plan when the raid ends or its loading is cancelled | what both pictures share travels as one piece from its old place to its new one, above both: the map's name, the MAP list, the summary, each quest's row to its block's head; travellers stay opaque until 55 % of their way, then fade as they land. The old rail fades out; the new one fades in under the travellers. The map's old picture fades over the new one; the mode chip drops in from 6 DIP above; the player's reference (the map's top-left YOU readout) fades in, only if a position is shown. It plays under the RAID LOADING cue, which covers only the map (owner, 2026-12-11) | travellers 420 ms out; old rail 147 ms out; new rail 231 ms out from 105 ms; old map 252 ms out; chip 180 ms out from 126 ms; YOU 210 ms out from 168 ms |
| **The desk becomes the raid card** | a raid loading takes the window from the desk | the rail as above (the MAP list travels; the rest fades); the desk fades out over the raid's map | as above; the desk 252 ms out |
| **Plan to the stash desk and back** | PLAN \| DESK, or a stash screenshot opening the desk | the desk slides over the map from the map column's right edge; the rail keeps PLAN \| DESK, the MAP list and the trader strip and changes its body as above; PLAN \| DESK's bar travels to the other word. Back: the desk slides out to the right, uncovering the map, and the bar travels back | desk in 300 ms in-out; desk out 300 ms out; the rail's fades scaled to 300 ms (old rail 105 ms, new rail 165 ms from 75 ms); the bar 300 ms in-out |
| **NEXT names another objective** | ticked, reached, or another now nearest after a fix | NEXT's objective line and its distance slide up 16 DIP and fade; the new ones rise in from 16 DIP below; NEXT's label and EXIT stay. On the map the guide line's end travels to the new objective | out 150 ms out; in 180 ms out after 40 ms; the guide line 260 ms in-out |
| **An input shows or stands aside** | the inputs' state changes (§8) | the inputs shown slide in from 18 DIP to the right and fade in; when they stand aside they slide out the same way | in 180 ms out after 60 ms; out 150 ms out |
| **The input help opens and closes** | a click, Enter or Space on the missing input; Esc, CLOSE, a click outside, recovery (§8) | the flyout drops from under the input: it is uncovered from its top while it moves 4 DIP down into place; closing, it is covered back up to its top and fades to 60 % before it goes. The input's chevron turns at once | 160 ms out, both ways |

Instant, as today: loading becoming the raid (the clock appears in the raid card's head), a transit (under its cue),
and everything at Shturmap's start. At a raid loading, PLAN | DESK goes with the old rail.

## 7. Card timing

- **Opening on a rest**: on a quest's or an item's row in the rail, or a marker on the map, with no card held, a card
  opens after the pointer has rested 0.43 s and is fully open at 0.65 s, when today's card appeared (owner,
  2026-12-11). **Departs from DESIGN.md**, "Quest cards", *Hover* (0.65 s). The trade-off was named when it was chosen:
  DESIGN.md set 0.65 s because the study log showed 62 % of cards opened from lists closed within a second, opened by a
  pointer only passing over; opening at 0.43 s opens more of those. The owner chose the earlier, readable card knowing
  it.
- **Replacing a held card** keeps today's full rest, 0.65 s from the rail or the map, 0.4 s on a card, then the switch.
- **On a card** (a nested card from a row on a card): 0.4 s as today, then the open of §6.
- **Switching** down a list after 0.12 s, as today, with the switch of §6 (§6, *Interrupted motion*, if one runs).
- **Closing** 0.35 s after the pointer has left both the card and what it was opened from, as today, then the close of
  §6. A held card, `CardAim`, `CardReach` and the other closing rules stay as DESIGN.md has them.

## 8. The status bar's inputs

**Departs from DESIGN.md**, "Screen anatomy", *Status bar* (three lights always shown, gold when something needs
attention).

- **Each input is found, on its way or missing.** Found: logs read, the screenshots folder watched, game data loaded
  fresh. On its way: today's words while Shturmap looks or loads ("Looking for the game…", "Looking for screenshots…",
  "Loading game data…"). Missing: logs, the *No game* states (no game found, or no log sessions yet); screenshots, the
  folder doesn't exist ("No screenshots yet" today); data, no game data after a failed load, or the saved copy in use
  after a failed download ("Data (offline copy)").
- **What shows**:
  - all found: nothing at the status bar's right but the three buttons;
  - one or more on its way and none missing: only those, each its word in `Muted` with today's tooltip, no light, no
    help;
  - one or more missing: all three, in their order. A found one is its square light in `Green` and its word (LOGS,
    SCREENSHOTS, DATA), as today; one on its way, its word in `Muted`; a missing one is a button (below);
  - a menu screenshot being read while all are found: only SCREENSHOTS · READING (DESIGN.md, *Status bar*), standing
    aside when the reading is done; with one missing, the screenshots input of the three says READING as today.
- **The missing input**: a button 28 DIP high, at least 28 DIP wide: a 1 DIP `Red` frame, `Red` at 14 % inside (24 %
  under the pointer, 34 % pressed), Windows' warning sign (Segoe Fluent Icons `E7BA`) in `Red`, its problem in words
  in `Ink`, and a chevron (`E70D`, `E70E` while its help is open). It takes the keyboard focus like any button, with
  the usual focus ring.
- **When the bar is narrow**, it gives way in this order, with today's 40 DIP of spare room before anything comes back:
  the found and on-its-way inputs' words (their squares stay); the last fix trims, then goes; a missing input's words
  trim with "…" (its sign and chevron stay, 28 DIP at least); the raid state trims. The brand, the mode, the chip and
  the three buttons never give way.
- **The help**: a flyout under its input, its right edge on the input's right edge, kept 8 DIP inside the window, 360
  DIP wide, no taller than the room less 16 DIP (then its text scrolls inside); text wraps. `Panel`, a 1 DIP
  `LineStrong` frame with a 2 DIP `Red` top edge, 3 DIP corners: the sign and the problem as its title (Bahnschrift
  condensed bold 15), one line of what it means (`Muted`, 12.5), numbered steps (13), and its buttons (30 DIP high,
  Bahnschrift semibold 11 uppercase). An action is filled with `Ink`, words in `Ground`; CLOSE is always a plain
  button. The first button has the focus when the help opens; Tab and Shift+Tab move between its buttons as in any
  dialog. One help at a time. Esc, CLOSE, a click outside it or another click on its input close it and give the focus
  back to the input. It never opens by itself.
- **Recovery**: when its input is found again while the help is open, the help closes; if the focus was in it, the
  focus goes to the status bar's help button (?). An action that fixes the input (below) ends the same way.
- **No new colour**: a missing input is `Red` (danger) with its sign and words (owner, 2026-12-11).
- **The helps** (texts in §11):
  - *Logs*: what it means, three steps, CHOOSE GAME FOLDER… (today's action, DESIGN.md §4, *No game*), CLOSE.
  - *Screenshots*: what it means, two steps, CHOOSE SCREENSHOTS FOLDER… (below), CLOSE.
  - *Data*: the title is the input's words; the line is today's explanation of that failure (`LoadProblem`'s words, as
    the data tooltip and notice say them); the steps are today's advice for it. A failure that is tried again by itself
    (no connection, a timeout, 5xx or 429, a page in place of the data, and the offline copy, which follows one of
    them) adds the retry step and TRY AGAIN NOW. One that isn't (another answer, data Shturmap can't read, a disk
    problem) has neither; where today's advice asks for a report, the help adds REPORT IT…, which opens the Report
    dialog as the notice's link does.
- **TRY AGAIN NOW** (new; owner, 2026-12-11): downloads the game data at once, as the retry schedule's next try would
  (DESIGN.md §8, *Asking again*): it asks only for what is missing or older than its keep time. While it runs the
  button reads TRYING… and is disabled; CLOSE and Esc still close the help, and the try goes on. If it succeeds, the
  data loads as after any download, the schedule starts over, and the help closes (*Recovery*). If it fails, the help
  stays open and its line and steps become the new failure's; the schedule keeps its next try (a press counts as a try
  only when it succeeds). **Departs from DESIGN.md**, §8, *Asking again*: until now only the schedule asked again.
- **CHOOSE SCREENSHOTS FOLDER…** (new; owner, 2026-12-11; in the screenshots help, while the folder isn't watched, and in
  settings): opens Windows' folder picker, starting in Documents. Any existing folder counts. The chosen folder is
  saved (`screenshotsFolder`), wins over the Documents one, and is watched at once, without a restart: from then on its
  new screenshots are read exactly as the Documents folder's are (file names for positions; menu screenshots as §2
  allows). If it holds no screenshot named as the game names one, a notice says so once, and it is watched all the
  same. A cancelled picker changes nothing. When the folder is watched, the help closes (*Recovery*). Settings' APP AND
  DATA row says where the folder comes from, as it does for the game folder, with CHOOSE… and, while a folder is
  saved, FIND AUTOMATICALLY, which forgets it and watches the Documents folder again *(build ruling: the way back, as
  for the game folder)*. **Departs from DESIGN.md**, §2 (screenshot file names are read in
  `Documents\Escape from Tarkov\Screenshots`) and §4, *No game* ("the screenshot folder is the user's Documents one
  either way"): the folder may now be the player's choice; what is read in it stays as §2 says.

## 9. Per screen, against today

- **Status bar**: the brand, the mode, then a **mode chip** naming the window's state (new): PLAN, STASH DESK, LOADING,
  IN RAID; Bahnschrift bold 11, uppercase, 3 × 8 DIP padding, 2 DIP corners. While a raid loads and in a raid it is
  filled with `Ink`, words in `Ground`, turned −1°; otherwise a 1 DIP `LineStrong` frame with `Muted` words. Then the
  raid state without the words the chip now says ("CUSTOMS · PMC · 27 MIN" where today it says "IN RAID · CUSTOMS ·
  PMC · 27 MIN"; the map's name alone while one loads; NOT IN A RAID outside one), its parts left out where unknown as
  today; the last fix as today; the inputs (§8); the three buttons. No line under the bar.
- **Plan**: grounds and tape heads (§4); picked rows tinted (§2) with the pen lit in the pick colour; the open row on
  `Raised` with its bar; PLAN | DESK's bar; lists move (§6); cards unroll (§6, §7).
- **Raid**: the raid card's head on `Raised`, the clock at 54 condensed; NEXT and EXIT as one ground, distances at 26
  condensed; EXIT's label and distance and every way out's distance in its kind's colour, as today; each quest's block
  a piece of its group's ground; picked blocks with the pick colour's bar at the head; the change from Plan under the
  cue (§6).
- **Quest card and item card**: `Panel`, 3 DIP corners, 40 DIP portrait or item cell; the pen at a quest card's head's
  right, lit in the pick colour when picked; ticks are 15 DIP boxes, the accent with an `AmberInk` check when ticked.
  Open, switch and close as §6.
- **Stash desk**: each region on its ground with its tape head; cells per §4; prices in `Ink`, the head's totals in the
  accent; the desk slides in (§6). The desk's own moves (DESIGN.md, "Design system", *Motion*: cells coming in, totals
  counting, the copy's flash, the sweep) stay, in the new colours.
- **Map**: §5.

## 10. Pick colours

Today's eight (`Pick1`–`Pick8`, ColorBrewer Set3, a set made for telling categories apart) stay (owner, 2026-12-11).
A Field kit set measured further apart was offered and not taken.

**Known limit**, measured against Field kit's colours with CIEDE2000 (ΔE₀₀) and the common colour-vision deficiencies
simulated (Machado, Oliveira and Fernandes 2009, full severity): with normal vision the closest is `Pick1` to the Scav
extracts' teal (8.6), then `Pick4` to PMC green (9.5) and `Pick2` to danger (10.5). With protanopia `Pick8` and PMC
green are 1.4 apart; with deuteranopia `Pick4` and `Pick8` are 1.7 apart and `Pick2` and PMC green 2.9. `Pick1` and
`Pick2`, the two a map hands out first, stay far apart in every vision (49.4 normal, 19.5 protanopia, 23.9
deuteranopia, 57.6 tritanopia). The limit is recorded, not a reason to change the set.

**Contrast on the map** comes from the marker's collar (§5): `Ground` at 75 %, 4 DIP beyond the tag on every side,
under every pick's tag and ring. Composited over the tint's lightest value (`#C7D199`) that collar is `#444836`, and
every pick stands at least 3.76:1 against it (`Pick2` the lowest), above the 3:1 asked of graphics; over the tint's
darkest value the lowest is 7.1:1. In the rail every pick stands at least 4.47:1 against `Rail` and `Panel`. A pick's
name on the map stands on the labels' usual dark halo.

## 11. Texts

New and changed English texts. Each goes into its `<Name>Texts.resx` and every supported and in-translation language
(docs/LANGUAGES.md). Words in capitals are set so by style; the source text is as written here. Texts named as
today's are reused as they are.

| where | text |
| --- | --- |
| mode chip, Plan | Plan |
| mode chip, the desk | Stash desk |
| mode chip, a raid loading | Loading (today's `StatusLoading`, now the chip's) |
| mode chip, in a raid | In raid (today's `StatusInRaid`, now the chip's) |
| mode chip, tooltip | Shturmap's view. It follows the game by itself. |
| raid state while a raid loads | {map} (was "Loading {map}", `StatusLoadingMap`) |
| raid state in a raid | its parts without "In raid": {map} · {side} · {minutes} min |
| inputs on their way | today's: Looking for the game… · Looking for screenshots… · Loading game data… |
| a found input, tooltip | {input}: found |
| a missing input, tooltip | Show how to fix it |
| logs missing, the input | Logs not found |
| logs missing, the help's line | Shturmap can't find the game's logs, so it can't follow your quests and raids. |
| logs missing, step 1 | Start the game once: it writes its logs at the first start. |
| logs missing, step 2 | Game installed in an unusual place? Choose its folder. |
| logs missing, step 3 | Still not found? Send feedback: the app log says where Shturmap looked. |
| logs missing, button | Choose game folder… (today's) |
| screenshots missing, the input | Screenshots folder not found |
| screenshots missing, the help's line | Without it, your position isn't shown on the map. |
| screenshots missing, step 1 | In the game, press your screenshot key once ({key}): the game makes the folder, and Shturmap starts watching it. |
| screenshots missing, step 2 | Moved your Documents folder? Choose the Screenshots folder. |
| screenshots missing, button | Choose Screenshots folder… |
| a chosen folder without game screenshots, notice | Watching {folder}: no screenshots from the game in it yet. |
| settings, APP AND DATA | Screenshots folder: {folder} (chosen by you) · Screenshots folder: {folder} (found automatically) · Screenshots folder: not found |
| settings, its buttons | Choose… · Find automatically (as the game folder's) |
| data, the input with the offline copy in use | Data download failed |
| data, the input with no data | No game data (today's) |
| data, the help's line with the offline copy | today's: A saved copy of tarkov.dev's data from {time}: tarkov.dev couldn't be reached. |
| data, the help's line with no data | today's explanation of the failure (`LoadProblem.What`) |
| data, the help's steps | today's advice for the failure (`LoadProblem`'s advice); for one tried again by itself, then: Shturmap tries again by itself, at first after 2 minutes, then less often. |
| data, button (tried again by itself) | Try again now |
| data, that button while it runs | Trying… |
| data, button (advice asks for a report) | Report it… |
| every help, the button that closes it | Close |

`{key}` is the game's screenshot key as Shturmap reads it (PrtSc by default); `{time}` as the data tooltip says it
today. The retry step is today's notice wording; it names no countdown. The section heads, the pen's and the ticks'
tooltips, the cue's words and every other text stay as they are.

## 12. What the mock-up fakes

The v3 mock-up kept by the owner is a single page with invented data. It fakes:

- all data: an invented map, traders, quests, items and prices; no game map is shown;
- the map's artwork: an invented drawing in artwork-like colours stands in for community artwork, then tinted; no pan
  or zoom; its squad grid is drawn simply (§5: DESIGN.md's grid stays);
- the RAID LOADING cue: drawn simply (its title rises instead of decoding letter by letter), and loading and the raid
  are one step;
- item pictures (line drawings) and trader portraits (grey letters);
- its own line icons in place of Segoe Fluent Icons and the map's glyphs, which stay as they are;
- the window frame, drawn;
- the input help's actions and its data variants: its buttons do nothing; §8 says what they do;
- the "heading for the card" grace (`CardAim`), left out;
- its own review switches (window size, text size, contrast theme, effects, a slow ×4 speed), which are not part of
  the app.
