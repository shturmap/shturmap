using Shturmap.Core;
using Shturmap.Core.Maps;

namespace Shturmap.Map;

public enum MarkerKind
{
    Objective,
    ObjectiveDone,
    PossibleLocation,
    ExtractPmc,
    ExtractScav,
    ExtractShared,
    Transit,

    /// <summary>AI Scav spawns, at the centroid of a group of a zone's points: small and quiet, no label.</summary>
    ScavSpawn,

    /// <summary>A boss's spawns, at the centroid of a group of a zone's points: red, labelled with the boss and its chances.</summary>
    BossSpawn,

    /// <summary>Sniper Scav spawns, at the centroid of a group of a zone's points: a hollow hexagon.</summary>
    SniperSpawn,

    /// <summary>A locked door or car trunk (tarkov.dev's locks): a padlock, labelled with its key's short name.</summary>
    Lock,

    /// <summary>A switch the game knows (power, alarms, elevator buttons, trap switches): a power symbol with its name.</summary>
    Switch,

    /// <summary>A hazard tarkov.dev outlines as such (Labyrinth's traps): a hatched outline, drawn as a zone.</summary>
    Hazard,
}

/// <summary>An extract ringing out as a list just read reached it: its turn, and whether it rang as lit (on the list) or as
/// "??:??:??".</summary>
public readonly record struct ExitRing(DateTime At, bool Listed);

/// <summary>
/// One row of the roll call's band, which the window hands the map so the row's icon can fly to its extract's place
/// (<see cref="MapScene.CallOutExits"/>).
/// </summary>
/// <param name="MarkerId">The extract's marker id.</param>
/// <param name="FromX">Where the icon lifts off: the centre of the row's triangle, in the map panel's pixels, the space
/// <see cref="MapRenderer.Render"/> draws in and <see cref="SymbolTrace.At"/> reports (physical pixels from the panel's top
/// left: a point in the map view's DIPs times its RasterizationScale). The centre is <see cref="MapRenderer"/>'s triangle
/// centre: a tenth of the triangle's height below the middle of its box.</param>
/// <param name="FromY">See <paramref name="FromX"/>.</param>
/// <param name="Turn">Its row's place in the roll call: 0, 1, 2 …, nearest the player first
/// (<see cref="MapScene.ExitsToCall"/>).</param>
public readonly record struct ExitCall(string MarkerId, float FromX, float FromY, int Turn);

/// <summary>An extract's flight from its row in the roll call's band to its place (<see cref="MapScene.CallOutExits"/>).</summary>
/// <param name="FromX">Where it lifts off, in the map panel's pixels (<see cref="ExitCall.FromX"/>).</param>
/// <param name="LiftOff">When its icon leaves its row; it lands <see cref="MapScene.FlightLength"/> later, and its ring
/// starts there (<see cref="Landing"/>).</param>
/// <param name="Turn">Its place in the flights' order: the call's own, or after the last for one a later list added.</param>
/// <param name="Listed">Whether it flies to be lit (on the list) or to carry its "?" ("??:??:??").</param>
public readonly record struct ExitFlight(string MarkerId, float FromX, float FromY, DateTime LiftOff, int Turn, bool Listed)
{
    /// <summary>When it lands on its place, and its ring starts (<see cref="MapScene.ExitsRinging"/>).</summary>
    public DateTime Landing => LiftOff + MapScene.FlightLength;
}

/// <summary>A point of interest drawn at a fixed screen size.</summary>
/// <param name="Group">Markers of one quest share a group, so selecting a quest highlights all its points.</param>
/// <param name="Objective">For quest markers, what the objective asks; drawn as a glyph inside the marker.</param>
/// <param name="Optional">A quest marker of an objective tarkov.dev marks optional: the quest can be finished without it.</param>
public sealed record MapMarker(string Id, MarkerKind Kind, WorldPoint Position, string Label, string? Group = null,
    Shturmap.Core.Quests.ObjectiveKind? Objective = null, bool Optional = false)
{
    /// <summary>
    /// A boss zone's label at rest, where it differs from <see cref="Label"/>, the label it has while lit (owner,
    /// 2026-10-17, from a panel of four: "A", stepped back until it matters): the boss's likeliest zone says its name
    /// and chance ("Killa 75%"), its other zones nothing (""). Null: the label is the same at rest.
    /// </summary>
    public string? RestLabel { get; init; }

    /// <summary>
    /// An extract a switch gates (owner, 2026-10-17; <see cref="Shturmap.Data.TarkovDev.SwitchExits"/>): the markers of
    /// what leaving there takes, in the order of use ("switch:&lt;id&gt;", "lock:&lt;id&gt;"), those the data places. It
    /// carries a switch badge at its lower left, and pointing at it lights them in its colour, named for it, with the
    /// guide line to the first. Null for an extract no switch gates and every other marker; empty for one whose steps
    /// the data places nowhere.
    /// </summary>
    public IReadOnlyList<string>? SwitchSteps { get; init; }
}

/// <summary>An area drawn as an outline, e.g. a quest zone or an extract's footprint.</summary>
public sealed record MapZone(string Id, MarkerKind Kind, IReadOnlyList<WorldPoint> Outline, string? Group = null);

public sealed record PlayerFix(WorldPoint Position, double? YawDegrees, DateTime At)
{
    /// <summary>
    /// A screenshot tap's position (the second or a later screenshot of a quick run; docs/DESIGN.md §4, "Screen anatomy",
    /// *Screenshot taps*): it moves the marker silently, without a ping, and the view goes where the taps' code takes it.
    /// </summary>
    public bool Quiet { get; init; }
}

