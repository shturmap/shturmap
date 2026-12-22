Shturmap: privacy
=================

Shturmap runs on your PC. It reads the game's log files, your screenshots' file names and public data from
tarkov.dev, and it keeps its own log on your PC. Of a screenshot you take in a raid it also looks at the top right
corner of the picture: if the game's extract list shows there, it reads which extracts are yours this raid, with the
text recognition built into Windows. Of a screenshot you take in the game's menus it looks at the item cells the
picture shows, and reads their names the same way, against the items your quests need; what it saw it keeps on your
PC as item ids with a count and a date (the "stash.json" file in its data folder), so that a quest's row can say
"Seen in your stash" with the date. It also reads a screenshot of your stash or of the GEAR tab (your loadout beside
it) against every item tarkov.dev lists, for the stash desk: the item grids' printed names, counts and condition
("46/50") and their found-in-raid marks, so the desk can show what each item is worth. That page stays on your PC as
item ids with where each lay, the counts, those marks and the screenshot's time (the "desk.json" file), no pixels,
until a newer screenshot changes it; a screenshot taken in a raid is never read for the desk. Of a screenshot you take
in a raid with your inventory open, alone or beside a container or body you loot, it reads the item grids the same way,
beside the extract list's corner (a strip at the picture's top tells an inventory screen from a picture of the world,
which goes no further), for a plate over the map that says for a few seconds what the loot is worth: nothing of that
reading is kept, not even an item id, and it goes when the raid ends. Of a screenshot of the
game's Tasks screen, on its OPERATIONAL tab, it reads the table of your daily and weekly tasks in the picture's left
two thirds the same way (each task's name, location, time left and, for the row you opened, its objectives; never
their rewards), and keeps those words with the times on your PC (the "operational.json" file) until the tasks run
out. Of a screenshot of a trader's TASKS tab with a daily or weekly selected, it reads the same two thirds for that
task's name and the time left of each daily and weekly in the trader's list, and of the right third only the header's
line, for the task's location and status, and each objective's line, for its words and count (never the trader's row
with your name and money above the header, the task's text between it and the objectives, nor the rewards below
them), and keeps them in the same file. Where Windows' recognition can't read an item's name or a task's time left at
all, Shturmap reads that one line of the picture once more with PaddleOCR's text recognition, a model that comes with
Shturmap and runs on your PC as well (ONNX Runtime runs it, its telemetry switched off): nothing is downloaded or sent
for it, and it reads nothing else. All of it happens on your PC; nothing of a picture is kept or sent, and unticking "Read the extract list from
screenshots" or "Read your stash, gear and tasks from menu screenshots, and loot in a raid" in settings stops each.
Nothing about you leaves your PC, with two exceptions that you control; and it asks GitHub for new versions of itself
(3) and downloads public data and pictures (4).

1. A report you send
--------------------
When you press Send in "Report a problem or idea" (the feedback button at the top right), Shturmap sends:

- whether it is a problem or an idea, the text you wrote, and the contact you gave, if any;
- Shturmap's version, whether it is installed or a folder build, and your Windows version;
- if "Include diagnostics" is ticked: the diagnostics that "Show what's sent" displays first. They say whether the
  game, its logs and its screenshots folder were found, the game mode and language, the state of tarkov.dev's data,
  how many quests are active, whether "Delete screenshots after reading", "Read the extract list from screenshots" and
  "Read your stash, gear and tasks from menu screenshots, and loot in a raid" are ticked (and the language Windows
  reads in), whether "Detailed log" is ticked, and the last 200 lines of Shturmap's own log (with "Detailed log" ticked
  they say more of what Shturmap did, under the same rules: no positions, no ids, your user folder masked). Never what
  it saw in your screenshots or logs.

2. A crash report, if you allow it
----------------------------------
After Shturmap crashed or ran into an error, it asks at the next start whether to send a report ("Crash reports" in
settings, the gear: Ask after a crash, the default; Always send; Never). A crash report holds the error's type and
message, where in Shturmap's code it happened, Shturmap's and Windows' versions and the last 50 lines of Shturmap's
own log.

3. Checking for a new version
-----------------------------
Installed with its Setup, Shturmap asks GitHub (operated by GitHub, Inc., USA) for a newer version of itself at
start and every 6 hours, and downloads it from there. GitHub sees your internet address, as with any download;
Shturmap sends nothing else. "Updates" in settings: Automatic, the default (a new version downloads in the background and
applies at the next start); Tell me only (it asks, and downloads only when you click); Off (no request at all).

