# Publishes the release eng\release.ps1 built (docs/DESIGN.md §8, "Distribution"): a GitHub pre-release
# "Shturmap <version> (private testing)", tag v<version> on the current commit, carrying Velopack's Setup, packages and
# update feed (vpk upload github), plus Shturmap-Setup.exe, the Setup under the name players look for, and its
# .sha256. The release notes are docs\release-notes\<version>.md (packed into the release by eng\release.ps1).
# The Release workflow (.github/workflows/release.yml) runs it after attesting the files; a release published from a PC
# has no provenance, which the README promises from 0.4.0 on.
# Refuses unless the working tree is clean, the commit is pushed, and artifacts\release was built from this commit.
# The token: GITHUB_TOKEN, else the GitHub CLI's (gh auth token), else Git's stored GitHub login (git credential).
# Usage: .\eng\publish-release.ps1 [-Draft]
param(
  # Leave the release as a draft on GitHub, to publish there by hand.
  [switch] $Draft
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$git = if (Get-Command git -ErrorAction SilentlyContinue) { 'git' } else { 'C:\Program Files\Git\cmd\git.exe' }
$version = (Select-Xml -Path (Join-Path $root 'Directory.Build.props') -XPath '//Version').Node.InnerText
$repo = 'https://github.com/shturmap/shturmap'
$api = 'https://api.github.com/repos/shturmap/shturmap'
$releases = Join-Path $root 'artifacts\release\packages'
$setup = Join-Path $root 'artifacts\release\Shturmap-Setup.exe'
$hash = "$setup.sha256"
$tag = "v$version"
# The release line's name, if the owner gave it one: docs\whats-new.md heads its first version with it ("## 0.4.0 -
# Praetorian", with a middle dot); a patch release keeps it (owner, 2026-10-09: named major releases).
# A suffixed version (0.9.0-beta.1) belongs to its numbers' line: the core before any "-" or "+".
$line = ([version]($version -split '[-+]')[0]).ToString(2)
$dot = [char]0x00B7  # the middle dot, spelled out: Windows PowerShell reads this file as ANSI
$heading = Get-Content (Join-Path $root 'docs\whats-new.md') -Encoding utf8 |
  Where-Object { $_ -match "^## $([regex]::Escape($line))\.\d+(-[0-9A-Za-z.]+)? $dot (.+)$" } | Select-Object -First 1
$named = if ($heading -match " $dot (.+)$") { " `"$($Matches[1].Trim())`"" } else { '' }
$name = "Shturmap $version$named (private testing)"

# Clean and pushed: the tag must point at what is on GitHub, and the build must be that commit.
$dirty = & $git -C $root status --porcelain
if ($dirty) { throw "The working tree isn't clean:`n$($dirty -join "`n")" }
& $git -C $root fetch --quiet origin
$head = (& $git -C $root rev-parse HEAD).Trim()
if (-not (& $git -C $root branch -r --contains $head)) { throw "Commit $head isn't pushed; push it first." }
$built = (Get-Item (Join-Path $root 'artifacts\release\app\Shturmap.exe')).VersionInfo.ProductVersion
if ($built -ne "$version+$head") { throw "artifacts\release is from $built, not $version+${head}: run eng\release.ps1 again." }
# The version names the commit only: eng\release.ps1's note says whether the tree it built from was that commit's.
$note = Join-Path $root 'artifacts\release\built-from.txt'
$from = if (Test-Path $note) { (Get-Content $note -Raw).Trim() } else { 'unknown' }
if ($from -ne "$head clean") { throw "artifacts\release was built from '$from', not from a clean tree at ${head}: run eng\release.ps1 again." }
if (-not (Test-Path (Join-Path $releases "ShturmapApp-$version-full.nupkg")) -or -not (Test-Path $setup) -or -not (Test-Path $hash)) {
  throw 'No release in artifacts\release: run eng\release.ps1 first.'
}

$token = $env:GITHUB_TOKEN
if (-not $token -and (Get-Command gh -ErrorAction SilentlyContinue)) { $token = (& gh auth token).Trim() }
if (-not $token) {
  $login = "protocol=https`nhost=github.com`n`n" | & $git credential fill
  $token = ($login | Where-Object { $_ -like 'password=*' }) -replace '^password=', ''
}
if (-not $token) { throw 'No GitHub token: set GITHUB_TOKEN, or log in with gh or Git.' }

$dotnet = Join-Path $PSScriptRoot 'dotnet.ps1'
Push-Location $root
try {
  & $dotnet tool restore | Out-Null
  # A draft first, whatever -Draft says: it is published below, once every file is on it.
  & $dotnet vpk upload github --repoUrl $repo --token $token --outputDir $releases --pre `
    --releaseName $name --tag $tag --targetCommitish $head
  if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally {
  Pop-Location
}

# Shturmap-Setup.exe beside vpk's ShturmapApp-win-Setup.exe (the name the README and the notes give), and its SHA-256.
$headers = @{ Authorization = "Bearer $token"; Accept = 'application/vnd.github+json'; 'X-GitHub-Api-Version' = '2022-11-28' }
$release = (Invoke-RestMethod -Headers $headers "$api/releases?per_page=20") | Where-Object tag_name -eq $tag | Select-Object -First 1
if (-not $release) { throw "Release $tag not found on GitHub after the upload." }
foreach ($file in $setup, $hash) {
  $leaf = Split-Path $file -Leaf
  $type = if ($leaf -like '*.sha256') { 'text/plain' } else { 'application/octet-stream' }
  $upload = $release.upload_url -replace '\{\?name,label\}$', "?name=$leaf"
  Invoke-RestMethod -Method Post -Headers $headers -ContentType $type -InFile $file $upload | Out-Null
}
# Publishing creates the tag on the commit given above.
if (-not $Draft) {
  $release = Invoke-RestMethod -Method Patch -Headers $headers -ContentType 'application/json' -Body '{"draft":false}' "$api/releases/$($release.id)"
}
Write-Output "$name $(if ($Draft) { 'is a draft' } else { 'is published' }): $($release.html_url)"
