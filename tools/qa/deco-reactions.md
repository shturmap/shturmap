# QA replay: Halloween's reactions

The owner, 2026-11-01, after the spider's sway and the graveyard's candle and fog: "Make some cute animations or things that
happen in a playful way when you click the spider or mouse-over the spider and the same with the graveyard." From a panel the
same night: the spider A, **"Startled"**, the graveyard A, **"Candle and hand"**, the hand cursor over a figure (Q1), held
still with the tour open (Q2), a mouse-over answered every time (Q3) (docs/DESIGN.md §4, "Halloween", *The reactions*).
Between raids only the figures answer: the spider (a hit circle 26 DIP across on its body), each tombstone and cross (its
outline and 3 DIP), the lit pumpkin (a circle 22 DIP across); the web, the thread, the tape, the mound, the tree, the glow and
the fog let the pointer through to the map. One reaction at a time, but a click takes over a mouse-over's; none in a raid or
while one loads, with the tour open, with Windows' animation effects off or in a snapshot. The rules are held by
`DecoReactionsTests` (which figure answers, where, one at a time, no rest, when they may) and `DevToolsTests` (the step); the
checks below are for the stills and the window's own hit test.

`deco-reactions.devscript` touches each figure with `deco <figure> [<n>] hover|click` (through the code the pointer's own
events call; the n-th tombstone or cross standing, from the left) and asks the window's hit test with `deco hits`. Each
reaction starts anew for each of its stills, so a still's moment is counted from its own touch; a still is taken about 0.1 s
after its step, and the waits before the stills are that much shorter than the moments below.

## Run it

On a developer build (Debug, or the dev build) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\deco-reactions'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\deco-reactions.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --halloween --no-follow --verbose --window 1600x900 --data `"$qa\data`" --dev-script `"$script`""
$app.WaitForExit()
```

- `--halloween` dresses the run up whatever the date; `--window 1600x900` stands the whole graveyard (about 1250×760 stands
  its right part alone, where `deco stone 2`, `stone 3`, `cross 2` and `cross 3` say "no … stands", and 900×560 none).
- Each folder holds `deco.png`, the decoration alone with its transparency (the panel's whole size, 1200×821 at 1600×900),
  over `window.png` (the window, its map's panel empty) and `map.png`. The figures are small: crop and enlarge `deco.png`
  over a dark ground (the spider within about 30–190 × 0–200, the graveyard within about 410–1110 × 690–815 at 1600×900).
- The app log (`$qa\data\logs`) has a line per `deco` step with its time: "deco spider hover: startle", "deco stone 1 hover:
  nothing: one at a time, the startle still runs", "… nothing: the figures answer nothing now", and `--verbose` adds
  "Halloween: the spider answers a hover: startle" as each starts.
- **The same script as a snapshot run:** add `--snapshot "$qa\snapshot-run" 300` to the arguments. Every `deco` step says
  "nothing: the figures answer nothing now", every `deco hits` finds the map everywhere, and every still's `deco.png` but
  `raid-loading`'s is the same to the byte, and the same as a plain `tools\fake-raid.ps1 -PlanOnly -Window 1600x900 -MoreArgs
  --halloween` snapshot's.

## What each still must show

Times are from the touch.

- **tour-open** (the session's first start, the tour open): the three `deco` steps before it said "nothing: the figures answer
  nothing now". The spider at its rest height (its body about 96 DIP down), legs not splayed; no hand, no puff, no flare.
- **The `deco hits` line** after `tour end`: `web`, `thread`, `tape`, `mound`, `fog`, `tree` and `glow` → `map`; `spider` →
  `spider`; `cross 1`, `stone 1`, `stone 2`, `cross 2`, `pumpkin 1`, `stone 3`, `cross 3` → their own figure.
- **spider-flinch** (0.15 s): the spider 8 DIP above its rest height (body about 88 DIP down), its legs splayed a third wider
  than at rest, the thread still running into its head.
- **spider-wide-1** (0.65 s) and **spider-wide-2** (1.95 s): the spider about 13 DIP to one side of the thread's anchor (108)
  and then about 13 DIP to the other, 8°, wider than the usual sway's 8 DIP; legs as at rest, at its rest height.
- **spider-drop-bottom** (0.35 s): the spider at the end of its stretched thread, 58 DIP below its rest (body about 154 DIP
  down), the thread straight and unbroken down to its head.
- **spider-bounce** (0.5 s): the spider about 10 DIP up from that bottom, the thread shortened with it.
- **spider-climb** (2.1 s): about halfway back up (body about 118 DIP down).
- **spider-click-takes-over**: the app log has, in this order, the startle, `stone 1 hover` and `pumpkin hover` "nothing: one
  at a time, the startle still runs", the drop, and the second click "nothing: one at a time, the drop still runs"; the still
  (0.35 s) shows the spider at the drop's bottom with its legs not splayed.
- **pumpkin-flare** (0.2 s): a warm halo around the lit pumpkin, about 18 DIP out, lighter towards the middle; the carved eyes
  and mouth brighter than at rest (compare `after-raid-rest`).
- **stone-wobble** (0.15 s) and **cross-wobble** (0.15 s): the first tombstone, then the right part's cross, leaning about 4° on
  its foot (its top about 2 DIP to one side); every other figure upright.
- **hand-out** (0.4 s): a small bony hand in `Ink`, a palm, four fingers and a thumb, about 13 DIP tall, all the way out of the
  mound in front of the second tombstone, its foot hidden at the ground line.
- **hand-wave** (0.5 s): the same before the second cross, leaning about 14° to one side about its wrist.
- **hand-sinking** (1.35 s): only the fingers above the ground line in front of the right part's tombstone, cut straight at the
  ground.
- **puff-out** (0.6 s): the pumpkin flared, and two soft `Muted` wisps on the mound's foot left and right of it, lower than the
  stones' tops, denser than the drifting wisp.
- **puff-thinned** (1.9 s): the two wisps further out (up to about 90 DIP from the pumpkin) and fainter.
- **raid-loading** (a click 0.3 s before `load`): the spider back at its rest height at once, as in any raid; the tape and the
  graveyard gone. The app log: `deco spider hover` "nothing: the figures answer nothing now", and `deco hits` finds `map` on
  the web, the thread and the spider.
- **after-raid-rest** (a second raid loaded 0.4 s into a hand): the graveyard back with no hand, every figure upright.
- **after-raid**: the `deco hits` line before it as after `tour end`, and the hand out in front of the first tombstone.

## What would be a fault

- Anything that answers in a raid, while one loads, with the tour open or in the snapshot run; a hand cursor or a lost map
  hover anywhere but right over a figure (a `deco hits` line with anything but `map` on the web, the thread, the tape, the mound,
  the tree, the glow or the fog).
- Two reactions at once (a hover's line not saying "one at a time" while one runs), or a click not taking over a hover's.
- A figure left out of its rest after its reaction or after a raid started mid-reaction: a leaning stone, a hand above the
  ground, a puff or a flare that stays, the spider below its rest or its legs splayed.
- Anything new over the map outside the graveyard's own place: a hand or a puff above the stones' tops, a puff past the mound's
  ends.
- The thread broken or not reaching the spider at the drop's bottom or a bounce.
