# QA replay: screenshot taps, more moments

Drafted by the UI QA pass of the screenshot taps (2026-11-04; docs/DESIGN.md §4, "Screen anatomy", *Screenshot taps*),
kept for the next pass: the moments `screenshot-taps.devscript` doesn't take. A code inside the 0.6 s move, the plate
over the first fix's notice, the plate with the edge badge, and a code that brings a position out of view back into it,
with following off. What the taps are and how a code moves the view: `screenshot-taps.md` beside this file.

## Run it

On a developer build (Debug, or the dev build) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\screenshot-taps-extra'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\screenshot-taps-extra.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --no-follow --verbose --window 900x560 --data `"$qa\data`" --dev-script `"$script`""
$app.WaitForExit()
```

Each folder holds `window.png` (the plate and the notices) and `map.png` (the map alone). A still takes 0.1 to 0.9 s,
so the "at once" stills are states, not times: the app log's `Screenshot taps:` lines say which code came.

## The stills

- **m1-mid-move**: two taps 1.2 s after the first position, a still at once: the view on its way to the area, the plate
  up (SCREENSHOT TAPS · AREA).
- **m2-plate-notice**: the move done: the plate at the top centre of the map above the first fix's notice, both whole,
  neither over the other.
- **m3-plate-edge**: two taps (near), then an ordinary screenshot far north, out of view: the sand edge badge at the
  map's edge, and under the plate the notice "Your new position is outside the part of the map shown: press F, or click
  the arrow at the edge."
- **m4-mid-whole**: three taps, a still at once, the view on its way to the whole map: the plate SCREENSHOT TAPS ·
  WHOLE MAP with three amber pips. The off-view notice is gone with the edge badge (the code brings the position into
  view; UI QA pass of 2026-11-04: it stood its 5 s on under the plate, its words false).
- **m5-whole-done**: the whole map, the position in view at the north, no edge badge, no off-view notice; the plate.
