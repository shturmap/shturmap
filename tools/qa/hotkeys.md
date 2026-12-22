# QA replay: the optional global hotkeys

The optional global hotkeys (owner, 2026-12-19; docs/QUESTVIEW.md §17, DESIGN.md §2): off unless `Shortcuts that work
while the game has the focus` is ticked in Settings' GLOBAL HOTKEYS; on, Shturmap asks Windows for eight combinations
with `RegisterHotKey` (`src/Shturmap.App/GlobalHotkeys.cs`, the one file allowed to), each changing only its own view:
previous and next quest in the raid's rail (Ctrl+Alt+K, J), mark or unmark (P), tick the nearest objective (T), pictures (O), details (D), zoom in and out
(Page Up, Page Down). Each row has its combination's box, `Reset` and its state (`OFF`, `REGISTERED`, `WINDOWS REFUSED
IT`); under it, where they apply: `Already used for {action}.`, the refusal's line, the clash with the game's
`Control.ini`, and the character the combination types on the keyboard layout. The shortcuts that do something
in the view on screen are named at the top of the window (none for a refused one), and help lists them all.

`hotkeys.devscript` replays it on the fake game. A script never asks Windows: its `hotkey` steps count every combination
as registered but those `hotkey refuse` names, and run an action as a press of its combination does, through the same
code; a refused one does nothing, as it never arrives. Real registration, a press while the game has the focus, a
combination another program holds and the exit giving them back are checked by hand on the PC, not in a replay. The quests are tarkov.dev's, named by their ids; their states
are made up through the fake game's log. The raid is played with the corrections file's real briefs and the wiki's
pictures, then with made-up ones drawn by the app (`wiki demo`). The game's bindings in `settings-warnings` are made up
(`hotkey game`). The rules are held by `NearestTickTests`, `HotkeysTests` (defaults, combinations, duplicates, the clash, a made-up layout,
diagnostics), `ShortcutLabelsTests` (which are named, heads, pairs), `GameSettingsTests` and `SafetyTests`.

## Run it

As `quest-details.md` says, with `tools\qa\hotkeys.devscript` and its own data folder; then at `900x560` with another
data folder (docs/QA.md, "Replay scripts"). Settings' stills are each folder's `settings.png`.

## The stills

Every still: no layout file reports a problem, a sideways scroller included; no WARN or ERROR in the app log.

- `settings-off`: GLOBAL HOTKEYS before Close-up: the tick unticked, the note, eight rows each `OFF`; no hint anywhere.
- `settings-on`: ticked; every row `REGISTERED`; under the first tick `Show the shortcuts at the top of the window`, ticked;
  in the window, the zoom keys at the top.
- `settings-refused`: Zoom out `WINDOWS REFUSED IT` in Amber, `Another program uses this combination. …` under it; in the
  window `PgUp Zoom in` alone at the top.
- `settings-recording`: Details' box in an Amber frame saying `Press a combination with Ctrl or Alt`.
- `settings-warnings`: under the tick, the two notes (the second `The game still sees Ctrl and Alt being pressed. …`);
  Mark or unmark `The game uses Ctrl+Alt+P too. …` beside a dotted Amber rule, Previous quest (the game's K alone) without one; Zoom in on Ctrl+Alt+Q with `On your keyboard this combination types @. …` on a German
  layout (no line on a US one); Details still Ctrl+Alt+D with `Already used for Mark or unmark.` under it.
- `start-notice`: the notice `Windows refused Ctrl+Alt+PageDown for Zoom out. Choose another in Settings.`
- `plan-hints`: Background Check shown in Plan, at the top Mark, Pictures, Details and the zoom, one head `Ctrl+Alt +`; no keys on
  the controls (their tooltips end with theirs).
- `plan-pictures`: its pictures over the map, no zoom at the top.
- `plan-details`: closed by Details, then opened again: the pane back on Background Check.
- `raid-hints`: the raid's pane following NEXT, nothing marked: no `‹ Quest ›` at the top.
- `raid-marked`: a second quest marked: `K ‹ Quest › J` at the top, first.
- `raid-next`: the tab after Next shown, `STAYS ON THIS QUEST`; with nothing marked only Next is there and nothing changes.
- `raid-pictures`: the shown quest's pictures over the map's room.
- `raid-ticked`: NEXT's objective ticked: the notice `Ticked: … Ctrl+Alt+T again undoes it.`, NEXT names another one.
- `raid-unticked`: `Open again: …`; NEXT names the first one again.
- `raid-closed`: the details closed; at the top Tick, Details and the zoom alone.
- `demo-raid-hints`, `demo-raid-previous`, `demo-raid-pictures`: the same with made-up briefs and pictures; Previous
  shows the tab before the shown one, round from Next to the last.
- `mixed`: three heads: `Ctrl +` F7 Mark and the zoom, `Alt +` F8 Pictures, `Ctrl+Alt +` Details.
- `labels-off`: no keys on the main screen; the same map height as before where the line stood in the bar.
- `off`: unticked, the second tick greyed: Settings' every row `OFF` (`settings.png`), no keys left in the window.
- `off-help`: help's one line under KEYS (`help.png`), no combinations listed.
