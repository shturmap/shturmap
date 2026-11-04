# QA replay: the sweep while a screenshot is read

Drafted by the UI QA pass of the feedback while a screenshot is read (2026-11-04; docs/DESIGN.md "Design system",
*Motion*, the desk's fourth motion; §4, *While a screenshot is read*), kept for the next pass. The sweep, a soft band of
the ink's light, crosses the outlines of the regions still being read, left to right at 700 DIP a second, resting
0.8 s past the page's edge. The stills of `reading-feedback.devscript` can't show it: a still takes 0.5 to 0.9 s and
the outline stands only a moment there. This replay slows each region to 8 s (`desk read 1 8000`) and takes six stills
back to back; the sweep runs on the window's own timer, so a still catches the band where it is. With Windows'
animation effects off there is no sweep (and the stills show none); keep them on.

## Run it

On a developer build (Debug, or the dev build) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\reading-sweep'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\reading-sweep.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --verbose --data `"$qa\data`" --dev-script `"$script`" --window 1600x900"
$app.WaitForExit()
```

## The stills

- **s1 to s6**: the desk under way over no page (C), the regions being read headed "· READING", their outlines in the
  outline's still look (`Raised` in a `Muted` frame). In most of the stills (the UI QA pass caught it in 4 of 6) a soft
  vertical band of light, at most a faint brightening, over the outlines, at a different place in each, further right
  the later the still within one crossing; none over an item, a region read or the dashed POUCH. A still without a band
  falls in the 0.8 s rest.
