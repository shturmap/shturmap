using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using Shturmap.App.Rules;
using Shturmap.Map;
using Shturmap.Session;
using SkiaSharp;
using SkiaSharp.Views.Windows;

namespace Shturmap.App;

// Halloween's bats (owner, 2026-10-31: "change the animation to be one with cool bats flying"; from a panel, the same day;
// docs/DESIGN.md, "Halloween", *The bats*). Two moves: in the roll call a bat carries each icon to its place and leaves as it
// lands, which the map draws itself (MapScene.BatsCarry, set here as the list is called out), and a colony bursts out of the
// big cue as RAID LOADING or QUEST COMPLETE springs open (Rules.ColonyRule). The colony draws over the band, so it has a
// canvas of its own above the cue, the map's panel's size, taking no clicks; it is there only while the bats fly and nothing
// ticks once they have gone. The drawing is the CPU's, about 1.5 ms a frame: a transparent swap chain over the window's own
// elements would be more than three seconds at a cue are worth.
public sealed partial class MainWindow
{
    /// <summary>
    /// The bats fly in this run whatever the date, also over an example: "--bats", the one way a "--snapshot" run has them, or a
    /// preview that shows them off, for the moment it starts them (WithBats). The roll call's flag and the colony take it as
    /// they start; the colony still keeps out of a raid (Rules.ColonyRule).
    /// </summary>
    public bool BatsForced { get; set; }

    // Whether the bats are on for a cue: the season, in a run of the player's own, but for the tour's and What's New's examples,
    // which stay as they are, unless a preview asks (WithBats).
    private bool BatsOn(bool example) => BatsForced || (HalloweenNow && !SnapshotMode && !example);

    // What's New's Halloween line starts its cue or its roll call with the bats on, whatever the date. They read the flag only
    // as they start, so it stands only around that start: a real cue, a raid or any other way the preview ends finds it as it
    // was, with nothing to clear and nothing that could stay forced on, and a "--bats" run stays one.
    private void WithBats(Action start)
    {
        var was = BatsForced;
        BatsForced = true;
        try
        {
            start();
        }
        finally
        {
            BatsForced = was;
        }
    }

    private BatColony? _colony;
    private SKXamlCanvas? _colonyCanvas;
    private DateTime _colonyStart;
    private DispatcherQueueTimer? _colonyFrames;
    private int _colonyPainted;
    private TimeSpan _colonyPainting;

    // As a big cue springs open (ShowCue): the colony, where the rule says so. One that is flying flies on: a second cue
    // within its three seconds starts none.
    private void ReleaseColony(ViewCue cue, bool example, bool effects)
    {
        if (_colony is not null || _stopped
            || !ColonyRule.Flies(cue.Kind == CueKind.RaidLoading, cue.Kind == CueKind.QuestComplete, _phase, BatsOn(example), effects)
            || CuePanel.Parent is not Panel { ActualWidth: > 0, ActualHeight: > 0 } panel)
            return;
        _colony = new BatColony(Environment.TickCount, (float)panel.ActualWidth, (float)panel.ActualHeight);
        _colonyCanvas = new SKXamlCanvas { IsHitTestVisible = false };
        _colonyCanvas.PaintSurface += PaintColony;
        // Right above the cue, and under whatever stands above the cue: made in code, so the window has no layer at rest.
        panel.Children.Insert(panel.Children.IndexOf(CuePanel) + 1, _colonyCanvas);
        _colonyStart = DateTime.Now;
        _colonyPainted = 0;
        _colonyPainting = TimeSpan.Zero;
        if (_colonyFrames is null)
        {
            _colonyFrames = WindowTimer(ColonyFrame);
            _colonyFrames.Interval = TimeSpan.FromMilliseconds(15);
        }
        _colonyFrames.Start();
    }

    private void ColonyFrame()
    {
        if (DateTime.Now - _colonyStart >= BatColony.Length)
            EndColony();
        else
            _colonyCanvas?.Invalidate();
    }

    private void PaintColony(object? sender, SKPaintSurfaceEventArgs e)
    {
        if (_colony is not { } colony || sender is not SKXamlCanvas { ActualWidth: > 0 } canvas)
            return;
        var painting = System.Diagnostics.Stopwatch.StartNew();
        e.Surface.Canvas.Clear(SKColors.Transparent);
        colony.Draw(e.Surface.Canvas, (DateTime.Now - _colonyStart).TotalSeconds, (float)(e.Info.Width / canvas.ActualWidth));
        _colonyPainted++;
        _colonyPainting += painting.Elapsed;
    }

    // The bats have gone, or the app is ending (StopForExit): the canvas goes with them. Collapsed first: a redraw it has still
    // queued then does nothing, where one that ran after the exit began would touch XAML that is gone (WindowTimer). Its frames
    // in the app log (developer detail), for the QA's pass.
    private void EndColony()
    {
        _colonyFrames?.Stop();
        if (_colonyCanvas is { } canvas)
        {
            canvas.PaintSurface -= PaintColony;
            canvas.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            (canvas.Parent as Panel)?.Children.Remove(canvas);
            AppLog.Debug(FormattableString.Invariant(
                $"Colony: {_colonyPainted} frames painted in {BatColony.Length.TotalSeconds:0} s, {_colonyPainting.TotalMilliseconds / Math.Max(1, _colonyPainted):0.0} ms each"));
        }
        _colonyCanvas = null;
        _colony = null;
    }
}
