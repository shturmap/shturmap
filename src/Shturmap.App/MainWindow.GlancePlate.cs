using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Media.Animation;
using Shturmap.App.Rules;
using Shturmap.Core.Desk;
using Shturmap.Core.Raid;
using Shturmap.Session;

namespace Shturmap.App;

// The in-raid glance's plate (owner, 2026-10-19, three choices, and from its panel Variant 1 with the looted container's or
// body's layout mirrored; docs/DESIGN.md §4, "Screen anatomy", *The in-raid glance*): a raid screenshot of an inventory
// screen read (SessionSnapshot.Glance, a new reading each time) puts the plate up at the top of the map's column, under the
// notes, in the desk's language (Controls.GlancePlate, Rules.GlancePlateRules). It stands 6 s from its arrival and fades
// out over 0.4 s (at once with the animation effects off); a newer reading replaces it at once and its clock starts again.
// It never covers the rail (it stands in the map's column) nor a cue: while a cue is up (QUEST COMPLETE, the extract list's
// roll call, any other) a reading waits for it to go, and a cue that comes ends the plate, as any cue ends another. Nothing
// on it takes a click. It draws from the snapshot alone and keeps nothing: the raid's end takes it.
// While the screenshot is still read (owner, 2026-12-22; SessionSnapshot.GlanceUnderway) the plate stands there already with
// one line, READING YOUR SCREENSHOT, in the place of a plate still up from the screenshot before: the reading replaces it,
// or it goes at once when the reading ends without one. The waiting for a cue is the same.
public sealed partial class MainWindow
{
    // The last reading the window took (on the plate, or waiting for a cue to go); the one waiting.
    private RaidGlance? _glanceTaken;
    private RaidGlance? _glanceWaiting;
    private DispatcherQueueTimer? _glanceHide;
    private DispatcherQueueTimer? _glanceWait;
    private Storyboard? _glanceFade;

    // The screenshot being read that the window took last, and whether its line waits for a cue to go.
    private GlanceUnderway? _glanceUnderway;
    private bool _glanceUnderwayWaits;
    private GlanceUnderway? _glanceExampleUnderway;

    // A developer run's made-up reading (GlanceExample), in the snapshot's place while the raid lasts, and its counter.
    private RaidGlance? _glanceExample;
    private int _glanceExampleReadings;

    /// <summary>"--glance &lt;n&gt;" (a fake game's runs: tools\fake-raid.ps1 -Glance): the made-up glance's reading n
    /// (<see cref="GlanceExample"/>) once a raid is on and the data is there, as a raid screenshot's reading brings it.</summary>
    public int? GlanceOnStart
    {
        get => _glanceOnStart;
        set
        {
            _glanceOnStart = value;
            _glanceRun |= value is not null;
        }
    }

    private int? _glanceOnStart;

    // A run started with "--glance": its picture is the plate's.
    private bool _glanceRun;

    /// <summary>A snapshot run keeps its last cue up for its picture, but not one whose picture is the glance's plate
    /// ("--glance"): there the cues go in their time, as live, and the reading, waiting for them as a live one does, comes
    /// after them (UI QA pass of 2026-10-19, F6: the plate and the roll call stood together in a still, a state the player
    /// never sees).</summary>
    private bool KeepsCues => SnapshotMode && !_glanceRun;

    private bool GlanceUp => RaidGlancePlate.Visibility == Visibility.Visible;

    // A cue holds the map's middle (or QUEST COMPLETE waits to show): a reading waits for it to go, in a snapshot run too.
    private bool GlanceWaits => CuePanel.Visibility == Visibility.Visible || _completedWaiting.Count > 0;

