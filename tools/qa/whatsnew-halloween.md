# QA replay: 0.7.3's What's New lines, moment by moment

The Halloween line (`halloween`) shows the owner's two moves whatever the date (docs/DESIGN.md §4, "Screen anatomy", *What's
New*; "Halloween", *The bats*): an example RAID LOADING with the colony bursting out of it, then after 1.8 s an example list
called out, a bat carrying each icon to its place. The infected maps' line (`infected`) shows Infected Factory as the data and
the app draw it. `whatsnew-lines.md` looks at the newest card at fixed moments; this script takes these lines' own, and a raid
loading while the Halloween line's preview shows, which ends it and must leave nothing forced on. The card says nothing of the
sounds, in any language (`WhatsNewTests`).

## Run it

On a developer build (Debug, or the dev build) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\whatsnew-halloween'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\whatsnew-halloween.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --no-follow --no-halloween --verbose --data `"$qa\data`" --dev-script `"$script`""
$app.WaitForExit()
```

- `--no-halloween`: whatever flies comes from the preview alone, so the date plays no part, the map's panel has no decoration,
  and a real cue that found the bats forced on would show.
- Then `--window 900x560` and `--culture de-DE` for the other runs (docs/QA.md, "Replay scripts").
- Windows' animation effects on: with them off the Halloween line shows its end at once. Keep the mouse off Shturmap's window.
- The app log (`$qa\data\logs`) has every step. Each folder holds `window.png` (its map's panel empty, the colony's canvas in
  it), `map.png` and `cue.png` as `extract-roll-call.md` says.

## What each still must show

- **colony**: `window.png`: RAID LOADING, CUSTOMS and "An example, not your raid.", bats over it, in the map's column only, the
  label PREVIEW · NEW IN 0.7.3 · HALLOWEEN with AN EXAMPLE, NOT YOUR RAID; `map.png`: Customs plain, no extract lit or struck
  out.
- **bats**: `map.png`: bats over icons in the air, each triangle whole under its bat; `window.png` or `cue.png`: YOUR EXTRACTS
  THIS RAID, 4 OF its total, its rows fading as they leave.
- **played**: no cue, no bat; Customs with three lit, one "?" and the rest struck out.
- **held**: as **played**, at once, nothing flying; the log's `What's New: 0.7.3:0 held`.
- **let-go**: the player's own Customs, no label, nothing lit; the log's `What's New: 0.7.3:0 let go`.
- **infected**: Factory's artwork under PREVIEW · NEW IN 0.7.3 · INFECTED FACTORY AND LAB, Gate 0 and Gate 3 alone among its
  exits, nothing moving.
- **raid-mid-preview**: the real RAID LOADING, its words without "An example, not your raid.", no bat in `window.png`, no label.
- **in-raid**: the raid card, no label, no bat.

The log's `Colony:` lines number one for each time the Halloween line began: two in this script, none for the real cue.

## What would be a fault

- A third `Colony:` line, or bats in **raid-mid-preview**: a real cue found the bats forced on.
- Bats or the example's RAID LOADING still up after the preview ended (**let-go**, **raid-mid-preview**).
- Extracts lit on the map under the colony, going out as they fly: the list is lit only as it is called.
- In **infected**, an exit other than Gate 0 and Gate 3, or Night Factory's or Factory's switches.
- Any word of the sounds on the card or the label.
