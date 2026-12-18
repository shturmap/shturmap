using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Shturmap.App.Controls;
using Shturmap.App.Rules;
using Shturmap.Core.Raid;

namespace Shturmap.App;

// Halloween's decoration (owner, 2026-10-31: "cute little deco that is not too annoying", from a panel: all five;
// docs/DESIGN.md §4, "Halloween"): the Ш-o'-lantern in the status bar and as the window's icon, and on the map panel the web
// and spider, the tape, the graveyard and the ghost (Controls.MapDeco). All of it comes and goes with HalloweenNow, looked
// at once a minute and at each state change, so a window left open past 2 November goes plain by itself. Outside the
// season that look at the date is all there is: no element is made and nothing else runs. Between raids its figures answer
// the pointer (owner, 2026-11-01; Rules.DecoReactions): the window says when they may (DecoAnswers), the decoration does
// the rest.
public sealed partial class MainWindow
{
    // The lantern's room in the status bar: its width, a little air, and the bar's 16 DIP to the first light.
    private const double LanternWidth = 26, LanternAir = 6;
    private const double LanternRoom = LanternWidth + LanternAir + StatusSpacing;

    private static readonly Windows.UI.ViewManagement.UISettings DecoSettings = new();
    private static readonly string PumpkinIcon = Path.Combine(AppContext.BaseDirectory, "Assets", "Shturmap-halloween.ico");

    private readonly Random _decoDice = new();
    private DispatcherQueueTimer? _decoLook;
    private DispatcherQueueTimer? _spiderLook;
    private MapDeco? _mapDeco;
    private Lantern? _lantern;
    private DateTime _spiderDue;
    private DateTime _ghostDue;
    private DateTime _lastRaid;

    /// <summary>"--ghost-out": the dressed-up window's ghost stands looked out, for a snapshot.</summary>
    public bool GhostOutOnStart { get; set; }

