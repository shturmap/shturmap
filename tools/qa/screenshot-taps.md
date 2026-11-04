# QA replay: screenshot taps

The owner's ask of 2026-11-04: "We do not want to work with global macros in the app. What we can do, however, is to
check if the user tapped the screenshot button in short succession and assign function to that. … two-tapping the
screenshot button toggles the map-zoom between close and 2/3 and three-taps zooms fully out." From the decision page of
2026-11-04 the owner chose D2 A, named "Screenshot taps" (docs/DESIGN.md §4, "Screen anatomy", *Screenshot taps*). In a
raid a screenshot within 0.7 s of the one before, by the files' times, is a tap of the same run: the first is an
ordinary screenshot (it pings), the second and third move the position silently and are a code each. Two taps go back
and forth between near (the close-up, settings' Close-up: CLOSEST by default, 12 DIPs a metre) and the area (1.7 times the whole
map's zoom, around the player); three show the whole map, and two from there go back to the view before it. The view
moves over 0.6 s; a plate at the top centre of the map says the code, naming the other one for the first three runs.

`screenshot-taps.devscript` replays it with the `taps <n> <s>` step: n screenshots at the last position, s seconds apart,
each written as the game writes them (the owner's check in the game: quick presses about 0.2 s apart). The rules are held
by `ScreenshotTapsTests` (timing, the silent taps, nothing read) and `TapViewsTests` (the views, the overrides, near
remembered, the whole map held while following).

## Run it

On a developer build (Debug, or the dev build) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\screenshot-taps'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\screenshot-taps.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --follow --verbose --data `"$qa\data`" --dev-script `"$script`""
$app.WaitForExit()
```

- Then `--culture de-DE`, `--window 900x560` and `--window 1600x900`, and once with `--no-follow` instead of `--follow`.
- `--verbose`: the app log has a `Screenshot taps: <n> taps, the view to <near|area|whole>` line for each code, and none
  for the slow double.
- Windows' animation effects on: with them off the view jumps and the plate goes without its fade; the stills are the
  same. Keep the mouse off Shturmap's window.

Each folder holds `window.png` (the window, the plate in the map's column; the map's panel empty) and `map.png` (the map
alone).

## The stills

Each code's still is taken 0.8 s after its taps (the move of 0.6 s done, the plate up for 3 s); 3.5 s lie between codes,
so each plate is gone before the next.

- **t0-start**: the raid on Customs, the position at K3-4, the whole map fitted (following on: on the player at that
  zoom). No plate.
- **t1-area**: `map.png` the area around the player, about 1.7 times the whole map's zoom, the player a sixth of the view
  behind its middle, the way they face; tap 1's ping still ringing (it is an ordinary screenshot). `window.png` the plate
  at the top centre of the map: two amber pips and one outlined, SCREENSHOT TAPS · AREA (AREA in amber), "Again: your
  zoom · 3 taps: whole map" under it. Must not: a second ping, a trail point at the player.
- **t2-near**: the close-up (CLOSEST: on Customs about 50 px a map unit, the buildings around the player large), on the player. The plate: SCREENSHOT TAPS · CLOSE-UP,
  "Again: area · 3 taps: whole map".
- **t3-whole**: the whole map, as the button shows it. The plate: three amber pips, SCREENSHOT TAPS · WHOLE MAP,
  "2 taps: back". The app log has an `area` line just before the `whole` one: the second tap set off, the third
  overrode it.
- **t4-whole-held**: a new position (J3-3) pinged on the whole map; following on, the view is still the whole map, not
  centred on it. No plate.
- **t5-back-later**: two taps from the whole map went back to near (the view before the three taps). The plate:
  SCREENSHOT TAPS · CLOSE-UP, and no line under it (the fourth run).
- **t6-slow-double**: two screenshots 1.5 s apart: no plate, no `Screenshot taps:` line in the log; the second pings.

At 900×560 the plate stands between the map's left edge and the floor list, whole, in both languages (German:
SCREENSHOT-TAPS · UMGEBUNG, "Nochmal: Nahansicht · 3 Taps: ganze Map"); the player's reference at the map's top left
isn't drawn under it. With `--no-follow` the views are the same; at t4 the view stays as it is, as it would without taps.

## More moments

Drafted by the UI QA pass of 2026-11-04 and kept beside this file, each with its own `.md`:
`screenshot-taps-extra.devscript` (with `--no-follow`: a code inside the move, the plate over a notice and with the edge
badge, a code taking the off-view notice with it) and `screenshot-taps-rollcall.devscript` (two taps during the extract
list's roll call).
