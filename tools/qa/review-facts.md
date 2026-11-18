# QA replay: the review of quest facts

The owner chose on 2026-11-18, from a design panel of four, option D for reviewing the claims the wiki-check leaves open
(docs/DESIGN.md §8, "Developer aids", *The review window*; §3, the wiki bullet): a card per quest, one lit fact at a
time answered by keys, facts alike decided as a group, and the wiki page's own Objectives, Guide, Related Quest Items
and pictures on the card, credited, in developer builds only. The queue, the groups, the answers file and its undo, and
the wiki text made readable are held by `ReviewTests` (made-up data); the stills below are for the window itself.

The real runs hold the wiki's text and pictures, which never enter the repository or a still kept with it, so
`review-facts.devscript` works on a made-up run: `review demo` writes two quests of a "Test Trader" (Test Quest Alpha:
objective maps open with a note, Kappa open, three facts agreed; Test Quest Bravo: Kappa open, two facts settled), their
made-up page sources and two generated placeholder pictures into `<data folder>\wiki-check-demo`, and opens the window
on it. The real runs, the shared cache and the real answers are not touched. The pictures stand in the card's browser
view (WebView2), which loads them from a made-up host mapped to the demo's folder, so the replay needs no network; its
own data goes to `<data folder>\wiki-check\browser`.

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
  log's "Snapshot: pictures.png at x,y DIP of review.png" says where it goes). Its texts are developer English in code (not translated), so one run is
  enough; the window's own sizes are t7 and t8.
- The answers of the run are in `$qa\data\wiki-check-demo\wiki-check\answers.jsonl`; with `--verbose` the app log
  (`$qa\data\logs`) has "Developer view: review …" for each step with what it said.

## What each still must show (review.png)

- **t1**: the bar: REVIEW QUEST FACTS, the two filters (All traders, All facts), "quest 1 of 2 · fact 1 of 2" in amber
  and an empty progress line. The card, a step lighter than the ground with a stronger hairline: "Test Quest Alpha",
  Test Trader, "level 12 (the wiki)"; "Page “Test Quest Alpha” · revision 100001, 2026-01-01" and a greyed "Open page ↗"
  (made up); "✓ 3 facts agree or were settled by rule ▸"; the lit row (amber tint): OBJECTIVE MAPS · DIFFER · OPEN,
  TARKOV.DEV "Test Map X; Test Map Z" and THE WIKI "Test Map X; Test Map Y" side by side in amber with their sources,
  the note in an amber-edged box, the buttons 1 TARKOV.DEV, 2 THE WIKI, ← FIX, ↓ SKIP (no → PROPOSAL: the claim has
  none); the Kappa row one line below; "One of 2 alike … G decides for all 2" does not show (the lit row stands alone).
  FROM THE WIKI ▾ with the credit right under it, "From the Escape from Tarkov wiki · revision 100001, 2026-01-01 · CC
  BY-NC-SA (made up for the replay)": OBJECTIVES (three bullets, the third indented), GUIDE (two lines, each followed by
  "Pictures 1 below" and "Pictures 2 below"), RELATED QUEST ITEMS (a header "Item name · Amount · Requirement" and two
  rows of the same three columns, no icon column), then PICTURES · P SHOWS THEM LARGER, below the card's first screen,
  and the browser view's empty place under it in `review.png`. `pictures.png`: the strip on the card's ground, two
  thumbnails 168 px wide side by side, their number in amber at the top left (1, 2), under each its caption in ink
  ("The office block, from the road", "The tank behind the garages") and "made up · Shturmap's replay" in muted grey;
  no line above it (no check, no failure). At the right, MAP: "Test Map X · Test Map Y", "as the wiki's
  infobox names them", and the empty place for the map. The foot: the keys and their words.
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
  view: the wiki is right for all 2 alike."): the card has left (taken a second after the key, so the motion is over): "Every open fact has an answer",
  "3 of 3 decided …" (the maps and both Kappa facts; the progress line full); the bar says "all answered" in place of
  the quest and fact count.
- **t6**: Alpha's card again, the Kappa row lit and waiting, the group line back in ink; the foot "Undone: the decision
  for 2 alike."; the progress line a third.
- **t7** (900x560): nothing clipped or overlapping in the bar (the counter and progress line may stand close to the
  filters), the card scrolls inside, the map's place narrower at the right; the foot's keys fit or are cut at the right
  edge only.
- **t8** (1600x900): the map's place wider, the card's text in one column at a readable width.

Not covered by a still: the motion itself (0.35 s out, 0.25 s in; none with Windows' animation effects off), the fix
editor (`←` without a value: a text box with the wiki's value and "Enter saves the fix · Esc cancels"), the filters'
lists, the mouse on a row or a thumbnail, a key typed on the real keyboard into the browser view (`page-key` fires the
key inside the page, past the keyboard), the image host's check and the captions with "Open picture ↗" after a failed
one (the made-up host never fails), and a real run's page (the real-data check is a one-off outside the repository,
never kept).
