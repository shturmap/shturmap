using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.Map;
using Shturmap.Session;

namespace Shturmap.App;

// Screenshot taps (owner, 2026-11-04, decision page: D2 A, named "Screenshot taps"; docs/DESIGN.md §4, "Screen anatomy",
// *Screenshot taps*): the game's screenshot key pressed two or three times in quick succession in a raid moves the map's
// view (two taps: a close-up, settings' Close-up, and the area around them, back and forth; three: the whole map), and a plate in
// the one-line notices' place says which, the first few times naming the other code too. The session tells the taps
// (SessionSnapshot.TapCode); the map moves its view (MapView.ScreenshotTapped).
public sealed partial class MainWindow
{
    /// <summary>The runs of taps whose plate names the other code too: the first few (a run of three taps is one).</summary>
    public const int TapPlatesWithNote = 3;

    /// <summary>How many runs of taps had their plate with the note, kept in the app's settings.</summary>
    public const string TapPlatesSetting = "screenshotTaps.notes";

    // A code older than this when the window gets it (the window was busy) moves nothing: the view would jump late.
    private static readonly TimeSpan TapLate = TimeSpan.FromSeconds(5);

    // How long the plate stands after the last code, and its fade.
    private static readonly TimeSpan TapPlateStands = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan TapPlateFades = TimeSpan.FromMilliseconds(300);

    // The last code the window acted on, and the run whose plates carry the note (or not).
    private (int Run, int Taps)? _tapSeen;
    private (int Run, bool Note)? _tapRunNote;
    private DispatcherQueueTimer? _tapHide;
    private Storyboard? _tapFade;

    // The close-up two taps show (owner, 2026-11-04: "Near should be a fixed close up value that should be able to set in
    // the settings. But it should be really close per default"): settings' row, the closest until the player chooses.
    private bool _closeUpLoaded;

    private void LoadCloseUpOnce()
    {
        if (_closeUpLoaded)
            return;
        _closeUpLoaded = true;
        ShowCloseUp(TapCloseUp.Parse(_session.GetSetting(TapCloseUp.Setting)));
    }

