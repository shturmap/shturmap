# QA replay of the feedback while a real screenshot is read (drafted by the UI QA pass of 2026-11-04): a Tasks screen and a
# GEAR tab of the git-ignored real set (the main checkout's tests\fixtures\ocr, found through git, so a worktree needs no
# link) dropped into the developer view's fake game while reading-real.devscript runs; stills to
# %TEMP%\shturmap-qa\reading-real\<moment>. Run from the repository's root with a Debug build: reading-real.md beside this
# file. Without the real set it stops at once.
param([string]$Pass = $PSScriptRoot)
$qa = Join-Path $env:TEMP 'shturmap-qa\reading-real'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$repo = (git rev-parse --path-format=absolute --git-common-dir) | Split-Path
$tasksPic = (Get-ChildItem "$repo\tests\fixtures\ocr\operational" -Filter *.png | Select-Object -First 1).FullName
$gearPic = (Get-ChildItem "$repo\tests\fixtures\ocr\real-2026-11-03\desk" -Filter *.png | Select-Object -First 1).FullName
if (-not $tasksPic -or -not $gearPic) { throw "The real set isn't on this PC: tests\fixtures\ocr\operational and tests\fixtures\ocr\real-2026-11-03\desk in $repo." }
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --verbose --data `"$qa\data`" --dev-script `"$Pass\reading-real.devscript`" --window 1600x900"
function WaitLog($pat) { $t0 = Get-Date; while (((Get-Date) - $t0).TotalSeconds -lt 60) { $l = Get-ChildItem "$qa\data\logs" -Filter 'shturmap-*.log' -ErrorAction SilentlyContinue | Select-Object -First 1; if ($l -and (Select-String -Path $l.FullName -Pattern $pat -SimpleMatch -Quiet)) { return $l.FullName }; Start-Sleep -Milliseconds 100 }; throw "no $pat" }
$log = WaitLog 'Using a fake game folder'
$fake = ((Select-String -Path $log -Pattern 'Using a fake game folder: (.*)$').Matches[0].Groups[1].Value) -replace '%USERPROFILE%', $env:USERPROFILE
[void](WaitLog 'script: wait 6'); Start-Sleep -Milliseconds 5600
Copy-Item $tasksPic (Join-Path "$fake\Screenshots" ((Get-Date).ToString('yyyy-MM-dd[HH-mm]') + ' (1).png'))
[void](WaitLog 'script: wait 8'); Start-Sleep -Milliseconds 7600
Copy-Item $gearPic (Join-Path "$fake\Screenshots" ((Get-Date).ToString('yyyy-MM-dd[HH-mm]') + ' (2).png'))
$app.WaitForExit()
