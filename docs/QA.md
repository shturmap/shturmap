# UI QA

How a change to what the player sees is checked before it counts as done (owner, 2026-10-15: "reviewing passes where
an agent acts as a expert UI QA entity that tests the User interface and the flow"). The 0.5.0 What's New card's tour
line moved its frames oddly and lit the wrong parts, and no one had looked at it. A pass uses the app's own headless
checks only (DESIGN.md §8, "Rules": verify UI with snapshots, never by capturing the screen) and judges what they show
against `docs/DESIGN.md`.

A pass is made by someone who didn't make the change: the **UI QA tester**, an agent in the role of an expert UI QA
tester of a second-monitor game companion, adversarial, patient and exact, who tests what the player sees and does, not
the code, and judges against DESIGN.md, never against taste. Locally it is `.claude/agents/ui-qa.md` (the `.claude`
folder isn't in the repository); its rules are these, so any reviewer applies the same. It never edits product files:
it returns findings, and the change's author fixes them.

## When a QA pass runs

- Once for a new feature or flow the player sees (a new view, card, cue, plate or flow, or the redesign of one), before
  it is reported done.
- Before a minor or major release (docs/UPDATES.md, step 6). A patch release with nothing new to see has step 5's
  layout check and its What's New card at 900x560 instead.
- After a layout change, in any language.

Not for a fix, a text, a few pixels moved or a finding's fix: its author runs the finding's repro (or one snapshot of
the view), and the coordinator opens that picture. No re-check pass: BLOCKS and SHOULD findings are fixed and checked
by their repro commands, or reported to the owner as open; NITs go to the owner as a list and start no fix round on
their own (owner, 2026-10-27: "we need to cut the UI QA way down"; over the 28 passes of 2026-10-15 to 26 the first
pass on a new feature found the bugs a player would meet, such as German hand-over items missing, the tour wiping the
window's texts, the stash past the window's edge or the glance losing a body's loot, while re-checks and passes on
small changes, about half the time, found mostly pixel offsets, the QA tools' own faults and checks not run).

What a pass can't see: the readers on real screenshots. On 2026-10-19 four passes had passed the made-up desk, and the
owner's evening of play found the page reshaping with every real screenshot; the owner's play test checks that.

## Builds and folders

- **The folder build** (Release, what players run, no developer tools): `.\eng\publish.ps1` →
  `artifacts\Shturmap\Shturmap.exe`.
- **Developer builds** (the layout files beside each picture, `--whats-new`, `--dev-view --dev-script`,
  `--switch-language`, `--text-scale`, `qps-ploc`): for the layout check and `--whats-new`, `.\eng\dotnet.ps1 publish
  src\Shturmap.App\Shturmap.App.csproj -c Release -o artifacts\layout-check\app '-p:ShturmapDev=true'`, what
  `tools\layout-check.ps1` builds when given no `-Exe`; for the replay scripts, the Debug build of `.\eng\dotnet.ps1
  build Shturmap.slnx`, as their `.md` says. Not `eng\dev.ps1`: it also packs into the dev feed, and the owner's
  installed dev app takes that build at its next start.
- All from the commit under review, again after each fix; the app log's first line names the build and commit.
- The CLI: `.\eng\dotnet.ps1 run --project tools\Shturmap.Cli -- <command>` (`shturmap-cli`).
- `$pass`: one folder per pass, outside the repository (an agent's session scratchpad); each run gets its own folder in it.
  Paths absolute and without spaces (`fake-raid.ps1` passes `-Out` and `-MoreArgs` to the app as they are). The replay
  scripts' stills go where the script names them, `%TEMP%\shturmap-qa\<flow>\`, and are copied into `$pass` after each run.
- Every app run gets `--data <a folder of its own>`: its app log lands beside its pictures, and nothing goes into
  `%LOCALAPPDATA%\Shturmap-dev`. `tools\layout-check.ps1` takes it through `-MoreArgs`, as `fake-raid.ps1` does.
- Sizes are DIP: 900x560 the smallest window, 1600x900 the large one. The layout check converts them to pixels at the
  scale of the monitor the app would open on (its `summary.md` names it); `fake-raid.ps1 -Window` (`--window`) takes
  pixels: the DIP size times that scale.

## What it runs

A pass runs the checks of each row the change reaches, and only those, with the replay script of the feature's flow
(every script once before a release). A feature's pass takes about 15 minutes, a release pass about 40 (owner,
2026-10-16: "we need to cut a bit on the computation time"; 2026-10-27: cut again). Within the time the checks the
change is judged by come first; what didn't fit is listed as not run:

| change | checks |
| --- | --- |
| the rail, a card, a cue, a dialog, the status bar, help, settings, a text | the views plan, raid, quest (help and settings in each) it reaches, en-US at 900x560 and 1600x900, de-DE at 900x560 (both sizes only when a text changed), folder build; the layout check only when a text or the layout changed, for those views, en-US and de-DE (qps-ploc before a release) |
| map drawing | `shturmap-cli render` of the maps it reaches (with `--pointer <fx> <fy>` where it reaches the grid under the pointer); `shturmap-cli frames` in the scene the change reaches, with `--glide`, `--notch` or `--step 2` only when the change moves the view (`--pointer` where it draws under the pointer); the raid view at the smallest window |
| an animation or a flow | the replay script of that flow, or one drafted in the pass folder for a flow without one; `frames` for a map animation |
| the layout, in any language | the layout check, every view, en-US and qps-ploc, both sizes |
| a release | the views as in the first row; the tour's seven chapters in both languages; the new What's New card and each of its lines' previews (older cards' are not checked); every replay script once, as its `.md` says; the layout check in full with `-SwitchCheck` |

While German is paused (owner, 2026-12-18; docs/LANGUAGES.md), the de-DE runs here and in `tools\qa\` are left out:
German is in translation, and only the languages offered are checked.

```powershell
# Views (folder build): plan, raid (a PMC raid on Streets, a list read, a walk), quest (Dandies' card and its item's)
.\tools\fake-raid.ps1 -Exe artifacts\Shturmap\Shturmap.exe -Out $out -PlanOnly -Culture de-DE -Window <px> -MoreArgs '--data', "$out\data"
.\tools\fake-raid.ps1 -Exe artifacts\Shturmap\Shturmap.exe -Out $out -Culture de-DE -Window <px> -MoreArgs '--data', "$out\data"
.\tools\fake-raid.ps1 -Exe artifacts\Shturmap\Shturmap.exe -Out $out -PlanOnly -ShowQuest Dandies -Culture de-DE -Window <px> -MoreArgs '--data', "$out\data"
# The layout check (developer build); -States: plan, raid, report, crash, whatsnew, quest, desk, glance, tour1 … tour7
# (glance: the in-raid glance's plate over the map in a fake Scav raid, no cue with it; UI QA pass of 2026-10-19, F6;
# desk: the made-up desk's reading 1, in screens where its page runs past the desk: desk, desk-2, desk-3 …, the summary
# saying how many; UI QA pass of step 2, F4, 2026-10-25)
.\tools\layout-check.ps1 -Out "$pass\layout" -Exe artifacts\layout-check\app\Shturmap.exe -Languages en-US,qps-ploc -Sizes 900x560,1600x900 -States plan,raid,quest -MoreArgs '--data', "$pass\layout\data"
# Map drawing; each frames run again with --glide, and list-read with --notch and with --step 2, into a folder of its own
.\eng\dotnet.ps1 run --project tools\Shturmap.Cli -- render streets-of-tarkov "$pass\render\streets.png" --data "$pass\render\data"
.\eng\dotnet.ps1 run --project tools\Shturmap.Cli -- frames customs "$pass\frames\list-read" --data "$pass\frames\data"
.\eng\dotnet.ps1 run --project tools\Shturmap.Cli -- frames customs "$pass\frames\whatsnew" --scene whatsnew-extracts --data "$pass\frames\data"
# The roll call: its view zooms out by itself, so no second run with --glide
.\eng\dotnet.ps1 run --project tools\Shturmap.Cli -- frames customs "$pass\frames\callout" --scene list-callout --data "$pass\frames\data"
# The map at the smallest window (900x560): names at its left edge, the scale bar stepping up from a symbol
.\eng\dotnet.ps1 run --project tools\Shturmap.Cli -- frames streets-of-tarkov "$pass\frames\small" --viewport 500x481 --data "$pass\frames\data"
# A release: the tour's chapters (also with -Culture de-DE), What's New (developer build), the full layout check
foreach ($n in 1..7) { $out = "$pass\tour\$n"; .\tools\fake-raid.ps1 -Exe artifacts\Shturmap\Shturmap.exe -Out $out -PlanOnly -Tour $n -MoreArgs '--data', "$out\data" }
$out = "$pass\whatsnew"; .\tools\fake-raid.ps1 -Exe artifacts\layout-check\app\Shturmap.exe -Out $out -PlanOnly -MoreArgs '--whats-new', '--data', "$out\data"
.\tools\layout-check.ps1 -Out "$pass\layout" -Exe artifacts\layout-check\app\Shturmap.exe -SwitchCheck -MoreArgs '--data', "$pass\layout\data"
```

Other states where a change reaches them: `-Scav`, `-LocalRaid`, `-HoldLoading`, `-GroupPick`, `-Map lab` (a sheet),
`-MoreArgs '--show-report'` or `'--show-crash'`, `-Operational 5 -OperationalEnded` (made-up daily and weekly tasks: the
list rows' framed glyphs, the open card's and the raid card's OPERATIONAL, with `-Scav` FIND IN RAID's hand-over
items; the snapshot keeps the cue of the tasks read up, its sixth row ENDED by then), `-Operational 8` (eight tasks: the
cue's five rows and "+3" in its sixth place; QA pass of 2026-10-19, F3), and on a developer build `-MoreArgs '--text-scale', '1.5'` (every text as
Windows' text size at 150 % draws it) or `'--text-step', 'largest'` (settings' LARGEST for the run; DESIGN.md §8,
"Developer aids"); at a larger text size the smallest window is taller (`-Window 900x663` at 125 %, `900x765` at 150 %;
DESIGN.md §4, "Screen anatomy", *Text size*). The setting's change while Shturmap runs is one moment more: a developer
script (`--dev-view --dev-script`, "Replay scripts" below) with `tour end`, `map streets-of-tarkov`, `wait 3`, `quest
here`, `wait 2`, `snapshot %TEMP%\shturmap-qa\text-size\before`, `textsize largest`, `wait 1`, `snapshot
%TEMP%\shturmap-qa\text-size\after`, `exit`: after it the window's text and the map's names and symbols are larger,
and the app log says `Text size: ×1.5 (Windows 1, settings largest)` and `Smallest window: 900×765` (DESIGN.md §8,
`textsize`). `render` also takes made-up screenshot names (dated 2026-01-01) for
positions, `--focus-item <item>` and `--pick <quest>`; `frames` 36 frames 100 ms apart (`--every`, `--count`, `--fix`,
`--viewport`), `summary.txt` first. What each tool writes: DESIGN.md §8, "Developer aids", and docs/LANGUAGES.md,
"Layout check".

## How it looks

- **The pictures the change is judged by**, opened: of each run the one that shows the change (`window.png` or
  `map.png`, a `card*.png`, `tour.png`, a replay's still), every `*.problems.png`, and of `frames` the first, one frame per
  moment the summary names and the last. The rest is checked without opening: the file is there and not empty, the
  layout files, the app log, the tools' summaries. A judged-by picture not opened is a check not run; one empty, cut
  short or missing is a finding.
- **A page that scrolls is seen whole**: the layout check's `desk` view (and a developer build's snapshot of the desk)
  takes the page in screens, each scrolled the desk's room less the scroll mark's band further down, `screen-2\window.png`
  and on beside `window.png` (the layout check's `desk-2`, `desk-3` …), so every text of the page is in view in some
  picture: each screen's `window.png` is opened as the first is (UI QA pass of step 2, F4: at 900×560 the desk's check
  passed with 95 texts below the first screen, none in a picture). Other views whose lists scroll (the rail, help,
  settings) are not taken in screens yet: their texts below the fold are checked for overflow and translation, not for
  text over text, and no picture shows them.
- **The popups not empty**: every `settings.png` and `help.png` of a quiet run must show its panel. They are drawn on
  transparency, so an empty one looks like a blank page: count the pixels that aren't transparent
  (`[Drawing.Bitmap]::FromFile(…).GetPixel(x, y).A`); none is a finding.
- **Closed 2026-10-16**: the empty `settings.png` of 2026-10-15 (f028dff, a quiet run's panel every pixel transparent)
  rendered in every run of the three passes since (74 panels counted); the pixel count stays part of a pass.
- **Again 2026-10-25, fixed 2026-10-26** (re-check of 94591a5, F4): settings opened while help closed under it was
  drawn as nothing in most runs; help now closes first, and an empty popup picture is taken again (the app log says so).
- **Against the words**: DESIGN.md's for that view (what shows, in which order, colour, type role, size; what is lit,
  framed, pulsing, stepped back), `docs/tour.md` and `docs/whats-new.md` (and their German files), a replay's `.md`.
- **The states DESIGN.md names**, where the change reaches them: animation effects off (a `--snapshot` run draws the
  tour and the raid replay without motion; elsewhere it is Windows' setting, which only the owner changes; a replay
  that needs it on reads it first, `SystemParametersInfo` with SPI_GETCLIENTAREAANIMATION, and isn't run when off), both
  languages, the pseudo-language for layout, the smallest window, PMC and Scav, Plan and Raid, a sheet map, no game.
- **The app log** of each run (`<out>\data\logs\shturmap-*.log`): any ERROR or WARN the run didn't provoke on purpose;
  the window line, which must say "Window off every monitor, …" (and a script's run "Developer view off every monitor,
  beside the window: …"). A run that opened on a monitor stops the pass: it may have taken the focus from a game.
- **The texts**: a word on screen not in a `<Name>Texts.resx` (without brackets in the pseudo-language), English in the
  German run, a placeholder shown raw.

## What counts as a finding

Anything the player would see that DESIGN.md doesn't say: overlap; clipping, a trim or a word broken where the design
doesn't allow it; a wrong state (the wrong map or view, a card or preview left behind); a symbol lit, framed, tinted or
pulsing that shouldn't be, or not where it should; motion where *Motion* names none or none where it names some, a frame
that jumps or goes into nothing; a colour off the token table; a text not in the texts files; a flow that ends in
another state than its `.md` says; an ERROR or WARN; a picture empty or missing. Not findings: a check not run (listed
under NOT RUN), what DESIGN.md says nothing of (at most three lines under FOR THE OWNER), a fault of the QA tools
themselves (one line under TOOLS).

- **BLOCKS**: the player reads something wrong or loses the way (a wrong map, state, extract, distance or time; the
  glance unreadable at 900x560; a UX principle broken; a flow ending in the wrong state; a window on a monitor; an ERROR).
- **SHOULD**: a visible defect the design contradicts that a player would notice, the right answer still readable (an
  overflow, trim or overlap that hides or cuts words in an offered language, motion off its timing, a symbol off the
  visual language, a text not in the texts files, a WARN).
- **NIT**: a few pixels off the spacing or alignment, an overlap that hides nothing, nothing misread; a pseudo-language
  overflow.

## How it reports

One line per finding, numbered, then the runs and a verdict:

```
FINDING <n> · BLOCKS|SHOULD|NIT · <view or flow> · <what the picture shows> · expected: <DESIGN.md §…, "<its words>"> · repro: <command> → <file>
PASS FOLDER: <the pass folder, the user folder written %USERPROFILE%>
CHECKED:
- <tool, view or flow, language, size, build and commit> → <its folder>
NOT RUN: <check: why>, …
FOR THE OWNER: <up to three lines>
TOOLS: <one line, or none>
PASS (<n> nits) | FAIL (<n> blocks, <n> should, <n> nits)
```

`PASS` when no BLOCKS or SHOULD finding stands; nits don't fail a pass.

## Replay scripts

`tools\qa\` holds the replays of flows, one `<flow>.devscript` and one `<flow>.md` of expectations per flow; a feature's
pass runs its flow's script on the Debug build as its `.md` says, then once at the smallest window, and in de-DE only
where its texts are new; a release pass runs every script once, as its `.md` says. The
first was `whatsnew-tour-line` (the 0.5.0 card's tour line; retired 2026-11-04: What's New opens no tour since
2026-10-27, so its click opened nothing and its stills showed none of what it was for); `extract-roll-call` (2026-10-15) replays the extract
list's roll call, YOUR EXTRACTS THIS RAID, from a list the script hands the session; `update-ready` (2026-10-15) the
update band under MAP and its cue, UPDATE READY, from `trigger update` (the next patch taken for downloaded) through a
raid and back; `operational-feedback` (2026-10-19) a Tasks screenshot's operational tasks read, from `tasks 5 ended`:
the rows' glow and the notice, the ended line, the other maps' cards and the raid card's section; `desk` (2026-10-19)
the stash desk's view from the made-up desk's readings (`desk 1`, `2`, `3`): the switch, the page's entry, a window's
light and stem, the rail's card, the scroll mark at the desk's foot and gone at the page's end, the regions kept and
dated (until 2026-10-25 the fold), PLAN and DESK, and a raid taking the window and giving it back; `glance`
(2026-10-19) the in-raid glance's plate from the made-up readings (`glance 1`, a drawer; `glance 2`, a body): its look,
a newer reading replacing it, its 6 s, a reading waiting for the roll call, and the raid's end taking it;
`whatsnew-lines` (2026-10-26, drafted in the release UI QA pass of 0.7.0) the newest What's New card line by line, the
build's own release whatever its number: each line pointed at (its preview on the map, or none for a `tour:N` line) and
tapped (a `tour:N` line opens the tour at chapter N); `desk-prices` (2026-10-26) the desk's pictures across new prices and
a reading that changed nothing: each cell's picture drawn in the first frame after, never blank while its file is
decoded again; `desk-look` (2026-10-27, in place of `desk-clear`, which went with CLEAR) the desk's newest look in front on the
made-up desk: reading 2's backpack full, every other region stepped back where it stands (faint, no figures, dated) and
its windows folded to a framed line, the page's shape as reading 1's, a stepped-back region and a folded window shown
whole while pointed at, "PRICES 3 MIN OLD" at the head line's right, and a copy's notice ending with the price's age
(amber for the LEDX's 52 minutes); `whatsnew-previews` (2026-10-26, drafted in the UI QA re-check of the grid's fixes) older cards' preview
lines, one of each kind, pointed at one after the other: the framings inside the grid's strips, the replay's tags off the
window's controls and the PREVIEW label, and each plate or cue over the player's map put back; `grid-pointer`
(2026-10-26) the mouse over Streets in Plan and in a raid (`pointer <fx> <fy>`, `pointer leave`): the grid's square and
ninth under it lit, the strips' letter and number, the readout's pointer line alone out of a raid and under YOU's in
one, under a notice not drawn, and all of it gone as the pointer leaves; `whatsnew-halloween` (2026-10-31) 0.7.3's two lines
moment by moment, out of season: the colony, the bats, the end, held and let go, and a raid loading mid-preview leaving nothing
forced on.

`screenshot-taps` (2026-11-04) the screenshot key tapped two and three times in a raid (`taps <n> <s>`): the views near,
area and whole map, the plate with its note for the first three runs and without it after, the whole map held under a
new position, and a slow double that is no code. `developer-notices` (2026-11-05) the developer notices at the top of the
developer view's PLAY tab, from `trigger notice`, newest first, and none of them in the main window. `review-facts` (2026-11-18) the
developer view's review of quest facts on a made-up run (`review demo`): the first card, an answer and the next row lit,
a group of alike facts, a picture shown large, the group decided and the card leaving, an undo, the card's map with a
place selected, nudged and saved (the ring at tarkov.dev's place), dragged, said wrong and added, and the window at
900x560 and 1600x900; since 2026-11-20 also the card's focus (the line of what to check, a kind per fact, the marked
values), a new quest's card with a place added and its record accepted, a quest without a wiki page, the list of
checked quests sorted, filtered, searched and opened, an answered quest answered again, and the map's size and edge
(f1, f2a to f2c). `quest-view` (2026-12-18) the quest view out of a raid (`quests …`): QUESTS, the list's groups and
states, the details of a quest in each state, the web around a quest (since slice 2: a tile chosen, a column too long
for the place, a deep line scrolled, a tile focused, the search lighting tiles; since slice 3: Could start, the map
menu, Clear filters, two quests of one name, a search with no match, the answers straight, branching with a state need
and routes, what a quest opens with its later and done quests, Kappa's graph and one quest left, an unlock's answer, a
search during an answer and Clear answer clearing it), the chips and the trader filter, the
search with its unlocks, a layout from the log waiting for the pointer, the view's memory, a quest card's IN THE QUEST WEB →, Esc, a stash screenshot's
desk over the view and a raid taking the window. `quest-view-keys` (2026-12-19) the quest view's focus and Esc: a
picture shown larger and closed by Esc, the pictures loading under a picture's focus, Esc on a focused tile clearing an
answer, a quest card's IN THE QUEST WEB → while an answer shows (the quest in it and not), and Esc leaving for Plan.
`row-keys` the keyboard in Plan's and a raid's quest lists and in the pane's tabs: what Tab reaches, the arrows, Enter and
Space, and the focus staying on its quest as rows are made again. `short-card` (2026-12-22) the small card of a quest
pointed at, in Plan, on the map and in a raid: which objectives it names, the pointer going onto it, a tick set and taken off.

- **`<flow>.devscript`**: a developer script (DESIGN.md §8, "Developer aids", `--dev-script`; `DevScript.Verbs`), for
  instance `tour end` (a `--dev-view` session starts as a first start: the tour opens by itself, and Follow my position
  is on, since 2026-10-28, unless the run says `--no-follow`), `quest start <id or name>`, `pick`, `show` (`show
  <quest> at row`: its card held at its own row, as a click holds it, so a card from
  a row near the window's foot can be pictured), `hover`, `point`, `pointer <fx> <fy> | leave` (the mouse onto the map at
  those fractions of its size, as its own moves are, or off it), `whatsnew [<version>] [<n>]` (an older version's
  card with its version, `whatsnew 0.4.0 3`), `whatsnew [<version>] click <n>` (taps line n, as a click does),
  `whatsnew leave` (the pointer leaves the line), `focus help|feedback|settings|map|rail|<x:Name>` (the keyboard focus
  there, as Tab moves it, so the next still shows its focus ring), `note <quest id or name> <text>` (a quest note
  through the session),
  `exits <name> [<name> …] | all` (the game's extract list as a screenshot taken now shows it; `"ZB-1013?"` marked
  "??:??:??"), `cards`, `wait <s>`, `snapshot <folder>` (with a cue up, also `cue.png`, the band alone, placed by its
  log line), `exit`. Each `snapshot` names `%TEMP%\shturmap-qa\<flow>\<moment>`, a
  folder per moment; the app expands `%TEMP%`, so a script in the repository names no user's folder.
- **`<flow>.md`**: the flow and the fault it guards against, "Run it" (its command line, with its own flags), when each
  still is taken, and per still what it must and must not show, with the DESIGN.md words it holds to.
- `DevToolsTests` read every script here: a `.md` beside it, every step one the app knows, every still under
  `%TEMP%\shturmap-qa\<flow>\`, `exit` last.
- **Running one**, as `extract-roll-call.md` says, from the repository's root (quiet: the app ends with the script):

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\extract-roll-call'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\extract-roll-call.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --no-follow --verbose --data `"$qa\data`" --dev-script `"$script`""
$app.WaitForExit()
```

Then `--culture de-DE` and `--window <px>` added to the arguments for the other runs, and after each run
`Copy-Item -Recurse $qa "$pass\flows\<flow>\<culture>\<size>"`: the next run clears `$qa`. Each moment holds the
window's pictures with their layout files and the developer view's tabs (`devview-play.png` shows the script's last ten
lines, newest first: the tabs are taken after the window's pictures while the script goes on, so its newest lines can
be a step or two past the still's); with `--verbose` the app log (`$qa\data\logs`) has every step, what it said and
when each still was taken. A step that found no quest or failed leaves its moments unchecked. A snapshot takes 0.15 to
1.5 s (each picture waits for a frame in a quiet run, longer at a larger window and on a busy PC), so a moment inside a
motion shows where the motion was by then, and a still timed by waits comes earlier or later from run to run; the map's
own motion frame by frame is `shturmap-cli frames`. A cue that has just faded out has no `cue.png`: between its fade's
end and its going a still draws it with no pixel, and the log says "no cue.png, the cue faded out (drawn empty)", or
"the cue gone while it was drawn" (release UI QA pass of 0.7.0, F2).
A cue's own motion (its entrance, the rows rising in 0.1 s apart from 0.5 s, 0.3 s each, in the roll call's and the
tasks' cues) can't be checked frame by frame: the stills are a second or more apart and `frames` draws the map, not the
cues; accepted as unchecked for now (QA pass of 2026-10-19, F4). The stash desk's entry, its cells coming in 50 ms
apart, can't be checked by a still at all: a still draws a storyboard's opacity as if it had ended, the compositor
running it where the still's render doesn't look (measured 2026-10-25, UI QA pass of step 2, F2: the window's thread
read the 52nd cell at 0 for 2.4 s, the still at 1 s showed it whole); the owner's eye on the dev build checks it.
A flow a change reaches without a script gets one, added here with the change.

## Rules

- No praise and no "looks fine" without the pictures opened; findings are not softened.
- The reviewer never edits product files; it writes only into its pass folder. The change's author fixes.
- "Not run" is said, never hidden: it is listed under NOT RUN, not counted as a finding.
- No `--visible`, `tools\record-window` or `fake-raid.ps1 -Demo` unless the owner has said they aren't playing; then
  `tools\record-window` records Shturmap's own window only (DESIGN.md §8). Never the owner's monitors.
- `--data` on every run that would otherwise use `%LOCALAPPDATA%\Shturmap-dev` (the layout check's through `-MoreArgs`);
  never the release's data folder; no change to Windows' settings.
- Nothing private in a report: `%USERPROFILE%` for the user folder, no real screenshot names, log lines or player data.
  The pictures stay on the PC and go into no commit.
