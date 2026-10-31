# QA replay: Halloween's bats

The owner's ask of 2026-10-31: "I also want to change the animation to be one with cool bats flying." From a panel the same
day, both of its moves (docs/DESIGN.md §4, "Halloween", *The bats*; *Motion*): **bats carry the extracts** in the roll call,
each triangle flying to its place in a bat's claws, the bat leaving as it lands; and **a colony bursts out of the big cue**
as RAID LOADING or QUEST COMPLETE springs open, 22 bats scattering off the map panel's edges, gone within 3 s. Never in a
raid but for the roll call's carriers; with Windows' animation effects off nothing flies. The rules are held by `BatTests`
and `ColonyRuleTests`.

## The map's frames: no window

Both moves frame by frame, every run the same; open the PNGs, `summary.txt` says what is in the air when, and each ends
with its drawing times:

```powershell
.\eng\dotnet.ps1 build tools\Shturmap.Cli\Shturmap.Cli.csproj
$cli = (Get-ChildItem tools\Shturmap.Cli\bin\Debug -Recurse -Filter shturmap-cli.dll | Select-Object -First 1).FullName
.\eng\dotnet.ps1 exec $cli frames customs "$env:TEMP\shturmap-qa\bats" --scene list-callout --bats
.\eng\dotnet.ps1 exec $cli frames customs "$env:TEMP\shturmap-qa\colony" --scene colony
```

`--scene list-callout --bats` is Customs' eight extracts, 33 ms apart. `--scene colony` is the map with a stand-in for the
cue's band, without its words, 100 ms apart from the moment it springs open, seed 11, the colony the owner approved
(`--seed <n>` another, `--viewport 500x481` the smallest window's map, `--every 33` closer).

| Frame | At | Must show |
| --- | --- | --- |
| `bats` 049 | 1.6 s | The first icon lifting off its row with a bat over it: nothing else moved. Before it, the frame is the plain roll call's to the pixel. |
| `bats` 061 | 2.0 s | Two bats, half-span 32, each 20 px above its triangle, the triangle whole under it, the legs running from the bat's foot to the triangle's top. |
| `bats` 079 | 2.6 s | Three carriers; a bat with a fast flight leans into it, up to 0.5 rad, never more; the wings in different places of their beat. |
| `bats` 103 | 3.4 s | The first has landed: its triangle lit and ringing where it stands, its bat already well off toward the nearer side and up. Three carriers. |
| `bats` 121 | 4.0 s | Three carriers and leavers; no bat on a landed triangle. |
| `bats` 216 | 7.1 s | The last bat has left. From here the frame is the plain roll call's to the pixel. |
| `colony` 002 | 0.2 s | The first bats, small, from the band's middle, none yet off it. |
| `colony` 005 | 0.5 s | About 20 in the air, at both sides, most going up. Small ones behind big ones; sizes clearly differ. |
| `colony` 008 | 0.8 s | The first have reached the panel's edges; the largest close to their full size. Each legible on the map, the band and the black beyond the map's edge, by its edge and its glow. |
| `colony` 014 | 1.4 s | Eight or so left in view, going off. |
| `colony` 019 on | 1.9 s | None in the panel; `summary.txt` says so. From frame 028 none is in the air. |

## The window: the colony over the cue, and the rule

`halloween-bats.devscript` plays it in the real window, quietly, off every monitor. On a developer build of the commit under
test, from the repository's root:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\halloween-bats'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\halloween-bats.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --no-follow --verbose --bats --data `"$qa\data`" --dev-script `"$script`""
$app.WaitForExit()
```

`--bats` has them fly whatever the date. Each folder holds `window.png` (its map's panel empty: a still can't take the map's
swap chain, but the colony's canvas it can), `map.png` and `cue.png` as `extract-roll-call.md` says. The app log has a `Colony:`
line for each colony that flew, with its frames and what each cost: **two lines in this script**, no more.

- **t0** (RAID LOADING, about 0.6 s on): `window.png`: the band and its words, with bats over them in the map's column,
  some across the title. Nothing outside the map's column: not on the rail, nor the status bar.
- **t1** (QUEST COMPLETE in the raid): the cue, and no bat in `window.png`.
- **t2** (the list, about 2.6 s on): `map.png`: bats over the icons in the air, as frame 079 above. The band's dark is still
  there at more than half: in `window.png` put together with `map.png`, a bat just lifted off shows only through it, as its
  triangle does, until it has flown past the band's edge.
- **t3** (about 3.6 s on): `map.png`: a landed extract ringing, its bat gone or going.
- **t4** (QUEST COMPLETE in the menus): bats over the cue in `window.png`, as at t0.

The app takes clicks through the colony: nothing in it can be hit.

## What would be a fault

- A bat at rest, or left in the air after its time: a bat frozen where the frames stopped, above all on a "??:??:??" extract,
  whose ring ends before its bat has left.
- A triangle that jumps at lift-off or at landing; a landing or a ring at another time than the plain roll call's.
- A colony in a raid, for a TRANSIT or RAID OVER cue, in the tour or in What's New's previews without `BatsForced`, or twice
  for one cue; a bat that disappears in view rather than leaving over an edge.
- Anything flying in a `--snapshot` run without `--bats`, or with Windows' animation effects off.
- The colony's canvas still in the window after 3 s: a `Colony:` line missing from the log, or a click on the map taken by it.
- A bat lost on the sheet's dark ground (a map without artwork): its edge must still show.
