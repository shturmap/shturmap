# QA replay: stable quest graphs

For the UI reviewer: `stable-graph.devscript` checks the stable graph and pin behaviour in QUESTVIEW §§5, 6 and 15
(owner, 2026-12-20). Use a developer build with the corrections catalogue. Run it as described in
[quest-details.md](quest-details.md#run-it), replacing the script and isolated data-folder names with `stable-graph`.
Run at 1600 × 900 and 900 × 560 with separate data and snapshot output folders; copy and change the script's output
folder for the second run, as docs/QA.md describes. Check the supported and pseudo languages for content fit.

- `falling-skies-10`, `falling-skies-13`: the complete Falling Skies graph, first with part 10 pinned and then part 13.
  Compare the graph's tile coordinates, step heads, content extent and scroll offsets: all must match exactly. Only
  the outline, related paths and details change. No travelling tiles or re-centring between the frames.
- `pinned-node-again`: the same pin and drawing as `falling-skies-13`, still with the pane open.
- `part-13-focused`: explicitly focusing part 13 brings it into view with its keyboard ring. In the short stacked
  viewport part 13 may be outside the unchanged scroll of the earlier comparison; selection alone must not scroll it.
- `chapter-top`, `chapter-end`: every chapter part, every branch and join, and the chapter's own selectable tile.
  Dependencies above what needs them; foot-to-top lines routed past intervening tiles; extra tiles wrap into rows.
  The graph scrolls vertically, with no omitted tiles or summary slots. No invented links from chapter membership.
- `unpinned`: the pane closes and the middle returns to §15's empty state.
- `trader-line`, `trader-follow-up`: Chemical's trader web, then Out of Curiosity selected inside it. The same tiles,
  coordinates, step heads and scroll offsets; the selected quest's needs and opens paths stay bright, other branches
  remain slightly dimmed. A narrower viewport adds wrapped rows and vertical scrolling, never sideways scrolling.
- `row-unpinned`: clicking the pinned quest through the row's pin path still unpins and returns the middle to empty.

Every still: no layout failures, clipped text without ellipses, horizontal scroll extent, WARN or ERROR. Check keyboard
Tab order from step to step in row order, Enter/Space on a pinned tile, native scroll keys, and focus retention during
selection. On a branching answer, choosing another drawn tile must likewise keep the goal graph's geometry and scroll;
its longest-chain marks keep their meaning. Run the replay to produce the stills and check the motion.
