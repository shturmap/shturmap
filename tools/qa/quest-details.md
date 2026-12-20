# QA replay: one quest's details everywhere

One quest's details everywhere (owner, 2026-12-19; docs/QUESTVIEW.md §15): out of a raid a click on a quest (a row in
Plan's rail, its marker on the map, a row in Quests' list, a tile) pins it into a pane at the right of Plan and of
Quests; a second row click unpins, a graph click on the pinned node leaves it pinned, another replaces it; Unpin in
the pane's band; the splitter and the width
kept in `details.width`; steps inside the pane with their breadcrumb and ← Back; Quests' middle only where it adds
something (the web around a linked quest, a branching answer's goal graph, a chosen map, one line with nothing pinned,
otherwise the details widened into it); a preview card on Quests' rows too.

`quest-details.devscript` replays it on the fake game: the quests are tarkov.dev's, named by their ids so every
language finds them; their states are made up through the fake game's log (Debut done, Background Check and Shootout
Picnic active). Its first part shows the corrections file's real raid briefs and the wiki's pictures (Background Check,
Postman Pat - Part 1 and First in Line have them); its last part the same states with made-up briefs and pictures drawn
by the app (`wiki demo`), never the wiki's or the game's. The model's rules are held by `QuestViewTests` (the pin, the
links, the middle) and `PaneWidthTests` (the width); the checks below are for the stills.

## Run it

On a developer build (Debug) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\quest-details-data'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\quest-details.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --no-follow --verbose --window 1600x900 --data `"$qa`" --dev-script `"$script`""
$app.WaitForExit()
```

Then `--window 900x560` with another data folder and the stills' folder changed in a copy of the script (docs/QA.md,
"Replay scripts"). A second run on the same data folder shows the width the first left (`details.width`): it starts at
440, as the first run's last `pane width 440` left it.

## The stills

The details' heads (owner, 2026-12-20): an `EyebrowText` line above the name, `STORY · {chapter}` with the book
for a story part or chapter, or `{TRADER} · TRADER QUEST` with the portrait for a trader quest. The part's title
stays unchanged. No generic source heading or paragraph in the pane, preview or raid rail; WIKI PAGE ↗ and any
objective-level Sources differ marks and lines stay.

Every still: no layout file reports a problem, a sideways scroller included; no text cut without "…"; no WARN or ERROR
in the app log. The pane: on `Ground`, its band on `Rail` with the pin glyph and PINNED QUEST at the left and Unpin at
the right (← Back before it while a step is open), the details under it scrolling inside; at 1600 × 900 the splitter, a
6 DIP `Rail` bar with a `LineStrong` grip, between the middle and the pane; at 900 × 560 the pane under the map or the
middle behind a `Line` rule, no splitter, the map keeping room for its buttons and floors.

- `plan-rest`: Plan as today, no pane, the map the whole width right of the rail.
- `plan-hover` (and its `card.png`): Background Check's preview card, today's frame, beside its row.
- `plan-pinned`: Background Check in the pane, 440 DIP wide; the map narrower, its buttons and foot at its new right
  edge; the raid brief under the head, the objectives with their tick boxes and the wiki's two pictures, BRING, UNLOCKS,
  WIKI PAGE ↗ and IN THE QUEST WEB →, NOTES with its field.
- `plan-unpinned`: as `plan-rest`.
- `plan-replaced`: Shootout Picnic in the pane.
- `plan-resized`: Background Check, the pane 560 DIP wide.
- `plan-step`: Debut as a step: the breadcrumb `Background Check › Debut` under the band, Background Check an Amber link,
  ← Back in the band.
- `plan-step-item`: Salewa first aid kit's item card as a second step, the breadcrumb three parts long.
- `plan-back`: Background Check again, no breadcrumb, no ← Back.
- `quests-pinned`: Quests with Background Check pinned; it has no quest links, so its details widen into the middle:
  the band across the whole width, the content one column at most 900 DIP wide, centred, pictures up to three a row.
- `quests-web`: Postman Pat - Part 1: the stable web (Part 1 above Part 2) in the middle, the pane beside it.
- `quests-empty`: nothing pinned: "Choose a quest in the list, or search above, to see its details here." at the middle's
  top left, no pane.
- `quests-widened`: First in Line widened, as `quests-pinned`.
- `quests-branch`: the second The Price of Independence's needs: the goal graph in the middle and the pane beside it,
  NEEDS saying its needs and gates are in the answer list.
- `quests-hover` (and its `card.png`): Debut's preview card from its row in Quests' list; Background Check pinned.
- `demo-quests-web`, `demo-quests-widened`, `demo-plan-pinned`: the same with the made-up briefs and drawn pictures.

- `trader-head`: Background Check's pane head, PRAPOR · TRADER QUEST above its name, with Prapor's portrait.
- `story-part-head`: The Labyrinth's second part in Plan's pane, STORY · THE LABYRINTH above its existing part title,
  with the book glyph.
- `story-chapter-head`: the chapter in Quests, the same eyebrow and book above its chapter name.
- `story-preview` (and its `card.png`): the second part's preview, with the same story eyebrow and book.
- `raid-story-head`, `raid-trader-head`: the corresponding heads in the raid rail; eyebrow and book/portrait remain
  visible at 900 × 560 as well.

## Motion check

Watch the developer replay's pin and unpin steps: the pane comes from the right and leaves to the right in 220 ms,
with the map or middle resizing throughout; in the small window its height resizes while it slides from the right.
Replacing the pin changes the contents with their existing fade/rise, with no pane slide. Interrupt an opening by
unpinning, then pin again before the close ends: it continues from its drawn position and finishes with usable
contents. Repeat with Windows' animation effects off: visibility and layout change at once. A snapshot during a
slide settles it to its end state.

`docs/QA.md`'s `frames` command renders map scenes only; it cannot capture this XAML pane's slide. The replay stills
check the end layouts; the slide, smooth resizing and interruption require the live developer replay.
