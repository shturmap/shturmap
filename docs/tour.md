# The tour

The first-start tour's chapters (docs/DESIGN.md §4, "Screen anatomy", *The tour*). Built into the app. A chapter is
`## stage · anchors`, then its title on a line of its own, then at most two lines of words, then the stage's own words
as `- key · text` lines where it has any. `{key}`, `{n}` and `{all}` are filled in as in the app's texts (docs/LANGUAGES.md,
"Writing a text"): the screenshot key, the extracts on the example list, all of the map's; braces are always
placeholders. `follows`' words are the status bar's two states, the menus' first, then the raid's (in amber). The
stage is what the chapter draws (`safe`, `follows`, `next`, `pick`, `key`, `raid`, `know`); the anchors are the
`x:Name`s in `MainWindow.xaml` of the parts it frames, comma-separated, with `|` between a part and the one framed when
the first isn't shown. Words as the design system's "Words": short, fragments are fine. A change to something a chapter
shows changes its chapter here, in the same commit, and a release that changed a chapter says so in its release notes:
What's New opens no tour since 2026-10-27 (owner, D4 B; docs/DESIGN.md §4, *What's New*), so it has no `tour:N` line
any more, and the feature has its own (CLAUDE.md's "Keep the tour current" says so since the same day). The tour stays
in help. `TourTests` check the stages, the anchors and the lengths.

A translation is `docs/tour.<code>.md` beside this file (`tour.de.md`), built in the same way and shown in that
language (docs/DESIGN.md §8, "Texts"): the same chapters in the same order, each with this file's stage and anchors
and, for `safe`, `key` and `know`, the keys before ` · ` as they are; its titles, lines and words translated (and
`follows`' keys, which are words), every placeholder kept, `{all}` with plural forms where the language needs them
(`{all, plural, one {…} other {…}}`). Where a language has no translation, or its chapters aren't this file's, the
app shows this file.

## safe
WHAT IT READS
Reads the game's logs and your screenshots, on this PC. Never touches the game.
An unofficial fan project, not made or endorsed by Battlestate Games. Use at your own risk.
- reads · The game's logs
- reads · Your screenshots' names
- reads · The extract list in a screenshot
- reads · Your stash, gear and tasks in a menu screenshot, when you take one
- reads · Your inventory and loot in a raid screenshot
- never · Touches the game
- never · Sends keys or clicks
- never · Captures your screen

## follows · RaidWord, Rail
IT FOLLOWS THE GAME
Put it on your second monitor. In the menus it plans, or prices your stash from a screenshot.
In a raid it follows the raid. It switches by itself: nothing to click while you play.
- NOT IN A RAID · Plan: where to go, what to bring
- IN RAID · Raid: the time left, and the quest nearest to you

## next · PlanRows | MapPicker, Map
NEXT RAID
Maps ranked by what your quests can do there.
Rest on a row: its map previews. Click it to plan that raid.

## pick · Map
PICK AND POINT
The pen beside a quest picks it for the raid: its own colour on the map.
Point at anything: every place it appears lights up.

## key · Map
YOUR SCREENSHOT KEY
In a raid, press it now and then: the file's name says where you are, and in which grid square.
Open the extract list first (O twice): Shturmap shows which extracts are yours, and where.
- list · IN THE GAME: O TWICE, THEN {key}
- read · YOUR LIST THIS RAID: {n} OF {all} EXTRACTS

## raid · Map
IN THE RAID
Loading: what to bring, while you can still cancel.
In the raid: the time left, the next objective, the nearest extract and the nearest quest's details.

## know · FeedbackButton, HelpButton, SettingsButton
HELP AND FEEDBACK
Story chapters (Falling Skies, Batya, …) aren't shown yet: tarkov.dev doesn't publish them.
Anything else missing? The speech bubble. F1: help, the legend and this tour again.
- FeedbackButton · A PROBLEM OR AN IDEA
- HelpButton · HELP · F1
- SettingsButton · SETTINGS