4. Downloading public data and pictures
---------------------------------------
Quest, map and item data, map artwork, trader portraits, item icons and the pictures of three maps (The Lab,
Labyrinth, Icebreaker) are downloaded from tarkov.dev's services and from GitHub's file hosting, and kept in the
download cache on your PC. Those servers see your internet address, as with any download, and which files are asked
for. Portraits, icons and the parts of those three maps are fetched when they are first shown, so the requests show
which of them your Shturmap displayed. The stash desk draws the items on its page with their pictures, fetched the
same way, so the first request for each shows tarkov.dev's image service an item your screenshots held. For the desk,
the item file (every item's prices, about 1.4 MB) is asked for again when tarkov.dev's next one is due, looked at when
a screenshot is read for the desk and while the desk is on screen (never while it isn't, nor with the window
minimised). It is due 45 seconds after the next file should be out: the time the file in hand was made, plus the
shortest gap seen between tarkov.dev's recent files (about ten minutes). While the answer is still the same file, it is
asked for again each minute; every five minutes until that gap is known (Shturmap learns it anew after each start),
after a failure, and once a file is a whole gap late. Never more often than once a minute, and the same file for
everyone, so the times of those requests show tarkov.dev when your desk was on screen or a screenshot was read for it.
No account, profile, quest list
or position is sent with them. On those
three maps the part displayed in a raid is usually the part you are in, so the requests for its picture can show
roughly where on the map that is, to tarkov.dev's image service and to no one else.

Shturmap's own corrections to the quest data (facts checked against the Escape from Tarkov wiki, and the short raid
briefs taken from it) are downloaded from Shturmap's repository on GitHub's file hosting with the quest data, at most
once an hour. The quest view shows the wiki's pictures of a quest's places, downloaded from the Escape from Tarkov
wiki (operated by Fandom, Inc., USA): first the picture's address from the wiki, then the picture, each request naming
the wiki page the picture is on. Shturmap fetches them for the quests your game log shows active, at start and when a
quest becomes active, and for a quest you open when its pictures aren't kept yet; each is kept in the download cache
and asked about again at most once a week. Fandom sees your internet address and which pictures are asked for, so
the requests show which quests you have active or looked at. No account, profile or position is sent with them.

What is never sent
------------------
Your Windows user folder is masked in everything that is sent (written as %USERPROFILE%), as are your user name
where it is a folder elsewhere and the name of a network PC in a folder path, and every game account, profile or
quest id is cut out. Nothing is sent from memory, no screenshots, no game files, no list of your
quests and no machine name. Sentry (below) sees your internet address when a report arrives, as any server does:
each report tells it not to use that address, and the project is set to store neither the address nor the town and
country it could be traced to.

Who receives it, and for how long
---------------------------------
Reports go to Shturmap's maintainer, to find and fix problems and to decide what to build next. They are kept with
Sentry (Functional Software, Inc., USA) in its EU data region (Frankfurt, Germany), and deleted there after at most
90 days. Nothing is sent without your say: pressing Send, or choosing "Always send" for crash reports. "Never" stops
crash reports from then on.

To get a copy of a report you sent, or to have it deleted, send a report from the app saying so and quote the report
id Shturmap showed after sending (8 letters and digits). Leave a contact if you want an answer.

What stays on your PC
---------------------
Story chapter screenshots are read on your PC with Windows text recognition. The local database keeps the chapter,
each part's state, the screenshot's time and the objective words that matched an identified part, separately for each
game mode, with the previous reading for Undo. These words let the app use the wording your game shows. No picture,
flavour text or unmatched words are kept; matched objective words are never logged or sent, including in reports.

Everything Shturmap keeps on your PC (settings, quest history, the items it saw in your screenshots and logs, logs,
reports waiting to be sent, crash records and the download cache) is in %LOCALAPPDATA%\Shturmap. The items it saw are
in "stash.json" there, as item ids with a count and a date: no names, no pictures. "Not any more" on an item's card
takes one out. The stash desk's page is in "desk.json" there: item ids with where each lay, the counts, condition and
found-in-raid marks, the titles of open container windows as the game printed them, and the screenshot's time; no
pictures, and a newer screenshot replaces what it shows. What it read from each of your last 50 menu screenshots is in
its "readings" folder, a text file per screenshot named after it (the words read on the item cells and the Tasks screen,
what they matched and where on the picture they stood; no pictures), so that a reading that went wrong can be looked
into; it is never sent, not even with a report. The notes you write on quest cards are in "notes.json" there,
in your words, and are never sent, not even with a report; the × beside a note deletes it. Crash records are kept
for 30 days (in its crashes folder), and a report that couldn't be sent waits in its outbox folder until it has gone.
A report the service refused stays there as a ".refused.txt" file, with its text and contact, and isn't sent again:
delete it yourself, or with the rest of the data. Shturmap keeps no study log of how you use it: only developer builds
of Shturmap have one. To delete all of it, use settings (the gear) → "Uninstall Shturmap…" and tick "Also delete my
Shturmap data"; or delete that folder yourself after uninstalling.
