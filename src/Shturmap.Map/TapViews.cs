namespace Shturmap.Map;

/// <summary>The views screenshot taps show: the player's own (none of the taps'), the close-up, the area around them, the whole map.</summary>
public enum TapView
{
    Own,
    Near,
    Area,
    Whole,
}

/// <summary>How close the taps' close-up is: settings' three steps (owner, 2026-11-04: "Near should be a fixed close up value
/// that should be able to set in the settings. But it should be really close per default").</summary>
public enum CloseUp
{
    Close,
    Closer,
    Closest,
}

/// <summary>
/// Which view a code of screenshot taps shows (owner, 2026-11-04, decision page: D2 A, "Screenshot taps"; docs/DESIGN.md
/// §4, "Screen anatomy", *Screenshot taps*). Two taps go back and forth between the close-up and the area around the
/// player; three show the whole map, and two taps from there go back to the view before it. The close-up is a fixed scale
/// the player chooses in settings (<see cref="CloseUp"/>, <see cref="DipsPerMetre"/>), the same every time and never the
/// zoom last set by hand (owner, 2026-11-04: "The zoomed in zoom needs to be much closer"; it had been the hand's zoom, and
/// a zoom out by hand made two taps a wide view), and at least <see cref="NearOverArea"/> times the area's; the area is
/// <see cref="AreaFactor"/> times the zoom that shows the whole map. A later tap of the same run overrides the code before
/// it: its view is worked out from where the view was before the run. Pure, for the tests; MapView moves the view.
/// </summary>
public sealed class TapViews
{
    /// <summary>
    /// The area's zoom, times the zoom that shows the whole map: about two thirds of the map around the player. From the
    /// owner's study log: 41 of 85 zoom-outs ended within twice the whole map's zoom, 7 at the whole map.
    /// </summary>
    public const double AreaFactor = 1.7;

    /// <summary>The close-up is at least this many times the area's zoom, so it is clearly closer on every map and window
    /// (on Factory's or the Labyrinth's small sheets a scale alone could come out near the area's).</summary>
    public const double NearOverArea = 2;

    /// <summary>How long the view takes to move to a code's view, eased in and out: the tour's pace (to try).</summary>
    public static readonly TimeSpan Move = TimeSpan.FromMilliseconds(600);

    /// <summary>
    /// The close-up's scale, in DIPs a metre of the game's world, for each step. Closest, the default, is 12: on Customs
    /// (0.239 map units a metre) about 50 px a map unit at the owner's display scale, past the 20 to 45 of most of the
    /// owner's own zooms in raids and short of the view's limit of 64; on the owner's 2576×1408 window about 110 m across
    /// the view's shorter side, at 900×560 about 40 m. Closer is 8, close 5: about the middle and the low end of the
    /// owner's own. A scale rather than metres across: the view's limit of 64 px a map unit would make "50 m" untrue on
    /// the large maps in a large window (Customs at 64 shows about 90 m across 1370 px, Shoreline about 135 m), and a scale
    /// shows the same buildings at the same size on every map.
    /// </summary>
    public static double DipsPerMetre(CloseUp step) => step switch
    {
        CloseUp.Close => 5,
        CloseUp.Closer => 8,
        _ => 12,
    };

    /// <summary>The close-up's zoom (px a map unit) for a map of <paramref name="unitsPerMetre"/> map units a metre, at
    /// <paramref name="pixelsPerDip"/> (the display's scale). The view's limits are the caller's.</summary>
    public static double CloseUpZoom(CloseUp step, double unitsPerMetre, double pixelsPerDip) =>
        unitsPerMetre > 0 ? DipsPerMetre(step) * pixelsPerDip / unitsPerMetre : 0;

    private int? _run;
    private TapView _beforeRun = TapView.Own;
    private TapView _beforeWhole = TapView.Near;

    /// <summary>The taps' view on screen, or <see cref="TapView.Own"/> once the player zoomed by hand.</summary>
    public TapView Shown { get; private set; } = TapView.Own;

    /// <summary>A code: <paramref name="taps"/> (2 or 3) of run <paramref name="run"/>. The view to show.</summary>
    public TapView Code(int taps, int run)
    {
        if (run != _run)
        {
            _run = run;
            _beforeRun = Shown;
        }
        var from = _beforeRun;
        if (taps >= 3)
        {
            if (from != TapView.Whole)
                _beforeWhole = from == TapView.Area ? TapView.Area : TapView.Near;
            Shown = TapView.Whole;
        }
        else
        {
            Shown = from switch
            {
                TapView.Area => TapView.Near,
                TapView.Whole => _beforeWhole,
                _ => TapView.Area,
            };
        }
        return Shown;
    }

    /// <summary>The player zoomed the map by hand: none of the taps' views is on screen (the close-up stays as settings
    /// have it).</summary>
    public void ZoomedByHand() => Shown = TapView.Own;

    /// <summary>The whole map was shown by the player (0, the button): two taps go back to the view before it.</summary>
    public void Fitted()
    {
        if (Shown != TapView.Whole)
            _beforeWhole = Shown == TapView.Area ? TapView.Area : TapView.Near;
        Shown = TapView.Whole;
    }

    /// <summary>Another map is shown, fitted: none of the taps' views is on screen.</summary>
    public void NewMap() => Shown = TapView.Own;

    /// <summary>The zoom of <paramref name="view"/> on a map whose whole map shows at <paramref name="whole"/>, the
    /// close-up's own zoom there being <paramref name="closeUp"/> (<see cref="CloseUpZoom"/>).</summary>
    public static double Zoom(TapView view, double whole, double closeUp) => view switch
    {
        TapView.Whole => whole,
        TapView.Area => whole * AreaFactor,
        _ => Math.Max(closeUp, whole * AreaFactor * NearOverArea),
    };

    /// <summary>The view's name in the study log.</summary>
    public static string Name(TapView view) => view switch
    {
        TapView.Near => "near",
        TapView.Area => "area",
        TapView.Whole => "whole",
        _ => "own",
    };
}

/// <summary>Settings' close-up of the screenshot taps (<see cref="CloseUp"/>), kept in shturmap.db, written only when the
/// player chooses one, so a changed default reaches every install that never chose.</summary>
public static class TapCloseUp
{
    public const string Setting = "screenshotTaps.closeUp";

    /// <summary>Where the player never chose: the closest (owner, 2026-11-04: "really close per default").</summary>
    public const CloseUp Default = CloseUp.Closest;

    public static CloseUp Parse(string? value) => value switch
    {
        "close" => CloseUp.Close,
        "closer" => CloseUp.Closer,
        "closest" => CloseUp.Closest,
        _ => Default,
    };

    public static string Format(CloseUp step) => step switch
    {
        CloseUp.Close => "close",
        CloseUp.Closer => "closer",
        _ => "closest",
    };
}
