using System.Globalization;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;
using Shturmap.App.Rules;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Shturmap.App.Controls;

/// <summary>
/// Halloween on the map panel (docs/DESIGN.md §4, "Halloween"): the web and spider, the tape, the graveyard and the ghost.
/// The window says when anything moves (MainWindow.HalloweenDeco, Rules.HalloweenDeco); this draws them, places them and
/// runs their moves, the spider's trips and the ghost's visits, and between raids the spider's sway, the candle's flicker
/// and the fog's drift, each a storyboard on the compositor, so nothing is drawn again on the window's thread. Between
/// raids its figures answer the pointer, one reaction at a time (owner, 2026-11-01; Rules.DecoReactions; *The reactions*):
/// only their hit shapes take the pointer, with the hand cursor, and the rest of it none.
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

    // The clicked pumpkin's flare's radius (DIP; its glow's is 20), and how far each half of its puff rolls out from it.
    private const double FlareRadius = 18, PuffOut = 92;

    // The hand stands this far below the ground line while it is in the earth (DIP: its fingertips 13 up, and a little more).
    private const double HandDown = 17;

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
    private GraveyardFit _fit = GraveyardFit.Whole;

    // The figures that answer the pointer (Rules.DecoReactions): the spider's hit circle, and each of the graveyard's with
    // its place (a tombstone or a cross on its own foot, which it wobbles on; none for the pumpkin) and its hit shape.
    private readonly Shape _spiderHit;
    private readonly List<(GraveFigure Figure, Canvas? Place, RotateTransform? Tilt, Shape Hit)> _graves = [];
    private bool _answering;
    // The one reaction running, what it answers and what puts its figure back at rest (Stop alone puts back what the
    // storyboard moved; true when it ran to its end).
    private Storyboard? _reaction;
    private DecoTouch? _reactionTouch;
    private DecoReaction? _reactionKind;
    private Action<bool>? _atRest;

    /// <summary>Whether the figures may answer now, asked again at each touch (the effects may have been turned off since the
    /// window last said so, <see cref="Answer"/>).</summary>
    public Func<bool>? MayAnswer { get; set; }

    /// <summary>A click's drop is over (or cut short): the window times the spider's next trip anew
    /// (Rules.DecoReactions.TimesTheNextTrip).</summary>
    public event Action? NextTrip;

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
        // Over a figure that answers, the hand (the owner's Q1); everywhere else the pointer is the map's.
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Hand);
        _spiderHit = Hit(Circle(DecoReactions.SpiderHit, 0), null);
        SpiderHere.Children.Add(_spiderHit);
        Figures();
    }

    private static Windows.UI.Color Alpha(string colour, byte alpha)
    {
        var c = (Windows.UI.Color)Application.Current.Resources[colour];
        return Windows.UI.Color.FromArgb(alpha, c.R, c.G, c.B);
    }

    // The tombstones and the crosses drawn from their outlines (Rules.DecoReactions.Graves), each in a place of its own that
    // turns about its foot, with its hit shape, the outline and a small margin; the pumpkin's hit circle over the graveyard.
    private void Figures()
    {
        var raised = (Brush)Application.Current.Resources["RaisedBrush"];
        var edge = (Brush)Application.Current.Resources["LineStrongBrush"];
        foreach (var figure in DecoReactions.Graves)
        {
            if (figure.Figure == DecoFigure.Pumpkin)
            {
                var circle = Hit(Circle(figure.Rounds[0], 0), figure);
                Graves.Children.Add(circle);
                _graves.Add((figure, null, null, circle));
                continue;
            }
            var tilt = new RotateTransform { CenterX = figure.FootX, CenterY = figure.FootY };
            var place = new Canvas { RenderTransform = tilt };
            place.Children.Add(new Path { Data = Drawn(Outline(figure, closed: true)), Fill = raised, IsHitTestVisible = false });
            // Every figure that answers wears the edge, so that it, and its wobble, show on the dark ground (design review of
            // 0.7.5, 2026-11-01: until then two tombstones only, as the panel drew them).
            place.Children.Add(new Path { Data = Drawn(Outline(figure, closed: false)), Stroke = edge, StrokeThickness = 0.8, IsHitTestVisible = false });
            var group = new GeometryGroup { FillRule = FillRule.Nonzero };
            foreach (var box in figure.Boxes)
                group.Children.Add(new RectangleGeometry
                {
                    Rect = new Windows.Foundation.Rect(box.Left - figure.Margin, box.Top - figure.Margin,
                        box.Right - box.Left + 2 * figure.Margin, box.Bottom - box.Top + 2 * figure.Margin),
                });
            foreach (var round in figure.Rounds)
                group.Children.Add(Circle(round, figure.Margin));
            var hit = Hit(new Path { Data = group }, figure);
            place.Children.Add(hit);
            GraveFigures.Children.Add(place);
            _graves.Add((figure, place, tilt, hit));
        }
    }

    private static Geometry Drawn(string data) => (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), data);

    private static EllipseGeometry Circle(DecoRound round, double margin) => new()
    {
        Center = new Windows.Foundation.Point(round.X, round.Y),
        RadiusX = round.Radius + margin,
        RadiusY = round.Radius + margin,
    };

    private Shape Hit(Geometry shape, GraveFigure? figure) => Hit(new Path { Data = shape }, figure);

    // A figure's hit shape: transparent, so it is hit but draws nothing; it takes the pointer only while the figures answer.
    private Shape Hit(Shape hit, GraveFigure? figure)
    {
        hit.Fill = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        hit.IsHitTestVisible = false;
        hit.PointerEntered += (_, _) => Touch(figure, DecoTouch.Hover);
        // The click is the figure's own: it doesn't also let go of held cards, as a click on the bare map does.
        hit.Tapped += (_, e) =>
        {
            e.Handled = true;
            Touch(figure, DecoTouch.Click);
        };
        return hit;
    }

    // The panel's drawing of a tombstone (straight sides, a rounded top) or a cross, around its outline's boxes. A tombstone's
    // edge is the same line without its foot.
    private static string Outline(GraveFigure figure, bool closed)
    {
        static string N(double v) => v.ToString(CultureInfo.InvariantCulture);
        var end = closed ? "Z" : "";
        if (figure.Figure == DecoFigure.Stone)
        {
            var b = figure.Boxes[0];
            var r = figure.Rounds[0].Radius;
            return $"M{N(b.Left)} {N(b.Bottom)}V{N(b.Top)}A{N(r)} {N(r)} 0 0 1 {N(b.Right)} {N(b.Top)}V{N(b.Bottom)}{end}";
        }
        var (up, arm) = (figure.Boxes[0], figure.Boxes[1]);
        return $"M{N(up.Left)} {N(up.Bottom)}V{N(arm.Bottom)}H{N(arm.Left)}V{N(arm.Top)}H{N(up.Left)}V{N(up.Top)}H{N(up.Right)}"
            + $"V{N(arm.Top)}H{N(arm.Right)}V{N(arm.Bottom)}H{N(up.Right)}V{N(up.Bottom)}{end}";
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
        // A reaction on a figure that goes stops with it.
        if (fit != _fit)
            EndReaction();
        _fit = fit;
        MoundWhole.Visibility = fit == GraveyardFit.Whole ? Visibility.Visible : Visibility.Collapsed;
        MoundPart.Visibility = fit == GraveyardFit.Part ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (figure, place, _, _) in _graves)
            if (place is not null)
                place.Visibility = DecoReactions.Stands(figure, fit) ? Visibility.Visible : Visibility.Collapsed;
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

    /// <summary>The spider lowers about 58 DIP, hangs a moment and climbs back slowly. A trip under way goes on, and so does a
    /// click's drop.</summary>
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
    /// where it is: the spider's trip and its sway, the candle and the fog. A reaction stops at once, its figure back at rest,
    /// so the still spider of a raid hangs as it always does.</summary>
    public void HoldStill()
    {
        _moving = false;
        EndReaction();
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
        // A startled spider's wider sway stands for the sway until it hands back to it.
        if (_reactionKind != DecoReaction.Startle)
            Run(ref _sway, () => Sway());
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
    // spider sway as one, lowered or not. A startled spider's sway hands back to it at one side, from where it is still
    // (from: the angle there, 5° to one side).
    private Storyboard Sway(double from = 0)
    {
        var angle = HalloweenDeco.SwayAngle;
        var period = HalloweenDeco.SwayPeriod.TotalSeconds;
        var sway = from == 0
            ? Keys(SpiderSway, "Angle",
                (0, 0, null), (period / 4, angle, EasingMode.EaseOut), (period * 3 / 4, -angle, EasingMode.EaseInOut), (period, 0, EasingMode.EaseIn))
            : Keys(SpiderSway, "Angle", (0, from, null), (period / 2, -from, EasingMode.EaseInOut), (period, from, EasingMode.EaseInOut));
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

    // ---- the reactions (owner, 2026-11-01; Rules.DecoReactions; docs/DESIGN.md "Halloween", *The reactions*) ----

    /// <summary>
    /// Whether the figures answer the pointer: between raids, with the effects on, outside a picture, with the tour closed and
    /// the desk down (Rules.DecoReactions.MayAnswer). Only then do their hit shapes take the pointer, with the hand cursor;
    /// otherwise the map under them has it, and a reaction running stops at once, its figure back at rest.
    /// </summary>
    public void Answer(bool answers)
    {
        if (!answers)
            EndReaction();
        if (answers == _answering)
            return;
        _answering = answers;
        _spiderHit.IsHitTestVisible = answers;
        foreach (var (_, _, _, hit) in _graves)
            hit.IsHitTestVisible = answers;
    }

    // The pointer came over a figure or clicked it (the spider: none of the graveyard's): its reaction starts, if the
    // figures answer and no other reaction runs, but a click's over a mouse-over's (Rules.DecoReactions.Starts). Says what
    // it did, for a developer script's step.
    private string Touch(GraveFigure? grave, DecoTouch touch)
    {
        var figure = grave?.Figure ?? DecoFigure.Spider;
        if (!_answering || MayAnswer?.Invoke() == false)
            return "nothing: the figures answer nothing now";
        if (!DecoReactions.Starts(touch, _reactionTouch))
            return $"nothing: one at a time, the {Said(_reactionKind!.Value)} still runs";
        // Made first, from where the figures stand (a flare under way, a trip down), then a mouse-over's reaction ends as a
        // click's takes over.
        var reaction = DecoReactions.Of(figure, touch);
        Action<bool>? atRest = null;
        var board = reaction switch
        {
            DecoReaction.Startle => Startle(out atRest),
            DecoReaction.Drop => DropDown(out atRest),
            DecoReaction.Wobble => Wobble(grave!),
            DecoReaction.Hand => Hand(grave!, out atRest),
            DecoReaction.Flare => Flare(),
            _ => Puff(),
        };
        EndReaction();
        board.Completed += (_, _) =>
        {
            if (ReferenceEquals(_reaction, board))
                EndReaction(ranOut: true);
        };
        _reaction = board;
        _reactionTouch = touch;
        _reactionKind = reaction;
        _atRest = atRest;
        board.Begin();
        var how = touch == DecoTouch.Hover ? "hover" : "click";
        Study.Ui("deco.react", ("figure", figure.ToString().ToLowerInvariant()), ("how", how), ("reaction", Said(reaction)));
        Shturmap.Session.AppLog.Debug($"Halloween: the {figure.ToString().ToLowerInvariant()} answers a {how}: {Said(reaction)}");
        return Said(reaction);
    }

    private static string Said(DecoReaction reaction) => reaction.ToString().ToLowerInvariant();

    // The reaction running ends: at its end, or at once, taken over by a click, held still (a raid, the desk, the effects
    // off), the tour opening or its figure gone. Its storyboard stopped puts back what it moved; the rest is its own.
    private void EndReaction(bool ranOut = false)
    {
        if (_reaction is not { } board)
            return;
        var atRest = _atRest;
        _reaction = null;
        _reactionTouch = null;
        _reactionKind = null;
        _atRest = null;
        board.Stop();
        atRest?.Invoke(ranOut);
    }

    // Startled, the spider flinches up its thread 8 DIP, legs splayed, for 0.3 s, settles, and swings wider, 8° either way
    // and quicker, first the way it was swinging, and at the end hands back to its usual sway at one side, where both are
    // still. Cut short, it hangs straight down, and sways on from there between raids.
    private Storyboard Startle(out Action<bool> atRest)
    {
        var period = HalloweenDeco.SwayPeriod.TotalSeconds;
        var usual = HalloweenDeco.SwayAngle;
        var wide = DecoReactions.WideSway;
        // The usual sway is its angle times sin(2πt/period): its way now is the sign of the cosine.
        var t = _sway is { } sway ? sway.GetCurrentTime().TotalSeconds % period : 0;
        var way = Math.Cos(2 * Math.PI * t / period) >= 0 ? 1 : -1;
        var now = SpiderSway.Angle;
        _sway?.Stop();
        _sway = null;
        var end = DecoReactions.StartleFor.TotalSeconds;
        var up = DecoReactions.FlinchFor.TotalSeconds;
        var swing = Keys(SpiderSway, "Angle", (0, now, null), (0.65, way * wide, EasingMode.EaseOut), (1.95, -way * wide, EasingMode.EaseInOut),
            (end, way * usual, EasingMode.EaseInOut));
        var flinch = Keys(SpiderFlinch, "Y", (0, 0, null), (0.08, -DecoReactions.FlinchUp, EasingMode.EaseOut), (up, -DecoReactions.FlinchUp, null),
            (up + 0.3, 0, EasingMode.EaseInOut));
        var splayX = Keys(LegsSplay, "ScaleX", (0, 1, null), (0.08, DecoReactions.LegsSplay, EasingMode.EaseOut), (up, DecoReactions.LegsSplay, null),
            (up + 0.3, 1, EasingMode.EaseInOut));
        var splayY = Keys(LegsSplay, "ScaleY", (0, 1, null), (0.08, 1.15, EasingMode.EaseOut), (up, 1.15, null), (up + 0.3, 1, EasingMode.EaseInOut));
        atRest = ranOut =>
        {
            if (!_moving)
                return;
            _sway = ranOut ? Sway(way * usual) : Sway();
            _sway.Begin();
        };
        return new Storyboard { Children = { swing, flinch, splayX, splayY } };
    }

    // Clicked, the spider drops fast to the end of its thread, 58 DIP in 0.35 s, bounces twice, hangs a moment and climbs back
    // over 2 s: the trip down in a quicker key. A trip under way is taken over from where the spider hangs; the next trip is
    // timed anew when the climb is over (NextTrip).
    private Storyboard DropDown(out Action<bool> atRest)
    {
        var from = SpiderShift.Y;
        _spider?.Stop();
        var bottom = SpiderRest + DecoReactions.DropBy;
        var keys = new List<(double Second, double Y, EasingMode? Ease)>
        {
            (0, from, null),
            (DecoReactions.DropIn.TotalSeconds, bottom, EasingMode.EaseIn),
        };
        foreach (var (up, top, down) in DecoReactions.Bounces)
        {
            keys.Add((top, bottom - up, EasingMode.EaseOut));
            keys.Add((down, bottom, EasingMode.EaseIn));
        }
        var climb = DecoReactions.ClimbFrom.TotalSeconds;
        keys.Add((climb, bottom, null));
        keys.Add((climb + DecoReactions.ClimbIn.TotalSeconds, SpiderRest, EasingMode.EaseInOut));
        var shift = Keys(SpiderShift, "Y", [.. keys]);
        // The thread stretches with it, as on a trip down.
        var thread = Keys(ThreadScale, "ScaleY", [.. keys.Select(k => (k.Second, (ThreadLength + k.Y - SpiderRest) / ThreadLength, k.Ease))]);
        var drop = new Storyboard { Children = { shift, thread } };
        _spider = drop;
        atRest = _ =>
        {
            if (ReferenceEquals(_spider, drop))
                _spider = null;
            NextTrip?.Invoke();
        };
        return drop;
    }

    // A tombstone or a cross under the pointer wobbles on its foot, 4° and back in 0.6 s, a little past and back again.
    private Storyboard Wobble(GraveFigure figure)
    {
        var tilt = _graves.First(g => g.Figure == figure).Tilt!;
        var angle = DecoReactions.WobbleAngle;
        var end = DecoReactions.WobbleFor.TotalSeconds;
        return new Storyboard
        {
            Children =
            {
                Keys(tilt, "Angle", (0, tilt.Angle, null), (0.15, angle, EasingMode.EaseOut), (0.33, -angle / 2, EasingMode.EaseInOut),
                    (0.47, angle / 4, EasingMode.EaseInOut), (end, 0, EasingMode.EaseInOut)),
            },
        };
    }

    // A clicked tombstone or cross: a bony hand rises out of the mound in front of it, waves twice and sinks back, 1.6 s in
    // all, clipped at the ground line under its foot so that it comes out of the earth.
    private Storyboard Hand(GraveFigure figure, out Action<bool> atRest)
    {
        Canvas.SetLeft(HandPlace, figure.FootX);
        Canvas.SetTop(HandPlace, figure.FootY);
        HandPlace.Visibility = Visibility.Visible;
        var end = DecoReactions.HandFor.TotalSeconds;
        const double wave = 14;
        var rise = Keys(HandMove, "TranslateY", (0, HandDown, null), (0.35, 0, EasingMode.EaseOut), (1.2, 0, null), (end, HandDown, EasingMode.EaseIn));
        var waves = Keys(HandMove, "Rotation", (0, 0, null), (0.35, 0, null), (0.5, wave, EasingMode.EaseInOut), (0.7, -wave, EasingMode.EaseInOut),
            (0.9, wave, EasingMode.EaseInOut), (1.1, -wave, EasingMode.EaseInOut), (1.2, 0, EasingMode.EaseInOut));
        atRest = _ => HandPlace.Visibility = Visibility.Collapsed;
        return new Storyboard { Children = { rise, waves } };
    }

    // The pumpkin under the pointer: its candle flares and its face brightens for 1.4 s, over the flicker, which goes on.
    private Storyboard Flare()
    {
        var flare = new Storyboard();
        foreach (var move in GravesPumpkin.Flare(FlareRadius, DecoReactions.FlareFor))
            flare.Children.Add(move);
        return flare;
    }

    // A clicked pumpkin flares, and a puff of fog, two Muted wisps, rolls out from it left and right along the mound's foot,
    // in the fog's lane, and thins away over 2.6 s.
    private Storyboard Puff()
    {
        var end = DecoReactions.PuffFor.TotalSeconds;
        var at = DecoReactions.PumpkinHit.X;
        var puff = Flare();
        foreach (var (half, move, way) in new[] { (PuffLeft, PuffLeftMove, -1), (PuffRight, PuffRightMove, 1) })
        {
            puff.Children.Add(Keys(half, "Opacity", (0, 0, null), (0.3, 1, EasingMode.EaseOut), (1, 1, null), (end, 0, EasingMode.EaseInOut)));
            puff.Children.Add(Keys(move, "TranslateX", (0, at + way * 8, null), (end, at + way * PuffOut, EasingMode.EaseOut)));
            puff.Children.Add(Keys(move, "ScaleX", (0, 0.5, null), (end, 1.8, EasingMode.EaseOut)));
        }
        return puff;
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
        EndReaction();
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

#if DEVTOOLS
    /// <summary>
    /// A developer script's "deco" step: the pointer over a figure, or a click on it, through the code the pointer's own
    /// events call: the spider, or the n-th standing tombstone, cross or pumpkin from the left. Says what it did.
    /// </summary>
    public string DevTouch(DecoFigure figure, int n, DecoTouch touch)
    {
        if (figure == DecoFigure.Spider)
            return Touch(null, touch);
        var shown = Graves.Visibility == Visibility.Visible && TapeAndGraves.Visibility == Visibility.Visible;
        var standing = _graves.Where(g => shown && g.Figure.Figure == figure && DecoReactions.Stands(g.Figure, _fit)).ToList();
        return n >= 1 && n <= standing.Count
            ? Touch(standing[n - 1].Figure, touch)
            : $"no {figure.ToString().ToLowerInvariant()} {n} stands (standing: {standing.Count})";
    }

    /// <summary>
    /// "deco hits": what the window's own hit test finds at places of the decoration, the topmost thing that takes the
    /// pointer there (the map, a figure, or something else, named): on the web, the thread, the spider, the tape, the mound,
    /// the fog, the tree, the pumpkin's glow, the pumpkin and each standing tombstone and cross. Only the figures may take it,
    /// and only while they answer.
    /// </summary>
    public string DevHits()
    {
        if (XamlRoot?.Content is not UIElement root)
            return "no window";
        var probes = new List<(string Name, UIElement Of, double X, double Y)>
        {
            ("web", WebPlace, 66, 34),
            ("thread", ThreadBelow, 0, 60),
            ("spider", SpiderHere, DecoReactions.SpiderHit.X, DecoReactions.SpiderHit.Y),
        };
        if (Tape.Visibility == Visibility.Visible && TapeAndGraves.Visibility == Visibility.Visible)
            probes.Add(("tape", Tape, 0, 0));
        if (Graves.Visibility == Visibility.Visible && TapeAndGraves.Visibility == Visibility.Visible)
        {
            probes.Add(("mound", Graves, _fit == GraveyardFit.Whole ? 300 : 420, 104));
            probes.Add(("fog", Graves, FogShift.X, 104));
            probes.Add(("tree", Graves, 625, 40));
            probes.Add(("glow", Graves, DecoReactions.PumpkinHit.X + 16, DecoReactions.PumpkinHit.Y));
            var count = new Dictionary<DecoFigure, int>();
            foreach (var (figure, _, _, _) in _graves.Where(g => DecoReactions.Stands(g.Figure, _fit)))
            {
                count[figure.Figure] = count.GetValueOrDefault(figure.Figure) + 1;
                var top = figure.Boxes.Count > 0 ? figure.Boxes.Min(b => b.Top) : figure.FootY;
                probes.Add(($"{figure.Figure.ToString().ToLowerInvariant()} {count[figure.Figure]}", Graves, figure.FootX, (top + figure.FootY) / 2));
            }
        }
        var said = new List<string>();
        foreach (var (name, of, x, y) in probes)
        {
            var at = of.TransformToVisual(root).TransformPoint(new Windows.Foundation.Point(x, y));
            var hit = VisualTreeHelper.FindElementsInHostCoordinates(at, root).FirstOrDefault();
            said.Add(FormattableString.Invariant($"{name} ({at.X:0},{at.Y:0}) → {Said(hit)}"));
        }
        return string.Join("; ", said);
    }

    // What a hit test found: a figure of this decoration, the map, or the element's kind and name.
    private string Said(UIElement? hit)
    {
        if (hit is null)
            return "nothing";
        if (ReferenceEquals(hit, _spiderHit))
            return "spider";
        foreach (var (figure, _, _, shape) in _graves)
            if (ReferenceEquals(hit, shape))
                return figure.Figure.ToString().ToLowerInvariant();
        for (DependencyObject? up = hit; up is not null; up = VisualTreeHelper.GetParent(up))
            if (up is MapView)
                return "map";
        return hit is FrameworkElement { Name.Length: > 0 } named ? $"{hit.GetType().Name} {named.Name}" : hit.GetType().Name;
    }
#endif
}
