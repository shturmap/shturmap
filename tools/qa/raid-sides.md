# QA replay: the lists at the left, the quest at the right

The two sides (owner, 2026-12-22; docs/QUESTVIEW.md §8 and §15): the lists of Plan or of a raid in the rail, the quest in
the pane, the same way in both. In a raid the pane follows NEXT until a click holds a quest.

`raid-sides.devscript` replays it on the fake game: the quests are tarkov.dev's; their states are made up through the fake
game's log. The rules are held by `RaidDetailsTests` (follow, hold, close), `RaidRowsTests` (the lists' rows) and
`QuestTabsTests` (the tabs); the checks below are for the stills.

## Run it

As `quest-details.md` says, with `tools\qa\raid-sides.devscript` and its own data folder, at `1600x900` and `2560x1400`;
then at `1050x800` with another data folder and the stills' folder changed in a copy of the script (docs/QA.md, "Replay
scripts"): there the pane stands under the map.

## The stills

Every still: no layout file reports a problem, a sideways scroller included; no text cut without "…"; no WARN or ERROR in
the app log. The rail is 384 DIP wide throughout; the shown quest's row framed in `Ink` with its bar, open towards the
pane.

- `plan-nothing-marked`: Plan's rail, the pane open with "Choose a quest". `plan-rest`: the first marked quest in it.
- `plan-shown`: a marked quest's row clicked: the pane with a tab per mark; `plan-foot`: the same at its foot.
- `plan-unmarked`: a quest without a mark: its tab last, `NOT MARKED`.
- `raid-loading`: the raid's head with its length, the kit, the lists; the pane where Plan had it, `WAITING FOR YOUR
  POSITION` under its tabs, the first marked quest.
- `raid-waiting`: the minutes left; the pane on the first marked quest with work here, `WAITING FOR YOUR POSITION` under its
  tabs, no distances.
- `raid-next`: NEXT, EXIT and OR under the head; the pane's `Next` tab, `FOLLOWING NEXT` and why; NEXT's quest, its placed
  objectives first with their distances, the others `Anywhere`, `On this map`, `After the raid` or their maps' names.
- `raid-foot`: both folds open, the pane at its foot.
- `raid-held`: `STAYS ON THIS QUEST`; the Next tab offers the way back. `raid-objective`: the first objective's place pointed
  at, its row lit.
- `raid-held-unmarked`: a tab `NOT MARKED` and Mark for raid. `raid-elsewhere`: no distances, no figure's room.
- `raid-held-moved`: a new position: NEXT may name another quest, the pane stays. `raid-next-again`: it follows.
- `raid-done-held`: the held quest completed: it stays, its tab `DONE`, its row gone from the lists.
- `raid-closed`: the map whole, the strip `QUEST DETAILS` at its right. `raid-late`: 9 minutes in Red.
- `raid-ways-out`: the lists at their foot: WAYS OUT, ANY MAP, the bosses, MAP; the head, NEXT and EXIT still in view.
- `raid-scav`: a Scav's raid: no NEXT, no quests, no pane.
