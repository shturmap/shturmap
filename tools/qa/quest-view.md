# QA replay: the quest view out of a raid

The quest view (owner, 2026-12-11, approved 2026-12-12; docs/QUESTVIEW.md) answers what a quest needs, what it leads to
and what is left; slice 1 builds it out of a raid: QUESTS beside PLAN and DESK at the rail's head and a quest card's IN
THE QUEST WEB → (§2); the list with its groups, states from the logs alone, chips, trader filter and memory (§3); the
search with its unlocks (§4); the chosen quest's details (§7); their motions (§12) and texts (§13). Slice 2 adds the web around one quest (§5). Slice 3
adds the map menu, Could start and Not seen yet, two quests of one name told apart, Kappa by the 1.0 rule (§3), the
search header's count and Clear search (§4), the web's fit without sideways scrolling (§5), the answers and the goal
graph (§6) and the details' questions (§7). Layout A adds the raid's details (§8), the raid briefs (§9) and the wiki's
pictures (§10), in the details out of a raid and in the raid's rail; the briefs and pictures here are made up and drawn by
the app (`wiki demo`), never the wiki's or the game's. The Story button and group, a story chapter's and a step's
details come with the corrections file's story chapters (§3, §7). Lightkeeper's goal row and quests known only to the
wiki need the file's routes and quests: no still shows them.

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
is up; the rail's fixed part (the trader strip, MAP with its menu, the chips ACTIVE · COULD START · DONE · KAPPA, Kappa's
count on Panel by the 1.0 set with What's left? at its right; no Lightkeeper row; the two questions) over the list; the
search at the top of the map's place, at most 520 DIP wide, "701 quests · 11 traders" (or the catalogue's count) at the
header's right, under the search at 900x560; no layout file reports a problem, a sideways scroller included;
the web around the chosen quest under it, and its details: at 1600x900 a column 440 DIP wide at the right behind a
Line rule, at 900x560 under the web, the web the upper 44 % and the details the lower 56 %. No map buttons, map foot or
floor list while the view is up. No text cut without "…" (a row's or a tile's name may end in one), no overlap; the
web's edges may cut tiles where it scrolls.

- `entering`: taken right after QUESTS; with animation effects on, the view part-way in from the map column's right
  edge, or already in place where the still came late (a still's time varies; §12's 300 ms).
- `list`: Active first (Shootout Picnic, The Tarkov Shooter - Part 2 with its K mark, Chemical - Part 4, Worst Job in
  the World, by level, each with its trader's portrait at the right), then STORY (below), then a group per trader in
  the strip's order, each
  head "{TRADER} · n OF m DONE"; Debut and Background Check muted with a check, the active rows with the amber square,
  quests never seen without a mark, those that could start saying "Could start" under their name ("· needs level n,
  {trader} loyalty n" where they name them); First in Line (the catalogue's first) chosen in the details, COULD START ·
  START IT AT THERAPIST, with WHAT DO I STILL NEED? and WHAT DOES IT OPEN? under its head.
- `detail-active`: Shootout Picnic, ACTIVE · FROM THE GAME LOG, {day}, in amber; its row Raised in Active and in Prapor's
  group.
- `detail-implied`: The Tarkov Shooter - Part 1, DONE · BECAUSE THE TARKOV SHOOTER - PART 2 NEEDS IT; no date.
- `detail-done`: Debut, DONE · FROM THE GAME LOG, {day}, muted; NEEDS says it is the first of its line.
- `detail-failed`: Supply Plans, FAILED · FROM THE GAME LOG, {day}; its row's mark is the word FAILED.
- `detail-conditional`: Out of Curiosity, COULD START · START IT AT THERAPIST (Chemical - Part 4 is active, which it
  accepts); NEEDS a chip "Chemical - Part 4: Started" with the amber square of an active quest, then "Level 9".
- `detail-unlocks` and `detail-lower`: Worst Job in the World: UNLOCKS "No further quests." and four trader unlocks,
  each with its item's cell and "for sale at Peacekeeper, loyalty 4" or "barter at …"; then WIKI PAGE ↗ (lower: the
  details scrolled to their end).
- `web`: Chemical - Part 4 chosen: NEEDS Chemical - Part 3 (done: its name and glyph Muted, a check, K), THIS QUEST
  Chemical - Part 4 on Raised with an Amber outline and the active square, LEADS TO Out of Curiosity, Big Customer and
  Loyalty Buyout (level order), each "{trader} · 9"; Amber lines from the needed tile's right middle to the needing
  one's left middle. 1600x900: three columns of 240 DIP, centred, nothing to scroll. 900x560: three columns of 200 DIP,
  scrolled so the chosen tile stands in the middle, the needs' tile cut at the left, fades at the right and the foot.
- `web-tile`: Out of Curiosity's tile clicked: the web centred on it (AND BEFORE Chemical - Part 3, NEEDS Chemical -
  Part 4, THIS QUEST Out of Curiosity, its words "Therapist · 9"); its details NOT STARTED with the need "Chemical - Part
  4: Started" (COULD START); its row Raised in Therapist's group where that shows.
