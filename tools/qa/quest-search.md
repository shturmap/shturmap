# QA replay: the search with suggestions

The search with suggestions (owner, 2026-12-19; docs/QUESTVIEW.md §18): from the first character typed into Quests'
field, a list under it of the items the quests name or unlock, the maps, the quests and the traders whose names hold the
words, each group under its head with its icons, then `Search all text for "…"`; Down and Up move the highlight with the
focus in the field, Enter chooses (all text where nothing is highlighted), Esc clears. An item chosen stands in the field
as a token and the list shows `NEED {item}` and `UNLOCK {item}`; a map sets the map menu; a quest pins it; a trader sets
the trader filter. Free text also searches the raid briefs, Bring's keys and gear and the places the corrections file
names, each row saying what matched. Plan has the same field at the top of its rail; a choice there opens Quests with it.

`quest-search.devscript` replays it on the fake game: the quests, items and briefs are tarkov.dev's and the corrections
file's; the states are made up through the fake game's log (Debut done, Background Check active). The search reads the
catalogue's briefs, not the made-up ones of `wiki demo`. The rules are held by `QuestSearchSuggestionsTests` (groups,
limits, matching and ranking, the item filter, free text and its lines on made-up data) and the real-data test in
`QuestDetailsRealDataTests` (typical searches' first suggestions); the checks below are for the stills.

## Run it

As `quest-details.md` says, with `tools\qa\quest-search.devscript` and its own data folder; then at `900x560` with
another data folder and the stills' folder changed in a copy of the script (docs/QA.md, "Replay scripts").

## The stills

Every still: no layout file reports a problem, a sideways scroller included (the list of suggestions is a deliberate
layer over what it covers); no WARN or ERROR in the app log. The list: under the field, as wide as it and at least
360 DIP, on `Panel` with a 1 DIP `LineStrong` frame, square corners, rows 28 DIP high, heads in the eyebrow style.

- `ammo-typed`: `M80` in the field; ITEMS with `7.62x51mm M80` first (its cell, its name, `Ammo` muted at the right),
  then its packs; no MAPS or TRADERS head; `Search all text for "M80"` last, in amber with the search glyph.
- `ammo-highlight`: the first row on the linked fill; the focus ring still on the field.
- `ammo-chosen`: the list closed; in the field the token (the round's cell, `7.62x51mm M80`, ×) and the caret after
  it; `Clear search` beside the field; the rail's list `NEED 7.62X51MM M80` (if a quest needs it) and `UNLOCK 7.62X51MM
  M80` with each offer's `{trader} · loyalty {n} · after {quest}` and `What do I still need?`.
- `shor-typed`: `Shor`; MAPS with `Shoreline` and its quest count; QUESTS and ITEMS that hold the word.
- `shor-chosen`: the map menu on Shoreline; the field empty; the middle shows Shoreline.
- `typed-keeps-pin`: `boiler roof` typed with Debut pinned: the suggestions open, the list narrowed to Background
  Check, and Debut still pinned in the pane, though it doesn't match: typing never pins or chooses a quest.
- `text-brief`: `boiler roof` in the field, the list closed; each row of the rail's list with a muted line under its
  name, `Raid brief · …` where a brief holds the words (or `Objective · …`, `Item · …`, `Map · …`, `Unlock · …`).
- `plan-typed`: Plan with its search field at the top of the rail under `PLAN | DESK | QUESTS`, the map list under it
  as before; the list under the field at least 360 DIP wide, over the map where the rail is narrower; QUESTS with the
  Gunsmith parts, each with its trader's portrait and `Mechanic · {state}`.
- `plan-chosen`: Quests with that quest pinned in the pane at the right and its row in view; the focus in Quests' field,
  which is empty; Plan's field empty.