    private void InstallHalloweenDeco()
    {
        _decoLook = WindowTimer(LookAtHalloween);
        _decoLook.Interval = TimeSpan.FromMinutes(1);
        _decoLook.Start();
        // The desk takes the map panel's place, and its items with it; the controls they keep clear of may change.
        StashDesk.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => LookAtHalloween());
        QuestPanel.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, (_, _) => LookAtHalloween());
        Map.SizeChanged += (_, _) => PlaceHalloweenDeco();
        MapFoot.SizeChanged += (_, _) => PlaceHalloweenDeco();
        MapControls.SizeChanged += (_, _) => PlaceHalloweenDeco();
        Map.ReadoutChanged += () =>
        {
            if (!_stopped)
                _mapDeco?.KeepOff(Map.Readout);
        };
    }

    private void StopHalloweenDeco()
    {
        _decoLook?.Stop();
        _spiderLook?.Stop();
        _mapDeco?.Stop();
    }

    // Asked at each state change and once a minute: dressed up or plain, and what moves now. From the first state on:
    // until then the raid's phase isn't known, and "--halloween" not yet read as the window's first bindings set the desk.
    private void LookAtHalloween()
    {
        if (_stopped || _snapshot is null)
            return;
        if (!HalloweenNow)
        {
            Undress();
            return;
        }
        if (_mapDeco is null)
            Dress();
        var deco = _mapDeco!;
        deco.Visibility = ViewModel.DeskUp || ViewModel.QuestsUp ? Visibility.Collapsed : Visibility.Visible;
        deco.BetweenRaids(HalloweenDeco.StandOnTheMap(_phase));
        PlaceHalloweenDeco();
        deco.Answer(DecoAnswers());

        var now = DateTime.Now;
        if (_phase != RaidPhase.Menu)
            _lastRaid = now;
        var mayMove = HalloweenDeco.MayMove(_phase, DecoSettings.AnimationsEnabled, SnapshotMode || DemoMode);
        if (GhostOutOnStart)
            deco.GhostStandsOut();
        else if (!mayMove)
            deco.GhostGone();
        // Under the desk it is hidden: it holds still there too, so that nothing goes on being drawn unseen.
        if (!mayMove || ViewModel.DeskUp || ViewModel.QuestsUp)
        {
            deco.HoldStill();
            return;
        }
        deco.MoveOn();
        if (TourOpen)
            return;
        if (now >= _spiderDue)
        {
            deco.Lower();
            _spiderDue = now + HalloweenDeco.SpiderAfter(_decoDice.NextDouble());
        }
        if (now >= _ghostDue && HalloweenDeco.GhostComes(mayMove, now - _lastRaid))
        {
            deco.Peek();
            _ghostDue = now + HalloweenDeco.GhostAfter(_decoDice.NextDouble());
        }
        // The next trip comes when it is due, 45 s to 2 minutes on, not at the next minute's look.
        _spiderLook ??= WindowTimer(LookAtHalloween);
        _spiderLook.IsRepeating = false;
        _spiderLook.Interval = TimeSpan.FromSeconds(Math.Max(1, (_spiderDue - now).TotalSeconds));
        _spiderLook.Start();
    }

    // Whether the figures answer the pointer now (owner, 2026-11-01; Rules.DecoReactions.MayAnswer): between raids, with the
    // effects on, outside a picture, the tour closed and the desk down. The effects are asked anew at each touch.
    private bool DecoAnswers() =>
        DecoReactions.MayAnswer(_phase, DecoSettings.AnimationsEnabled, SnapshotMode || DemoMode, TourOpen, ViewModel.DeskUp || ViewModel.QuestsUp);

    // The tour opened or closed: with it open the figures hold still and take no pointer (the owner's Q2), and a reaction
    // running stops at once.
    private void AnswerHalloweenPointer() => _mapDeco?.Answer(DecoAnswers());

    // A click's drop is over: the spider's next trip down is timed anew from here, so it never goes down again just after it
    // came back up (Rules.DecoReactions.TimesTheNextTrip).
    private void TimeNextSpiderTrip()
    {
        var now = DateTime.Now;
        _spiderDue = now + HalloweenDeco.SpiderAfter(_decoDice.NextDouble());
        if (_spiderLook is not { } look || _stopped)
            return;
        look.Stop();
        look.Interval = _spiderDue - now;
        look.Start();
    }

    // Right above the map, under the desk and everything else that lies over it (the glance's plate, the cue, the notes,
    // the tour's dim, the flyouts).
    private void Dress()
    {
        var now = DateTime.Now;
        _spiderDue = now + HalloweenDeco.SpiderAfter(_decoDice.NextDouble());
        _ghostDue = now + HalloweenDeco.GhostAfter(_decoDice.NextDouble());
        _lastRaid = now - HalloweenDeco.GhostAfterRaid;
        _mapDeco = new MapDeco { MayAnswer = DecoAnswers };
        _mapDeco.NextTrip += TimeNextSpiderTrip;
        MapPanel.Children.Insert(MapPanel.Children.IndexOf(Map) + 1, _mapDeco);
        _mapDeco.KeepOff(Map.Readout);
        // The status bar says whether it has the room (FitStatusBar, FitLantern).
        _lantern = new Lantern { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, LanternAir, 0), Visibility = Visibility.Collapsed };
        StatusRight.Children.Insert(0, _lantern);
        FitStatusBar();
        // The release's icon only: the dev build's cyan one tells it from the release all year.
        AppWindow.SetIcon(App.IsDevBuild ? App.IconPath : PumpkinIcon);
    }

    private void Undress()
    {
        if (_mapDeco is null)
            return;
        // The decoration first: a click's drop it ends asks for the next trip, which the timer's stop then takes back.
        _mapDeco.Stop();
        _spiderLook?.Stop();
        MapPanel.Children.Remove(_mapDeco);
        _mapDeco = null;
        StatusRight.Children.Remove(_lantern);
        _lantern = null;
        AppWindow.SetIcon(App.IconPath);
    }

    // What the map's own controls leave: each item of the decoration keeps clear of them (MapDeco.Place).
    private void PlaceHalloweenDeco()
    {
        if (_mapDeco is not { ActualWidth: > 0 } deco || _stopped)
            return;
        Windows.Foundation.Rect Of(FrameworkElement control) =>
            control.TransformToVisual(deco).TransformBounds(new Windows.Foundation.Rect(0, 0, control.ActualWidth, control.ActualHeight));
        var credit = MapFoot.Children.OfType<FrameworkElement>().Where(c => c.Visibility == Visibility.Visible && c.ActualWidth >= 1)
            .Select(c => Of(c).Right).DefaultIfEmpty(0).Max();
        deco.Place(Of(MapControls).Top, credit, Of(FollowButton).Left, GridStrips.Bottom);
    }

    // A snapshot's window.png shows the map's panel empty, to be filled with map.png, and the decoration over that empty
    // panel: it goes apart too, with its transparency, as the tour does (tour.png), to lay over map.png.
    private async Task SaveDecoSnapshotAsync(string folder)
    {
        if (_mapDeco is { Visibility: Visibility.Visible } deco)
            await RenderToPngAsync(deco, Path.Combine(folder, "deco.png"));
    }

    // The lantern's room while it stands, for what the rest of the bar needs (FitStatusBar).
    private double LanternTaken => _lantern is { Visibility: Visibility.Visible } ? LanternRoom : 0;

    private void FitLantern(double needed)
    {
        if (_lantern is null)
            return;
        var shows = StatusBarFit.Lantern(_lantern.Visibility == Visibility.Visible, StatusBar.ActualWidth, needed, LanternRoom);
        _lantern.Visibility = shows ? Visibility.Visible : Visibility.Collapsed;
    }
}
