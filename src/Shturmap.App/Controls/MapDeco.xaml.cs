using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Shturmap.App.Rules;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Shturmap.App.Controls;

/// <summary>
/// Halloween on the map panel (docs/DESIGN.md §4, "Halloween"): the web and spider, the tape, the graveyard and the ghost.
/// The window says when anything moves (MainWindow.HalloweenDeco, Rules.HalloweenDeco); this draws them, places them and
/// runs their moves, the spider's trips and the ghost's visits, and between raids the spider's sway, the candle's flicker
/// and the fog's drift, each a storyboard on the compositor, so nothing is drawn again on the window's thread.
/// </summary>
public sealed partial class MapDeco : UserControl
{
    // The web from the panel's drawing, around the corner at 0,0: radius 168, 7 gaps between its spokes and 6 sagging rings.
    private const string Web =
        "M0 0L118 -1.5M0 0L137.3 29.3M0 0L132.6 68.3M0 0L121.2 98.3M0 0L104.3 129.4M0 0L68.6 137.1M0 0L31.7 129M0 0L3.8 115.7" +
        "M17.2 -0.2Q16.1 1.6 20 4.3M20 4.3Q17.1 6.1 19.3 10M19.3 10Q16 10.5 17.7 14.3M17.7 14.3Q14.3 14.3 15.2 18.9M15.2 18.9Q10.8 16.9 10 20M10 20Q6.2 16.8 4.6 18.8M4.6 18.8Q2.1 15.4 0.5 16.9" +
        "M35.5 -0.4Q33.2 3.3 41.3 8.8M41.3 8.8Q35.3 12.6 39.9 20.5M39.9 20.5Q33 21.6 36.4 29.6M36.4 29.6Q29.4 29.5 31.4 38.9M31.4 38.9Q22.3 34.8 20.6 41.2M20.6 41.2Q12.8 34.7 9.5 38.8M9.5 38.8Q4.4 31.8 1.1 34.8" +
        "M52.6 -0.7Q49.3 4.9 61.2 13M61.2 13Q52.3 18.7 59.1 30.5M59.1 30.5Q49 32 54 43.9M54 43.9Q43.6 43.8 46.5 57.7M46.5 57.7Q33.1 51.5 30.6 61.1M30.6 61.1Q18.9 51.5 14.1 57.5M14.1 57.5Q6.5 47.2 1.7 51.6" +
        "M71.9 -0.9Q67.4 6.7 83.7 17.8M83.7 17.8Q71.5 25.5 80.8 41.6M80.8 41.6Q67 43.8 73.9 59.9M73.9 59.9Q59.6 59.8 63.6 78.9M63.6 78.9Q45.3 70.5 41.8 83.6M41.8 83.6Q25.9 70.4 19.3 78.6M19.3 78.6Q8.9 64.5 2.3 70.5" +
        "M87.9 -1.1Q82.4 8.2 102.3 21.8M102.3 21.8Q87.4 31.2 98.8 50.9M98.8 50.9Q81.9 53.5 90.3 73.3M90.3 73.3Q72.9 73.1 77.7 96.4M77.7 96.4Q55.3 86.1 51.1 102.1M51.1 102.1Q31.6 86 23.6 96.1M23.6 96.1Q10.9 78.9 2.8 86.2" +
        "M107.1 -1.3Q100.3 9.9 124.6 26.6M124.6 26.6Q106.4 38 120.4 62M120.4 62Q99.7 65.2 110 89.3M110 89.3Q88.8 89.1 94.6 117.5M94.6 117.5Q67.4 104.9 62.3 124.4M62.3 124.4Q38.6 104.8 28.8 117.1M28.8 117.1Q13.2 96.1 3.4 105";

    // The spider: 58 DIP down from where it hangs and slowly back, over its thread of 88 DIP.
    private const double SpiderRest = 94, SpiderDown = 58, ThreadLength = 88;

    // The ghost's middle behind the rail's edge and looked out.
    private const double GhostIn = -26, GhostOut = 20;

    // The thread's place along the top edge (SpiderAnchor in the XAML).
    private const double ThreadAt = 108;

    // The fog's clip starts this far down the graveyard (110 high), well under the lowest tombstone's top at 75; and where
    // along its lane the wisp stands while nothing moves (a snapshot, the effects off).
    private const double FogTop = 88, FogRest = 0.45;

