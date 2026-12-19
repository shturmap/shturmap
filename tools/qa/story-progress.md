# QA replay: story progress from screenshots

Story progress from screenshots (owner, 2026-12-19; docs/QUESTVIEW.md §19): the player opens a chapter in the game's
story screen and takes a screenshot; Shturmap reads it and updates that chapter, and never shows a story state as certain
that it can't vouch for. Slice E1 builds everything but the reader: the chapters' records and UNDO, their freshness (a
raid, a story-related log event, 7 days), drift, the lines on the Story group's rows, the details' head, answers and
tiles, the notices, the Story group's overview, and the counts taking a part as done only when done. Until the owner's
sample screenshots define the screen no reader is registered; the script's `story read <chapter> done <n>… [active <n>]
[unread <n>]`, `story fail`, `story age <days>` and `story undo` hand made-up readings to the same consumer (DESIGN.md §8,
`--dev-script`).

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

Every still: QUESTS up with the Story button held, STORY alone in the list; no layout file reports a problem, a sideways
scroller included; the app log has no WARN or ERROR line.

- `never-read`: the head "STORY · 10 NOT READ YET" (the corrections file's chapters), under it in Muted "To update a
  chapter, open it in the game's story screen and take a screenshot."; each chapter's row "n steps" and "Not read yet"
  under its name, no state mark.
- `chapter-not-read`: The Labyrinth chosen; its details' state line "Not read yet", its parts' chips with no word under
  them.
- `reading`: the notice "The Labyrinth: part 4 done, part 1 now active" and on its second line "Part 5 couldn't be read;
  it keeps its last state.", with UNDO; the head "STORY · 1 UP TO DATE · 9 NOT READ YET"; the chapter's row and details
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
  parts 3 to 5 Probably not started (a reading names the parts it saw; the others it read as not started), each with
  its age.
- `log-started`: the notice "Tour · part 5: started", the part named by its chapter and number, never ": started"
  with no name.
- `drift`: Tour chosen after part 5 started in the log: the block says POSSIBLY OUT OF DATE, the line, and "The game shows
  progress your last screenshot doesn't: take a new one."; part 4 Done with the check ("Done (a later quest shows it)"
  under its chip), part 5 Active with the amber square (the log's).
- `many-items`: Tour · part 4 pinned: its objective "Hand over 5 of these 38 items, found in raid", under it the amber
  link SHOW THE ITEMS, no item names in the line; part 5's "Hand over 2 of these 172 items, found in raid" likewise
  in the chapter's parts. An objective of three items or fewer names them, joined with "or".
- `many-items-open`: the link reads HIDE THE ITEMS and the 38 item names stand under it, one to a line, wrapping inside
  the pane; no sideways scroller.
- `failed`, `unknown`: the notice "Couldn't read the story chapter in your screenshot. Take it again with the whole list of
  parts in view.", without UNDO; nothing else changed.
- `overview`: the head "STORY · 1 UP TO DATE · 1 POSSIBLY OUT OF DATE · 8 NOT READ YET".
- `aged`: eight days on: "STORY · 2 POSSIBLY OUT OF DATE · 8 NOT READ YET", the lines "From your screenshot · 8 days".

At 900x560 the same, the details under the web; the overview's head and the how-to wrap, nothing cut.