/// <summary>Everything the renderer draws for one map.</summary>
public sealed class MapScene
{
    /// <param name="artwork">Null for a map without SVG artwork.</param>
    /// <param name="tiles">tarkov.dev's tile render for a map without SVG artwork (The Lab, Labyrinth, Icebreaker), or
    /// null. With neither, or while the tiles can't be had, the renderer draws a schematic sheet.</param>
    public MapScene(MapDefinition definition, MapArtwork? artwork, MapTiles? tiles = null)
    {
        Definition = definition;
        Artwork = artwork;
        Tiles = artwork is null ? tiles : null;
        Projection = MapProjection.For(definition);
        if (artwork is not null)
            Placement = Projection.PlaceSvg(artwork.ViewBox.Left, artwork.ViewBox.Top, artwork.ViewBox.Width, artwork.ViewBox.Height);
    }

    public MapDefinition Definition { get; }

    public MapArtwork? Artwork { get; }

    /// <summary>The map's tile render, for maps tarkov.dev publishes only as tiles; null otherwise.</summary>
    public MapTiles? Tiles { get; }

    /// <summary>
    /// Whether the map is drawn as the grid sheet now: no SVG artwork, and no tile render (or none to be had). On a sheet
    /// the container dots show, and landmarks at any zoom; over artwork or tiles they would be clutter.
    /// </summary>
    public bool IsSheet => Artwork is null && Tiles is not { Status: not TileStatus.Unavailable };

    public MapProjection Projection { get; }

    /// <summary>Where the artwork sits in map units; default when there is no artwork.</summary>
    public SvgPlacement Placement { get; }

    /// <summary>
    /// Counts the changes to what a frame's layout is made from (markers, zones, the player, the picks, the focus, the
    /// floor, labels on or off), so that the renderer can keep the last layout while it stands
    /// (<see cref="MapRenderer.LayoutOf"/>). Every setter that feeds the layout counts; a new one must too.
    /// </summary>
    internal int LayoutVersion { get; private set; }

    /// <summary>The last frame's layout with what it was made from (<see cref="MapRenderer.LayoutOf"/>).</summary>
    internal (MapRenderer.LayoutKey Key, MapRenderer.MapLayout Layout)? LastLayout { get; set; }

    /// <summary>The last repel's input and how far it set each symbol off its place (<see cref="MapRenderer.Repel"/>):
    /// panning moves every place alike, so the same symbols at the same zoom are set off alike; and while the view
    /// moves, the next repel goes on from it, so nothing jumps from one frame to the next.</summary>
    internal MapRenderer.RepelPlacement? LastRepel { get; set; }

    /// <summary>How the last repel's placement came about, for the layout that asked for it (<see cref="MapRenderer.MapLayout.Repel"/>).</summary>
    internal MapRenderer.RepelRun LastRepelRun { get; set; }

    /// <summary>Where the scale bar stood in the last layout, for which view: while the view only moves it keeps that
    /// place (<see cref="MapRenderer.ScaleBar.Held"/>).</summary>
    internal MapRenderer.ScaleBarPlacement? LastScaleBar { get; set; }

    /// <summary>The scale bar as the last frame drew it (<see cref="MapRenderer.Render"/>; null before one): where it
    /// stood, and whether it held its place while the view moved, so the window draws one more frame for it to settle
    /// in once the view is still (MapView), and the frames tool records where it stood.</summary>
    public MapRenderer.ScaleBar? ScaleBarShown => LastLayout?.Layout.Scale;

    /// <summary>The squad grid as the last frame drew it (null before one, or without the grid): its lines, words and the
    /// player's readout, for the tests and the developer tools that measure it.</summary>
    public MapRenderer.GridLayout? GridShown => LastLayout?.Layout.Grid;

    /// <summary>Where the last frame drew the grid's readout at the map's top left, pixels, YOU's line and the pointer's on
    /// their one plate (null before a frame, without one, or without the grid), for what the window lays over the map.</summary>
    public SkiaSharp.SKRect? ReadoutShown { get; internal set; }

    /// <summary>How the last frame placed the symbols set apart on leaders (null before one): afresh, going on from the
    /// frame before while the view only moved, or as the frame before (its layout or its repel's placement held); the
    /// frames tool records it.</summary>
    public MapRenderer.RepelRun? RepelShown { get; internal set; }

    /// <summary>The floor shown above the base layer, or null for the base layer only.</summary>
    public MapLayer? Floor
    {
        get => _floor;
        set
        {
            _floor = value;
            LayoutVersion++;
        }
    }

    private MapLayer? _floor;

    /// <summary>The map's floors with artwork of their own, top first (the base layer as null); empty without floors.</summary>
    public IReadOnlyList<MapLayer?> FloorStack => _floorStack ??= FloorResolver.Stack(Definition);

    private IReadOnlyList<MapLayer?>? _floorStack;

    public PlayerFix? Player
    {
        get => _player;
        set
        {
            _player = value;
            LayoutVersion++;
        }
    }

    private PlayerFix? _player;

    /// <summary>
    /// Whether the squad grid is drawn (owner, 2026-10-26, from a panel of five: E; settings' "Grid on the map", on unless
    /// unticked; docs/DESIGN.md §4, "Map drawing", *The grid*): its lines, the strips of letters and numbers at the view's
    /// edges, a reference in each square, and the player's reference beside the marker and at the map's top left. The
    /// window sets it on every scene it shows (MapView); off in one nobody set it on (a test, a legend's swatch).
    /// </summary>
    public bool ShowGrid
    {
        get => _showGrid;
        set
        {
            if (_showGrid == value)
                return;
            _showGrid = value;
            LayoutVersion++;
        }
    }

    private bool _showGrid;

    /// <summary>The map's squad grid, its A1 the app's own (<see cref="SquadGrid.For"/>).</summary>
    public SquadGrid Grid => _grid ??= SquadGrid.For(Definition);

    private SquadGrid? _grid;

    /// <summary>
    /// Where the window's plates and labels lie over the map for a while (pixels; the in-raid glance's plate for its 6 s, the
    /// notes at the map's top: a notice, the crash question, a preview's or a look's label), none while none does: the
    /// player's reference at the map's top left isn't drawn where one lies over it, its room still kept, and the marker's
    /// tag says it (UI QA pass of the squad grid, 2026-10-26, F5: the plate left "YOU C" showing; the re-check, R6: the
    /// tour's PREVIEW label stood over "YOU F6-1"); a replay's tags keep off them (R7). Only drawn differently, never laid
    /// out anew.
    /// </summary>
    public IReadOnlyList<SkiaSharp.SKRect> PlateOver { get; set; } = [];

