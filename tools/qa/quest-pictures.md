# QA replay: a quest's pictures in the middle, and the preview card

A quest's pictures in the middle (owner, 2026-12-19; docs/QUESTVIEW.md §16): a click or Enter on any picture thumbnail
(the pane, in a raid too, a preview card, the widened details) shows all of the quest's pictures at once over
Plan's map, Quests' middle or, in a raid, the map's room right of the rail, in a balanced grid sized to fit; `One large`
shows one with ← Previous and Next →; the back button (`← Back to map`, `← Back to the web`, `← Back to the goal graph`
or `← Back to the details`) or Esc closes them; they close by themselves when the view, or the shown quest changes, a raid loads or ends, or screenshot taps ask for the map. The preview card shows the details'
content in their order (§15, *Its content*): the questions out of a raid, the raid brief, NEEDS, the objectives with
their pictures' small thumbnails, BRING, UNLOCKS, where this comes from, the links and NOTES.

`quest-pictures.devscript` replays it on the fake game: the quests are tarkov.dev's, named by their ids; their states
are made up through the fake game's log (Debut done, Background Check and Shootout Picnic active). Its first part shows
the corrections file's real raid briefs and the wiki's pictures (Background Check and Postman Pat - Part 1 have two
each), fetched from the wiki on the run; its last part made-up pictures drawn by the app (`wiki demo`), never the
wiki's or the game's. The rules are held by `PictureGridTests` (the grid), `QuestPictureShelfTests` (the quest's
pictures in order, a file once) and `QuestViewTests` (when they close); the checks below are for the stills.

## Run it

As `quest-details.md` says, with `tools\qa\quest-pictures.devscript` and its own data folder; then at `900x560` with
another data folder and the stills' folder changed in a copy of the script (docs/QA.md, "Replay scripts"). 

## The stills

Every still: no layout file reports a problem, a sideways scroller included; no WARN or ERROR in the app log. The
pictures: on `Ground`, 22 DIP in; the quest's name in capitals over `All {n} pictures` or `Picture {k} of {n}`; the back
button with a muted `Esc` at the head's right, the focus ring on it after opening; `All pictures | One large` under it,
the chosen one on `Raised` with an `Amber` word and frame, the hint at the right in `Muted`; each picture in a 1 DIP
`LineStrong` frame, contained, never cropped, over its caption block (`{k} · {caption}`, the objective's maps where its
row shows them, the credit). The pane stands beside them as it was.

- `preview` (its `card.png`): Background Check's preview card: head, the two questions, RAID BRIEF, NEEDS (the first of
  its line), OBJECTIVES with tick boxes and the two pictures as small thumbnails two to a row under the objective,
  BRING, UNLOCKS (No further quests.), WHERE THIS COMES FROM, the links.
- `plan-grid`: Background Check shown, its two pictures over the map, one above the other, the pane beside them.
- `plan-large`: `Picture 2 of 2`, the picture with its caption block and `Open on the wiki ↗`, ← Previous enabled,
  `2 / 2`, Next → disabled.
- `plan-closed`: the map as it was, the pane beside it.
- `quests-grid`: Quests; the widened details back in the pane at its width, the pictures over the middle, `← Back to the
  details`.
- `quests-closed`: after Esc, the details widened again.
- `quests-web-pictures`: Postman Pat - Part 1's pictures over its web, `← Back to the web`.
- `raid-pictures`: in a raid, Background Check held in the pane, its pictures over the map's room,
  `← Back to map`.
- `raid-large`: one large in the raid.
- `raid-closed`: Shootout Picnic held in the pane; the pictures closed, the map back.
- `demo-pane`: Chemical - Part 4 in the pane, its three made-up thumbnails, a caption alone under each; under the last
  objective with pictures the credit: two lines, as the pictures stand under two licences, each naming its author, a
  link to the wiki. No author of a picture shown is missing (`QuestPictureShelfTests`).
- `demo-grid`: Chemical - Part 4's three made-up pictures: the first down the whole first column, two beside it.
- `demo-large`: `Picture 3 of 3`, Next → disabled.
- `demo-preview` (its `card.png`): Background Check's preview card with the made-up brief and thumbnails.
- `demo-offline`: the pictures open, offline with none kept: the one line in place of the grid.
- `demo-loading`: the frames loading, each with its words.
