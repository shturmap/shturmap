# QA replay: the review of quest facts

The owner chose on 2026-11-18, from a design panel of four, option D for reviewing the claims the wiki-check leaves open
(docs/DESIGN.md §8, "Developer aids", *The review window*; §3, the wiki bullet): a card per quest, one lit fact at a
time answered by keys, facts alike decided as a group, and the wiki page's own Objectives, Guide, Related Quest Items
and pictures on the card, credited, in developer builds only. The queue, the groups, the answers file and its undo, and
the wiki text made readable are held by `ReviewTests` (made-up data); the stills below are for the window itself.

The real runs hold the wiki's text and pictures, which never enter the repository or a still kept with it, so
`review-facts.devscript` works on a made-up run: `review demo` writes quests of a "Test Trader" (Test Quest Alpha:
objective maps open with a note that tarkov.dev contradicts itself, Kappa open, three facts agreed; Test Quest Bravo:
Kappa open, two facts settled; Test Quest Charlie: an open fact of each kind; Test Quest New, which only the wiki has;
Test Quest Wikiless, which has no wiki page; Test Story Chapter), thirty of a "Test Trader Two" for the list (a third
with an open level, two answered before, one of them against a different value pair), their made-up page sources and two
generated placeholder pictures into `<data folder>\wiki-check-demo`, and opens the window on it. The real runs, the shared cache and the real answers are not touched. The pictures stand in the card's browser
view (WebView2), which loads them from a made-up host mapped to the demo's folder, so the replay needs no network; its
own data goes to `<data folder>\wiki-check\browser`.

For the quest-run part it also writes a separate `wiki-check-demo\facts-demo\quest-run\facts.jsonl`: seven invented
facts of six quests, covering every open reason, a changed answer, an unchanged answer with newer provenance, and an
agreement. The script opens that folder after the original claims replay. Its answers stay in
`wiki-check-demo\facts-demo\wiki-check\answers.jsonl`.

## Run it