    /// <summary>
    /// Where the pointer is over the map (pixels; the map view sets it as the pointer moves, null once it leaves): with the
    /// grid on, the square and the ninth under it are lit, the strips' letter and number drawn stronger, and the readout
    /// at the map's top left says its reference (owner, 2026-10-26: "When you are with the mouse over the map highlight the
    /// current square and sub-square and show the currently mouse-overed position somewhere where it makes sense";
    /// <see cref="MapRenderer.GridPointer"/>). Only drawn differently, never laid out anew: a move of the pointer places
    /// nothing.
    /// </summary>
    public SkiaSharp.SKPoint? Pointer { get; set; }

    /// <summary>What the last frame drew for the pointer (<see cref="MapRenderer.Render"/>; null for nothing): the map view
    /// draws a frame for a move of the pointer only where that changes it (<see cref="MapRenderer.PointerMoved"/>).</summary>
    public (GridReference Reference, bool LineShown)? PointerShown { get; internal set; }

    /// <summary>
    /// Where the window's own controls stand over the map (pixels; the window gives them while the grid shows, none
    /// otherwise): the WIKI MAP link with the credit, the buttons with the floor list. No label, name or plate is placed
    /// under them and a square's reference is left out there, as under the strips (UI QA pass of the squad grid,
    /// 2026-10-26, F2: inside the strips the credit ran over "Transit to Interchange" and the link stood over "A9"). Laid
    /// out anew when they move.
    /// </summary>
    public IReadOnlyList<SkiaSharp.SKRect> ControlsOver
    {
        get => _controlsOver;
        set
        {
            if (_controlsOver.SequenceEqual(value))
                return;
            _controlsOver = value;
            LayoutVersion++;
        }
    }

    private IReadOnlyList<SkiaSharp.SKRect> _controlsOver = [];

    /// <summary>Earlier fixes in this raid, oldest first.</summary>
    public IReadOnlyList<WorldPoint> Trail { get; set; } = [];

    /// <summary>
    /// The raid replay on this map while it plays (owner, 2026-10-07; <see cref="RaidReplay"/>): the map recedes, and the
    /// pen is drawn up to <see cref="ReplayMinute"/>. Null otherwise.
    /// </summary>
    public RaidReplay? Replay { get; set; }

    /// <summary>The raid's minute the replay's playhead is at: positions up to it are drawn, and the pen grows toward the next.</summary>
    public double ReplayMinute { get; set; }

    /// <summary>The replay has played to its end: every position, and the last one's LAST SEEN tag.</summary>
    public bool ReplayDone { get; set; }

    /// <summary>DIPs at the view's foot the replay's band covers: the minute tags stay above it.</summary>
    public float ReplayFoot { get; set; }

    /// <summary>How strongly the replay is drawn, 0 to 1: it fades in as its band comes up and out at its end.</summary>
    public float ReplayOpacity { get; set; } = 1;

    /// <summary>
    /// The places of quests the log just reported completed, which ring out in gold with a check and go (owner,
    /// 2026-10-07: "For completed quests, also make a nice animation"), each with when it began. Not with animation
    /// effects off.
    /// </summary>
    public IReadOnlyList<(MapMarker Marker, DateTime Since)> Leaving { get; set; } = [];

    /// <summary>How long a completed quest's places take to ring out and go.</summary>
    public static readonly TimeSpan LeaveLength = TimeSpan.FromSeconds(1.6);

    /// <summary>Whether a completed quest's places are ringing out now.</summary>
    public bool LeavingNow => Pulse && Leaving.Any(l => DateTime.Now - l.Since < LeaveLength);

    public IReadOnlyList<MapMarker> Markers
    {
        get => _markers;
        set
        {
            _markers = value;
            _focusShown = null;
            _heldShown = null;
            _exitsOfSteps = null;
            LayoutVersion++;
        }
    }

    private IReadOnlyList<MapMarker> _markers = [];

    /// <summary>The gated extracts each switch or lock is a step of (<see cref="MapMarker.SwitchSteps"/>), by the step's
    /// marker id: pointing at the extract lights the step in its colour and names it for it.</summary>
    internal IReadOnlyDictionary<string, IReadOnlyList<MapMarker>> ExitsOfSteps => _exitsOfSteps ??= _markers
        .Where(m => m.SwitchSteps is { Count: > 0 })
        .SelectMany(m => m.SwitchSteps!.Select(step => (Step: step, Exit: m)))
        .GroupBy(s => s.Step, StringComparer.Ordinal)
        .ToDictionary(g => g.Key, g => (IReadOnlyList<MapMarker>)g.Select(s => s.Exit).ToList(), StringComparer.Ordinal);

    private IReadOnlyDictionary<string, IReadOnlyList<MapMarker>>? _exitsOfSteps;

    public IReadOnlyList<MapZone> Zones
    {
        get => _zones;
        set
        {
            _zones = value;
            _focusShown = null;
            _heldShown = null;
            // No zone is laid out, but whether the focus shows on this map can turn on one.
            LayoutVersion++;
        }
    }

    private IReadOnlyList<MapZone> _zones = [];

    // Whether any marker or zone belongs to these quest groups or marker ids. A highlight with nothing on this map
    // (a quest kept from another map, a quest for any map) must not grey out everything else.
    private bool Shows(IReadOnlySet<string> ids) =>
        ids.Count > 0 &&
        (_markers.Any(m => ids.Contains(m.Id) || (m.Group is not null && ids.Contains(m.Group))) ||
         _zones.Any(z => z.Group is not null && ids.Contains(z.Group)));

    private bool? _focusShown;

    private bool FocusShown => _focusShown ??= Shows(_focus);

