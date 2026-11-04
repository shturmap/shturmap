# QA replay: the same screenshot read again over the page

Drafted by the release UI QA pass of 0.8.0 (2026-11-04) for its finding on the feedback while a screenshot is read
(docs/DESIGN.md §4, *The stash desk*, *While a screenshot is read*, D: "a region read unchanged moves nothing"). With
the page up, the same screenshot read again (`desk read 1` over reading 1's page) ended with the whole page going out
and coming back in: 0.45 s after the log's `Example desk: reading 1 in` every item cell was gone (the loadout, the rig,
the pockets, the backpack, the stash, the ZHUK and WZ windows; `window.texts.txt` without an item), the head line's
totals and PRICES 3 MIN OLD standing; 3 s later everything was back. The cause was the developer script's staging, not
the session: its page at the reading's end was `DeskExample.View(1)`, which says what reading 1 changed over no page
(every region, the mode's first), so `DeskReadingRules.Entering` let every region come in anew. It now takes what the
reading changed over the page it was read over, as the session's end does (`DeskExample.Taken`); the log line says how
many regions changed. `DeskReadingRulesTests` (the made-up readings over a page) and `DeskReadingSessionTests` (the same
screenshot read again in the session) hold it.

`reading-reread-windows.devscript` runs C (reading 1 over no page), then D (the same reading again over the page), and
takes stills from just after D's end until 18 s past it.

## Run it

As `reading-feedback.md` says, with this script and `--window 1600x900`:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\reading-reread-windows'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\reading-reread-windows.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --verbose --data `"$qa\data`" --dev-script `"$script`" --window 1600x900"
$app.WaitForExit()
```

Windows' animation effects on (with them off nothing comes in either way, and the replay shows nothing). Keep the mouse
off Shturmap's window.

## What each still must show

- **c-end**: the page as reading 1 brings it, whole: the loadout, the rig, the pockets, the backpack, the stash, the
  ZHUK window with its items under the backpack's stem, the WZ window; the head line "ON YOU 3.70 M+ ₽ · STASH 7.46 M+ ₽
  · KEEP 2 · 6 · 3" and PRICES 3 MIN OLD at its right. The app log: `Example desk: reading 1 in, 8 regions changed`.
- **d-end-1s, d-end-3s, d-end-8s, d-end-18s**: each the same as c-end, item for item, no READING anywhere: nothing went
  out and nothing came in. `window.texts.txt` lists the items in every one, as many lines as c-end's. The app log:
  `Example desk: reading 1 in, 0 regions changed`.

## What the fault looked like

**d-end-1s** with every item cell empty (the frames and the regions' heads standing, a faint headwear coming in first),
the ZHUK and WZ windows empty longest; **d-end-3s** whole again. `reading-feedback.devscript`'s **d-done**, 2.1 s after
D's end, caught the ZHUK and WZ windows still empty.
