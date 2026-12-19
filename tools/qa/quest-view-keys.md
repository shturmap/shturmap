# QA replay: focus and Esc in the quest view out of a raid

Where the keyboard's focus goes in the quest view (docs/QUESTVIEW.md §2, §6, §7, §10), drafted in the UI QA pass of the
raid's layout A (2026-12-19), where the pictures turning to loading frames dropped a picture's focus onto the next
control and scrolled the details to it, and a quest card's IN THE QUEST WEB → while an answer showed focused nothing.
`quest-view-keys.devscript` replays it on the fake game: Chemical - Part 4 started through its log, its brief and
pictures made up and drawn by the app (`wiki demo`), never the wiki's or the game's. Tab order and Enter or Space on
rows and tiles have no script step; `quests focus` gives a tile the focus as Tab brings it there.

## Run it

On a developer build (Debug) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\quest-view-keys'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\quest-view-keys.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --no-follow --verbose --data `"$qa\data`" --dev-script `"$script`""
$app.WaitForExit()
```

Then `--window 900x560` (docs/QA.md, "Replay scripts"). The app log (`$qa\data\logs`) names where a card's link put the
focus ("opened by its card's link, focus on its row in the answer" or "…, not in the answer, focus on the details") and
where Esc left it ("Quest view left: focus on the MAP list").

## The stills

Every still: QUESTS chosen, Chemical - Part 4 chosen with its details at the right; no layout file reports a problem.

- `picture-open`: its first picture in the details' place: "Chemical - Part 4 · picture 1 of 2" with CLOSE focused.
- `picture-esc`: Esc: the details back where they stood, the focus ring on the first picture (below the details'
  fold at 900x560, the details not scrolled to it).
- `loading-focus`: the pictures loading ("Loading picture…" in each frame): the focus ring around the
  details' scroller, the details not scrolled (the objectives' pictures where they stood), no control of the details
  focused.
- `answer-tile-focus`: its needs asked: COMPLETE ANSWER, "Before Chemical - Part 4", its row under THE GOAL; the small
  web, the Chemical - Part 4 tile with the focus ring.
- `answer-esc`: Esc on the tile: the answer cleared, the list's groups back, no header, no middle head.
- `card-answer-row`: its needs asked again, PLAN, its card's IN THE QUEST WEB → clicked: the view with the answer kept
  (header, "Before Chemical - Part 4"), its row under THE GOAL with the focus ring, no card open.
- `card-answer-details`: Debut's needs asked, PLAN, Chemical - Part 4's card link clicked: the answer kept ("Before
  Debut", Debut under THE GOAL, no row focused), Chemical - Part 4 chosen in the details, the focus ring around the
  details' scroller.
- `view-esc`: Esc clears the answer, Esc again leaves: Plan, the MAP list with the focus ring; the log says "Quest view
  left: focus on the MAP list".
