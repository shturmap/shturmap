# QA replay: the crash of 2026-11-04 in a raid with screenshot taps

The owner's dev build 0.7.6-dev.261104184031 ended in a raid on Customs (window maximised 2576×1408 on a second monitor,
text ×1.25, PvE, Follow my position on): two taps to the area, two to near, a wheel zoom out, then an ordinary raid
screenshot, two taps (area) and 0.23 s later a third (the whole map, overriding the area's move in flight), and 3.3 s
after that code a new ordinary screenshot while the plate faded. 0.5 s later Windows ended the process: Microsoft.UI.Xaml.dll,
exception 0xc000027b (a stowed exception, fail-fast), E_UNEXPECTED, no managed exception, so the app's own crash handler
had nothing to record.

**What the dump showed** (the user-mode dump Windows kept in `%LOCALAPPDATA%\CrashDumps`, read with `dotnet-dump analyze`;
the dump stays on the PC): the window's thread was inside XAML's layout of a template (its generated
`IComponentConnector.Connect`), creating the .NET wrapper of a XAML object, and waiting in `Monitor.Enter` under
`ComWrappers`' wrapper registration (a table behind one Monitor lock shared by every thread), while another thread held
it; the extract list's reader was decoding the new raid screenshot through WinRT (`BitmapDecoder.GetSoftwareBitmapAsync`)
on a pool thread. On the window's single-threaded apartment the runtime's wait for a contended lock dispatches window
messages (COM's modal loop, `CoWaitForMultipleHandles`); the raw stack above the wait went through combase, user32's
dispatch and CoreMessagingXP into Microsoft.UI.Xaml.dll at the fault's offset and KERNELBASE's fail-fast: XAML, entered
again in the middle of its layout, ended the process. None of the taps' code was on the stack; what the taps added was a
raid screenshot read while the window laid itself out.

**The fix** (`src/Shturmap.App/Rules/WindowThreadContext.cs`, put on the window's thread in `App`'s constructor): the
thread's SynchronizationContext asks for wait notification, so the runtime hands every alertable wait of the thread, a
contended lock's included, to the context, which waits on the handles alone and dispatches nothing (as WPF's dispatcher
waits while it lays out). Posts and sends still go to WinUI's own context. `WindowThreadContextTests` hold it: a
contended lock's wait goes through the context, its wait returns what the handles did, a task's wait finishes, posts go
through.

`screenshot-taps-crash.devscript` plays the owner's sequence (made-up positions, not the owner's) and its variants, then
the dump's moment itself with `trigger contend`: the window's thread waits 0.4 s for a lock another thread holds, inside
a frame XAML draws, with work queued for the thread before the wait. The app log then says whether that work ran inside
the wait: with the runtime's own wait it does (the wait dispatches, XAML is entered again from inside its frame); through
the window's context nothing runs until the wait is over. The fail-fast itself is a race (a reader holding the runtime's
lock just as XAML lays out a template, and XAML's own message waiting) that no headless step makes happen on demand; the
replay shows the step that let it in.

## Run it

On a developer build (Debug, or the dev build) of the commit under test, from the repository's root, in PowerShell:

```powershell
.\eng\dotnet.ps1 build Shturmap.slnx
$qa = Join-Path $env:TEMP 'shturmap-qa\screenshot-taps-crash'
if (Test-Path $qa) { Remove-Item -Recurse -Force $qa }
$exe = (Get-ChildItem src\Shturmap.App\bin\Debug -Recurse -Filter Shturmap.exe | Select-Object -First 1).FullName
$script = (Resolve-Path tools\qa\screenshot-taps-crash.devscript).Path
$app = Start-Process -FilePath $exe -PassThru -ArgumentList "--dev-view --follow --verbose --data `"$qa\data`" --window 2576x1408 --dev-script `"$script`""
$app.WaitForExit(); $app.ExitCode
```

- Then without `--window` (maximised on the main monitor).
- A clean run: the exit code 0, no `ERROR` in the app log (`$qa\data\logs`), no "Application Error" event for
  Shturmap.exe in Windows' Application log since the start, and the line
  `Developer view: contend: … through the window's context (1 waits); nothing ran inside the wait`.
- Before the fix the same line said `… with the runtime's own wait; work queued for the thread ran inside the wait`.
- The script sets settings' text size to larger (×1.25), as the owner's. It has no wheel step: the owner's wheel zoom
  set near before 0.8.0; near no longer follows the hand's zoom (`TapViews`).

## The stills

- **c1-whole-held**: `map.png` the whole map, as the button shows it, the new position pinged on it, not centred; the
  app log has `area` then `whole` for the run, 0.24 s apart.
- **c2-near**: two taps from the whole map went back to near (the view before the three taps): the close-up, on the
  player. `window.png` the plate, SCREENSHOT TAPS · CLOSE-UP.
- **c3-whole-no-plate**: three taps 0.1 s apart (the third inside the area's move), a position with the plate up, then
  one with it gone: the whole map held, no plate.
- **c4-after-contend**: the app still there after the contended wait; the whole map held.
- **c5-near-again**: two taps: the close-up again.
- **c6-after-preview**: What's New's taps preview (0.8.0's first line) pointed at and left, then two taps at once: the
  area around the player (from near), the plate without the example's words; the preview's own map and plate gone.