    private void OnCloseUpClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string tag } || !Enum.TryParse<CloseUp>(tag, out var step) || step == Map.TapCloseUp)
            return;
        _session.SetSetting(TapCloseUp.Setting, TapCloseUp.Format(step));
        Study.Ui("settings.closeUp", ("step", TapCloseUp.Format(step)));
        ShowCloseUp(step);
    }

    // The next code takes it; a close-up on screen stays until then.
    private void ShowCloseUp(CloseUp step)
    {
        ViewModel.CloseUpStep = step.ToString();
        Map.TapCloseUp = step;
    }

    // Each snapshot, before the map's Refresh: a new code moves the view, so its quiet position neither pings nor glides
    // off where the code takes it. Out of a raid the plate goes.
    private void ApplyTaps(SessionSnapshot s)
    {
        if (!ViewModel.InRaid)
        {
            _tapSeen = null;
            // What's New's example plate stands over its own Customs, out of a raid; its preview's end takes it.
            if (TapPlate.Visibility == Visibility.Visible && !_tapExample)
                EndTapPlate();
            return;
        }
        if (s.TapCode is not { } code || _tapSeen == (code.Run, code.Taps))
            return;
        _tapSeen = (code.Run, code.Taps);
        if (Shturmap.Core.Logs.WallClock.Elapsed(code.At, DateTime.Now) > TapLate)
            return;
        if (Map.ScreenshotTapped(code.Taps, code.Run) is not { } view)
            return;
        Study.Ui("map.taps", ("taps", code.Taps), ("view", TapViews.Name(view)));
        AppLog.Info($"Screenshot taps: {code.Taps} taps, the view to {TapViews.Name(view)}");
        DropOffViewNotice();
        // Taps ask for the map: a quest's pictures over it close (docs/QUESTVIEW.md §16).
        ClosePictures("taps", focus: false);
        ShowTapPlate(code.Taps, code.Run, view);
    }

    // Every code brings the position into view (near and the area centre on it, the whole map shows all of it), so the
    // edge arrow goes, and with it the notice that pointed to it: its words would be false (UI QA pass of the screenshot
    // taps, 2026-11-04: with following off, the run's first screenshot raised it, the code moved the view onto the
    // player, and it stood its 5 s on under the plate).
    private void DropOffViewNotice()
    {
        if (!ViewModel.NoticeOpen || ViewModel.NoticeText != AppTexts.NoticePositionOffScreen)
            return;
        _noticeTimer.Stop();
        ViewModel.NoticeOpen = false;
    }

    private void ShowTapPlate(int taps, int run, TapView view)
    {
        _tapExample = false;
        SayTapPlate(taps, view, TapNoteFor(run), stands: !SnapshotMode);
    }

    // What's New's preview of the taps (MainWindow.WhatsNewPreviews): the plate as a code puts it up, with its note, standing
    // until the preview ends; the count of runs with the note in the player's settings untouched.
    private bool _tapExample;

    private void ShowTapPlateExample(int taps, TapView view)
    {
        _tapExample = true;
        SayTapPlate(taps, view, note: true, stands: false);
    }

    private void EndTapsExample()
    {
        if (!_tapExample)
            return;
        _tapExample = false;
        EndTapPlate();
    }

    // The plate's words and pips; with <paramref name="stands"/>, it fades out after TapPlateStands.
    private void SayTapPlate(int taps, TapView view, bool note, bool stands)
    {
        TapPlateName.Text = AppTexts.TapPlateName + " · ";
        TapPlateView.Text = view switch
        {
            TapView.Whole => AppTexts.TapViewWhole,
            TapView.Area => AppTexts.TapViewArea,
            _ => AppTexts.TapViewNear,
        };
        TapPlateNote.Text = !note ? "" : view switch
        {
            TapView.Whole => AppTexts.TapNoteWhole,
            TapView.Area => AppTexts.TapNoteArea,
            _ => AppTexts.TapNoteNear,
        };
        TapPlateNote.Visibility = note ? Visibility.Visible : Visibility.Collapsed;
        var lit = (Brush)Application.Current.Resources["AmberBrush"];
        var unlit = (Brush)Application.Current.Resources["LineStrongBrush"];
        var pips = TapPips.Children.OfType<Rectangle>().ToList();
        for (var i = 0; i < pips.Count; i++)
        {
            pips[i].Fill = i < taps ? lit : null;
            pips[i].Stroke = i < taps ? lit : unlit;
        }
        _tapFade?.Stop();
        _tapFade = null;
        TapPlate.Opacity = 1;
        TapPlate.Visibility = Visibility.Visible;
        _tapHide?.Stop();
        if (!stands)
            return;
        if (_tapHide is null)
        {
            _tapHide = WindowTimer(FadeTapPlateOut);
            _tapHide.IsRepeating = false;
        }
        _tapHide.Interval = TapPlateStands;
        _tapHide.Start();
    }

    // Whether this run's plates name the other code: the first few runs' do, counted in the app's settings.
    private bool TapNoteFor(int run)
    {
        if (_tapRunNote is { } known && known.Run == run)
            return known.Note;
        var shown = int.TryParse(_session.GetSetting(TapPlatesSetting), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : 0;
        var note = shown < TapPlatesWithNote;
        if (note)
            _session.SetSetting(TapPlatesSetting, (shown + 1).ToString(CultureInfo.InvariantCulture));
        _tapRunNote = (run, note);
        return note;
    }

    // Its time gone: the plate fades out, or goes at once with the animation effects off.
    private void FadeTapPlateOut()
    {
        _tapHide?.Stop();
        if (TapPlate.Visibility != Visibility.Visible)
            return;
        if (!new Windows.UI.ViewManagement.UISettings().AnimationsEnabled)
        {
            TapPlate.Visibility = Visibility.Collapsed;
            return;
        }
        var fade = new DoubleAnimation { From = TapPlate.Opacity, To = 0, Duration = TapPlateFades };
        Storyboard.SetTarget(fade, TapPlate);
        Storyboard.SetTargetProperty(fade, "Opacity");
        var story = new Storyboard { Children = { fade } };
        story.Completed += (_, _) =>
        {
            if (ReferenceEquals(story, _tapFade))
            {
                TapPlate.Visibility = Visibility.Collapsed;
                _tapFade = null;
            }
        };
        _tapFade = story;
        story.Begin();
    }

    private void EndTapPlate()
    {
        _tapHide?.Stop();
        _tapFade?.Stop();
        _tapFade = null;
        TapPlate.Visibility = Visibility.Collapsed;
    }
}
