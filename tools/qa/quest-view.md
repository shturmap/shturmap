# QA replay: the quest view out of a raid

The quest view (owner, 2026-12-11, approved 2026-12-12; docs/QUESTVIEW.md) answers what a quest needs, what it leads to
and what is left; slice 1 builds it out of a raid: QUESTS beside PLAN and DESK at the rail's head and a quest card's IN
THE QUEST WEB → (§2); the list with its groups, states from the logs alone, chips, trader filter and memory (§3); the
search with its unlocks (§4); the chosen quest's details (§7); their motions (§12) and texts (§13). The web (§5), the
ways (§6), the raid's details (§8), the briefs (§9) and the pictures (§10) come later, and so do story chapters and
quests known only to the wiki, which need the corrections file: no still shows them.

`quest-view.devscript` replays it on the fake game: the quests are tarkov.dev's, named by their ids so every language
finds them, and their states are made up through the fake game's log (two done, four active, one failed, one started
later while the pointer is over the list). The model's rules are held by `QuestViewTests` (made-up quests) and
`QuestsSwitchTests`; the checks below are for the stills. The script's `quests` steps go through the code the player's
clicks, keys and typing call (DESIGN.md §8, `--dev-script`).

## Run it

On a developer build (Debug) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\quest-view'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\quest-view.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --no-follow --verbose --data `"$qa\data`" --dev-script `"$script`""
$app.WaitForExit()
```

Then `--window 900x560` and `--culture de-DE` (docs/QA.md, "Replay scripts"). In a session without the desktop the app
may end with exit code -1073740286 before the first still; run it on the logged-in desktop then.

## The stills

Every still: the switch's three words in one frame, QUESTS on Raised with its amber bar and amber word while the view
is up; the rail's fixed part (the trader strip, the chips ACTIVE · DONE · KAPPA, Kappa's count on Panel; no Lightkeeper
row, as tarkov.dev marks no quest for him) over the list; the search at the top of the map's place, at most 520 DIP wide;
the chosen quest's details under it. No map buttons, map foot or floor list while the view is up. No text cut without
"…" (a row's name may end in one), no overlap.

- `entering`: taken right after QUESTS; with animation effects on, the view part-way in from the map column's right
  edge, or already in place where the still came late (a still's time varies; §12's 300 ms).
- `list`: Active first (Shootout Picnic, The Tarkov Shooter - Part 2 with its K mark, Chemical - Part 4, Worst Job in
  the World, by level, each with its trader's portrait at the right), then a group per trader in the strip's order, each
  head "{TRADER} · n OF m DONE"; Debut and Background Check muted with a check, the active rows with the amber square,
  quests never seen without a mark; First in Line (the catalogue's first) chosen in the details, NOT STARTED.
- `detail-active`: Shootout Picnic, ACTIVE · FROM THE GAME LOG, {day}, in amber; its row Raised in Active and in Prapor's
  group.
- `detail-implied`: The Tarkov Shooter - Part 1, DONE · BECAUSE THE TARKOV SHOOTER - PART 2 NEEDS IT; no date.
- `detail-done`: Debut, DONE · FROM THE GAME LOG, {day}, muted; NEEDS says it is the first of its line.
- `detail-failed`: Supply Plans, FAILED · FROM THE GAME LOG, {day}; its row's mark is the word FAILED.
- `detail-conditional`: Out of Curiosity, NOT STARTED, needed level 9; NEEDS a chip "Chemical - Part 4: Started" with
  the amber square of an active quest.
- `detail-unlocks` and `detail-lower`: Worst Job in the World: UNLOCKS "No further quests." and four trader unlocks,
  each with its item's cell and "for sale at Peacekeeper, loyalty 4" or "barter at …"; then WIKI PAGE ↗ (lower: the
  details scrolled to their end).
- `filter-active`, `filter-done`, `filter-kappa`: the chip on Raised with amber words and its amber bar; only active,
  only done, only Kappa quests; a group with nothing left shows no head.
- `filter-or`: ACTIVE and KAPPA with Prapor's portrait held (framed in amber): Prapor's active quests alone.
- `trader`: KAPPA alone with Prapor held: no quest, so no group at all.
- `search`: "flare" typed, the caret at its end, the field's focus ring; "n quests and 0 unlocks match "flare"" over the
  matching groups; the first match chosen where the chosen quest doesn't match.
- `search-unlock`: "lancer": one unlock; UNLOCKS lists it ("{trader} · loyalty n · after {quest}") and its quest is
  chosen.
- `search-multiple`: "grenade": several unlocks listed, the chosen quest kept where it matches, else the first match.
- `search-empty`: "zzzz": "0 quests and 0 unlocks match "zzzz"", no groups, the details as they were.
- `search-short`: "hp": its unlocks listed, none chosen for them (no word of three characters).
- `search-cleared`: Esc in the field: the field empty with its placeholder, the whole list back, still in the view.
- `waits`: Background Check chosen, the pointer over the list, Ironclad Proof started in the log: its row in Prapor's
  group has the amber square and Prapor's portrait counts 2, but Active hasn't grown (the list waits for the pointer).
- `moved`: the pointer gone: Ironclad Proof in Active.
- `plan` and `memory`: PLAN with its MAP list and rail; QUESTS again with KAPPA still on and Background Check still
  chosen.
- `card-entry`: Plan, Chemical - Part 4's card held, IN THE QUEST WEB → after WIKI PAGE ↗ at its foot (`card.png`).
- `card-link`: the link clicked: the view with Chemical - Part 4 chosen, its row in Skier's group in view and focused
  (the focus ring), no card open.
- `esc`: Esc: Plan.
- `desk-over`: the made-up desk's reading over the quest view: the desk in the map's place, DESK chosen.
- `desk-back`: Esc on that desk: the quest view again, as it was.
- `raid`: a raid loading took the window: the raid card, no switch.
- `after`: the raid over: Plan.