- `web-states`: The Tarkov Shooter - Part 2, active, chosen; Part 1 done (because Part 2 needs it) at its left, Part 3
  at its right; the K marks over the state marks.
- `web-more`: Keeper's Word: AND BEFORE two quests, NEEDS six. 1600x900: all six, lines from each to Keeper's Word,
  LineStrong lines from the two at the left. 900x560: two of the six and "+ 4 more" in a dashed frame in the last slot,
  the fade at the foot over it.
- `web-deep`: Offensive Reconnaissance, a line six columns deep: only NEEDS (Hidden Layer, "Mechanic" without a level),
  THIS QUEST and LEADS TO (five quests at 1600x900; two and "+ 3 more" at 900x560); tiles as high as the two-line name.
- `web-scrolled`: the web at its right end and foot: at 1600x900 unchanged (nothing to scroll); at 900x560 the LEADS TO
  column whole at the right, no fade at the right or the foot.
- `web-focus`: Hypotheses Testing's tile with the keyboard's focus ring, inside the web.
- `web-search`: Chemical - Part 4 chosen, "chemical" typed: the matching tiles (Chemical - Part 3, Chemical - Part 4,
  Out of Curiosity, Big Customer) with the linked fill, Loyalty Buyout without it.
- `filter-active`, `filter-done`, `filter-kappa`: the chip on Raised with amber words and its amber bar; only active,
  only done, only Kappa quests; a group with nothing left shows no head.
- `filter-or`: ACTIVE and KAPPA with Prapor's portrait held (framed in amber): Prapor's active quests alone.
- `trader`: KAPPA alone with Prapor held: no quest, so no group at all.
- `story-button`: the strip's portraits, then the Story button, a cell as wide as a portrait's with the book glyph,
  not held; STORY under ACTIVE: one row per chapter (Falling Skies, Tour, …), each with a chevron pointing right, "n
  steps" and "Not read yet: open the chapter in the game and take a screenshot." under its name, no state mark (the
  head "STORY · n NOT READ YET" and the how-to line under it, docs/QUESTVIEW.md §19); no trader group holds a story
  step, and the strip has no portrait for a trader only story steps name.
- `story`: the Story button held (framed in amber), CLEAR FILTERS after the chips: STORY alone, folded, no ACTIVE and no
  trader group; the details as they were.
- `story-open`: Falling Skies opened, its chevron pointing down: "Falling Skies · part 1" … "part 15" under it, 16 DIP
  further in, without the honest words again; the other chapters folded.
- `story-chapter`: Falling Skies chosen: the details' head with the book glyph in the portrait's place, "Story" in the
  trader's, STORY PROGRESS ISN'T IN THE GAME'S LOG as its state; its row Raised; its web tile "Story" with the honest
  words on a line of their own, the tile as tall as they need.
- `story-step`: Falling Skies · part 1 chosen: named so in the head, the row and the tile, "Story" in the trader's place;
  its need the data lacks named "an earlier story step", never an id.
