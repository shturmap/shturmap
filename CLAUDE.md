# Shturmap

## Binding design and owner decisions

Read [docs/DESIGN.md](docs/DESIGN.md) before changing anything. It binds scope, game terms of service, copyright, UX
(second monitor, no clicks in a raid, minimal), visual language, taxonomy and engineering. Keep to the three questions
in §1, including the stash desk's valuation and pricing. No feature bloat. If a change conflicts, name the section and
conflict and stop for the owner's decision. Judge requests and ideas, the owner's included, against the design (owner,
2026-10-07). If a planned or existing feature has a simpler, more robust or better answer, explain why and the
trade-offs; ask before building it differently. Follow the owner's decision; update DESIGN.md in the same change if the
decision changes it.

Design panels (owner, 2026-10-15): discuss a new design or interface idea as an HTML panel of the best options (local
`.html` or private artifact, never local images). Draw each in the app's visual language (DESIGN.md §4), with trade-offs
and a recommendation. Record the dated choice in DESIGN.md ([precedents](docs/NEXT.md)); no page links in the
repository.

Never touch the game process, send input, hook, register global hotkeys or capture the screen (`SafetyTests`). Picture
reading stays within these seven owner decisions (DESIGN.md §2), on the PC with Windows text recognition: the top-right
extract list (`ExitListReader`; owner, 2026-10-05); stash grids (`StashReader`; owner, 2026-10-11); the Tasks screen's
OPERATIONAL table (`TasksReader`; owner, 2026-10-17); a trader's TASKS operational task and list countdowns
(`TasksReader`; owner, 2026-10-25); stash/gear grids against the whole catalogue for the desk, and raid inventory/LOOT
for the in-raid glance (`DeskReader`; owner, 2026-10-19 for both); the TASKS → STORY chapter screen
(`StoryChapterReader`; owner, 2026-12-12), for its chapter, state and objective boxes against catalogue parts, before the
desk; no flavour text or picture kept. Bundled PaddleOCR (`PaddleReader`; owner, 2026-10-26)
is fallback only for DeskReader label bands and TasksReader countdown bands Windows left unread: never first, never on
counts, never on the extract list or StashReader's What You Have reading. Follow the narrower limits in DESIGN.md §2.
Any other picture reading needs a new owner decision. Real screenshots never enter the repository; reader tests draw
pictures or use git-ignored `tests/fixtures/ocr`. Never bundle tarkov.dev data, map artwork or Battlestate art: download
at runtime, credit, personal use only.

## Public repository and Git

Everything committed is public for good (owner, 2026-10-03). Never put these in tracked files, tests/fixtures, commit
messages, release notes, issues or builds:

- Secrets: tokens, passwords, private keys, certificates, `.env` files or the Sentry DSN. The DSN stays only in
  untracked `eng/sentry.dsn` or the `SENTRY_DSN` Actions secret. Use a pasted token only for its task, never write it to
  a file, and remind the owner to revoke it.
- Private identity: only commit author `shturmap <339214139+shturmap@users.noreply.github.com>`, every commit signed
  with that account's SSH key; never commit or push with another identity or GitHub login (owner, 2026-10-07). No other
  emails, postal address, phone number, Windows user name, machine name, IPs, user-folder paths (write `%USERPROFILE%`)
  or screenshots of the owner's screen.
- Players' profile/account ids, nicknames, IPs or session tokens. No game log, scrubbed or not (owner, 2026-10-04):
  replay fixtures stay in git-ignored `tests/fixtures/logs`, made by `tools/make-log-fixtures.ps1`; tests skip without
  them. Write test log lines by hand with made-up ids. Never copy backend logs, study logs, diagnostics or Sentry
  reports.
- Links to private workspaces: no session or artifact links, so commit messages end with the `Co-Authored-By` line only,
  without a `Claude-Session` link.
- Owner notes (owner, 2026-11-05; clarified owner, 2026-11-16): record what was decided and why, with a dated marker
  (for example, owner, 2026-11-04). Never retell or paraphrase what the owner asked or wrote, or quote it word for word
  or nearly, in tracked files, code comments, tests, commit messages, release notes or issues. Older quotes in
  DESIGN.md, NEXT.md, comments and commits are no model to copy.
- Copyrighted data: no full quest texts/dumps (one-line test objectives only, DESIGN.md §3), tarkov.dev payloads or
  Battlestate art. Wiki-derived facts and raid briefs only in Shturmap's corrections file, under CC BY-NC-SA 4.0 with
  the wiki's credit (owner, 2026-12-12).

