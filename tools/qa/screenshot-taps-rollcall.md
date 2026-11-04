# QA replay: screenshot taps during the roll call

Drafted by the UI QA pass of the screenshot taps (2026-11-04; docs/DESIGN.md §4, "Screen anatomy", *Screenshot taps*,
and *Extracts*, the roll call), kept for the next pass: two taps while the extract list's roll call, YOUR EXTRACTS THIS
RAID, stands at a raid's start, following on. The roll call takes the cue's place in the map's column and the plate
the notices' place at the top centre of the map; the two must not cover each other. What the taps are:
`screenshot-taps.md` beside this file; the roll call alone: `extract-roll-call.md`.

## Run it

On a developer build (Debug, or the dev build) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\screenshot-taps-rollcall'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\screenshot-taps-rollcall.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --follow --verbose --window 900x560 --data `"$qa\data`" --dev-script `"$script`""
$app.WaitForExit()
```

Then `--culture de-DE`, and `--window 1600x900`.

## The stills

- **r1-taps-in-rollcall**: 0.8 s after the taps, inside the roll call: the plate (two amber pips, SCREENSHOT TAPS and
  the view in amber) whole at the top centre of the map, the roll call's band and its extracts whole under it; the
  view moved as the code says.
- **r2-later**: 2.5 s on: the plate gone or fading (it stands 3 s after the code, then fades over 0.3 s); the roll call
  as it goes on.
- **r3-after**: the roll call over and its icons landed; no plate, nothing left of the taps but the view.

Open nit from that pass, for the owner: the plate pushes a notice onto the roll call's top hairline (docs/NEXT.md).
