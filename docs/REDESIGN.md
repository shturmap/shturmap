# Shturmap redesign: restyled

The redesign approved on 2026-12-11 (owner, 2026-12-11, after three rounds of a clickable mock-up), with its look
replaced by neutral greys, plain type and flat grounds for quieter reading (owner, 2026-12-12). Layout, structure,
behaviour, motion and timings retain the earlier approval. This document binds for the redesign until each part is
built; as a part lands, its text moves into docs/DESIGN.md §4 and leaves
here. Where this document and DESIGN.md disagree, this one wins for the redesign, and every such place is marked
**Departs from DESIGN.md**, with the section named.

**Where this document is silent, DESIGN.md holds**: today's behaviour, placement, states, texts, sizes and colours
(read through §2's new token values) stay as DESIGN.md describes them. That covers the layout, what each screen shows,
the principles, the cue of principle 11, the linked highlight's rules, the cards' behaviour, the map's symbols, their
meanings and placement rules, the squad grid, and every section and its order.

The visual reference is the restyled mock-up (v5) kept by the owner, with its default neutral unpicked quest
markers, NEXT distance and raid clock (owner, 2026-12-12): ordinary objectives, distance and time do not call for
action. It is a reference for the look, not for behaviour: what it fakes is listed at the end. A guide-level choice made while settling this spec for building is marked *(build
ruling)*; it is not an owner decision.

## 1. What changes, in short

- The look: neutral greys for information; colour reserved for picked quests, map extracts and transits, danger
  and attention (§2); Segoe UI Variable Text for words and labels, Display for titles and figures (§3).
- Grouping: no box around every row; each group stands on a ground of its own under a plain ruled head (§4).
- The map artwork becomes monochrome; quest markers become square tags (§5).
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

Each colour keeps one meaning. Neutral greys carry information; the few hues distinguish picks, map symbols, danger
and action (owner, 2026-12-12), so routine information does not compete for attention. **Departs from DESIGN.md**,
"Design system", *Colours* (the values and the narrowed roles) and "Visual language" (gold as the one accent).

| token | hex | role |
| --- | --- | --- |
| `Ground` | `#1A1A1A` | the page; dark collars and halos; opaque map overlays and cue band |
| `Rail` | `#1E1E1E` | the rail, status bar and gaps between and inside groups |
| `Panel` | `#222222` | groups, cards, flyouts, tooltips; desk item cells |
| `Raised` | `#2A2A2A` | selected surfaces, picked Plan rows, raid head; portrait grounds |
| `Line` | `#383838` | hairlines; plain section rules; PLAN \| DESK, MAP list, map buttons, portraits and desk cell edges |
| `LineStrong` | `#777777` | stronger control edges, card frames; open NEXT RAID row's left bar; pinned card outline |
| `Cell` | `#2A2A2A` | need and inventory cells outside the desk (same value as `Raised`) |
| `Ink` | `#CACACA` | primary words, map labels, spawn rings, locks, switches, loose spots; the squad grid |
| `Muted` | `#A0A0A0` | secondary words, done objectives, healthy input squares and words |
| `Amber` | `#BABABA` | neutral objectives, figures, selected controls, ticks and keep notches; unpicked quest tags |
| `AmberInk` (new) | `#1A1A1A` | text and glyphs on neutral filled controls and quest tags |
| `AmberHover`, `AmberHi`, `AmberDeep` | `#BABABA` | neutral link hover, focus ring and pressed accent; grounds supply control state differences |
| `Attention` (new) | `#C5AB7C` | recovery action; NEXT label briefly after its objective changes |
| `Green` | `#93B394` | PMC extract shapes on the map |
| `Teal` | `#86ACB0` | Scav extract shapes on the map |
| `Khaki` | `#B1AA8D` | both-side extracts on the map (the split triangle) |
| `Violet` | `#A69AB8` | transits on the map |
| `Red` | `#D58E7F` | danger: bosses, missing inputs and the raid's last ten minutes |
| `Sand` | `#D6D6D6` | the player: marker, trail, ping, edge badge and reference |
| `SheetPanel` | `#272727` | map sheets without artwork (the mock-up's land ground) |
| `SheetMinor` | `#464646` | map sheet's 10 m lines (the mock-up's grid grey) |
| `Pick1`–`Pick8` | unchanged | one colour per picked quest (§10) |
| `Kept`, `Pumpkin` | unchanged | the dev build's icon plate; Halloween |

**Resource names** *(build ruling)*: keep the existing names, including `Amber` and `Sand`, with the values above;
this avoids renaming their XAML, brush and map references. Their roles here, rather than their old colour names,
bind. `AmberHover`, `AmberHi` and `AmberDeep` map to `SystemAccentColorLight1`, `SystemAccentColorLight2` and
`SystemAccentColorDark1`; `Amber` maps to `AmberColor` and `SystemAccentColor`. All four are the same neutral grey:
v5 has one neutral accent, not four shades. Use `AmberHi` for the 2 DIP focus ring, with `Ground` inside. Add
`AttentionColor` / `AttentionBrush` for action; do not make it the system accent. Healthy inputs use `Muted`, not
`Green`. `Tape` and `TapeInk` are no longer needed: section heads use `Panel`, `Muted` and `Line`. The brand, logo,
light-logo and website tokens (`LightGround` … `WebTealText`) stay as they are.

**Colour budget** (owner, 2026-12-12):

| colour | its one meaning | where it appears |
| --- | --- | --- |
| neutral greys (`Ground` through `AmberHi`, and sheet greys) | information and control state | grounds, rules, words, objectives, ticks, healthy inputs, prices, totals, keep notches; unpicked map tags; NEXT and EXIT distances and ordinary raid clock |
| `Pick1`–`Pick8` | a picked quest's identity, never its type | its row bar, pen, map tag, ring, name and guide; one colour per quest |
| `Green` | PMC exit | map extract shape only |
| `Teal` | Scav exit | map extract shape only |
| `Khaki` | exit for both sides | map split triangle only |
| `Violet` | transit | map diamond only |
| `Red` | danger | bosses; missing input's frame, warning sign and fill; help's top edge; last-ten-minutes clock warning retained |
| `Attention` | act now or a changed target | enabled recovery action that restores tracking; NEXT label for 2 s after its objective changes |
| `Sand` | the player | player marker, trail, ping, edge badge and reference only |
| `Kept`, `Pumpkin` | dev build; Halloween | their existing uses only |

Unpicked map tags, NEXT's distance and the ordinary raid clock stay `Amber`, neutral (owner, 2026-12-12), because
these persistent readouts carry information rather than a request to act. EXIT labels and all exit distances in the
rail are neutral too; extract-side hues are confined to the map. A disabled recovery action returns to `Raised`,
`Muted` words and `LineStrong` edge. The NEXT label's 2 s colour cue does not change §6's motion or any wait; effects
off keep the colour cue.

**Tests** *(build ruling)*: `DesignTokenTests` read one app table, DESIGN.md's table with this section's values in
place of the listed ones, and check App.xaml, every XAML and code colour literal and `Palette` against it as today;
the website's CSS and `brand\build.cs` stay checked against DESIGN.md's table. Black at an alpha for the shadows
(§4, §6) is an allowed primitive, not a token.

**Alphas and layers**: the linked fill is neutral `Amber` at 8 % (`rgba(186,186,186,.08)` in v5); what belongs to the
pointed-at thing keeps the lower-alpha rule, at 4 % *(build ruling: retain the existing half-strength relation)*.
The base is `Panel`, or `Raised` for an open NEXT RAID row or picked Plan row. Picked Plan rows replace the former
12 % pick tint with `Raised`, retaining the 3 DIP pick-colour bar and pen; the linked fill lies over that base. A
missing input's fill remains `Red` at 14 % (24 % under the pointer, 34 % pressed). Map collars remain `Ground` at 75 %.

**Flat grounds.** Flat `Rail` replaces the canvas weave on rail and status bar; neither carries a texture. Portraits
use flat `Raised`. The artwork is monochrome (§5); Shturmap's symbols stay outside its filter.

**Measured contrast and brightness.** In the v5 browser audit, 19,174 settled text runs had no failures against
4.5:1 for body words and 3:1 for figures; the minimum app ratio was 5.434:1 (`Ink` over the pressed missing-input
fill, approximately `#5C443F`). `Muted` on `Raised` measured 5.489:1, neutral figures on `Raised` 7.396:1,
`Ground` on the recovery action 7.865:1, and the lowest pick text on `Panel` 6.389:1 (`Pick2`). Map label measurements
use their opaque dark halo as the ground; transparent fills are composited. Existing transitional fades pass through
lower contrast and are not settled colours. These are mock-up measurements, not Windows rendering or game-artwork
validation; actual second-monitor use at night and colour-vision performance are unverified.

In the native 1600 × 900 raid frame, the brightest 160 × 90 rectangle (1 % of the frame), including words and
symbols, had mean linear-sRGB relative luminance 0.09641. `Raised` is 0.02315 and `Panel` 0.01600. This measures
relative luminance, not a monitor's physical brightness.

**Light and dark.** Dark only. **Contrast themes** are not part of this change. The mock-up checked that no meaning
rests on colour alone: every coloured thing also has its own shape or words. Its contrast-theme review switch is
not a new app feature.

## 3. Type

**Departs from DESIGN.md**, "Design system", *Type*, and "Visual language", *Type* (families, stretch, case and role
sizes). Segoe UI Variable Text carries words and labels; Segoe UI Variable Display carries titles and figures
(owner, 2026-12-12), for plain, readable words without the former condensed capitals. Both are system fonts; nothing
is embedded. The mock-up's fallback stacks are `"Segoe UI Variable Text", "Segoe UI", system-ui, sans-serif` and
`"Segoe UI Variable Display", "Segoe UI", system-ui, sans-serif`; use Segoe UI as the app fallback. `UiFont` becomes
Segoe UI Variable Text; titles and figures use the Display family explicitly.

Sizes are DIP at 100 % (CSS px in the mock-up), following today's text-size setting (DESIGN.md §4, *Text size*).
Every role has normal stretch (100 %), no forced uppercase and zero added tracking unless noted. Sentence case
replaces styled capitals; established abbreviations, grid references and the brand keep their spelling. Figures keep
tabular numerals. Sizes on the map stay as DESIGN.md has them; only their families follow these roles.

| role (today's style) | family, weight | size | colour or exception |
| --- | --- | --- | --- |
| body: implicit text style, objective lines, card text, tooltips, text fields | Segoe UI Variable Text, regular (400) | 13 | `Ink` |
| names in rows (quests, items) | Segoe UI Variable Text, semibold (600) | 13 | `Ink` |
| note, secondary (`NoteText`: synopses, facts, hints) | Segoe UI Variable Text, regular (400) | 12 | `Muted` |
| section head (`EyebrowText`) | Segoe UI Variable Text, semibold (600) | 10.5 | `Muted` |
| status word (`StatusText`, `StatusBarText`) | Segoe UI Variable Text, semibold (600) | 11.5 | per state |
| directions, AT THE END, WIKI PAGE ↗ | Segoe UI Variable Text, semibold (600) | 10.5 | per role |
| a quest card's state line | Segoe UI Variable Text, semibold (600) | 10 | neutral `Amber` |
| buttons' words | Segoe UI Variable Text, semibold (600) | 11 | per state |
| title (`TitleText`: the open card's and raid card's map name) | Segoe UI Variable Display, semibold (600) | 17 | `Ink` |
| a quest card's or item card's name | Segoe UI Variable Display, semibold (600) | 16 | `Ink` |
| a NEXT RAID row's map name | Segoe UI Variable Display, semibold (600) | 15 | `Ink` |
| PLAN \| DESK | Segoe UI Variable Display, semibold (600) | 14 | chosen `Ink`, otherwise `Muted` |
| figure (`FigureText`: counts, distances in rows) | Segoe UI Variable Display, semibold (600), tabular | 14 | neutral `Amber` |
| the glance's distances (NEXT, EXIT) | Segoe UI Variable Display, semibold (600), tabular | 26 | neutral `Amber` |
| the raid clock's minutes | Segoe UI Variable Display, semibold (600), tabular | 54 | neutral `Amber`; `Red` in the last ten minutes as today |
| an item card's price | Segoe UI Variable Display, semibold (600) | 26 | neutral `Amber` |
| the brand in the status bar | Segoe UI Variable Display, semibold (600) | 11 | uppercase spelling, 0.22 em tracking retained |
| mode chip | Segoe UI Variable Text, bold (700) | 11 | per §9 |
| input help's title | Segoe UI Variable Display, bold (700) | 15 | `Ink` |

The clock's MIN LEFT, MIN IN and its other words keep their sizes and colours. The cue's sizes (13 / 48 / 15) and the
tour's band stay; their titles use Segoe UI Variable Display semibold at normal stretch. The cue's eyebrow uses
Segoe UI Variable Text bold (700), neutral `Amber`, with no added tracking. These are style changes, not new texts:
§11's source strings stay as written, without the former uppercase transformation.

## 4. Shapes, grounds and grouping

**Departs from DESIGN.md**, "Design system", *Shape and spacing*, and "Visual language", *Shape* (square corners
everywhere; boxes around cards and rows). Today's density, with a box around every card and a hairline between rows,
gives way to grounds: one surface per group, which keeps what belongs together together with fewer lines (owner,
2026-12-11, chosen from three ways of grouping beside today's look).

- **Corners**: controls 2 DIP (buttons, cells, the PLAN | DESK frame, the MAP list, map buttons, floor list); cards and
  flyouts 3 DIP. No pills, no Mica.
- **Shadows**: quest cards and input help use (0, 6 DIP, blur 18, black at 30 %), as in v5; a travelling row
  keeps §6's shadow. No section head casts one.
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
- **A group's head**: plain `Muted` words on `Panel`, with a 1 DIP `Line` rule across the top (owner, 2026-12-12),
  replacing the tape, its rotation and sharp shadow so ornament does not lead the eye. Keep the existing head's
  place and group spacing: 10 DIP either side, 4 DIP below; words retain 1 DIP above and 7 DIP either side, none
  below, without a painted strip. Desk heads keep 12 DIP either side and 6 DIP below. An action at the right
  (CLEAR PICKS) stays words in neutral `Amber`.
- **The open map's card in Plan**: its head (the map's name, the summary, raid length and bosses) stands on the rail,
  without a ground; its groups follow.
- **The raid card**: its head (the map's name, the side, the clock and the rule) on `Raised`, 12 DIP top, 14 DIP either
  side, 10 DIP at its foot; the summary and bosses under it on the rail; then its groups.
- **Cards and flyouts** (quest, item, the input help): `Panel`, a 1 DIP `LineStrong` frame, 3 DIP corners; a held or
  pinned card keeps its 1.5 DIP outline: held quest card in neutral `Amber`, pinned item card in `LineStrong`.
- **PLAN | DESK**: a 1 DIP `Line` frame; the chosen half on `Raised`, its word in `Ink`, the other in
  `Muted`; a 4 DIP neutral `Amber` bar along the chosen half's foot (§6 moves it).
- **The open NEXT RAID row**: `Raised`, with a 3 DIP `LineStrong` bar at its left.
- **Item cells, need cells**: `Cell`, 1 DIP `LineStrong`, 2 DIP corners; a key's cell keeps its 2 DIP ink bar at its
  foot. In rows the cells' frames are left out. Desk cells use `Panel` with a 1 DIP `Line` frame; empty cells
  are transparent.
- **Trader portraits**: grey (no colour), on flat `Raised`, in a thin `Line` frame.
- **Icons**: the mock-up's strokes are 1.7 DIP with round caps, replacing square-ended heavy strokes; the app keeps
  Segoe Fluent Icons and the map glyphs. No ornamental rotation remains, including on the mode chip (§9).

## 5. The map

- **The artwork is monochrome** (owner, 2026-12-12), so geography remains readable without competing hues.
  **Departs from DESIGN.md**, "Visual language", *Map artwork recedes*: the 38 % colour, 85 % brightness and
  amber-clearing filter (`ArtworkColors`) give way to a neutral transform. Each artwork pixel's lightness
  `y = 0.33 R + 0.50 G + 0.17 B` (sRGB values 0–1, alpha kept) becomes
  `R = G = B = 0.04 + 0.51 y`: black becomes approximately `#0A0A0A`, white `#8C8C8C`. This replaces the olive tint;
  the amber-clearing step goes. Apply the filter to artwork only, never Shturmap's symbols or labels.
- **Maps without artwork** (sheets) draw on `SheetPanel` with `SheetMinor` lines.
- **The squad grid** stays as DESIGN.md draws it ("Map drawing", *The grid*: lines, keypad, strips, the reference in
  every square with its halo and omissions, the player's reference), in `Ink` as today.
- **Quest markers are square tags** (**departs from DESIGN.md**, "Map drawing": quest markers are discs). Every quest
  objective's marker takes the square, joined and tabbed ones and places it may be among them: a 26 DIP square of the
  neutral `Amber`, the type glyph 16 DIP in `AmberInk` at its centre, on a 34 DIP square collar of `Ground` at 75 %. A picked
  quest's tag takes its pick colour, with a 1.5 DIP ring of it as a 32 DIP square (3 DIP outside the tag's edge, on the
  collar), and its name in the pick colour on the labels' usual halo. A done objective's marker is a 16 DIP square in
  `Muted` with its check, where today's small disc is. The visible square is the hit area and the layout bound (repel,
  labels, leaders); badges keep their places at the square's corners (floor upper right, count lower right, OPT upper
  left) and their sizes; overlap priority is unchanged. Extracts, transits, bosses, spawns, locks, the "?" plate and
  the floor badges keep their shapes; their colours follow §2.
- **The player** is neutral `Sand`; the pointed-at objective's rings are neutral `Amber`, as today; a picked quest's
  guide keeps its pick colour.
- **Labels and overlays**: map labels, square references and scale text keep opaque `Ground` halos so they can be
  read over the drawing. Map controls, floor list, YOU readout and cue band use opaque `Ground`; artwork credits
  use `SheetPanel`. Grid drawing, omissions and placement stay as DESIGN.md specifies.
- **Mock-up drawing colours**, not a new cartography system: land `#272727` (`SheetPanel`), water `#282828`, water
  edge `#484848`, road `#474747`, road edge `#252525`, buildings `#363636`, building edges `#4F4F4F`, vegetation
  `#2D2D2D`, grid `#464646` (`SheetMinor`), contours `#353535`, labels `#CACACA` (`Ink`), halos `#1A1A1A`
  (`Ground`). The invented drawing's individual road and building paints are reference values, not app resources:
  real community artwork uses the single transform above.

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
  - one or more missing: all three, in their order. A found one is its square light in `Muted` and its word (LOGS,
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
  `LineStrong` frame with a 2 DIP `Red` top edge, 3 DIP corners: the sign and the problem as its title (Segoe UI Variable
  Display bold 700, 15), one line of what it means (`Muted`, 12.5), numbered steps (13), and its buttons (30 DIP high,
  Segoe UI Variable Text semibold 600, 11, sentence case). A recovery action that restores tracking is filled with
  `Attention`, words in `Ground`; disabled, `Raised` with `Muted` words and a `LineStrong` edge. REPORT IT… and
  CLOSE are plain buttons. The first
  button has the focus when the help opens; Tab and Shift+Tab move between its buttons as in any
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
  IN RAID; Segoe UI Variable Text bold 700, 11, sentence case, 3 × 8 DIP padding, 2 DIP corners. While a raid loads
  and in a raid it is filled with `Raised`, words in `Ink`, without rotation; otherwise a 1 DIP `LineStrong` frame
  with `Muted` words. Then the
  raid state without the words the chip now says ("CUSTOMS · PMC · 27 MIN" where today it says "IN RAID · CUSTOMS ·
  PMC · 27 MIN"; the map's name alone while one loads; NOT IN A RAID outside one), its parts left out where unknown as
  today; the last fix as today; the inputs (§8); the three buttons. No line under the bar.
- **Plan**: grounds and plain ruled heads (§4); picked rows on `Raised` (§2) with the pen lit in the pick colour;
  the open row on `Raised` with its bar; PLAN | DESK's bar; lists move (§6); cards unroll (§6, §7).
- **Raid**: the raid card's head on `Raised`, the clock at 54, normal stretch, neutral `Amber` except for today's
  `Red` last-ten-minutes warning; NEXT and EXIT as one ground, distances at 26, normal stretch, neutral `Amber`;
  EXIT's label and distance and every way out's distance neutral too; each quest's block
  a piece of its group's ground; picked blocks with the pick colour's bar at the head; the change from Plan under the
  cue (§6).
- **Quest card and item card**: `Panel`, 3 DIP corners, 40 DIP portrait or item cell; the pen at a quest card's head's
  right, lit in the pick colour when picked; ticks are 15 DIP boxes, neutral `Amber` with an `AmberInk` check when ticked.
  Open, switch and close as §6.
- **Stash desk**: each region on its ground with its plain ruled head; cells per §4; prices in `Ink`, the head's
  totals in neutral `Amber`; the desk slides in (§6). The desk's own moves (DESIGN.md, "Design system", *Motion*: cells coming in, totals
  counting, the copy's flash, the sweep) stay, in the new colours.
- **Map**: §5.

## 10. Pick colours

Today's eight (`Pick1`–`Pick8`, ColorBrewer Set3, a set made for telling categories apart) stay (owner, 2026-12-11).
A different set measured further apart was not adopted (owner, 2026-12-11); the eight pastels remain the
quest-identity colours in the restyled look (owner, 2026-12-12).

**Known limit of the former palette**, measured against Field kit's colours with CIEDE2000 (ΔE₀₀) and the common
colour-vision deficiencies
simulated (Machado, Oliveira and Fernandes 2009, full severity): with normal vision the closest is `Pick1` to the Scav
extracts' teal (8.6), then `Pick4` to PMC green (9.5) and `Pick2` to danger (10.5). With protanopia `Pick8` and PMC
green are 1.4 apart; with deuteranopia `Pick4` and `Pick8` are 1.7 apart and `Pick2` and PMC green 2.9. `Pick1` and
`Pick2`, the two a map hands out first, stay far apart in every vision (49.4 normal, 19.5 protanopia, 23.9
deuteranopia, 57.6 tritanopia). The limit is recorded, not a reason to change the set. These are historical
measurements of the former
semantic colours, not a colour-vision validation of §2's replacement values.

**Contrast on the map** comes from the marker's collar (§5): `Ground` at 75 %, 4 DIP beyond the tag on every side,
under every pick's tag and ring. Composited over the monochrome artwork's lightest value (0.55 sRGB, approximately
`#8C8C8C`), that collar is approximately `#373737`, and every pick stands at least 4.81:1 against it (`Pick2` the
lowest), above the 3:1 asked of graphics; over the darkest artwork value (0.04 sRGB) the lowest is 7.26:1. These
ratios use unrounded filter endpoints and compositing. In the rail every pick stands at least 6.389:1 against
`Rail` and `Panel`; picked Plan rows now stand on `Raised`, where the minimum is 5.764:1. A pick's name on the map
stands on the labels' usual dark halo.

## 11. Texts

New and changed English texts. Each goes into its `<Name>Texts.resx` and every supported and in-translation language
(docs/LANGUAGES.md). The source text is as written here; the restyled look uses sentence case, retaining
established abbreviations. Texts named as today's are reused as they are.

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

The restyled mock-up (v5) kept by the owner is a single page with invented data. It fakes:

- all data: an invented map, traders, quests, items and prices; no game map is shown;
- the map's artwork: an invented drawing stands in for community artwork, then made monochrome; no pan or zoom; its squad grid is drawn simply (§5: DESIGN.md's grid stays);
- the RAID LOADING cue: drawn simply (its title rises instead of decoding letter by letter), and loading and the raid
  are one step;
- item pictures (line drawings) and trader portraits (grey letters);
- its own line icons in place of Segoe Fluent Icons and the map's glyphs, which stay as they are;
- the window frame, drawn;
- the input help's actions and its data variants: folder recovery and retry are simulated, without real pickers,
  downloads or failures; §8 says what the app does;
- the "heading for the card" grace (`CardAim`), left out;
- its own review switches (window size, text size, contrast theme, effects, a slow ×4 speed), which are not part of
  the app.

The design pane's alternative attention-coloured quest tags and readouts are comparisons only; the neutral defaults
bind (§2). Synthetic recovery buttons do not validate real folder selection or downloads. The mock-up's retry line
says every five minutes and its replacement of a held card on a rest is incomplete: §8's retry schedule, §11's texts
and §7's held-card timing bind. Neither the review's contrast-theme switch nor its enlarged-text scroll bounds adds
behaviour to this look change. The ordinary neutral clock does not remove today's last-ten-minutes danger warning.