    private void InstallGlance()
    {
        // A new room, or notes that come or go at the map's top: the plate laid out anew where it stands.
        Map.SizeChanged += (_, _) => RefitGlance();
        MapNotes.SizeChanged += (_, _) => RefitGlance();
        // Where it stands, the map knows: the player's reference at its top left isn't drawn under it.
        RaidGlancePlate.SizeChanged += (_, _) => PlateOverMap();
        RaidGlancePlate.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => PlateOverMap());
        // And so for the notes at the map's top, each as it shows, goes or changes its size, after the layout pass.
        Map.SizeChanged += (_, _) => PlateOverMapSoon();
        MapNotes.SizeChanged += (_, _) => PlateOverMapSoon();
        foreach (var note in MapNotes.Children.OfType<FrameworkElement>())
        {
            note.SizeChanged += (_, _) => PlateOverMapSoon();
            note.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => PlateOverMapSoon());
        }
    }

    private void PlateOverMapSoon() => DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, PlateOverMap);

    // The plates over the map, for the map's drawing: at the smallest window the glance's plate lies over the player's
    // reference at the map's top left for its 6 s, and the cut reference ("YOU C") read as broken, so the map leaves it out
    // under the plate while the marker's tag says it (UI QA pass of the squad grid, 2026-10-26, F5); the same under the
    // notes at the map's top, a preview's label among them (the re-check, R6: the tour's chapter 5 at 900×560 stood
    // "PREVIEW · THE TOUR · CUSTOMS" over "YOU F6-1"), whose room a replay's tags keep off too (R7). Looked at again as a
    // plate shows, goes, changes its size or is placed anew.
    private void PlateOverMap()
    {
        var over = new List<Windows.Foundation.Rect>();
        if (!_stopped)
        {
            Windows.Foundation.Rect Of(FrameworkElement plate) =>
                plate.TransformToVisual(Map).TransformBounds(new Windows.Foundation.Rect(0, 0, plate.ActualWidth, plate.ActualHeight));
            bool Shows(FrameworkElement plate) => plate.Visibility == Visibility.Visible && plate.ActualWidth >= 1 && plate.ActualHeight >= 1;
            if (GlanceUp && Shows(RaidGlancePlate))
                over.Add(Of(RaidGlancePlate));
            if (Shows(MapNotes))
                over.AddRange(MapNotes.Children.OfType<FrameworkElement>().Where(Shows).Select(Of));
        }
        if (!over.SequenceEqual(Map.PlateOver))
            Map.PlateOver = over;
    }

    // Each snapshot: a new reading in a raid puts the plate up, or waits for a cue; out of a raid it goes. A screenshot being
    // read says so there until then.
    private void UpdateGlance(SessionSnapshot s)
    {
        if (!ViewModel.InRaid)
        {
            _glanceExample = null;
            _glanceExampleUnderway = null;
        }
        var glance = ViewModel.InRaid ? _glanceExample ?? s.Glance : null;
        var underway = ViewModel.InRaid ? _glanceExampleUnderway ?? s.GlanceUnderway : null;
        if (glance is null && (_glanceTaken is not null || GlanceUp && !RaidGlancePlate.Reading))
        {
            EndGlance("raid");
            _glanceTaken = null;
        }
        var arrived = glance is not null && !ReferenceEquals(glance, _glanceTaken);
        if (arrived)
            TakeGlance(glance!);
        UpdateGlanceUnderway(underway, arrived);
    }

    // The screenshot being read: a new one puts its line up (unless a reading arrived with it, which says more), or waits for
    // a cue; none, and the line goes at once.
    private void UpdateGlanceUnderway(GlanceUnderway? underway, bool arrived)
    {
        if (underway is null)
        {
            _glanceUnderway = null;
            _glanceUnderwayWaits = false;
            if (GlanceUp && RaidGlancePlate.Reading)
            {
                EndGlancePlate();
                Study.Ui("glance.reading.end");
            }
            return;
        }
        if (underway.Run == _glanceUnderway?.Run)
            return;
        _glanceUnderway = underway;
        _glanceUnderwayWaits = false;
        if (arrived)
            return;
        if (GlanceWaits)
        {
            _glanceUnderwayWaits = true;
            WaitForGlanceRoom();
            return;
        }
        ShowGlanceUnderway(underway);
    }

    // The plate with its one line, at once and still (the glance's own motion call); announced once to a screen reader.
    private void ShowGlanceUnderway(GlanceUnderway underway)
    {
        _glanceUnderwayWaits = false;
        _glanceHide?.Stop();
        _glanceFade?.Stop();
        _glanceFade = null;
        PlaceGlanceUnderway();
        RaidGlancePlate.Opacity = 1;
        RaidGlancePlate.Visibility = Visibility.Visible;
        (FrameworkElementAutomationPeer.FromElement(RaidGlancePlate) ?? FrameworkElementAutomationPeer.CreatePeerForElement(RaidGlancePlate))
            ?.RaiseNotificationEvent(AutomationNotificationKind.Other, AutomationNotificationProcessing.MostRecent, AppTexts.NoticeReadingScreenshot, "glance-reading");
        Study.Ui("glance.reading");
        AppLog.Info("In-raid glance: says the screenshot is being read" + SinceSeen(underway.Seen));
        HideGlanceAfter(GlancePlateRules.ReadingAtMost);
    }

    private static string SinceSeen(long seen) =>
        seen == 0 ? "" : $" ({System.Diagnostics.Stopwatch.GetElapsedTime(seen).TotalMilliseconds:0} ms after the screenshot was seen)";

    // A snapshot run keeps the plate for its picture.
    private void HideGlanceAfter(TimeSpan time)
    {
        _glanceHide?.Stop();
        if (SnapshotMode)
            return;
        if (_glanceHide is null)
        {
            _glanceHide = WindowTimer(FadeGlanceOut);
            _glanceHide.IsRepeating = false;
        }
        _glanceHide.Interval = time;
        _glanceHide.Start();
    }

    private void TakeGlance(RaidGlance glance)
    {
        _glanceTaken = glance;
        if (GlanceWaits)
        {
            _glanceWaiting = glance;
            EndGlancePlate();
            WaitForGlanceRoom();
            Study.Ui("glance.wait", ("reading", glance.Reading));
            return;
        }
        ShowGlance(glance);
    }

    // The cue gone, the reading waiting shows, or that a screenshot is still being read; it is checked every quarter of a second.
    private void WaitForGlanceRoom()
    {
        if (_glanceWait is null)
        {
            _glanceWait = WindowTimer(() =>
            {
                if (_glanceWaiting is null && !_glanceUnderwayWaits || !ViewModel.InRaid)
                {
                    _glanceWait?.Stop();
                    _glanceWaiting = null;
                    _glanceUnderwayWaits = false;
                    return;
                }
                if (GlanceWaits)
                    return;
                _glanceWait?.Stop();
                if (_glanceWaiting is { } waiting)
                    ShowGlance(waiting);
                else if (_glanceUnderway is { } underway)
                    ShowGlanceUnderway(underway);
            });
            _glanceWait.Interval = TimeSpan.FromSeconds(0.25);
            _glanceWait.IsRepeating = true;
        }
        if (!_glanceWait.IsRunning)
            _glanceWait.Start();
    }

    private void ShowGlance(RaidGlance glance)
    {
        _glanceWaiting = null;
        _glanceUnderwayWaits = false;
        _glanceWait?.Stop();
        _glanceFade?.Stop();
        _glanceFade = null;
        PlaceGlance(glance);
        RaidGlancePlate.Opacity = 1;
        RaidGlancePlate.Visibility = Visibility.Visible;
        var laid = RaidGlancePlate.Arrangement;
        Study.Ui("glance.show", ("reading", glance.Reading), ("loot", glance.Loot is not null), ("cell", laid?.Cell ?? 0), ("short", laid?.CutShortCount ?? 0),
            ("cut", laid?.Cut.Count ?? 0));
        var room = RaidGlancePlate.Room;
        AppLog.Info($"In-raid glance: reading {glance.Reading}, {(glance.Loot is not null ? "a LOOT pane" : "no LOOT pane")}" +
                    (laid is null ? "" : $", room {room.Width:0}x{room.Height:0} DIP: {laid.Shown.Count} regions at {laid.Cell:0} DIP, {laid.CutShortCount} cut short, " +
                                         $"{laid.Cut.Count} in the ALSO line") + SinceSeen(glance.Seen));
        HideGlanceAfter(GlancePlateRules.Stands);
    }

    private void PlaceGlanceUnderway()
    {
        RaidGlancePlate.Margin = new Thickness(GlancePlateRules.Margin, GlanceTop(), GlancePlateRules.Margin, 0);
        RaidGlancePlate.ShowReading(Math.Max(200, Map.ActualWidth - 2 * GlancePlateRules.Margin));
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, PlateOverMap);
    }

    // The plate in its room: the map column's width less its margins, about half its height, under the notes at its top.
    private void PlaceGlance(RaidGlance glance)
    {
        var width = Math.Max(200, Map.ActualWidth - 2 * GlancePlateRules.Margin);
        var height = Math.Max(120, Map.ActualHeight * GlancePlateRules.HeightShare);
        RaidGlancePlate.Margin = new Thickness(GlancePlateRules.Margin, GlanceTop(), GlancePlateRules.Margin, 0);
        RaidGlancePlate.Show(glance, width, height);
        // Placed anew at the same size (the notes went): where it stands, after the layout pass.
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, PlateOverMap);
    }

    // DIPs from the map's top: under the notes there and 8 more, or the notes' own margin while they show nothing.
    private double GlanceTop() =>
        MapNotes.ActualHeight >= 1 && Shown(MapNotes) ? MapNotes.Margin.Top + MapNotes.ActualHeight + GlancePlateRules.UnderNotes : GlancePlateRules.Margin + GridStrips.Top;

    // The map's size or the notes changed while the plate stands: laid out anew, after the layout pass that brought it.
    private void RefitGlance()
    {
        if (_stopped || !GlanceUp)
            return;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_stopped || !GlanceUp)
                return;
            if (RaidGlancePlate.Glance is { } glance)
                PlaceGlance(glance);
            else if (RaidGlancePlate.Reading)
                PlaceGlanceUnderway();
        });
    }

    // 6 s gone: the plate fades out over 0.4 s, or goes at once with the animation effects off; the line of a reading that
    // never ended goes at once.
    private void FadeGlanceOut()
    {
        _glanceHide?.Stop();
        if (!GlanceUp)
            return;
        if (RaidGlancePlate.Reading || !new Windows.UI.ViewManagement.UISettings().AnimationsEnabled)
        {
            RaidGlancePlate.Visibility = Visibility.Collapsed;
            return;
        }
        var fade = new DoubleAnimation { From = RaidGlancePlate.Opacity, To = 0, Duration = GlancePlateRules.FadesOut };
        Storyboard.SetTarget(fade, RaidGlancePlate);
        Storyboard.SetTargetProperty(fade, "Opacity");
        var story = new Storyboard { Children = { fade } };
        story.Completed += (_, _) =>
        {
            if (ReferenceEquals(story, _glanceFade))
            {
                RaidGlancePlate.Visibility = Visibility.Collapsed;
                _glanceFade = null;
            }
        };
        _glanceFade = story;
        story.Begin();
    }

    // The plate goes at once (a reading that waits, a cue, the raid's end).
    private void EndGlancePlate()
    {
        _glanceHide?.Stop();
        _glanceFade?.Stop();
        _glanceFade = null;
        RaidGlancePlate.Visibility = Visibility.Collapsed;
    }

    /// <summary>A cue takes the screen: the plate on it goes, as any cue ends another; a reading waiting keeps waiting.</summary>
    private void GlanceGivesWay()
    {
        if (!GlanceUp)
            return;
        EndGlancePlate();
        Study.Ui("glance.end", ("how", "cue"));
    }

    // The raid is over (or the app ends): the plate goes, and a reading waiting with it.
    private void EndGlance(string how)
    {
        var was = GlanceUp || _glanceWaiting is not null;
        _glanceWaiting = null;
        _glanceUnderwayWaits = false;
        _glanceWait?.Stop();
        EndGlancePlate();
        if (was)
            Study.Ui("glance.end", ("how", how));
    }

    // ---- the made-up glance ----

    // "--glance <n>": the made-up reading once a raid is on and the data is there.
    private void ShowGlanceExampleOnStart(SessionSnapshot s)
    {
        if (GlanceOnStart is not { } reading || s.Data is null || s.Raid.Phase != RaidPhase.InRaid)
            return;
        GlanceOnStart = null;
        ShowGlanceExample(reading, s);
    }

    /// <summary>The made-up glance's reading n as a raid screenshot's reading brings it (<see cref="GlanceExample"/>).</summary>
    private void ShowGlanceExample(int reading, SessionSnapshot s)
    {
        reading = Math.Clamp(reading, 1, GlanceExample.Readings);
        var data = s.Data;
        _glanceExampleUnderway = null;
        _glanceExample = GlanceExample.Glance(reading, ++_glanceExampleReadings,
            data is null ? null : id => data.TraderName(id) is { Length: > 0 } name ? name : id, DateTimeOffset.Now);
        AppLog.Info($"Example glance: reading {reading} of {GlanceExample.Readings}");
        UpdateGlance(s);
    }

    /// <summary>A made-up screenshot being read for the glance, held until a made-up reading comes, or (false) ended without
    /// one (the developer script's "glance reading" and "glance nothing").</summary>
    private void HoldGlanceUnderway(bool reading, SessionSnapshot s)
    {
        _glanceExampleUnderway = reading ? new GlanceUnderway(--_glanceExampleRuns, 0) : null;
        UpdateGlance(s);
    }

    // Made-up runs count down from -1, so none is a screenshot's.
    private int _glanceExampleRuns;
}
