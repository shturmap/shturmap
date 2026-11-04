# QA replay: feedback while a screenshot is read

The owner's ask: feedback while a stash or GEAR screenshot is read ("a visual feedback that we detect that the user wants
to get the value of the items … like … Spotify … placeholder albums"); on the owner's PC a GEAR picture took 2.25 to
3.71 s to read with nothing on screen changing until all of it was done. From the decision page of 2026-11-04 the owner
picked D1 C + D, with the note "Also maybe the sweep animation in the outlines?" (docs/DESIGN.md §2, *The desk's layout
looks first*; §4, *The stash desk*, *While a screenshot is read*; "Design system", *Motion*, the desk's fourth motion).

`reading-feedback.devscript` stages the made-up desk's readings (`Rules.DeskExample`) as a screenshot's reading under way
brings them, slowed so the states can be pictured: the developer script's `desk read <n> <ms>` says READING in the status
bar at once, hands the desk the reading's outline 0.3 s in (the made-up regions' cells as frames of no item), then one
region read every `<ms>`, then the page in hand, through the same composition as the session's (`DeskUnderway.Compose`).
First over no page (C), then over the page up (D, the same screenshot again), then reading 2's screenshot over it (a LEDX
new to the backpack). The rules are held by `DeskUnderwayTests`, `DeskReadingRulesTests`, `DeskReadingSessionTests` and
`DeskReaderTests` (the drawn GEAR tab's hand-over); the stills are for the looks. A still takes longer than the 0.3 s the
outline takes, so the stills are states, not times: the app log's `Example desk: reading n under way, k of m regions
read` says which.

## Run it

On a developer build (Debug, or the dev build) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\reading-feedback'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\reading-feedback.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --verbose --data `"$qa\data`" --dev-script `"$script`" --window 1600x900"
$app.WaitForExit()
```

- The stills go to `%TEMP%\shturmap-qa\reading-feedback\c-0s`, `c-outline`, `c-sweep`, `c-sweep2`, `c-mid`, `c-done`, `d-0s`,
  `d-outline`, `d-mid`, `d-done`, `d-new` and `d-new-done`; then `--culture de-DE` and `--window 900x560` for the other
  runs.
- Windows' animation effects on: with them off there is no sweep and every cell stands at once (the outlines still and
  the regions filling all the same). Keep the mouse off Shturmap's window.

## What each still must show

- **c-0s, c-outline** (C, no page before): the status bar's "SCREENSHOTS · READING", "· READING" in amber ("SCREENSHOTS ·
  WIRD GELESEN" in German), fitting its bar at 900×560. The desk in the map's place, PLAN | DESK with DESK raised; the
  head line "READING YOUR SCREENSHOT" („DEIN SCREENSHOT WIRD GELESEN"), its right end empty (no prices' age). Every
  region the screenshot shows headed "<NAME> · READING", the word in amber, no date; a head that wraps (SPECIAL SLOTS)
  wraps within the room its head always keeps, nothing under it moved. In each region the cells as outlines at their
  real shapes (the backpack's Zhuk two by two, the stash's case), each in the outline's still look, `Raised` in a 1 DIP
  `Muted` frame: told apart at a glance from an empty slot (`Cell` in `LineStrong`) and a grid's empty cells (`Line`
  hairlines), with the effects off too (UI QA pass of 2026-11-04: they were the same); never dashed, never amber; POUCH
  the dashed frame (no screenshot showed it). A region read already (the stash, the first the made-up page lists) full,
  its head without READING. No notice at the top.
- **c-sweep, c-sweep2** (0.6 and 0.9 s on): the outlines as in c-outline. These stills can't show the sweep: a still
  takes 0.5 to 0.9 s and the band moves on meanwhile (the UI QA pass of 2026-11-04 never caught it here);
  `reading-sweep.devscript` beside this file, with the regions slowed to 8 s, catches it.
- **c-mid**: more regions in (their art, figures and notches), their "· READING" gone; the rest still outlines with their
  word; the Zhuk's stem drawn once its cell is in. The head line still "READING YOUR SCREENSHOT".
- **c-done**: the page as `desk.md`'s `first`: no READING anywhere, the head line's totals "ON YOU 3.70 M+ ₽ · STASH
  7.46 M+ ₽ · KEEP 2 · 6 · 3" (counted up from nothing; a still catches it at its end), "PRICES … OLD" at its right, the
  status bar's SCREENSHOTS alone.
- **d-0s, d-outline** (D, the page up, the same screenshot again): the page as it stood, nothing dimmed or moved; the head
  line keeps its totals and says READING in amber at its right end („WIRD GELESEN"), in the prices' age's place; the
  regions the screenshot shows headed "· READING"; no outline over an item (the page's items stand). No notice.
- **d-mid**: the regions read so far without their word, nothing on them moved (an unchanged region comes in no more);
  the rest still "· READING".
- **d-done**: as c-done; the totals as they were (the reading changed nothing).
- **d-new** (reading 2's screenshot over the page: the backpack with a LEDX more at 3,4): the backpack "· READING", the
  LEDX's place an outline in the outline's look among the backpack's items (amber nowhere on it), and so the cell at
  3,3 that the page read as nothing (a cell of no item in a region being read); the rest as it stood.
- **d-new-done**: the LEDX in at 3,4 with its notch, the backpack's head undated; every other region stepped back
  (faint, dated "· 1 JAN 14:02" in UTC), as `desk.md`'s `kept`; "ON YOU 4.60 M+ ₽".

## More replays

Drafted by the UI QA pass of 2026-11-04 and kept beside this file, each with its own `.md`: `reading-sweep.devscript`
(the sweep's band caught in stills, the regions slowed to 8 s) and `reading-real.devscript` with `run-real.ps1` (real
pictures of the git-ignored set dropped into the developer view's fake game: the notice's wait and the outline's time on
a real reading).