    /// <summary>
    /// The quests picked for the coming raid (quest groups, or marker ids): drawn in the kept look (cyan, larger,
    /// ringed) with a line from the player to what NEXT names among them, for as long as they are picked. Unlike
    /// what the pointer is on, picks never make anything else step back: every other quest marker stays at full
    /// strength (owner, 2026-10-03: "Still it should show all other quest markers").
    /// </summary>
    public IReadOnlySet<string> Kept
    {
        get => _kept;
        set
        {
            _kept = value.Count == 0 ? Nothing : value;
            _keptKeys = KeysOf(_kept);
            _keptBosses = BossesOf(_kept);
            LayoutVersion++;
        }
    }

    private IReadOnlySet<string> _kept = Nothing;

    /// <summary>
    /// The quest shown at the right (its group), or null: brackets of ink stand around each of its open places, its name is
    /// in ink, and its places out of view get chevrons (owner, 2026-12-22; docs/QUESTVIEW.md §15). As a pick it makes
    /// nothing else step back.
    /// </summary>
    public string? ShownQuest
    {
        get => _shownQuest;
        set
        {
            if (value == _shownQuest)
                return;
            _shownQuest = value;
            LayoutVersion++;
        }
    }

    private string? _shownQuest;

    /// <summary>
    /// The objective NEXT names (its id, as its markers' ids carry it), or null: where its quest is picked, the guide line
    /// leads from the player to its nearest place (owner, 2026-12-22). The map decides nothing of its own, so the line
    /// and NEXT never name different quests.
    /// </summary>
    public string? Next
    {
        get => _next;
        set
        {
            if (value == _next)
                return;
            _next = value;
            LayoutVersion++;
        }
    }

    private string? _next;

    /// <summary>
    /// Which of the picks' colours each picked quest has (<see cref="MapRenderer.PickColors"/>); a pick that isn't in
    /// here has the first. Each pick has a colour of its own, so its places are told from the other picks' at a
    /// glance (owner, 2026-10-04).
    /// </summary>
    public IReadOnlyDictionary<string, int> PickSlots
    {
        get => _pickSlots;
        set
        {
            _pickSlots = value;
            LayoutVersion++;
        }
    }

    private IReadOnlyDictionary<string, int> _pickSlots = new Dictionary<string, int>();

