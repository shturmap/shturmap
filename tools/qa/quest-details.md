# QA replay: one quest's details everywhere

One quest's details everywhere (owner, 2026-12-19; docs/QUESTVIEW.md §15): out of a raid a click on a quest (a row in
Plan's rail, its marker on the map, a row in Quests' list, a tile) shows it in a pane at the right of Plan and of
Quests; a second click changes nothing, another quest replaces it; × closes the pane to a
strip at the right edge, which opens it again; open or closed stays so over a restart, open at first (owner, 2026-12-22); the splitter and the width
kept in `details.width`; steps inside the pane with their breadcrumb and ← Back; Quests' middle only where it adds
something (the web around a linked quest, a branching answer's goal graph, a chosen map, one line with nothing shown,
otherwise the details widened into it); a preview card on Quests' rows too.

`quest-details.devscript` replays it on the fake game: the quests are tarkov.dev's, named by their ids so every
language finds them; their states are made up through the fake game's log (Debut done, Background Check and Shootout
Picnic active). Its first part shows the corrections file's real raid briefs and the wiki's pictures (Background Check,
Postman Pat - Part 1 and First in Line have them); its last part the same states with made-up briefs and pictures drawn
by the app (`wiki demo`), never the wiki's or the game's. The model's rules are held by `QuestTabsTests` (the tabs), `QuestPaneStateTests` (open,
closed, what it opens on), `QuestViewTests` (the links, the middle) and `PaneWidthTests` (the width); the checks below are for the stills.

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
stays unchanged. No generic source heading or paragraph in the pane or preview; WIKI PAGE ↗ and any
objective-level Sources differ marks and lines stay.

Every still: no layout file reports a problem, a sideways scroller included; no text cut without "…"; no WARN or ERROR
in the app log. The pane: on `Ground`, its top strip with a tab per marked quest and
the shown one's last (QUEST DETAILS with none, and in Quests), × at the right, the steps' line under it while a step is
open, the details scrolling inside; the shown quest's row framed in `Ink` with its bar and semibold name; at 1600 × 900 the splitter, a
6 DIP `Rail` bar with a `LineStrong` grip, between the middle and the pane; at 900 × 560 the pane under the map or the
middle behind a `Line` rule, no splitter, the map keeping room for its buttons and floors.

- `plan-rest`: as Shturmap starts: the pane open with "Choose a quest" and one sentence, nothing marked; the map whole
  beside it.
- `plan-hover` (and its `card.png`): Background Check's preview card, today's frame, beside its row.
- `plan-shown`: Background Check in the pane, 440 DIP wide; the map narrower, its buttons and foot at its new right
  edge; Mark for raid at the state line, BRING under the head, the raid brief, the objectives with their tick boxes and the
  wiki's two pictures, UNLOCKS with its question, NOTES with its field, then WIKI PAGE ↗ and IN THE QUEST WEB →.
- `plan-shown-again`: the same as `plan-shown`.
- `plan-closed`: no pane; the strip QUEST DETAILS at the right edge over the map's whole height, at 900 × 560 one line
  along the bottom; the map takes the rest.
- `plan-replaced`: Shootout Picnic in the pane.
- `plan-resized`: Background Check, the pane 560 DIP wide.
- `plan-step`: Debut as a step: the breadcrumb `Background Check › Debut` under the tabs, Background Check an Amber link,
  ← Back before it.
- `plan-step-item`: Salewa first aid kit's item card as a second step, the breadcrumb three parts long.
- `plan-back`: Background Check again, no breadcrumb, no ← Back.
- `quests-shown`: Quests with Background Check shown; it has no quest links, so its details widen into the middle:
  the top strip across the whole width, the content one column at most 900 DIP wide, centred, pictures up to three a row.
- `quests-web`: Postman Pat - Part 1: the stable web (Part 1 above Part 2) in the middle, the pane beside it.
- `quests-empty`: nothing shown: "Choose a quest in the list, or search above, to see its details here." at the middle's
  top left, the strip at the right under the search.
- `quests-widened`: First in Line widened, as `quests-shown`.
- `quests-branch`: the second The Price of Independence's needs: the goal graph in the middle and the pane beside it,
  NEEDS saying its needs and gates are in the answer list.
- `quests-hover` (and its `card.png`): Debut's preview card from its row in Quests' list; Background Check shown.
- `demo-quests-web`, `demo-quests-widened`, `demo-plan-shown`: the same with the made-up briefs and drawn pictures.

- `trader-head`: Background Check's pane head, PRAPOR · TRADER QUEST above its name, with Prapor's portrait.
- `story-part-head`: The Labyrinth's second part in Plan's pane, STORY · THE LABYRINTH above its existing part title,
  with the book glyph.
- `story-chapter-head`: the chapter in Quests, the same eyebrow and book above its chapter name.
- `story-preview` (and its `card.png`): the second part's preview, with the same story eyebrow and book.
- `raid-rest`: a raid's pane following NEXT (raid-sides.md has the raid's states).
- `raid-story-head`, `raid-trader-head`: the corresponding heads in the raid's pane, each held; eyebrow and book/portrait
  remain visible at 900 × 560 as well.
- `raid-closed`: × closed the raid's pane; its strip at the right edge.

## Motion check

Watch the developer replay's show and close steps: the pane comes out of the strip at the right and goes back into it in 220 ms,
with the map or middle resizing throughout; in the small window it rises from the strip at the bottom.
Another quest changes the contents with their existing fade/rise, with no pane slide. Interrupt an opening by
closing, then show the quest again before the close ends: it continues from its drawn position and finishes with usable
contents. Repeat with Windows' animation effects off: visibility and layout change at once. A snapshot during a
slide settles it to its end state.

`docs/QA.md`'s `frames` command renders map scenes only; it cannot capture this XAML pane's slide. The replay stills
check the end layouts; the slide, smooth resizing and interruption require the live developer replay.
