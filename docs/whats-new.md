# What's New in the app

The lines of the card at the top of Plan's rail after an update (docs/DESIGN.md §4, "Screen anatomy", *What's New*).
Built into the app. One section per version, newest first, up to five lines each:
`- preview · Name · What it is.` The preview says what pointing at the line shows on the map: `replay` (the raid replay
on an example raid), `extracts` (an example extract list), `clock` (the raid card's clock with example times), `joined`
(Gratitude's two objectives on one spot), `leaders` (symbols set apart at Streets' Scav Checkpoint), `stash` (the SEEN
IN YOUR STASH cue with example items), `stash-card` (an item card with an example mark from a screenshot and NOT ANY
MORE), `stash-given` (one with an example mark from the game's log), `notes` (a quest at the right with two example
notes), and from 0.7.0 on, a feature's own key, its picture drawn by the app beside the line (owner, 2026-10-27, D4 B:
"each feature should have a icon and a appropriate picture or even animation"): `desk` (a made-up desk page coming in
on a plate, its prices counting up, a copy), `tasks` (the cue of three made-up dailies and weeklies read, each on its
map), `textsize` (the same lines at NORMAL and LARGEST on a plate), `glance` (the in-raid glance's plate rising in with
made-up loot) or `grid` (Customs with the grid, YOU moving into D5-8), and from 0.7.1 `desk-look` (the made-up desk's
second screenshot stepping its first back, faint, dated and folded, and the pointer showing a region whole), `prices`
(the made-up desk with PRICES 3 MIN OLD in its head, then a copy and its notice with the price's age in amber) or
`grid-pointer` (Customs with the grid, a pointer moving over it, its square and ninth lit, POINTER D4-2 under YOU), and
from 0.7.3 `halloween` (Customs: bats bursting out of an example RAID LOADING, then an example list carried to its places
by bats, whatever the date) or `infected` (Infected Factory as the data and the app draw it), and from 0.8.0 `taps`
(Customs with an example position: two screenshot taps' plate and the area around it, then three taps' and the whole map)
or `reading` (the made-up desk read anew: its item frames as outlines under the sweep, its parts filled in one by one, the
last two left being read), and from 0.9.0-beta.1 `quests` (a made-up search with its suggestions, and a made-up quest's line as a
graph), `pane` (a made-up quest's pane: its brief, its objectives with pictures), `story` (made-up chapter chips and
parts done and active), `lab` (The Lab's map as the data and the app draw it) or `hotkeys` (the optional keys on made-up
key caps), and from 0.9.0-beta.2 `raid-quests` (made-up quests by distance, two marked, and the next one's pane beside them)
or `endings` (a made-up decision, its two answers and three endings, one of them closed).
A beta's section has its own number, and a player who has seen an earlier beta's still gets it. A click on a line holds its preview; What's New
opens no tour. A new feature gets a key of its own with its picture and preview (`Rules.WhatsNew.Previews`, the
app's `MainWindow.WhatsNewPreviews`), never the tour. An older version's line about the tour (`tour`, `tour:5`)
previews nothing and stays as it was written (until 0.7.0 a click on one opened the tour at that chapter). Only what is new for the player has a
line (owner, 2026-10-19: "Don't add 'new in' entries for stuff that is not really relevant to the player, only add
really new things, like the desk."): a fix or a refinement goes in the release notes alone. Words as the design
system's "Words": short, fragments are fine. Add the next version's section with its release (CLAUDE.md). A release
that raises the minor or major number has a name, the owner's, after its version (`## 0.4.0 · Praetorian`); a patch
release keeps its line's name without repeating it. The name shows in the card's heading, help's link to it, the
version line in settings and the release's title on GitHub.

A translation is `docs/whats-new.<code>.md` beside this file (`whats-new.de.md`), built in the same way and shown in
that language (docs/DESIGN.md §8, "Texts"): a section per version this file has, from the release the language came
with on, each with this section's lines in the same order and their previews as they are, the names and words
translated. A version the translation lacks, or whose lines aren't this section's, shows from this file.

## 0.9.0-beta.2 · Mungo

- raid-quests · Your quests through the raid · Mark them on their rows. In the raid they stand by distance; the next opens at the right.
- endings · The Ticket's endings · All four in Quests: what each means for you, and which decisions close it.

## 0.9.0-beta.1 · Mungo

- quests · The Quests view · Search with suggestions, traders and story chapters, and a quest's line as a graph.
- pane · One quest's details everywhere · Click a quest: its raid brief and wiki pictures open at the right, in Plan, Quests and a raid.
- story · Story from a screenshot · Screenshot the game's story chapter screen: chapter chips, parts done and active.
- lab · The Lab, like the other maps · Each floor drawn in the other maps' style, from the community's map.
- hotkeys · Optional keys · Step through and mark quests while the game has the focus. Off until you switch them on in settings.

## 0.8.0 · Forseti

- taps · Screenshot taps · In a raid, tap the screenshot key twice: a close-up or the area around you; three times: whole map.
- reading · The desk, while it reads · Screenshot your stash: the desk comes up with its item frames and fills each part in as it's read.

## 0.7.5 · Kaomoji

- halloween · Spider and graveyard answer · Point at or click the spider, a tombstone, a cross or the pumpkin between raids. Until 2 November.
- desk · Screenshots from the hideout · Stash and gear screenshots taken in the hideout now show on the desk too.

## 0.7.4 · Kaomoji

- desk · The item's wiki page · Point at a desk item: its card ends in WIKI PAGE, its page on the Tarkov wiki.
- notes · The list follows the pointer · Point at the map: a long list scrolls to the row lit there, ticked off or not.

## 0.7.3 · Kaomoji

- halloween · Halloween · Bats carry your extracts, with a little decoration. Goes by itself after 2 November.
- infected · Infected Factory and Lab · Factory's and The Lab's maps, with the exits reported open. Not yet played with the app.

## 0.7.2 · Kaomoji

- glance · Loot at a glance, at 1080p · Now at 1920×1080 too: in a raid, screenshot a body or a container for its loot's prices.

## 0.7.1 · Kaomoji

- desk-look · Your newest screenshot in front · The desk shows what you just screenshotted; earlier parts step back; point at one to see it whole.
- prices · Prices with their age · The desk's head says how old its prices are; a copied price says its own.
- grid-pointer · The grid under the pointer · Point at the map: its square and ninth light up; under YOU, top left, its reference (D5-8).

## 0.7.0 · Kaomoji

- desk · The stash desk · Screenshot your stash or gear: each item's price, flea or trader, and what to keep. DESK, top left.
- tasks · Dailies and weeklies · Screenshot the Tasks screen or a trader's TASKS tab (English game): dailies and weeklies on maps.
- textsize · Text as large as you need · Windows' text size now reaches the map too; Text size in settings adds LARGER and LARGEST.
- glance · Loot at a glance · In a raid, screenshot a body or a container: its items' prices, laid out as the game shows them.
- grid · A grid for your squad · 100 m squares to call out where you are; top left, YOU says your square (D5-8).

## 0.6.2 · Okami

- leaders · Bosses, stepped back · Boss zones rest hollow with one name each; they light when pointed at or targeted by a quest.
- extracts · Exits, with their facts · A badge on an exit that needs a switch; keys, no backpack, single use and timed windows on its row.
- tour:3 · Plan by trader · A row of trader portraits under the map list: point to light their quests, click to hold.
- leaders · Lit things breathe · What lights up while you point at a trader, a boss or an item breathes, so it stays easy to find.

## 0.6.1 · Okami

- extracts · Your extracts, slower · Each icon flies 1.5 s, one after the other, so your eye can follow it to its extract.
- leaders · Above or below, bolder · The other-floor arrow is a bold caret in a larger disc, readable on a small second screen.

## 0.6.0 · Okami

- extracts · Your extracts, called out · Screenshot the extract list: yours line up mid-map, nearest first, then fly to their places.
- notes · Notes on a quest · Click a quest and write on its card what to remember next raid. Each note keeps its time.
- tour:5 · Your list, in the tour · Chapter 5 shows the call-out. A screenshot taken as the raid fades in is read now too.

## 0.5.0 · Hyena

- stash · What you have · Screenshot your key tool or stash in the game: the items your quests need say "Seen in your stash".
- stash-given · From the game's log · What a quest hands you at its start, its rewards and insurance returns get a mark too.
- stash-card · Not any more · One click on an item's card takes a mark back; settings forget them all. Never changes the plan.
- tour:5 · Your extracts, clearer · Not on your list: struck out. "??:??:??": a ? in the triangle. A new list rings yours out.
- tour:1 · What it reads · Menu screenshots too, for your stash. "Delete screenshots after reading" clears them as well.

## 0.4.0 · Praetorian

- tour · The tour · Seven short chapters on how it works. Click to take it; help brings it back.
- replay · Raid replay · After a raid with a few screenshots: where you took them, in order, faint to bright by time.
- extracts · Your extracts this raid · Screenshot the game's extract list: yours glow, the others are struck out.
- clock · Raid time, large · Minutes left as the raid card's largest figure; red for the last ten.
- joined · One spot, one marker · Several objectives of a quest on one spot: one marker that says how many.