    // The web four times over, each copy clipped to one side of the grid's readout, so that together they draw it around
    // the plate: a UIElement's clip is one rectangle (KeepOff). Without a readout the first alone draws all of it.
    private readonly Path[] _web = new Path[4];

    private Storyboard? _spider;
    private Storyboard? _ghost;
    // What moves on and on between raids (owner, 2026-11-01): the spider's sway, the candle's flicker, the fog's drift.
    private Storyboard? _sway;
    private Storyboard? _flicker;
    private Storyboard? _fog;
    private bool _moving;
    private (double From, double To)? _lane;
    private (double, double, double, double, double) _placed;

    public MapDeco()
    {
        // Asked to move before it stands in the window: it starts as it comes in (MoveOn).
        Loaded += (_, _) =>
        {
            if (_moving)
                MoveOn();
        };
        InitializeComponent();
        var ink = new SolidColorBrush(Alpha("InkColor", 0x4D));
        for (var part = 0; part < _web.Length; part++)
        {
            _web[part] = new Path
            {
                Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), Web),
                Stroke = ink,
                StrokeThickness = 0.8,
                Visibility = part == 0 ? Visibility.Visible : Visibility.Collapsed,
            };
            WebPlace.Children.Add(_web[part]);
        }
        GravesPumpkin.Set(0.72, 20);
        SaidAgain.OnLanguage(TapeWords, SayTape);
    }

    private static Windows.UI.Color Alpha(string colour, byte alpha)
    {
        var c = (Windows.UI.Color)Application.Current.Resources[colour];
        return Windows.UI.Color.FromArgb(alpha, c.R, c.G, c.B);
    }

    // The words over and over along the tape, longer than it is: the middle of the three at its middle.
    private void SayTape() =>
        TapeWords.Text = string.Join("  ✕  ", Enumerable.Repeat(ViewTexts.HalloweenTape, 3));

    private void OnTapeWordsSized(object sender, SizeChangedEventArgs e) =>
        Canvas.SetLeft(TapeBox, -e.NewSize.Width / 2);

    private void OnRoomSized(object sender, SizeChangedEventArgs e)
    {
        RoomClip.Rect = new Windows.Foundation.Rect(0, 0, e.NewSize.Width, e.NewSize.Height);
        GhostShift.Y = HalloweenDeco.GhostAt(e.NewSize.Height);
    }

    /// <summary>Where the map's own controls leave room (DIP in this panel).</summary>
    /// <param name="controlsTop">The top of the buttons and the floor list at the right.</param>
    /// <param name="creditRight">The right end of the wiki link and the credit at the lower left.</param>
    /// <param name="buttonsLeft">The left edge of the buttons at the lower right.</param>
    /// <param name="foot">How far up the graveyard stands, for the grid's strip of letters at the foot.</param>
    public void Place(double controlsTop, double creditRight, double buttonsLeft, double foot)
    {
        var placed = (controlsTop, creditRight, buttonsLeft, foot, ActualWidth);
        if (placed == _placed)
            return;
        _placed = placed;
        if (HalloweenDeco.TapeInset(controlsTop, ActualWidth) is { } inset)
        {
            Tape.Margin = new Thickness(0, inset, inset, 0);
            Tape.Visibility = Visibility.Visible;
        }
        else
            Tape.Visibility = Visibility.Collapsed;
        // Clear of the credit and of the buttons by a gap each; the panel's drawing ended 94 DIP before the panel's edge.
        const double gap = 16;
        var right = Math.Max(94, ActualWidth - buttonsLeft + gap);
        var fit = HalloweenDeco.Graveyard(ActualWidth - right - creditRight - gap);
        Graves.Visibility = fit == GraveyardFit.None ? Visibility.Collapsed : Visibility.Visible;
        Graves.Margin = new Thickness(0, 0, right, foot);
        GravesLeft.Visibility = fit == GraveyardFit.Whole ? Visibility.Visible : Visibility.Collapsed;
        MoundPart.Visibility = fit == GraveyardFit.Part ? Visibility.Visible : Visibility.Collapsed;
        // The fog's lane goes with what stands: a drift under way starts again along the new one.
        var lane = HalloweenDeco.FogLane(fit);
        if (lane == _lane)
            return;
        _lane = lane;
        _fog?.Stop();
        _fog = null;
        if (lane is { } l)
        {
            FogClip.Rect = new Windows.Foundation.Rect(l.From, FogTop, l.To - l.From, Graves.Height - FogTop);
            FogShift.X = l.From + FogRest * (l.To - l.From);
        }
        KeepGravesMoving();
    }

    /// <summary>The tape and the graveyard stand on the map or are gone, at once (Rules.HalloweenDeco.StandOnTheMap).</summary>
    public void BetweenRaids(bool between) =>
        TapeAndGraves.Visibility = between ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// The map draws the grid's readout ("YOU C8-7") at its top left, under this layer, where the player reads it from a
    /// metre away: the web's lines and the spider's thread stop at it, as if they ran behind the plate.
    /// </summary>
    /// <param name="plate">Where it stands in this panel (DIP), null while there is none.</param>
    public void KeepOff(Windows.Foundation.Rect? plate)
    {
        if (plate is not { } p)
        {
            _web[0].Clip = null;
            for (var part = 1; part < _web.Length; part++)
                _web[part].Visibility = Visibility.Collapsed;
            ThreadAbove.Visibility = Visibility.Collapsed;
            ThreadBelow.Clip = null;
            return;
        }
        const double far = 400;
        Windows.Foundation.Rect[] sides =
        [
            new(-far, -far, far + p.Left, 2 * far), // left of it
            new(p.Left, -far, p.Width, far + p.Top), // above it
            new(p.Left, p.Bottom, p.Width, far), // below it
            new(p.Right, -far, far, 2 * far), // right of it
        ];
        for (var part = 0; part < _web.Length; part++)
        {
            _web[part].Clip = new RectangleGeometry { Rect = sides[part] };
            _web[part].Visibility = Visibility.Visible;
        }
        var behind = ThreadAt >= p.Left && ThreadAt <= p.Right;
        ThreadAbove.Y2 = p.Top;
        ThreadAbove.Visibility = behind ? Visibility.Visible : Visibility.Collapsed;
        ThreadBelow.Clip = behind ? new RectangleGeometry { Rect = new Windows.Foundation.Rect(-2, p.Bottom, 4, far) } : null;
    }

    /// <summary>The spider lowers about 58 DIP, hangs a moment and climbs back slowly. A trip under way goes on.</summary>
    public void Lower()
    {
        if (_spider is not null)
            return;
        var shift = Frames(SpiderShift, "Y", (0, SpiderRest), (4, SpiderRest + SpiderDown), (7, SpiderRest + SpiderDown), (15, SpiderRest));
        var stretched = (ThreadLength + SpiderDown) / ThreadLength;
        var thread = Frames(ThreadScale, "ScaleY", (0, 1), (4, stretched), (7, stretched), (15, 1));
        var trip = new Storyboard { Children = { shift, thread } };
        trip.Completed += (_, _) =>
        {
            if (ReferenceEquals(_spider, trip))
                _spider = null;
        };
        _spider = trip;
        trip.Begin();
    }

    /// <summary>In a raid or while one loads, under the desk, with the effects off and in a picture, everything holds still
    /// where it is: the spider's trip and its sway, the candle and the fog.</summary>
    public void HoldStill()
    {
        _moving = false;
        _spider?.Pause();
        _sway?.Pause();
        KeepGravesMoving();
    }

    /// <summary>Between raids a trip held goes on, the spider sways on its thread, and while the graveyard stands its candle
    /// flickers and its fog drifts, each from where it held still.</summary>
    public void MoveOn()
    {
        _moving = true;
        if (!IsLoaded)
            return;
        _spider?.Resume();
        Run(ref _sway, Sway);
        KeepGravesMoving();
    }

    // The candle and the fog move while everything may and the graveyard stands, and hold still where they are otherwise.
    private void KeepGravesMoving()
    {
        if (_moving && IsLoaded && _lane is { } lane)
        {
            Run(ref _flicker, GravesPumpkin.Flicker);
            Run(ref _fog, () => Drift(lane));
        }
        else
        {
            _flicker?.Pause();
            _fog?.Pause();
        }
    }

    private static void Run(ref Storyboard? board, Func<Storyboard> make)
    {
        if (board is null)
        {
            board = make();
            board.Begin();
        }
        else
            board.Resume();
    }

    // The spider sways as a pendulum about the thread's anchor on the top edge, about 5° to either side once in 5 s, round
    // after round: out to one side, across to the other and back, fastest as it passes straight down. The thread and the
    // spider sway as one, lowered or not.
    private Storyboard Sway()
    {
        var angle = HalloweenDeco.SwayAngle;
        var period = HalloweenDeco.SwayPeriod.TotalSeconds;
        var sway = Keys(SpiderSway, "Angle",
            (0, 0, null), (period / 4, angle, EasingMode.EaseOut), (period * 3 / 4, -angle, EasingMode.EaseInOut), (period, 0, EasingMode.EaseIn));
        return new Storyboard { Children = { sway }, RepeatBehavior = RepeatBehavior.Forever };
    }

    // The fog drifts along its lane at an even pace in 25 s, fading in as it comes onto it and out as it leaves, and starts
    // again from the lane's start unseen.
    private Storyboard Drift((double From, double To) lane)
    {
        var pass = HalloweenDeco.FogPass.TotalSeconds;
        var fade = HalloweenDeco.FogFade(lane.To - lane.From) * pass;
        var along = Keys(FogShift, "X", (0, lane.From, null), (pass, lane.To, null));
        var shows = Keys(Wisp, "Opacity", (0, 0, null), (fade, 1, EasingMode.EaseInOut), (pass - fade, 1, null), (pass, 0, EasingMode.EaseInOut));
        return new Storyboard { Children = { along, shows }, RepeatBehavior = RepeatBehavior.Forever };
    }

    /// <summary>The ghost looks out from behind the rail's edge, stays about 2 s and goes back.</summary>
    public void Peek()
    {
        if (_ghost is not null)
            return;
        Ghost.Visibility = Visibility.Visible;
        var visit = new Storyboard { Children = { Frames(GhostShift, "X", (0, GhostIn), (0.8, GhostOut), (2.8, GhostOut), (3.6, GhostIn)) } };
        visit.Completed += (_, _) =>
        {
            if (ReferenceEquals(_ghost, visit))
                GhostGone();
        };
        _ghost = visit;
        visit.Begin();
    }

    /// <summary>The ghost gone at once, without motion: a raid is loading.</summary>
    public void GhostGone()
    {
        _ghost?.Stop();
        _ghost = null;
        GhostShift.X = GhostIn;
        Ghost.Visibility = Visibility.Collapsed;
    }

    /// <summary>A developer's picture of the ghost looked out ("--ghost-out"): it stands there, without motion.</summary>
    public void GhostStandsOut()
    {
        GhostShift.X = GhostOut;
        Ghost.Visibility = Visibility.Visible;
    }

    /// <summary>The window is ending or the season is over: nothing runs any more.</summary>
    public void Stop()
    {
        _moving = false;
        foreach (var board in new[] { _spider, _sway, _flicker, _fog })
            board?.Stop();
        _spider = _sway = _flicker = _fog = null;
        GhostGone();
    }

    // Eased in and out, as the app's other moves over a distance are ("Design system", *Motion*).
    private static DoubleAnimationUsingKeyFrames Frames(DependencyObject target, string property, params (double Second, double Value)[] frames)
    {
        var animation = new DoubleAnimationUsingKeyFrames();
        foreach (var (second, value) in frames)
            animation.KeyFrames.Add(new EasingDoubleKeyFrame
            {
                KeyTime = TimeSpan.FromSeconds(second),
                Value = value,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
            });
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        return animation;
    }

    // Each key reached along a sine's ease (a pendulum's swing, a fade), or at an even pace without one (the fog's drift).
    private static DoubleAnimationUsingKeyFrames Keys(DependencyObject target, string property, params (double Second, double Value, EasingMode? Ease)[] keys)
    {
        var animation = new DoubleAnimationUsingKeyFrames();
        foreach (var (second, value, ease) in keys)
            animation.KeyFrames.Add(ease is { } mode
                ? new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromSeconds(second), Value = value, EasingFunction = new SineEase { EasingMode = mode } }
                : new LinearDoubleKeyFrame { KeyTime = TimeSpan.FromSeconds(second), Value = value });
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        return animation;
    }
}
