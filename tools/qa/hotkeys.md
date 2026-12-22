# QA replay: the optional global hotkeys

The optional global hotkeys (owner, 2026-12-19; docs/QUESTVIEW.md §17, DESIGN.md §2): off unless `Shortcuts that work
while the game has the focus` is ticked in Settings' GLOBAL HOTKEYS; on, Shturmap asks Windows for eight combinations
with `RegisterHotKey` (`src/Shturmap.App/GlobalHotkeys.cs`, the one file allowed to), each changing only its own view:
previous and next quest in the raid's rail (Ctrl+Alt+K, J), mark or unmark (P), tick the nearest objective (T), pictures (O), details (D), zoom in and out
(Page Up, Page Down). Each row has its combination's box, `Reset` and its state (`OFF`, `REGISTERED`, `WINDOWS REFUSED
IT`); under it, where they apply: `Already used for {action}.`, the refusal's line, the clash with the game's
`Control.ini`, and the character the combination types on the keyboard layout. The combinations stand under their
controls' words while on (none for a refused one), and help lists them.

`hotkeys.devscript` replays it on the fake game. A script never asks Windows: its `hotkey` steps count every combination
as registered but those `hotkey refuse` names, and run an action as a press of its combination does, through the same
code; a refused one does nothing, as it never arrives. Real registration, a press while the game has the focus, a
combination another program holds and the exit giving them back are checked by hand on the PC, not in a replay. The quests are tarkov.dev's, named by their ids; their states
are made up through the fake game's log. The raid is played with the corrections file's real briefs and the wiki's
pictures, then with made-up ones drawn by the app (`wiki demo`). The game's bindings in `settings-warnings` are made up
(`hotkey game`). The rules are held by `NearestTickTests` (tick, undo, too late, gone in between), `HotkeysTests` (defaults, combinations, duplicates, the clash, a made-up layout,
diagnostics), `GameSettingsTests` and `SafetyTests`.

## Run it

As `quest-details.md` says, with `tools\qa\hotkeys.devscript` and its own data folder; then at `900x560` with another
data folder (docs/QA.md, "Replay scripts"). Settings' stills are each folder's `settings.png`.

## The stills

Every still: no layout file reports a problem, a sideways scroller included; no WARN or ERROR in the app log.

- `settings-off`: GLOBAL HOTKEYS before Close-up: the tick unticked, the note, eight rows each `OFF`; no hint anywhere.
- `settings-on`: ticked; every row `REGISTERED`; in the window, the map's + and − with Ctrl+Alt+PageUp and PageDown under
  them.
- `settings-refused`: Zoom out `WINDOWS REFUSED IT` in Amber, `Another program uses this combination. …` under it; in the
  window no hint under the map's −.
- `settings-recording`: Details' box in an Amber frame saying `Press a combination with Ctrl or Alt`.
- `settings-warnings`: under the tick, the two notes (the second `The game still sees Ctrl and Alt being pressed. …`);
  Mark or unmark `The game uses Ctrl+Alt+P too. …` beside a dotted Amber rule, Previous quest (the game's K alone) without one; Zoom in on Ctrl+Alt+Q with `On your keyboard this combination types @. …` on a German
  layout (no line on a US one); Details still Ctrl+Alt+D with `Already used for Mark or unmark.` under it.
- `start-notice`: the notice `Windows refused Ctrl+Alt+PageDown for Zoom out. Choose another in Settings.`
- `plan-hints`: Background Check shown in Plan, no hint in its pane (×'s and Mark for raid's tooltips end with theirs); the zoom combinations under + and −.
- `plan-pictures`: its pictures over the map, Ctrl+Alt+O under `← Back to map`.
- `plan-details`: closed by Details, then opened again: the pane back on Background Check.
- `raid-hints`: the raid's pane following NEXT: `Ctrl+Alt+K / Ctrl+Alt+J` at the end of the line under its tabs.
- `raid-next`: the tab after Next shown, `STAYS ON THIS QUEST`; with nothing marked only Next is there and nothing changes.
- `raid-pictures`: the shown quest's pictures over the map's room.
- `raid-ticked`: NEXT's objective ticked: the notice `Ticked: … Ctrl+Alt+T again undoes it.`, NEXT names another one.
- `raid-unticked`: `Open again: …`; NEXT names the first one again.
- `raid-closed`: the details closed; `Quest details` on the map with Ctrl+Alt+D under it.
- `demo-raid-hints`, `demo-raid-previous`, `demo-raid-pictures`: the same with made-up briefs and pictures; Previous
  shows the tab before the shown one, round from Next to the last.
- `off`: unticked: Settings' every row `OFF` (`settings.png`), no hint left in the window.
- `off-help`: help's one line under KEYS (`help.png`), no combinations listed.