Before each commit, read `git diff --cached` for all of this. `RepositoryScanTests` catches token shapes, DSNs, private
keys, private workspace links, user-folder paths, emails and real-looking screenshot/log dates, not everything. Every
example uses 2026-01-01: play times can identify a player alongside positions or quests. After adding a package, scan a
local release build for the Windows user name (DESIGN.md §8, "Reports"). If privacy is uncertain, stop and ask.

## Windows and WSL commands

Sessions use Windows-native PowerShell or WSL2 Ubuntu over ssh on the same PC and checkout under `/mnt/c/...` (owner,
2026-11-16). Follow the machine-wide global instructions for WSL basics. Coordinate writes, builds and dev-feed
publication between sessions. In WSL use `git.exe`, never Linux git, for the Windows identity, credentials and SSH
signing; use `gh.exe` too. Verify the required account and signing before commits. All script examples below are Windows
PowerShell, from the checkout root. In WSL invoke scripts like this:

```bash
powershell.exe -NoProfile -File '.\eng\dotnet.ps1' build Shturmap.slnx
powershell.exe -NoProfile -File '.\eng\dotnet.ps1' test --solution Shturmap.slnx
```

Keep the wrapper: it selects a Windows .NET 10 SDK, including the per-user SDK; Linux dotnet or pwsh is no substitute.
CLI: `.\eng\dotnet.ps1 run --project tools\Shturmap.Cli -- <command>`. Launch exes by explicit path, e.g.
`./artifacts/Shturmap/Shturmap.exe` in WSL. Convert paths with `wslpath -w` for Windows; quote backslashes. Bash does
not expand percent variables; PowerShell uses `$env:USERPROFILE` / `$env:LOCALAPPDATA`. The CLI expands literal percent
variables in `--data`. Run array-valued arguments such as `-MoreArgs` inside one `powershell.exe -Command` invocation.
If a headless snapshot, render or replay fails over ssh, say it may need the logged-in desktop and report it as not run.

## Daily build and verification

Build with `.\eng\dotnet.ps1 build Shturmap.slnx`; test with `.\eng\dotnet.ps1 test --solution Shturmap.slnx`. Keep
tests green. Check Debug then Release (`-c Release`; owner, 2026-10-11); every push runs both in
`.github/workflows/ci.yml`, plus `eng/audit-packages.ps1` for known vulnerabilities. No Dependabot: its commits would
use another identity. CI logs are public; tests never print private data. `.\eng\publish.ps1` makes the folder build at
`artifacts/Shturmap`, used by `tools/fake-raid.ps1`.

Installed release data: `%LOCALAPPDATA%\Shturmap`; other builds, CLI and tests: `%LOCALAPPDATA%\Shturmap-dev`. `--data
<folder>` isolates database/settings/logs; all runs share downloads in `%LOCALAPPDATA%\Shturmap\cache` (DESIGN.md §8,
"Data folders"). CLI access to release data: `--data '%LOCALAPPDATA%\Shturmap'`.

Never capture monitors for UI checks. Use the app's `--snapshot <folder>` or CLI `render`/`frames`. Follow
[docs/QA.md](docs/QA.md), "Builds and folders": absolute output paths without spaces, outside the repository, and a
separate `--data` folder for every run, including snapshot/render/tour checks. Use its complete command examples.

Independent UI QA before reporting a new visible feature or flow done, before minor/major releases, and after layout
changes in any language (owner, 2026-10-15; cut 2026-10-27): follow docs/QA.md, "When a QA pass runs" and "What it
runs". One pass per feature, no re-check pass; small fixes, texts, pixel moves and findings' fixes get repro/snapshot
checks. Fix and check findings by their repros or report them open; nits go to the owner without a fix round. The
reviewer didn't make the change and judges snapshots, layout, frames and `tools/qa/` replays against DESIGN.md. The
local role file (`.claude/agents/ui-qa.md`) is optional; docs/QA.md supplies the role and later limits on DESIGN.md §8's
broader wording. Ask the owner if a layout-change/exemption boundary is unclear.

