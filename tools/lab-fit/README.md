# lab-fit

Regenerates `data/lab-fit.json`: where each floor of the community `Labs.svg` lies on the frame of tarkov.dev's
`labs_v4` tiles, and where the tiles show instead of the drawing (docs/DESIGN.md §4, "Map drawing", *The Lab: the
community drawing on tarkov.dev's frame*). Run it when the drawing or the tiles changed: the app then shows the
recoloured tiles and tells the developer (`MapTiles.FitProblem`) until the file is regenerated.

No artwork is kept here or in `data/`. The inputs are downloaded for the run and stay in the work folder.

## Inputs (in the work folder, `sources/`)

- `Labs.svg.txt`: the drawing, from `https://assets.tarkov.dev/maps/svg/Labs.svg` (Shebuka and the tarkov-dev-svg-maps
  contributors, CC BY-NC-SA 4.0).
- `lab-map-config.json`, `lab-pve.json`: tarkov.dev's map entry for The Lab (the projection) and its PVE data (the
  extracts' and locks' positions, for the checks).
- `prior-calibration.json`: the earlier similarity fit, the registration's starting point.
- Shturmap's download cache (`SHTURMAP_CACHE`): `map-tiles/the-lab/<floor>/3/*.png`, the 48 tiles of each floor.
- `validation-points.json` (the locked doors paired with the drawing's door boxes, for `verify.py`): hand-made from
  tarkov.dev's positions, so not kept here.

`hybrid-regions.json` (beside the scripts) holds the polygons, one rectangle each, in the stitched tile frame:
hand-made from a look at the three floors, where the drawing lacks areas.

Python 3 with `requirements.txt` (`pip install -r requirements.txt`; `rasterize.py` also needs Playwright's headless
Chromium, its executable's path in `LAB_FIT_CHROMIUM`).

## One command

```
export LAB_FIT_WORK=<work folder> SHTURMAP_CACHE=<Shturmap's cache folder> LAB_FIT_CHROMIUM=<chrome-headless-shell>
python rasterize.py && python registration.py && python make_fit.py "$LAB_FIT_WORK" <repo>/data/lab-fit.json
```

`rasterize.py` renders each floor of the drawing at 1440 × 1172 px (the viewBox × 2; the arrows and the drop shadow
left out, as `LabHybrid.RenderDrawing` does), `registration.py` fits each floor's matrix to the tiles' wall edges,
`make_fit.py` writes the file with the hashes (`python make_fit.py --hash <svg>` prints a drawing's).

## Checks

- `render.py` makes the stitched tiles, the registered drawing and the hybrid for each floor with the door and
  extract markers, as pictures to look at (tiles | registered drawing | hybrid), and `verify.py` checks the inputs'
  hashes, the projection of all known positions, the residuals of the paired doors (median and maximum per
  floor) and that the hybrid equals the drawing outside the polygons and the recoloured tiles inside.
- `test_registration.py` is not kept: the app's tests (`tests/Shturmap.Map.Tests/LabFitTests.cs`) check the file, the
  matrix, the compositing and the fallback with made-up pictures.
- Look at the three floors in the app (`--dev-view` with `pos` steps on The Lab: the first floor at height 1, the
  second at 4, the technical level at -3) against the research's comparison pictures.

## Limits

The fit is an affine matrix per floor, not a local warp, so it keeps the drawing's rooms straight and is off by up
to 4.31 m at a door (median 1.44 m, twelve locked doors). The research proposed 1 m and 2 m as limits for replacing
the tiles; the owner chose this fit regardless (2026-12-20). A regeneration that is worse than these figures
(`verify.py`) is not to be committed without the owner. The app falls back to the recoloured tiles whenever the
drawing's or a floor's tile hash differs from the file's, so a stale file shows the old look, never a misplaced one.