On the Debug build of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\review-facts'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\review-facts.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --no-follow --verbose --data `"$qa\data`" --dev-script `"$script`""
$app.WaitForExit()
```

- The stills go to `%TEMP%\shturmap-qa\review-facts\t1` … `t8` (and `t4b`); each holds the window's pictures, the
  developer view's tabs and `review.png`, the review window, and where the browser view stands in the window,
  `pictures.png`: the view's own capture (WebView2 isn't drawn into `review.png`, where its place stays empty; the app
  log's "Snapshot: pictures.png at x,y DIP of review.png" says where it goes), and `review-map.png`, the card's map as
  drawn (its GPU surface isn't in `review.png` either; "Snapshot: review-map.png at x,y DIP" says where). Its texts are developer English in code (not translated), so one run is
  enough; the window's own sizes are t7 and t8.
- The answers of the run are in `$qa\data\wiki-check-demo\wiki-check\answers.jsonl`; with `--verbose` the app log
  (`$qa\data\logs`) has "Developer view: review …" for each step with what it said.
- The quest-run stills are `q1`, `q-run`, `q-result`, `q-rule`, and `q2` … `q6`, under the same replay folder.

## What each still must show (review.png)

- **t1**: the bar: REVIEW QUEST FACTS, the tabs CARD (amber, underlined) and LIST · L, the two filters (All traders, All
  facts), "quest 1 of 15 · fact 1 of 2" in amber and an empty progress line. The card, a step lighter than the ground with a stronger hairline: "Test Quest Alpha",
  Test Trader, "level 12 (the wiki)"; "Page “Test Quest Alpha” · revision 100001, 2026-01-01" and a greyed "Open page ↗"
  (made up); under it, in an amber-edged line, "Check this: tarkov.dev's objective text names Test Map Y, its objective
  maps don't; the wiki says Test Map X; Test Map Y."; "✓ 3 facts agree or were settled by rule ▸"; the lit row (amber
  tint): OBJECTIVE MAPS and the badge TARKOV.DEV CONTRADICTS ITSELF (amber outline), TARKOV.DEV "Test Map X; Test Map Z"
  and THE WIKI "Test Map X; Test Map Y" side by side with their sources, Test Map X muted on both, Test Map Z and Test
  Map Y amber and underlined; under them "tarkov.dev's objective maps Test Map Z its own objective text also names Test
  Map Y the wiki Test Map X; Test Map Y" and the legend "Amber, underlined only this source has it · Muted both have
  it"; the buttons 1 TARKOV.DEV, 2 THE WIKI, ← FIX, ↓ SKIP (no → PROPOSAL: the claim has none); the Kappa row one line
  below with SOURCES DISAGREE; "One of 2 alike … G decides for all 2" does not show (the lit row stands alone).
  FROM THE WIKI ▾ with the credit right under it, "From the Escape from Tarkov wiki · revision 100001, 2026-01-01 · CC
  BY-NC-SA (made up for the replay)": OBJECTIVES (three bullets, the third indented), GUIDE (two lines, each followed by
  "Pictures 1 below" and "Pictures 2 below"), RELATED QUEST ITEMS (a header "Item name · Amount · Requirement" and two
  rows of the same three columns, no icon column), then PICTURES · P SHOWS THEM LARGER, below the card's first screen,
  and the browser view's empty place under it in `review.png`. `pictures.png`: the strip on the card's ground, two
  thumbnails 168 px wide side by side, their number in amber at the top left (1, 2), under each its caption in ink
  ("The office block, from the road", "The tank behind the garages") and "made up · Shturmap's replay" in muted grey;
  no line above it (no check, no failure). At the right, two fifths of the window: MAP, "Customs", the map's place
  (empty in `review.png`: the map is `review-map.png`), under it OBJECTIVE 1, "Find the Test ledger in the office" and
  "2 places · M selects one · drag one to move it · A adds a place". `review-map.png`: Customs framed to the two
  made-up places, the ledger's (a hand) in the pointed-at look with the quest's name, the fuel tank's (a marker) smaller;
  no extracts or other content. The foot: the keys and their words.
- **f1**: A for the hand-over (no place yet), then Esc ("Cancelled."): under the map OBJECTIVE 1 "Find the Test
  ledger in the office" again, the map's own rule, not OBJECTIVE 3 (the hand-over has no place on the map).
- **t1a**: the ledger's place in the picks' cyan ring; under the map "place 1 of 1 · ground", "as tarkov.dev gives it";
  the foot shows ← ↑ ↓ → MOVE 1 M, SHIFT 10 M, ENTER SAVE, ESC CANCEL, DEL WRONG PLACE, M NEXT PLACE.
- **t1b**: the ledger moved 60 m right and 40 m down, not saved: a small Muted ring at tarkov.dev's place joined by a
  thin line to the cyan-ringed place; "moved 72.1 m from tarkov.dev's place, not saved · Enter saves · Esc cancels".
- **t1c**: saved: the ring and line stay, the place no longer selected, the foot back to the card's keys and "Find the
  Test ledger in the office: place moved.".
- **t1d**: the tank's place dragged to the map's lower left and saved at once: a second ring and line.
- **t1e**: A for the hand-over (no place in the record): a cyan-ringed place 30 m above the map's middle, "Adding a
  place … Enter saves · Esc cancels"; **t1f** saved ("place added. (no height known: 0)"): three places.
- **t1g**: the ledger's place said wrong: drawn at tarkov.dev's place in the done look, its ring gone; Z after it moves
  it back (t2 on).
- **t2**: the maps row one line, faint, "answered: tarkov.dev is right"; the Kappa row lit (KAPPA · DIFFER · OPEN, "no"
  against "yes"), with the buttons and G DECIDE FOR THE GROUP; under it "One of 2 alike (kappa: tarkov.dev no, the wiki yes) ·
  G decides for all 2"; the counter "fact 2 of 2"; the progress line a third amber (1 of the 3 open facts).
- **t3**: the group line in amber: "Deciding for all 2 alike: 1 tarkov.dev · 2 the wiki · ← fix · Esc for this one
  alone"; the foot says the same.
- **t4**: the first picture large over the card's place, nearly black around it, "1 of 2 · The office block, from the
  road", its file title, "made up · Shturmap's replay" and the credit, and "Esc closes · ← → the other pictures · 1–9
  one of them". The bar and the foot stay. The picture is drawn by the browser view: `review.png` has its place dark,
  `pictures.png` the grey grid with its amber band, centred on near-black.
- **t4b**: → pressed inside the browser view (`review page-key right`: the view takes the focus as a click into it
  gives it, and the page passes the key back): "2 of 2 · The tank behind the garages" in the foot, `pictures.png` the
  darker grid with its green band. The app log says "page-key right, the focus on WebView2" and "key right from the
  browser view: Picture 2."; then `page-key esc` closes it ("Picture closed.").
- **t5**: 2, pressed inside the browser view on the card (`review page-key 2`; the app log: "key 2 from the browser
  view: the wiki is right for all 2 alike."): Alpha's card has left (taken a second after the key, so the motion is
  over) and the next quest with a waiting fact stands, Test Quest Charlie ("quest 3 of 15"), Bravo's Kappa answered
  with the group.
- **t6**: Alpha's card again, the Kappa row lit and waiting, the group line back in ink; the foot "Undone: the decision
  for 2 alike."; the progress line a third.
- **t7** (900x560): nothing clipped or overlapping in the bar (the counter and progress line may stand close to the
  filters), the card scrolls inside, the map column about 360 DIP wide, the map framed again to the places; the foot's keys fit or are cut at the right
  edge only.
- **t8** (1600x900): the map column wider (two fifths), framed again, the card's text in one column at a readable width.
- **f2a to f2c** (900x560): the map's size the same in all three (the app log's "review-map.png at 531,114 DIP …,
  323×247" three times) and its frame unchanged: no place selected; a place selected (the text under the map trims
  rather than pushing the map up); the place pushed 5 km right ("… It stopped at the map's edge.", the place at the
  map's bounds, out of the framed view: an arrow at the map's edge points to it).
- **l1** (1600x900): the LIST · L tab lit; CHECKED QUESTS, "Type to search", the filters Status: any, Trader: all,
  Kind: any; a second filter row OPEN BY REASON, "Open by reason: any"; in amber "36 quests · 11 open · 1 new quest · 1 missing on the wiki · 1 changed since your answer · 1
  answered · 20 all agree · 1 story chapter"; the heads STATUS, TRADER ▲ (amber), QUEST, LVL, OPEN, ANSWERED, AGREE,
  KINDS PRESENT, LAST ANSWERED, RULE, RESULT, CHANGED IN RUN (WIKI PAGE drops at this width); the claims fallback
  shows its settling rules under RULE and — under RESULT and CHANGED IN RUN. Test Quest Alpha's row lit; the Test Trader's quests first, then Test Trader
  Two's, Test Story Chapter last; each status with its mark (Open filled amber, New quest filled ink, Missing on the
  wiki an outline, Changed since your answer an amber ring, Answered filled green, All agree filled grey), Charlie's
  kinds DISAGREE, CONTRADICTS, NOT IN TARKOV.DEV, NOT ON WIKI; "rows 1–N of 36", where N is the rows that fit after
  the added filter row (each row is 26 DIP high); the bar's counter
  "36 of 36 quests", the queue's filters and progress line hidden; the foot shows the list's keys.
- **l2**: sorted by level, LVL ▲ in amber, the rows without a level (—) first. **l3**: Status: Answered, Test Quest 03
  alone. **l4**: Kind: New quest, not in tarkov.dev, Test Quest New alone. **l5**: "charlie" in the search, Test Quest
  Charlie alone.
- **c1**: Enter on it: Charlie's card, "quest 3 of 15 · fact 1 of 5", LEADS TO lit with SOURCES DISAGREE, "Check this:
  Test Quest Echo only in tarkov.dev, Test Quest Foxtrot only on the wiki.", Test Quest Delta muted, Echo and Foxtrot
  amber and underlined; the other rows each with its badge: TARKOV.DEV CONTRADICTS ITSELF, MISSING IN TARKOV.DEV,
  MISSING ON THE WIKI (muted outlines for the two missing ones), SOURCES DISAGREE; the map "No map named".
- **c2**: HAND-OVER COUNT lit: tarkov.dev's 10 struck in muted, the wiki's 20 in amber, "tarkov.dev's objective count 10
  its own objective text 20 the wiki 20" with 10 struck, the legend with "Struck the quest's own text rules it out".
- **c3**: LOYALTY LEVEL lit: 2 and 3 both amber, not underlined, no legend.
- **n1**: Test Quest New from the list: "NEW QUEST, NOT IN TARKOV.DEV" filled amber at the title's right, "level 5 (the
  wiki)", "Missing from tarkov.dev since the wiki-check of 2026-01-01.", "Check this: the wiki has this quest and
  tarkov.dev has no record of it. …"; PROPOSED RECORD · FROM THE WIKI ONLY: trader, min level, unlocked by, leads to,
  objective maps, hand-over item, hand-over count, Kappa with the wiki's values, the trader's row lit; "Objective
  places: 3 of 3 to place · none from tarkov.dev; A adds each on the map"; the buttons → ACCEPT THE RECORD, 2 THIS FACT,
  ← FIX, ↓ SKIP THE QUEST; the map Customs with no place, "No place on this map yet · A adds one".
- **n2**: a place added for "Find the Test crate in the warehouse on Customs" ("place added. (no height known: 0)"),
  "2 of 3 to place"; `review-map.png` its marker with the quest's name.
- **n3**: → accepted the whole record ("Test Quest New: the wiki's record is right (8 facts)."): the next card, Test
  Quest Wikiless, MISSING ON THE WIKI at its title, "No wiki page: tarkov.dev's record gives no wikiLink.", TARKOV.DEV'S
  RECORD "no wikiLink" alone, the buttons 1 TARKOV.DEV IS RIGHT: THE WIKI LACKS IT and ↓ SKIP; FROM THE WIKI "The wiki
  has no page for this quest."
- **r1**: Test Quest New again from the list (Esc first cleared "charlie"): every record row faint with "answered: the
  wiki is right (the whole record)", the trader's row lit.
- **r2**: its trader fixed as "Test Trader Two": the list again, "new" still in its search, Test Quest New Answered,
  LAST ANSWERED today.
- **l6** (900x560, the search cleared): only STATUS, TRADER, QUEST, LVL, OPEN, RULE and CHANGED IN RUN fit; both filter rows
  stay visible; the columns stand in one line each, nothing
  clipped but the quest's name trimmed where long; **l7**: Page Down: the next rows, the selection on the last row
  shown, "rows … of 36". The added filter row reduces the number of visible rows here too.
- **q1** (1600x900): six rows, "6 quests · 3 open · 1 changed since your answer · 1 answered · 1 all agree", and the
  reason filter on its own row. Test Fact History has OPEN 2, RULE R5 open, two results of 10 (open), and CHANGED IN RUN 7
  (its other fact changed in run 6). Test Fact Pages and Test Fact Marked each have OPEN 1. Test Fact Changed has
  ANSWERED 1 and the changed status; Test Fact Answered has ANSWERED 1 and the answered status; Test Fact Agree has
  AGREE 1. Hovering History's OPEN count says "History rules out both: 2". The new column cells trim with full rule and
  result text in their tooltips. **q-run**, **q-result**, **q-rule**: CHANGED IN RUN ▲, RESULT ▲, then RULE ▲ show that
  the list's arrow keys can sort each new column.
- **q2**: search "Test Fact History" finds one quest, OPEN 2; **q3**: Enter opens its card with two facts and
  "R5 open · 10 (open) · changed in run 7" on the lit row. **q4**: after answering its first fact, the same search
  finds the same row with OPEN 1, ANSWERED 1; the history reason count is now 1. The script then undoes that answer.
- **q5**: Status: Changed since your answer finds Test Fact Changed alone. **q6**: Status: Answered finds Test Fact
  Answered alone; changed provenance with the same pair does not make it changed.

For the new reason selector, open the facts fixture again in the developer view with
`review open %TEMP%\shturmap-qa\review-facts\data\wiki-check-demo\facts-demo`, then `review list`, and choose each
reason with the mouse or Tab. History rules out both finds History (2 facts); Pages contradict each other finds Pages
(1); Sources differ and marked only finds Marked (1); Changed since your answer finds Changed (1). Combine a reason
with the trader, status, kind and search controls, then clear it with "Open by reason: any". This is a manual check:
the existing script parser accepts only status, trader and kind filters, and its file is outside this change's scope.

Not covered by a still: typing on the real keyboard into the list's search (`list type` adds the words as the
keyboard's letters do), a click on a column's head or a row, the wheel in the list, the filters' lists open, the
motion itself (0.35 s out, 0.25 s in; none with Windows' animation effects off), the fix
editor (`←` without a value: a text box with the wiki's value and "Enter saves the fix · Esc cancels"), the filters'
lists, the mouse on a row or a thumbnail, a key typed on the real keyboard into the browser view (`page-key` fires the
key inside the page, past the keyboard), the image host's check and the captions with "Open picture ↗" after a failed
one (the made-up host never fails), and a real run's page (the real-data check is a one-off outside the repository,
never kept).