Texts and languages (owner, 2026-10-10): normal product UI words belong in `<Name>Texts.resx`, never code or XAML; use
whole sentences, named placeholders and plurals in the text. Tour/What's New Markdown and developer-only English are
existing exceptions. Follow [docs/LANGUAGES.md](docs/LANGUAGES.md): new/changed English is translated into every
`UiLanguage.Supported` language in the same commit, with `en: <the English text>` comments. An independent senior
translator reviews before the commit, again after fixes until nothing remains; tracked docs/LANGUAGES.md supplies the
role if the local `.claude/agents/senior-translator.md` is absent. German is paused until Shturmap is feature complete
(owner, 2026-12-18): in translation, new texts English only, its files left as they are; it returns only after
docs/LANGUAGES.md's full checklist. `TranslationTests` enforce the files. Run every supported language and the
pseudo-language's layout check before releases and after layout changes; use docs/LANGUAGES.md's checklist for a new
language.

Keep the tour current (owner, 2026-10-09): changes to what a chapter shows update `docs/tour.md` in the same commit;
mention changed chapters in release notes. What's New opens no tour (owner, 2026-10-27, D4 B): a new feature gets its
own line, picture and preview. Before releases, look at all seven chapters using docs/QA.md's isolated tour commands.
`TourTests` catch missing window parts; check the words yourself.

## After committing app changes

Run `.\eng\dev.ps1` (owner, 2026-10-03): "Shturmap DEV", cyan icon, developer tools and `%LOCALAPPDATA%\Shturmap-dev`
data, packed into `artifacts/dev/feed`. The installed dev app takes it at next start; the first run installs it. It
leaves the release install and player database/settings/logs alone; downloads are shared. See DESIGN.md §8, "Developer
aids". For QA-only builds follow docs/QA.md instead: dev.ps1 also publishes to the feed.

## Release checklist

Raise `<Version>` in `Directory.Build.props` yourself every release (owner, 2026-10-04): patch for fixes, wording or
small UI tweaks; minor for a new feature or visible redesign. Say which and why. Write `docs/release-notes/<version>.md`
(what Shturmap is and what's new since last release) and the version's `docs/whats-new.md` section, up to five short
lines; translate player-facing texts as above, commit and push. A minor/major release gets the owner's name: ask for it
(owner, 2026-10-09; first 0.4.0, Praetorian). Put it after the version (`## 0.4.0 · Praetorian`) and in the notes' first
line; patches keep their line's name (DESIGN.md §4, "Release names").

Before each release, complete [docs/UPDATES.md](docs/UPDATES.md), the tour/layout checks and applicable UI QA above. The
owner's go is running `.github/workflows/release.yml` (owner, 2026-10-09): `gh.exe workflow run release.yml` or the
Actions tab; `-f draft=true` leaves a draft. It audits packages, builds with `eng/release.ps1`, runs
`eng/install-test.ps1` (install, start once, uninstall), attests Setup/packages, then uses `eng/publish-release.ps1` to
publish the named private-testing pre-release with `Shturmap-Setup.exe` and its `.sha256`. The installer test refuses on
a PC with Shturmap installed or release data; `-f test_only=true` builds/tests without publishing. Never publish from
the PC: it lacks the provenance README promises from 0.4.0. Local `.\eng\release.ps1` builds `artifacts/release` (Setup,
`packages/`, `app/`), uploads nothing. Test updates with an installed build and `--update-feed <folder>`, never a
published test release. Verify downloads with `gh.exe attestation verify Shturmap-Setup.exe -R shturmap/shturmap`
(README, "Check it yourself").

Reports: publish/release scripts build in untracked `eng/sentry.dsn`; the workflow uses `SENTRY_DSN`. Tests use
`FakeSentry`. For release delivery, launch its exe by explicit path with `--send-report "<text>" <folder>`; press Send.
The dialog must say "Sent. Thank you." Only developer builds send automatically, save the window and exit. A release
cannot prove delivery unattended. Never send a real crash report for testing (DESIGN.md §8, "Reports").

## After game/data updates and website changes

After tarkov.dev/game updates and before releases, follow docs/UPDATES.md (owner, 2026-10-05): refresh data, run
`synopses`, `effort`, `bring`, `handovers`, `spawns` in both modes and tests against the fresh cache; after a game
patch, do the played-raid steps. Fix drift with made-up-id tests, update DESIGN.md and log the check in docs/UPDATES.md.
Tests read the local cache; no full quest texts or dumps. The CLI's `simulate` plays a scripted raid against a fake
game. Re-record website screenshots/hero clip only on the owner's say (owner, 2026-10-02); remind them when a release
goes up on GitHub. Then, if the sibling website checkout is available, follow its CLAUDE.md and hand-check list and run
`tools/make-media.ps1` there (`../shturmap.github.io`); it is a separate repository.
