# QA replay: real pictures while a screenshot is read

Drafted by the UI QA pass of the feedback while a screenshot is read (2026-11-04; docs/DESIGN.md §4, *While a
screenshot is read*), kept for the next pass: what the made-up desk of `reading-feedback.devscript` can't tell, the
times of a real reading. `run-real.ps1` beside this file starts the developer view with `reading-real.devscript` and
drops two real pictures of the git-ignored set into its fake game's Screenshots folder: a Tasks screen
(`tests\fixtures\ocr\operational`) at the end of the script's "wait 6", and a GEAR tab
(`tests\fixtures\ocr\real-2026-11-03\desk`) at the end of its "wait 8". It finds the set in the main checkout through
git, so a worktree needs no link to it; without the set it stops at once. Real screenshots never go into the
repository, and neither do these stills.

## Run it

On a Debug build of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
.\tools\qa\run-real.ps1
```

The stills go to `%TEMP%\shturmap-qa\reading-real\<moment>`, the app log to its `data\logs`: its `Desk outline from a
menu screenshot (Gear): … ms into the reading`, `Desk region read: …` and `Desk up from a menu screenshot … ms into the
reading` lines give the reading's times. A still takes 0.1 to 0.9 s; which moment each caught, the log says.

## The stills

- **t1 to t4**: after the Tasks screen. (On 2026-11-04 the picture left no trace in the developer view's fake game, a
  question of the tool, docs/NEXT.md.)
- **g1, g2**: the GEAR picture seen, before its outline (about 0.8 s into the session's first reading on a Debug build):
  the status bar's "SCREENSHOTS · READING", no desk yet and no notice ("Reading your screenshot…" waits 1.5 s with no
  desk on screen, `DeskReadingRules.NoticeAfter`; at the 0.5 s of 2026-11-04 it flashed).
- **g3, g4**: the desk up over no page, the regions not read yet as outlines, those read filling in, the head line
  "READING YOUR SCREENSHOT"; no notice.
- **g5**: the page in hand, its totals counted up, READING gone from the status bar.