- `story-chapter-details`: Falling Skies chosen again, with the corrections file's own data: under OBJECTIVES its parts
  in order, "Falling Skies · part 1", "part 2" …, each a chip with its type glyph over its objectives' rows, each row a
  sentence ("Visit the place", "Find … in raid", "Hand over …" for what goes to the trader with the hand-over mark,
  money as its amount ("Hand over 2,000 Dollars"), "Complete Falling Skies · part …", "Reach loyalty level 2 with
  Prapor") with its map under it where it has one; never "Trader", "Exploration" or another type word, never an id; a
  part whose conditions the game keeps to itself says "Its conditions are tracked by the game out of sight".
- `story-step-details`: Falling Skies · part 2 chosen: its objectives as sentences, an item's cell at the right of a
  find, the visit's map under it; NEEDS and UNLOCKS name quests, never an id.
- `detail-real-pictures`: Background Check, a trader quest, with the corrections file's brief under its head and the
  wiki's pictures of its objectives' places, each credited, or their loading frames where the download is still under
  way (never the demo's drawn ones).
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
- `esc`: Esc: Plan. The row focused in `card-link` was inside the view, so the MAP list has the focus; the app log says
  "Quest view left: focus on the MAP list".
- `filter-couldstart`: COULD START on: only quests the logs haven't shown whose quest needs are met, each saying "Could
  start" under its name.
- `map`: Reserve in the map menu, CLEAR FILTERS after the chips: "n quests active or could start with objectives on
  Reserve" over the groups, each row with "n objectives on this map" (could-start rows "Could start" first), the note
  "Every objective of these quests counts as open: …" under the groups; the middle shows Reserve's map with those
  quests' objectives, beside the details and under the search (`map.png` beside the still pictures it, the window's
  picture leaves the map's surface dark).
- `filters-cleared`: Clear filters: All maps, no chip, the whole list; Clear filters gone; the web back in the middle.
- `duplicate`: "The Price of Independence" typed, CLEAR SEARCH beside the field: BTR Driver's two rows "The Price of
  Independence · after Battery Change after Stick in the Wheel" and "… after Stabilize Business", names wrapping to two
  lines; the chosen one's details and tiles carry the same name; its need "Battery Change · after Stick in the Wheel".
- `empty`: "No such quest": "0 quests and 0 unlocks match …" and "No quests match. Clear search or filters to return.",
  no groups, the details as they were.
- `needs-straight`: Gunsmith Master - Part 13 asked: the header COMPLETE ANSWER · CLEAR ANSWER, "Before Gunsmith Master -
  Part 13", "12 quests with unmet conditions", the scope line; CAN START NOW Part 1 ("Mechanic · 40 · Could start",
  Longest chain, "Could start · needs level 40, Mechanic loyalty 4"), AFTER THOSE Part 2, LATER · STEP n …, THE GOAL;
  every row with the Amber bar of the chain; the middle NO GRAPH NEEDED, "A straight line: the list shows it all", its
  words, the small web around Part 13 under them; the details "Its needs and gates are in the answer list.".
- `needs-branch`: A Helping Hand done, the second The Price of Independence asked: "9 quests with unmet conditions · or
  16 by the other route"; NEEDS ANOTHER STATE A Helping Hand (Done, STATE NEED "Shipping Delay - Part 1 needs it active ·
  your log shows it done"), Shipping Delay - Part 1 with its own STATE NEED line; the middle THE GOAL GRAPH, "The way to
  your goal", "Longest remaining quest chain · 9 quests" in Amber, its line, the state need's note, FIRST STEPS and GO TO
  GOAL →; STEP 1 … tiles top to bottom with their state lines, the chain's tiles framed Amber with "━ Longest chain", the
  state need's line dashed. Nothing scrolls sideways.
- `needs-routes`: the list scrolled: ONE OF THESE with "If Hot Wheels is done" and "If Hot Wheels failed", each route's
  rows under it (Hot Wheels - Let's Try Again's STATE NEED "Needs Hot Wheels failed · your log hasn't seen it yet").
- `graph-goal`: Go to goal →: the graph scrolled to its last step, "STEP n · THE GOAL", the goal's tile chosen.
- `graph-chosen`: Swift Retribution's tile clicked: it chosen (Raised, the Amber outline), its details; the answer and
  its header kept.
- `opens`: What Shipping Delay - Part 1 opens: "26 follow-ups · 1 direct, 25 later", DIRECT FOLLOW-UPS Hot Wheels
  ("Could start after this", its STATE NEED line), SHOW 25 LATER QUESTS; the graph "Direct and later follow-ups", the
  chosen quest its first step, GO TO CHOSEN QUEST →.
- `opens-later`: the later quests shown under LATER, the button HIDE LATER QUESTS.
- `opens-done`: What Chemical - Part 1 opens: "2 done, hidden · Show" in the graph's head, the done follow-ups not drawn.
- `opens-done-shown`: "2 done · Fold": the done quests drawn in place, their names Muted.
- `kappa-graph`: Kappa's What's left?: the Kappa row with its Amber bar, "To Kappa", "n quests left", the graph of the
  1.0 set; Collector chosen.
- `kappa`: the four quests Collector needs done in the log (the QUEST COMPLETE cue gone): "Kappa: 10 of 11 done, 1 to
  go" (The Tarkov Shooter - Part 2, active in the log, counts done because Part 3, done, needs it completed); one quest
  left, Collector under THE GOAL with its level and trader gates in one line, both notes under the groups; ONE QUEST: THE
  LIST SHOWS IT ALL over the small web around Collector.
- `unlock-answer`: "lancer" typed, its unlock's WHAT DO I STILL NEED? clicked: "To unlock {item}", its quest chosen.
- `answer-search`: "flare" typed meanwhile: the answer and the chosen quest unchanged.
- `answer-cleared`: Clear answer clicked: the list back with the search's line and groups ("flare" still typed); no
  header, no middle head.
- `desk-over`: the made-up desk's reading over the quest view: the desk in the map's place, DESK chosen.
- `desk-back`: Esc on that desk: the quest view again, as it was.
- `detail-brief`: Chemical - Part 4's details: under the questions, RAID BRIEF on Panel with its LineStrong bar, three
  lines each ending in an Amber [n], "From the wiki · CC BY-NC-SA 3.0"; under the first objective two drawn pictures side
  by side at 16 : 9 in LineStrong frames, each with its caption and "Picture: {uploader}, Escape from Tarkov Wiki ·
  {licence}" (the second without its licence, its caption the file's title); under the second objective one picture.
  The made-up differences: under the first counted objective, before its pictures, the framed mark "SOURCES DIFFER · THE
  WIKI SAYS n" in Ink and under it, behind a hairline, "Wiki n · tarkov.dev m · showing the wiki's", always shown, no
  chevron; closing NEEDS the "or" prerequisite's mark and line ending "showing tarkov.dev's". Above WIKI PAGE ↗, WHERE
  THIS COMES FROM and its words.
- `picture-large`: the first picture in the details' place: "Chemical - Part 4 · picture 1 of 2" with CLOSE, the picture
  across the width, its caption, credit, OPEN ON THE WIKI ↗ and the objective's line; the web unchanged.
- `pictures-loading`: each frame "Loading picture…" in Muted (a still draws no sweep); captions and credits kept.
- `pictures-failed`: each frame the sign, "Picture didn't load." and OPEN ON THE WIKI ↗.
- `pictures-offline`: no frame; one line under the objectives, "Pictures need the internet; everything else here works
  without them.".
- `pictures-mixed`: each set's first picture drawn, its second failed, nothing empty.
- `raid`: a raid loading took the window: the rail 440 DIP wide, the raid card; no switch.
- `raid-waiting`: the raid started, no position yet: the head alone at the rail's top (CUSTOMS, PMC, the minutes and MIN
  LEFT at its right, no MIN IN and no rule; no MAP list or THIS RAID), no NEXT or EXIT yet (as on today's raid card,
  both wait for a position to measure from), a LineStrong rule, NEAREST with Pin (off) and Close details, and "Waiting
  for your position"; no Quest details on the map.
