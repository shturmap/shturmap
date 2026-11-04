namespace Shturmap.Session;

/// <summary>
/// Where a screenshot stands in a run of quick ones (<see cref="ScreenshotTaps"/>): <paramref name="Taps"/> the screenshots
/// of the run so far, this one included (1, an ordinary screenshot), <paramref name="Run"/> the run's number, and
/// <paramref name="RunStarted"/> the first one's file time.
/// </summary>
public sealed record ScreenshotTap(int Taps, int Run, DateTime RunStarted)
{
    /// <summary>Two or three taps: a code the map answers (taps past the third change nothing more).</summary>
    public bool IsCode => Taps is 2 or ScreenshotTaps.Most;
}

/// <summary>
/// A code of screenshot taps in a raid, for the window (<see cref="SessionSnapshot.TapCode"/>): two taps or three, the
/// run's number (a later tap of the same run overrides the code before), and the tap's file time.
/// </summary>
public sealed record ScreenshotTapCode(int Taps, int Run, DateTime At);

/// <summary>
/// Screenshot taps (owner, 2026-11-04, decision page: D2 A, named "Screenshot taps"; docs/DESIGN.md §4, "Screen anatomy",
/// *Screenshot taps*): the player's screenshot key pressed again within <see cref="Window"/> of the press before, measured
/// by the files' creation times (when the game wrote them), not by when the app saw them. The first screenshot of a run
/// is an ordinary one; the second and third are a code each, the map's view answering at once (two taps: the player's
/// own zoom and an area of the map, back and forth; three: the whole map). Not thread-safe: the watcher's events feed it
/// one at a time (GameSession).
/// </summary>
public sealed class ScreenshotTaps
{
    /// <summary>
    /// How soon after the screenshot before a screenshot counts as a tap of the same run. The owner's check in the game
    /// (2026-11-04): two quick presses write two screenshots, three write three, their files' creation times 0.195 s apart
    /// for a double and 0.175 s and 0.180 s for a triple; slower single presses came 1.5 s and 2.0 s apart. So quick taps
    /// land about 0.2 s apart, and 0.7 s is over three times that and still takes a relaxed tap. Of the 704 gaps between
    /// raid screenshots in the owner's study log (79 raids) 1 was under 1 s, so an accidental code is rarer than one in 79
    /// raids.
    /// </summary>
    public static readonly TimeSpan Window = TimeSpan.FromSeconds(0.7);

    /// <summary>The taps of the longest code: three, the whole map.</summary>
    public const int Most = 3;

    private DateTime? _last;
    private int _taps;
    private int _run;
    private DateTime _started;

    /// <summary>A screenshot written at <paramref name="at"/> (its file's creation time): where it stands in its run.</summary>
    public ScreenshotTap Tap(DateTime at)
    {
        // A file time a little before the last one's (two files seen out of order) is as near as one after it.
        if (_last is { } last && (at - last).Duration() <= Window)
        {
            _taps++;
        }
        else
        {
            _taps = 1;
            _run++;
            _started = at;
        }
        _last = _last is { } l && l > at ? l : at;
        return new ScreenshotTap(_taps, _run, _started);
    }
}
