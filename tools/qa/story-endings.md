# QA replay: a story chapter's endings

A story chapter with several endings (owner, 2026-12-22; docs/QUESTVIEW.md §21): The Ticket in Quests, with its endings'
cards, the graph of its decisions, the way to an ending in the list, and the details of an ending, a decision, a part and
the chapter.

`story-endings.devscript` replays it on the fake game: the chapter, its parts, decisions and texts are the corrections
file's; every reading is made up (`story read <chapter> done <n>… [active <n>] [failed <n>]`; what an earlier reading
saw done stays done). `quests endings <key>` clicks something above or in the graph by its key:
`card:<ending>`, `all`, `past`, `stretch:<id>`, `fork:<id>`, `part:<id>`, `end:<ending>`; `in:<key>` clicks it in the
details. The rules are held by `StoryWaysTests`, `StoryPathTests`, `EndingsGraphTests`, `EndingsListTests` and
`EndingsDetailsTests`; the checks below are for the stills.

## Run it

On a developer build (Debug) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\story-endings-data'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\story-endings.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --no-follow --verbose --data `"$qa`" --dev-script `"$script`" --window 1600x900"
$app.WaitForExit()
```

Stills go to `%TEMP%\shturmap-qa\story-endings\<still>`; then once more, each with a fresh data folder, with `--window
2560x1369 --text-scale 1.25` and with `--window 900x560`. The texts are English only while German is paused.

## The stills

In all of them: no line of the graph crosses another or runs through a box; no box stands over another; nothing scrolls
sideways; no text is cut; the app log has no WARN or ERROR line.

- `nothing-read`: the head says NOT READ YET, `All` is held, the four cards say no state; `Your next step` asks for a
  screenshot, `First decision` is the armored case. The graph starts at part 1. The details say `59 parts, 4 endings` and
  `Four ways to end it` with each ending's reward before the chapter's parts.
- `nothing-read-foot`: the four ending boxes stand at one height at the graph's foot.
- `nothing-read-case`: the decision's details: `Changes only the price`, two answers with four lines each, no endings named
  as led to, the note under them, `Find the armored case and decide` as its part; the breadcrumb `The Ticket › Who gets the
  armored case?`.
- `nothing-read-survivor`: Survivor's card and its way lit, the rest stepped back; the list answers `The way to Survivor`
  with all its parts under `In order`.
- `alone`: Falling Skies isn't read, so no part of either side of `Who gets the armored case?` has a check, there or in
  the list; the decision stands open in its place with `A screenshot of Falling Skies settles it.`; the next step is part
  6, the next decision Kerman's offer.
- `alone-case`: the decision's state is `NOT KNOWN YET`, the same line over its note; `After that` begins with part 2 and
  names neither the case nor parts 14, 31 to 40; the count has two numbers and no condition. Off Survivor's way the boxes
  stand back, their words still readable.
- `early`: the cards say Open; the next step is part 6, the next decision Kerman's offer; one line under them names Skier's
  quest. In the graph `Done so far` and the stretch with part 6 in it, its amber square; the list shows the chapter's parts
  with the decisions between them.
- `early-savior`: Savior's way in amber, nothing moved against `early`; `24 parts to go, 4 decisions ahead`; the details
  begin with what happens and what it means for you.
- `early-savior-foot`: what you get, the five decisions on the way, the first with its check, for the way out, and the two
  parts during and after the last raid.
- `early-skier`: the breadcrumb has three steps; `Can close Savior, at any time`; the way to Savior still lit, the
  decision's box brought into view.
- `early-esc`: the first Esc went back to Savior, the second ended its way: `All` held, the chapter's own details, Quests
  still up.
- `stretch`: Prapor's codes unfolded where they stand, part 55 chosen: its box framed, its short title in the details,
  `On the way to` Fallen alone.
- `part-10`: over its objectives, that the game always ends it as failed.
- `decide-now`: the amber box `Decide now · it can't be undone` with what each answer closes; the decision's details with
  every ending each answer leads to.
- `decide-now-debtor`: the same box says which answer Debtor needs.
- `hours`: the reading's notice still stands; `72 hours are running`; three cards closed; the decision is one box with both outcomes, running now.
- `late`: only Savior is left, its way without a choice; the closed ways are gone from the graph, `Done so far` names what
  each decision closed.
- `late-debtor`: every way is back, Debtor's in grey, the answers given marked `Your choice`; list and details say what
  closed it.
- `late-done`: `Done so far` unfolded, every part in its place.
- `finished`: Savior reached; the list has only what is done and the ending.
- `pvp`: PvP's rewards ($200,000, 10,000,000 ₽); the case given to Prapor, the way to get it back running.

## By hand

- Tab goes through `All`, the cards, the boxes under them, the graph and then its boxes down each way, the left one first;
  Enter and Space do what a click does; Page Up and Page Down scroll the graph, or the details with the focus there.
- With Windows' animation effects on: choosing an ending moves nothing and fades its way in; a stretch unfolds where it
  stands; with effects off all of it is instant.
- Narrator says the way chosen with its count, and what a new reading closed.
