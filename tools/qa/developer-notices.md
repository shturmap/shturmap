# QA replay: the developer notices

The owner decided on 2026-11-05 that the developer build's two notices for the checks of docs/UPDATES.md, a newer game
build and tarkov.dev's data changed, leave the main window's notice line, which is the player's, and show in the
developer view only (docs/DESIGN.md §8, "Developer aids", *A new game build*, *tarkov.dev's data changed* and *The
developer view*). The session keeps them with their times (`GameSession.DevNotices`), since they come seconds after the
start, and the view shows them at the top of its PLAY tab, DEVELOPER NOTICES, newest first. That neither goes through the
main window's notices is held by `GameBuildNoticeTests`, `DataDriftNoticeTests` and `DevNoticesTests`; the checks below
are for the stills.

A `--dev-view` session's own checks are off (its game is made up, and its data would take the news before the
developer's own session), so `developer-notices.devscript` makes an example with `trigger notice`, which keeps a notice
through the same path: "Example: Game build 1.1.6.0.48001 is new: time for the checks after a patch (docs/UPDATES.md)".

## Run it

On a developer build (Debug, or the dev build) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\developer-notices'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\developer-notices.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --no-follow --verbose --data `"$qa\data`" --dev-script `"$script`""
$app.WaitForExit()
```

- The stills go to `%TEMP%\shturmap-qa\developer-notices\t0`, `t1` and `t2`. The texts are English in code in every
  language (developer texts aren't translated), so one run at the default size is enough.
- Each folder holds `window.png` (the main window) and the developer view's `devview-play.png` and `devview-build.png`.
- `--verbose`: the app log (`$qa\data\logs`) has "Developer view: script: trigger notice" and "Developer view: trigger
  notice" for each.

## What each still must show

- **t0**: `devview-play.png` begins with FAKE GAME; no DEVELOPER NOTICES heading (a fake game's session shows the
  section once a notice has come). `window.png`: Customs in Plan, its notice line at the map's top with the player's own
  notice of `tour end`, "The tour stays in help: F1, then TAKE THE TOUR.": where a developer notice stood until
  2026-11-05.
- **t1**: `devview-play.png` begins with DEVELOPER NOTICES in the view's amber headings, then one line: the time
  (HH:mm:ss, in the mono face, a little faint) and "Example: Game build 1.1.6.0.48001 is new: time for the checks after a
  patch (docs/UPDATES.md)" wrapped within the view's width; FAKE GAME below it. `window.png`: the tour's notice gone, no
  notice line, no badge, nothing new.
- **t2**: two such lines, the newer time first; `window.png` as in t1.

Not covered by a still: F12 on a session reading the real game, where the section stands at the top of PLAY above "NOT A
DEVELOPER SESSION", with "None since the start. …" until a notice comes (a script runs only in a `--dev-view` session).
