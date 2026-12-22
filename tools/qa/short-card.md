# QA replay: a quest's short card

The small card a quest opens where the pointer rests on it, in Plan and in a raid (docs/QUESTVIEW.md §15, *Pointing: the short
card*). `short-card.devscript` replays it on the fake game with quests started through its log. `hover` and `point ... card`
put the pointer on a quest's row and on one of its places, `cards enter` onto the card, `cards tick <n>` clicks a box on it,
`cards leave` leaves it, through the code the pointer's own events call; nothing is sent to Windows. Which objectives the card
names is held by `ShortCardsTests`.

## Run it

As `quest-details.md` says, with `tools\qa\short-card.devscript` and its own data folder; again with `textsize larger` after its
first line. The app log has a line per `cards` step: the card's title, its objectives with their ticks, where it stands and
what it stands beside.

## What the log must show

- In Plan: `none` 0.2 s after the pointer came, the card at 0.8 s; still there with the pointer on the card and off the row; `none`
  1 s after it left both.
- On the map the objective of the place is among those named, also the seventh of 27 (`and ... more` at the end).
- With Golden Swag shown at the right, `none`.
- In the raid the same with distances; `tick 1` makes the first `[x]` in its place, again `[ ]`; after `tick 2` and leaving, the
  card opened anew names only the open one.
- The card never lies over what it stands `beside`, and is at most 260 tall.

## The stills

`card.png` in each; no layout file reports a problem; no WARN or ERROR in the app log.

- `plan-row`, `plan-map`, `plan-many`: portrait, name, trader, Marked in the quest's colour, the pictures' number, a box per
  objective, what to bring. In `plan-many` the row of the place pointed at is lit.
- `raid-row`, `raid-map`: distance and direction in each row, or Anywhere.
- `raid-ticked`, `raid-unticked`: the first struck through without a distance and its thing gone from what to bring, then as before.
- `raid-after`: one objective.