- `raid-nearest`: a position: the strip's tabs (the shown first, its 3 DIP Ink foot line, After, the picks), the shown
  quest's head with its portrait, "{trader} · Active · from the game log", its brief, OPEN OBJECTIVES with "Fix n s ago",
  each placed objective's distance in Amber 22 over its direction, BRING, LANDMARKS two to a row at 64 DIP. The head a
  plain band on Panel. A made-up count difference under its objective, across the row under the distance, always open;
  no prerequisite's mark. Nothing scrolls sideways; a strip that doesn't fit wraps into rows.
- `raid-pinned`: the second tab clicked: PINNED with the pin mark on Raised with its Ink bar, Unpin, the tab PINNED, the
  name bold.
- `raid-picture-large`: Chemical - Part 4 pinned, its first landmark in the quest's place: the head with CLOSE, the
  picture, caption, credit, OPEN ON THE WIKI ↗, the objective's line; the band and the strip stay.
- `raid-pictures-offline`: no frame; "No pictures: they were fetched before the raid only where there was a connection."
  under LANDMARKS.
- `raid-pictures-loading`: the landmarks' frames "Loading picture…".
- `raid-done`: Chemical - Part 4's first objective ticked: it left OPEN OBJECTIVES, "Done objectives · 1" unfolded with
  its "DONE · TICKED BY YOU" line.
- `raid-closed`: Unpin, then Close details: the raid card back in the 440 DIP rail with THIS RAID, its lists and a book
  on each quest's line; QUEST DETAILS at the map's top right.
- `raid-book`: Shootout Picnic's book: the details open again, PINNED on it, its objectives "Anywhere".
- `after`: Esc closed the details; the raid over: Plan, the rail 384 DIP.