    /// <summary>The pick a lock's key is for: of the picks that need it here, the one with the first colour.</summary>
    public string? PickOfKey(string keyGroup) =>
        _kept.Where(q => _questKeys.TryGetValue(q, out var keys) && keys.Contains(keyGroup))
            .OrderBy(q => _pickSlots.GetValueOrDefault(q)).ThenBy(q => q, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>
    /// The locks of the keys the picked quests need on this map (<see cref="QuestKeys"/>): lit in the picks' colour
    /// with their key's name at every zoom, so the door reads as part of the pick (owner, 2026-10-03: Golden Swag's
    /// trailer park cabin). They are a means, not a goal: the guide line never leads to one.
    /// </summary>
    public IReadOnlySet<string> KeptKeys => _keptKeys;

    private IReadOnlySet<string> _keptKeys = Nothing;

    /// <summary>
    /// Per quest, the lock groups ("key:&lt;item&gt;") of the keys it needs on this map
    /// (<see cref="MapContent.QuestKeys"/>). A quest picked or pointed at lights them with its own markers.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> QuestKeys
    {
        get => _questKeys;
        set
        {
            _questKeys = value;
            _keptKeys = KeysOf(_kept);
            Held = _heldAsked;
            Focus = _focusAsked;
            LayoutVersion++;
        }
    }

    private IReadOnlyDictionary<string, IReadOnlyList<string>> _questKeys = new Dictionary<string, IReadOnlyList<string>>();

    // The lock groups of the keys the given quests need here.
    private IReadOnlySet<string> KeysOf(IReadOnlySet<string> quests) => Of(quests, _questKeys);

    // The boss groups the given quests' kill objectives target here.
    private IReadOnlySet<string> BossesOf(IReadOnlySet<string> quests) => Of(quests, _questBosses);

    private static IReadOnlySet<string> Of(IReadOnlySet<string> quests, IReadOnlyDictionary<string, IReadOnlyList<string>> perQuest)
    {
        if (quests.Count == 0 || perQuest.Count == 0)
            return Nothing;
        var groups = quests.Where(perQuest.ContainsKey).SelectMany(q => perQuest[q]).ToHashSet(StringComparer.Ordinal);
        return groups.Count == 0 ? Nothing : groups;
    }

    /// <summary>
    /// Per quest, the groups of the boss markers its open kill objectives target on this map
    /// (<see cref="MapContent.QuestBosses"/>). A quest picked, pointed at or held lights those bosses' zones, which rest
    /// stepped back otherwise (owner, 2026-10-17: the red dots were "too distracting when trying to parse the quest
    /// icons"; from a panel of four, "A": stepped back until it matters).
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> QuestBosses
    {
        get => _questBosses;
        set
        {
            _questBosses = value;
            _keptBosses = BossesOf(_kept);
            Held = _heldAsked;
            Focus = _focusAsked;
            LayoutVersion++;
        }
    }

    private IReadOnlyDictionary<string, IReadOnlyList<string>> _questBosses = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>The boss groups the picked quests target here (<see cref="QuestBosses"/>): lit for as long as they are
    /// picked, as the picks' doors are, and like the picks they make nothing else step back.</summary>
    public IReadOnlySet<string> KeptBosses => _keptBosses;

    private IReadOnlySet<string> _keptBosses = Nothing;

    /// <summary>Whether something pointed at, or a trader's held focus, is highlighted on this map (picks alone don't
    /// count: they dim nothing).</summary>
    public bool HasHighlight => FocusShown || HeldShown;

    /// <summary>
    /// Quest groups or marker ids the pointer is on somewhere in the window (linked highlighting). While set, these
    /// are drawn emphasised and everything else steps back. A quest brings the locks of its keys along
    /// (<see cref="QuestKeys"/>), and the bosses its kill objectives target (<see cref="QuestBosses"/>).
    /// </summary>
    public IReadOnlySet<string> Focus
    {
        get => _focus;
        set
        {
            _focusAsked = value;
            var (keys, bosses) = (KeysOf(value), BossesOf(value));
            IReadOnlySet<string> shown = keys.Count + bosses.Count == 0 ? value : value.Concat(keys).Concat(bosses).ToHashSet(StringComparer.Ordinal);
            var same = shown.SetEquals(_focus);
            _focus = shown;
            _focusShown = null;
            LayoutVersion++;
            if (FocusShown && !same)
                FocusSince = DateTime.Now;
            KeepLast();
        }
    }

    // What the dimming fades out from once nothing is in focus any more: what the pointer is on, else the held focus.
    private void KeepLast()
    {
        if (FocusShown)
        {
            LastFocus = _focus;
            _lastFocusObjective = _focusObjective;
            _lastLook = LinkedSet ? LastLook.Set : LastLook.One;
        }
        else if (HeldShown)
        {
            LastFocus = _held;
            _lastFocusObjective = null;
            _lastLook = LastLook.Held;
        }
    }

    // How the last focus shown was drawn, for the dimming's fade out: one thing's rings, a set's breath, a held focus.
    private enum LastLook { One, Set, Held }

    private LastLook _lastLook;

    /// <summary>
    /// Whether what the pointer is on (<see cref="Focus"/>) is a linked set: a trader's portrait (their quests), a boss's
    /// name or marker (its zones), an item (its locks, the quests it is for). Its places then breathe together
    /// (<see cref="Breath"/>) where one thing pointed at rings (<see cref="Pulsing"/>; owner, 2026-10-17, from a panel of
    /// four: "B"). The window says it before it sets the focus: the ids alone can't tell a trader with one quest from that
    /// quest pointed at.
    /// </summary>
    public bool LinkedSet { get; set; }

    /// <summary>The linked highlight's breath, which the map view shares with the rows of the rail (one clock, so the two
    /// are in phase); a scene of its own has one that nothing lights.</summary>
    public LinkedBreath Breath { get; set; } = new();

    /// <summary>
    /// Whether what is drawn emphasised is a linked set, in its breathing or its static look (<see cref="SettleAt"/>): a
    /// set the pointer lights, or a held focus, which always stands still. One thing pointed at rings instead.
    /// </summary>
    public bool ShowsSet => FocusShown ? LinkedSet : HeldShown || (Dim > 0 && _lastLook != LastLook.One);

    /// <summary>
    /// How far a linked set shown (<see cref="ShowsSet"/>) has settled from its breath (0) to its static look (1): the
    /// breath's own (<see cref="LinkedBreath.Settle"/>) while the pointer lights it; 1 for a held focus, which never
    /// breathes (it lasts through a raid, and in a raid nothing breathes but under the pointer).
    /// </summary>
    public float SettleAt(DateTime now) =>
        FocusShown ? (LinkedSet && Breath.Lit ? Breath.Settle(now) : 1)
        : HeldShown || _lastLook == LastLook.Held ? 1 : Breath.Settle(now);

    /// <summary>Whether the breath of a set the pointer lights moves at <paramref name="now"/> (breathing or settling): the
    /// map view draws frames for it.</summary>
    public bool BreathingAt(DateTime now) => FocusShown && LinkedSet && Breath.Running(now);

    private IReadOnlySet<string> _focus = new HashSet<string>();

    /// <summary>
    /// The quests of a trader whose focus is held (owner, 2026-10-17, the trader strip: a click on a trader's portrait
    /// under the MAP list). While nothing is pointed at, they are drawn as the focus is, everything else stepping back by
    /// kind (in a raid too, by the raid's measure), but they hold still: only what the pointer is on pulses, so a focus
    /// held all raid is no motion at the edge of the player's eye. What the pointer is on goes before it while it lasts.
    /// A quest brings its doors and the bosses it targets along, as in <see cref="Focus"/>. Empty: none held.
    /// </summary>
    public IReadOnlySet<string> Held
    {
        get => _held;
        set
        {
            _heldAsked = value;
            var (keys, bosses) = (KeysOf(value), BossesOf(value));
            _held = keys.Count + bosses.Count == 0 ? value : value.Concat(keys).Concat(bosses).ToHashSet(StringComparer.Ordinal);
            _heldShown = null;
            LayoutVersion++;
            KeepLast();
        }
    }

    private IReadOnlySet<string> _held = new HashSet<string>();

    // The held focus as it was asked for, before its quests' doors and bosses were added.
    private IReadOnlySet<string> _heldAsked = new HashSet<string>();

    private bool? _heldShown;

    private bool HeldShown => _heldShown ??= Shows(_held);

    // The focus as it was asked for, before the locks of its quests' keys and the bosses they target were added.
    private IReadOnlySet<string> _focusAsked = new HashSet<string>();

    /// <summary>The last non-empty focus: still emphasised while the dimming fades out.</summary>
    public IReadOnlySet<string> LastFocus { get; private set; } = new HashSet<string>();

    /// <summary>
    /// The objective the pointer is on, within the quest in <see cref="Focus"/> (its id, as its markers' ids carry
    /// it), or null when the pointer is on the quest as a whole. With one, only that objective's places pulse and
    /// take the pointed-at size; the quest's other places stay lit and hold still.
    /// </summary>
    public string? FocusObjective
    {
        get => _focusObjective;
        set
        {
            if (value == _focusObjective)
                return;
            _focusObjective = value;
            LayoutVersion++;
            if (!FocusShown)
                return;
            // Another objective of the same quest: its pulse starts anew, as a new focus's does.
            FocusSince = DateTime.Now;
            _lastFocusObjective = value;
        }
    }

    private string? _focusObjective;

    // The objective of the last focus shown: its places keep their size while the dimming fades out.
    private string? _lastFocusObjective;

    /// <summary>The objective marked within what is drawn emphasised (<see cref="ShownFocus"/>), or null.</summary>
    public string? ShownFocusObjective => FocusShown ? _focusObjective : HeldShown ? null : Dim > 0 ? _lastFocusObjective : null;

    /// <summary>
    /// How far the markers outside the focus have stepped back, 0 to 1. The map view eases it toward 1 while
    /// something is in focus and back to 0 after, so the highlight fades in and out rather than blinking. How far
    /// each kind steps back at 1 is <see cref="MapRenderer.StepBackOf"/>.
    /// </summary>
    public float Dim { get; set; }

    /// <summary>
    /// The player is in a raid on this map. Markers outside the focus then step back less than while planning:
    /// extracts, nearby objectives and bosses still matter at a glance.
    /// </summary>
    public bool InRaid { get; set; }

    /// <summary>
    /// What is drawn emphasised: what the pointer is on, else a trader's held focus (<see cref="Held"/>), else (while the
    /// dimming fades out) what was in focus last. Picks (<see cref="Kept"/>) have their own look and are never part of it.
    /// </summary>
    public IReadOnlySet<string> ShownFocus =>
        FocusShown ? _focus : HeldShown ? _held : Dim > 0 ? LastFocus : Nothing;

    private static readonly IReadOnlySet<string> Nothing = new HashSet<string>();

    /// <summary>When the current focus began: its pulse starts from there.</summary>
    public DateTime FocusSince { get; private set; }

    /// <summary>Focused markers pulse so the eye finds them at once; off when Windows' animation effects are off.</summary>
    public bool Pulse { get; set; } = true;

    /// <summary>
    /// Whether the emphasised markers pulse now: all the while the pointer is on one thing (with an objective pointed
    /// at, only that objective's places: <see cref="FocusObjective"/>); a linked set breathes instead
    /// (<see cref="LinkedSet"/>). Picks hold still: a pick pulsing all raid would be motion at the edge of the player's
    /// eye.
    /// </summary>
    public bool Pulsing => Pulse && FocusShown && !LinkedSet;

    /// <summary>How long a new position pings: rings leave the player marker, or its edge arrow when out of view.</summary>
    public static readonly TimeSpan PingLength = TimeSpan.FromSeconds(2.6);

    /// <summary>
    /// When a new position arrived: it shows where you are, and moves the map only while Follow my position is on
    /// (owner, 2026-10-01 and 2026-10-03). Null when the position isn't new, e.g. an old screenshot found at start.
    /// </summary>
    public DateTime? PingSince { get; set; }

    /// <summary>Whether the newest position is still pinging.</summary>
    public bool Pinging => PingingAt(DateTime.Now);

    /// <summary>Whether the newest position pings at a frame's time (<see cref="MapRenderer.Render"/>'s).</summary>
    public bool PingingAt(DateTime now) => PingSince is { } since && now - since < PingLength;

    /// <summary>
    /// While the view glides to a new position (Follow my position): the position is on its way into view, so the edge
    /// badge waits rather than flash for a moment.
    /// </summary>
    public bool Gliding { get; set; }

    /// <summary>
    /// The extracts the game's own list didn't name this raid (marker ids), once that list was read from a screenshot
    /// (owner, 2026-10-05): struck out and faint, their names fainter, so the ones the player can leave by are the solid
    /// ones (hollow until 2026-10-14). Empty while no list was read: then every extract is drawn solid, as outside a raid.
    /// </summary>
    public IReadOnlySet<string> ExitsNotListed
    {
        get => _exitsNotListed;
        set
        {
            _exitsNotListed = value.Count == 0 ? Nothing : value;
            LayoutVersion++;
        }
    }

    private IReadOnlySet<string> _exitsNotListed = Nothing;

    /// <summary>
    /// The extracts the game's own list named this raid without "??:??:??" (marker ids): they are lit, a steady glow in
    /// their colour and their names in bold (owner, 2026-10-05: "highlighted better on the map so it can be seen that
    /// they are active"); a list just read lights each at its turn, its name bold from then on (owner, 2026-10-15;
    /// <see cref="ExitsRinging"/>). Empty while no list was read.
    /// </summary>
    public IReadOnlySet<string> ExitsListed
    {
        get => _exitsListed;
        set
        {
            _exitsListed = value.Count == 0 ? Nothing : value;
            LayoutVersion++;
        }
    }

    private IReadOnlySet<string> _exitsListed = Nothing;

    /// <summary>
    /// The listed extracts the game marked "??:??:??" (marker ids): it may be closed, or it needs something. They
    /// carry the "?" a possible location carries, maybe here, in their triangle (at its corner until 2026-10-14).
    /// </summary>
    public IReadOnlySet<string> ExitsUnsure
    {
        get => _exitsUnsure;
        set
        {
            _exitsUnsure = value.Count == 0 ? Nothing : value;
            LayoutVersion++;
        }
    }

    private IReadOnlySet<string> _exitsUnsure = Nothing;

    /// <summary>
    /// The extracts a list the player just showed rings out (owner, 2026-10-14: "animate the icons for a couple of
    /// seconds so they are visible pre-attentively when the exits are read"), each with its turn and whether it rang
    /// as lit or as "??:??:??" (<see cref="RingExits"/>). Rings that are over stay until the next list.
    /// </summary>
    public IReadOnlyDictionary<string, ExitRing> ExitsRinging => _ringing;

    private Dictionary<string, ExitRing> _ringing = new(StringComparer.Ordinal);

    /// <summary>
    /// A list just read, with <see cref="ExitsListed"/> and <see cref="ExitsUnsure"/> set from it: its extracts ring
    /// out one after another, the lit ones first, each kind nearest you first, for about three seconds. Players take
    /// several screenshots in a run (owner, 2026-10-14: "updated on the fly with the newly added items that come in
    /// after the first animation has been started"): while rings are still going, a later list adds only what it lit
    /// or marked anew, after the last turn, and what is already ringing carries on. Once they are over, a list rings
    /// them all again: the player looked at it again. Not after a roll call in this raid (<paramref name="called"/>;
    /// owner, 2026-10-15, from the design panel: option A, "Roll call, then fly-out"): a list that comes once the roll
    /// call's cue has gone rings only what it lit or marked anew, where it stands, a turn apart, nearest you first, lit and
    /// "??:??:??" alike as the roll call names them; the same list again changes nothing. Until then a list after the
    /// rings rang them all again.
    /// </summary>
    /// <param name="called">What a roll call called in this raid (marker id to lit), or null where none ran in it. The
    /// window keeps it for the raid, not the scene: a look at another map and back makes the scene anew, and the scene's
    /// own record went with it, so the next list got a whole roll call again (coordinator, 2026-10-15).</param>
    public void RingExits(DateTime now, IReadOnlyDictionary<string, bool>? called = null)
    {
        var going = RingsGoing(now);
        var turn = MapRenderer.ExitTurn;
        if (called is not null)
        {
            var at = going ? Max(now, _ringing.Values.Max(r => r.At) + turn) : now;
            foreach (var exit in ExitsToCall())
            {
                var listed = ExitsListed.Contains(exit.Id);
                if ((_ringing.TryGetValue(exit.Id, out var rung) && rung.Listed == listed)
                    || (called.TryGetValue(exit.Id, out var was) && was == listed))
                    continue;
                _ringing[exit.Id] = new ExitRing(at, listed);
                // Rung where it stands: a flight it had (one marked "??:??:??" lit meanwhile) would land off its ring.
                _flights.Remove(exit.Id);
                at += turn;
            }
            return;
        }
        if (!going)
            StartAfresh();
        // A list read at once: its turns from now, the lit ones' few, then the "??:??:??" ones'. One joining a ring
        // still going: the turns after its last.
        var next = going ? Max(now, _ringing.Values.Max(r => r.At) + turn) : now;
        var cap = going ? int.MaxValue : MapRenderer.ExitTurns;
        foreach (var listed in new[] { true, false })
        {
            var turns = 0;
            foreach (var exit in Near(listed ? ExitsListed : ExitsUnsure))
            {
                if (_ringing.TryGetValue(exit.Id, out var ring) && ring.Listed == listed)
                    continue;
                _ringing[exit.Id] = new ExitRing(next + turn * Math.Min(turns, cap - 1), listed);
                // Rung where it stands now: a flight it had (one marked "??:??:??" lit meanwhile) would land off its ring.
                _flights.Remove(exit.Id);
                turns++;
            }
            next += turn * Math.Min(turns, cap);
        }
    }

    // Nearest you first, where there is a you; else in the data's order.
    private IEnumerable<MapMarker> Near(IReadOnlySet<string> ids)
    {
        var these = Markers.Where(m => ids.Contains(m.Id));
        return Player is { } you ? these.OrderBy(m => m.Position.HorizontalDistanceTo(you.Position)) : these;
    }

    // Whether an extract still rings out, flies or waits for its turn at this moment.
    private bool RingsGoing(DateTime now) => _ringing.Values.Any(r => now - r.At < MapRenderer.RingLength(r.Listed));

    // A list with nothing going: what rang before is over, and goes.
    private void StartAfresh()
    {
        _ringing = new Dictionary<string, ExitRing>(StringComparer.Ordinal);
        _flights = new Dictionary<string, ExitFlight>(StringComparer.Ordinal);
    }

    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;

    // ---- the roll call: the band names the list's extracts, then each flies to its place (owner, 2026-10-15, from the
    // design panel: option A, "Roll call, then fly-out") ----

    /// <summary>From the list's reading to the first icon's lift-off: the band has come in and called its rows by then, and
    /// the view has begun to zoom out.</summary>
    public static readonly TimeSpan CallOutLiftOff = TimeSpan.FromSeconds(1.6);

    /// <summary>
    /// How far apart the icons lift off, in their turns' order: the roll call's own turn, not the rings'
    /// (<see cref="MapRenderer.ExitTurn"/>, 0.16 s, which a list after the cue still rings by). Owner, 2026-10-16: "too
    /// fast"; at the rings' turn eight icons were in the air within 1.1 s.
    /// </summary>
    public static readonly TimeSpan CallOutTurn = TimeSpan.FromSeconds(0.4);

    /// <summary>
    /// How long an icon takes from its row to its extract's place, eased in and out, near or far. Owner, 2026-10-16: "too
    /// fast"; at 0.9 s the farthest on Customs crossed 575 px of a 1600 px view at about 1,800 px/s at its peak, now about
    /// 1,100.
    /// </summary>
    public static readonly TimeSpan FlightLength = TimeSpan.FromSeconds(1.5);

    /// <summary>When the view begins to zoom out to frame the listed extracts and the player (<see cref="Camera.FittingAll"/>),
    /// from the list's reading; the window moves it with MapView.AnimateView.</summary>
    public static readonly TimeSpan CallOutFitAt = TimeSpan.FromSeconds(1.2);

    /// <summary>How long the view takes to zoom out to that framing.</summary>
    public static readonly TimeSpan CallOutFitLength = TimeSpan.FromSeconds(1.2);

    /// <summary>
    /// The extracts the roll call names, in its order: the list's lit and "??:??:??" ones alike, nearest the player first,
    /// in the data's order without a position. The window lays out the band's rows by it and gives their
    /// <see cref="ExitCall.Turn"/>s from it.
    /// </summary>
    public IReadOnlyList<MapMarker> ExitsToCall()
    {
        var on = new HashSet<string>(ExitsListed, StringComparer.Ordinal);
        on.UnionWith(ExitsUnsure);
        on.ExceptWith(ExitsNotListed);
        return [.. Near(on).Where(m => IsExtract(m.Kind))];
    }

    private static bool IsExtract(MarkerKind kind) => kind is MarkerKind.ExtractPmc or MarkerKind.ExtractScav or MarkerKind.ExtractShared;

    /// <summary>
    /// The extracts flying from the roll call's band to their places, or flown there (<see cref="CallOutExits"/>), by
    /// marker id. Flights that are over stay until the next list that starts afresh.
    /// </summary>
    public IReadOnlyDictionary<string, ExitFlight> ExitFlights => _flights;

    private Dictionary<string, ExitFlight> _flights = new(StringComparer.Ordinal);

    /// <summary>
    /// The map's side of the roll call (owner, 2026-10-15, from the design panel: option A, "Roll call, then fly-out"): a
    /// list just read, with <see cref="ExitsListed"/>, <see cref="ExitsUnsure"/> and <see cref="ExitsNotListed"/> set from
    /// it, and the band's rows. Each called extract's icon lifts off its row <see cref="CallOutLiftOff"/> after
    /// <paramref name="now"/> plus a <see cref="CallOutTurn"/> per <see cref="ExitCall.Turn"/>, flies to its place over
    /// <see cref="FlightLength"/>, and lands as its ring starts: the ring <see cref="RingExits"/> rings, at the landing
    /// (<see cref="ExitsRinging"/>). Until then the extract at its place is drawn as before its turn: not lit, no "?". A
    /// call for an extract the list doesn't light or mark (struck out, a transit, one it leaves out), or for one already
    /// ringing, flying or waiting in that state, changes nothing; while flights or rings are going, a later list's new
    /// calls go after the last turn, as <see cref="RingExits"/> adds what a later list lit anew; once all is over, a list
    /// calls afresh (the player looked again). With animation effects off nothing flies and nothing is recorded: the
    /// extracts are simply lit, as with <see cref="RingExits"/>.
    /// </summary>
    /// <returns>The flights it added, in their turns' order: when each row's icon lifts off, for the band to fade the row
    /// as it leaves.</returns>
    public IReadOnlyList<ExitFlight> CallOutExits(IReadOnlyList<ExitCall> calls, DateTime now)
    {
        if (!Pulse)
            return [];
        var going = RingsGoing(now);
        if (!going)
            StartAfresh();
        var markers = Markers.Where(m => IsExtract(m.Kind)).GroupBy(m => m.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var added = new List<ExitFlight>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var call in calls.Select((c, i) => (Call: c, Index: i)).OrderBy(c => c.Call.Turn).ThenBy(c => c.Index).Select(c => c.Call))
        {
            // Struck-out extracts never move, and transits take no part: only what the list lights or marks flies.
            if (!markers.ContainsKey(call.MarkerId) || ExitsNotListed.Contains(call.MarkerId) || !seen.Add(call.MarkerId))
                continue;
            bool listed;
            if (ExitsListed.Contains(call.MarkerId))
                listed = true;
            else if (ExitsUnsure.Contains(call.MarkerId))
                listed = false;
            else
                continue;
            if (_ringing.TryGetValue(call.MarkerId, out var ring) && ring.Listed == listed)
                continue;
            added.Add(new ExitFlight(call.MarkerId, call.FromX, call.FromY, default, Math.Max(0, call.Turn), listed));
        }
        if (added.Count == 0)
            return [];
        // Called at once: each lifts off at its own turn, as its row in the band was called. Joining flights still going:
        // after the last turn, never in the past.
        var flights = _flights.Values.ToList();
        if (flights.Count == 0)
        {
            for (var i = 0; i < added.Count; i++)
                added[i] = added[i] with { LiftOff = now + CallOutLiftOff + CallOutTurn * added[i].Turn };
        }
        else
        {
            var last = flights.MaxBy(f => f.LiftOff);
            var next = Max(now, last.LiftOff + CallOutTurn);
            var turn = flights.Max(f => f.Turn) + 1;
            for (var i = 0; i < added.Count; i++)
                added[i] = added[i] with { LiftOff = next + CallOutTurn * i, Turn = turn + i };
        }
        foreach (var flight in added)
        {
            _flights[flight.MarkerId] = flight;
            _ringing[flight.MarkerId] = new ExitRing(flight.Landing, flight.Listed);
        }
        return added;
    }

    /// <summary>
    /// While the season is on, a bat carries each icon the roll call flies, and leaves as it lands (owner, 2026-10-31: "change
    /// the animation to be one with cool bats flying"; docs/DESIGN.md, "Halloween", *The bats*): the window sets it as it calls
    /// a list out, and the map knows nothing of dates. The flight's arc, times and landing are the same with it or without.
    /// </summary>
    public bool BatsCarry { get; set; }

    /// <summary>How long a bat takes to leave once it has let go of its icon.</summary>
    public static readonly TimeSpan BatLeaves = TimeSpan.FromSeconds(1.2);

    /// <summary>Whether a bat is on its way out at a frame's time: a "??:??:??" extract's ring is over before its bat has left.</summary>
    public bool BatsLeavingAt(DateTime now) => Pulse && BatsCarry && _flights.Values.Any(f => now >= f.Landing && now - f.Landing < BatLeaves);

    /// <summary>Whether an extract still rings out, or waits for its turn to.</summary>
    public bool ExitsArriving => ExitsArrivingAt(DateTime.Now);

    /// <summary>Whether an extract rings out, or waits for its turn to, at a frame's time (<see cref="MapRenderer.Render"/>'s).</summary>
    public bool ExitsArrivingAt(DateTime now) => Pulse && _ringing.Values.Any(r => now - r.At < MapRenderer.RingLength(r.Listed));

    /// <summary>Where the item the pointer is on spawns as loose loot on this map (shown only while pointing at it).</summary>
    public IReadOnlyList<WorldPoint> Spawns { get; set; } = [];

#if DEVTOOLS
    /// <summary>The developer's review window only: places moved from where tarkov.dev has them, each drawn as a small ring
    /// at its old place joined to the new one by a thin line (MapRenderer); empty in every other scene.</summary>
    public IReadOnlyList<(WorldPoint From, WorldPoint To)> DevMoves { get; set; } = [];
#endif

    /// <summary>
    /// Where the map's loot containers stand (tarkov.dev's positions). Drawn only on a sheet, as faint dots: real points
    /// that sketch rooms and corridors where no artwork does. With artwork they would be clutter.
    /// </summary>
    public IReadOnlyList<WorldPoint> Containers { get; set; } = [];

    public bool ShowLabels
    {
        get => _showLabels;
        set
        {
            _showLabels = value;
            LayoutVersion++;
        }
    }

    private bool _showLabels = true;
}
