# QA replay: the keyboard in the quest lists and the pane

Which control Tab, the arrows, Enter and Space reach in Plan, the quest pane and a raid (docs/QUESTVIEW.md §15, *Keyboard and
focus*, *For Narrator*). `row-keys.devscript` replays it on the fake game with quests started through its log. `focus next` and
`focus previous` ask the app's own focus manager for what Tab and Shift+Tab would reach, `key` runs a key's code on what has
the focus; nothing is sent to Windows. The keys' rules are held by `RowKeysTests`.

## Run it

As `quest-details.md` says, with `tools\qa\row-keys.devscript` and its own data folder. The app log has a line per step,
`Developer view: focus next: QuestLineRow [Golden Swag, ...] ListItem Marked`: the control, what a screen reader calls it, what
it is and its status.

## What the log must show

- From the search each list of quest rows is reached once, at one of its rows, never at a marker; the next step leaves it.
- `key down` goes to the row below, `key right` to its marker (`KeepToggle [Marked for raid: ...] Button`), `key left` back.
- `key enter` on a row shows its quest; the focus stays on the row, whose status then has `Shown`. `key space` on a marker
  takes the mark off and the focus stays on that quest's marker, in the list it moved to.
- In the pane the shown tab is the only one Tab reaches (`QuestTabButton`, `TabItem`); right goes on to the next and stops at the
  last; then ×, the details' scroller, the marking button and the content; `focus previous` the same way back.
- In a raid a new position makes the rows again with new distances; the focus is still on the same quest's row.

## The stills

No layout file reports a problem; no WARN or ERROR in the app log.

- `marker-focus`: the focus ring round a marked row's marker, its row not lit.
- `row-focus`: the ring round the row, whose quest the pane shows.
- `marker-unmarked`: the quest without its colour under COMPLETE, the ring on its marker.
- `tab-focus`: the ring on a tab beside the shown one.
- `raid-focus`, `raid-focus-kept`: the ring on a row of the raid's lists, before and after the player moved.
