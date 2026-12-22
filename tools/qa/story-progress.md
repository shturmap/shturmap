# QA replay: story progress from screenshots

Story progress from screenshots (owner, 2026-12-19; docs/QUESTVIEW.md §19): the player opens a chapter in the game's
story screen and takes a screenshot; Shturmap reads it and updates that chapter, and never shows a story state as certain
that it can't vouch for. The replay exercises the chapter records and Undo, freshness (a raid, a story-related log event, 7 days), drift,
rows, details, answers, tiles and notices, plus active work and local wording. The script's synthetic readings use the
same consumer as StoryChapterReader; no real screenshots enter this replay. `story read <chapter> done <n>… [active <n>]
[unread <n>]`, `story fail`, `story age <days>` and `story undo` exercise the original progress flow.

`story-progress.devscript` replays it on the fake game: the chapters and their steps are the corrections file's, named by
their ids; the readings are made up, and the quests' states come through the fake game's log. The model's rules are held
by `StoryProgressTests` (made-up chapters) and `QuestStoryTests`; the checks below are for the stills.

## Run it

On a developer build (Debug) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\story-progress-data'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\story-progress.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --no-follow --verbose --data `"$qa`" --dev-script `"$script`" --window 1600x900"
$app.WaitForExit()
```

Stills go to `%TEMP%\shturmap-qa\story-progress\<still>`; then once more with `--window 900x560` and a fresh data folder.
The texts are English only while German is paused.

## The stills

The original stills: QUESTS up with the Story button held, STORY alone in the list; no layout file reports a problem, a sideways
scroller included; the app log has no WARN or ERROR line.

- `never-read`: the head "STORY · 10 NOT READ YET" (the corrections file's chapters), under it in Muted "To update a
  chapter, open it in the game's story screen and take a screenshot."; each chapter's row "n steps" and "Not read yet"
  under its name, no state mark.
- `chapter-not-read`: The Labyrinth chosen; its details' state line "Not read yet", its parts' chips with no word under
  them.
- `reading`: the notice "The Labyrinth: part 4 done, part 1 now active" with UNDO; part 5 keeps its previous state without an off-screen failure notice; the head "STORY · 1 UP TO DATE · 9 NOT READ YET"; the chapter's row and details
  "From your screenshot · 0 s" (seconds); under the parts' chips Active, Not started, Not started, Done (part 4's chip
  with the check).
- `undone`: no notice; The Labyrinth not read yet again, the head back to 10 NOT READ YET.
- `fresh`: no notice; The Labyrinth and Tour up to date, "From your screenshot · n s" under their names.
- `part-fresh`: The Labyrinth open, part 2 chosen: its details' state line ACTIVE and "From your screenshot · n s" under
  it in Muted; part 1 with the check.
- `part-stale`: after a raid on Customs, part 2 still chosen: PROBABLY ACTIVE · LAST SEEN n S AGO, and under it the block
  with its dotted Amber rule: POSSIBLY OUT OF DATE, "From your screenshot · n s · 1 raid since"; in the list the
  chapter's row carries the same block under "5 steps", part 2 under it "Probably active · last seen n s ago" with no
  block of its own.
- `stale`: The Labyrinth chosen: its state line gone, the block alone under "Story"; part 1 Done, part 2 Probably active,
  part 3 Waiting for part 2, parts 4 and 5 Probably not started (a reading names the parts it saw; the others are inferred), each of these two with
  its age.
- `log-started`: the notice "Tour · part 5: started", the part named by its chapter and number, never ": started"
  with no name.
- `drift`: Tour chosen after part 5 started in the log: the block says POSSIBLY OUT OF DATE, the line, and "The game shows
  progress your last screenshot doesn't: take a new one."; part 4 Done with the check ("Done (a later quest shows it)"
  under its chip), part 5 Active with the amber square (the log's).
- `many-items`: Tour · part 4 shown: its objective "Hand over 5 of these 38 items, found in raid", under it the amber
  link SHOW THE ITEMS, no item names in the line; part 5's "Hand over 2 of these 172 items, found in raid" likewise
  in the chapter's parts. An objective of three items or fewer names them, joined with "or".
- `many-items-open`: the link reads HIDE THE ITEMS and the 38 item names stand under it, one to a line, wrapping inside
  the pane; no sideways scroller.
- `failed`, `unknown`: the notice "Couldn't read the story chapter in your screenshot. Take it again with the whole list of
  parts in view.", without UNDO; nothing else changed.
- `overview`: the head "STORY · 1 UP TO DATE · 1 POSSIBLY OUT OF DATE · 8 NOT READ YET".
- `aged`: eight days on: "STORY · 2 POSSIBLY OUT OF DATE · 8 NOT READ YET", the lines "From your screenshot · 8 days".

- `plan-waiting`, `details-waiting`: Falling Skies with part 1 done and part 6 active, on Shoreline: part 7 stands last under
  PROGRESS with "Waiting for part 6" under its name, no mark of it on the map, nothing of it under BRING, and the counts
  leave it out; shown at the right it says WAITING FOR PART 6 and its place is on the map.

At 900x560 the same, the details under the web; the overview's head and the how-to wrap, nothing cut.

## Active parts and local wording (2026-12-20)

The last four stills extend the replay to active story work. `story words <chapter> <part>` injects a reading with
fixed made-up matched objective lines; it accepts no screenshot text. `quests chapter <chapter>` uses the chapter chip's
click handler. The placed example is Falling Skies part 15 on Woods (numbered in play order since 2026-12-20); Batya part 1 currently has no supplied place.

- `plan-story-mark`: Plan lists and counts the active part on Woods; its place has a map mark. Its title includes the
  made-up copper beacon wording. Its state line retains the screenshot age.
- `chapter-chips`: all chapters have named chips with status marks under Story; Falling Skies is selected and only that
  chapter's rows remain. At both window sizes the chips wrap and the fixed rail can scroll vertically when necessary.
  Tab reaches each chip; Space or Enter filters it. A trader portrait clears the chapter choice.
- `own-words`: the shown part's title and objective use the made-up reading, with the small provenance note. Typed
  wording remains the fallback for objectives absent from a reading. Hover its row to check the same preview title.
- `raid-story`: the Woods plane objective becomes NEXT at the scripted position and the
  pane at the right shows the made-up wording with screenshot provenance. No click is needed to open it.

Build Debug and Release, run the solution tests, then replay at 1600x900 and 900x560 with separate data folders as above.
Check that logs contain no made-up objective sentence; story diagnostics contain counts only. Tests use synthetic ids
and 2026-01-01. Windows build, tests, snapshots and independent UI QA must be run by the conductor.
