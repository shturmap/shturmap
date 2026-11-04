namespace Shturmap.Map;

/// <summary>The views screenshot taps show: the player's own (none of the taps'), near, the area around them, the whole map.</summary>
public enum TapView
{
    Own,
    Near,
    Area,
    Whole,
}

/// <summary>
/// Which view a code of screenshot taps shows (owner, 2026-11-04, decision page: D2 A, "Screenshot taps"; docs/DESIGN.md
/// §4, "Screen anatomy", *Screenshot taps*). Two taps go back and forth between near and the area around the player; three
/// show the whole map, and two taps from there go back to the view before it. Near is the zoom the player last set by hand
/// on the map, remembered for each map (with none yet, <see cref="NearOfArea"/> times the area's); the area is
/// <see cref="AreaFactor"/> times the zoom that shows the whole map. A later tap of the same run overrides the code
/// before it: its view is worked out from where the view was before the run. Pure, for the tests; MapView moves the view.
/// </summary>
public sealed class TapViews
{
    /// <summary>
    /// The area's zoom, times the zoom that shows the whole map: about two thirds of the map around the player. From the
    /// owner's study log: 41 of 85 zoom-outs ended within twice the whole map's zoom, 7 at the whole map.
    /// </summary>
    public const double AreaFactor = 1.7;

    /// <summary>Near before the player set a zoom by hand on the map: three times the area's (a guess, from the panel).</summary>
    public const double NearOfArea = 3;

    /// <summary>How long the view takes to move to a code's view, eased in and out: the tour's pace (to try).</summary>
    public static readonly TimeSpan Move = TimeSpan.FromMilliseconds(600);

    private readonly Dictionary<string, double> _near = new(StringComparer.Ordinal);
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

    /// <summary>The player zoomed the map of <paramref name="map"/> by hand to <paramref name="zoom"/>: near from now on.</summary>
    public void ZoomedByHand(string map, double zoom)
    {
        _near[map] = zoom;
        Shown = TapView.Own;
    }

    /// <summary>The whole map was shown by the player (0, the button): two taps go back to the view before it.</summary>
    public void Fitted()
    {
        if (Shown != TapView.Whole)
            _beforeWhole = Shown == TapView.Area ? TapView.Area : TapView.Near;
        Shown = TapView.Whole;
    }

    /// <summary>Another map is shown, fitted: none of the taps' views is on screen.</summary>
    public void NewMap() => Shown = TapView.Own;

    /// <summary>The zoom of <paramref name="view"/> on <paramref name="map"/>, whose whole map shows at <paramref name="whole"/>.</summary>
    public double Zoom(TapView view, string map, double whole) => view switch
    {
        TapView.Whole => whole,
        TapView.Area => whole * AreaFactor,
        _ => _near.TryGetValue(map, out var near) ? near : whole * AreaFactor * NearOfArea,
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
