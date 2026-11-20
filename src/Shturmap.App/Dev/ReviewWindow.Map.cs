#if DEVTOOLS
using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Shturmap.App.Controls;
using Shturmap.App.Dev.Review;
using Shturmap.Core;
using Shturmap.Core.Maps;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;
using Shturmap.Map;
using Shturmap.Session;
using FontStretch = Windows.UI.Text.FontStretch;

namespace Shturmap.App.Dev;

/// <summary>What the review's map needs from the app: a quest's record in tarkov.dev's data, the map drawing a map id is
/// drawn with (a map definition's key), a drawing's name, and a scene of it with its artwork or tiles, as the main window's
/// map gets them (its cache and rules).</summary>
internal sealed record ReviewMapSource(Func<string, ApiTask?> Task, Func<string, string?> MapKeyOf, Func<string, string> MapName,
    Func<string, Task<MapScene?>> SceneFor, Func<string, string?> MapIdOfName);

/// <summary>
/// The card's map (owner, 2026-11-18, the second slice of option D; docs/DESIGN.md §8, *The review window*): the app's own
/// map drawing in the card's right column, with the quest's objective places as tarkov.dev gives them, marked as the main
/// window marks them, the lit objective's places in its pointed-at look, the selected place in the picks' ring. A place is
/// corrected by dragging it (release saves) or by the keys (M selects, the arrows move it 1 m, Shift 10 m, Enter saves,
/// Esc cancels, Del: wrong with no right place known; A adds a place for an objective that has none). Each is a line of
/// answers.jsonl ("objective place"), undone by Z. Read-only otherwise: no hover cards, no raid, no player. The map draws
/// only when something changes, and only while the card is shown.
/// </summary>
internal sealed partial class ReviewWindow
{
    private readonly ReviewMapSource _maps;
    private readonly Dictionary<string, IReadOnlyList<ReviewObjective>> _objectivesOf = [];
    private readonly Dictionary<string, MapScene?> _scenes = [];
    private readonly HashSet<string> _scenesLoading = [];
    private readonly Grid _mapColumn = new() { Padding = new Thickness(14), RowSpacing = 6 };
    private readonly StackPanel _mapHead = new() { Spacing = 2 };
    private readonly Border _mapFrame = new();
    // The text under the map in room of its own, a fixed number of lines that trims, so the map's size never follows it.
    private readonly StackPanel _placeRow = new() { Spacing = 3, Height = PlaceRowHeight };

    private const double PlaceRowHeight = 96;
    private MapView? _map;
    private string? _mapQuest;
    private int _mapIndex;
    private string? _framed;
    private string? _litObjective;
    private string? _selKey;
    private WorldPoint? _pending;
    private ReviewObjective? _adding;
    private int _addAfter = -1;
    private IReadOnlyList<ShownPlace> _shown = [];

    private const string AddedMarker = "added";

    /// <summary>The quest's objectives and their places: the made-up run's records first, else tarkov.dev's; for a quest
    /// only the wiki has, the page's objectives without places, on the maps the wiki names (once its card is shown).</summary>
    private IReadOnlyList<ReviewObjective> Objectives(string questId)
    {
        if (_objectivesOf.TryGetValue(questId, out var kept))
            return kept;
        if (ReviewFocus.IsNewQuest(questId))
        {
            if (_session?.Current is not { } q || q.Id != questId || Reading() is not { } reading)
                return [];
            var names = q.Facts.Concat(q.Settled).Where(c => c.FactKind == "objective maps").SelectMany(c => c.WikiValue.Split("; ", StringSplitOptions.RemoveEmptyEntries))
                .Concat(reading.Maps);
            var ids = names.Select(_maps.MapIdOfName).OfType<string>().Distinct().ToList();
            var lines = reading.Objectives?.Where(b => b.Kind == WikiBlockKind.Bullet && b.Depth == 1).Select(b => b.Text).ToList() ?? [];
            return _objectivesOf[questId] = ReviewPlaces.OfWiki(questId, lines, ids);
        }
        // A quest the data hasn't (yet: before the game data is in) isn't kept: the next card asks again.
        if ((_place.Tasks?.GetValueOrDefault(questId) ?? _maps.Task(questId)) is not { } task)
            return [];
        return _objectivesOf[questId] = ReviewPlaces.Of(task, _maps.MapKeyOf);
    }

    private bool HasPlaces(string questId) => ReviewPlaces.HasPlaces(Objectives(questId));

    private bool Selecting => _selKey is not null;

    // ---- the column ----

    private Grid MapColumn()
    {
        if (_mapColumn.Children.Count > 0)
            return _mapColumn;
        _mapColumn.BorderBrush = B("LineBrush");
        _mapColumn.BorderThickness = new Thickness(1, 0, 0, 0);
        _mapColumn.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _mapColumn.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _mapColumn.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _mapColumn.Children.Add(_mapHead);
        _mapFrame.Background = B("CardBrush");
        _mapFrame.BorderBrush = B("LineBrush");
        _mapFrame.BorderThickness = new Thickness(1);
        _mapFrame.MinHeight = 160;
        Grid.SetRow(_mapFrame, 1);
        _mapColumn.Children.Add(_mapFrame);
        Grid.SetRow(_placeRow, 2);
        _mapColumn.Children.Add(_placeRow);
        return _mapColumn;
    }

    private MapView Map()
    {
        if (_map is not null)
            return _map;
        _map = new MapView { DevDraggable = m => _markerPlaces.ContainsKey(m.Id), DevDragged = Dragged };
        // A new width (the window resized) frames the places again; a new height alone (the line under the map) doesn't.
        _map.SizeChanged += (_, e) =>
        {
            if (Math.Abs(e.NewSize.Width - e.PreviousSize.Width) > 1)
                _framePending = true;
            FrameIfPending();
        };
        Closed += (_, _) => _map.StopDrawing();
        return _map;
    }

    /// <summary>The map column drawn for the card's quest: its maps, the map shown with the places, the selected place.</summary>
    private void RenderMap(ReviewQuest quest)
    {
        MapColumn();
        if (_mapQuest != quest.Id)
        {
            _mapQuest = quest.Id;
            _mapIndex = 0;
            _framed = null;
            _addAfter = -1;
            ClearSelection();
            _litObjective = null;
        }
        var objectives = Objectives(quest.Id);
        var keys = ReviewPlaces.MapKeys(objectives, _maps.MapKeyOf);
        _mapHead.Children.Clear();
        _placeRow.Children.Clear();
        _mapHead.Children.Add(Eyebrow("MAP", B("MutedBrush")));
        if (keys.Count == 0)
        {
            var facts = _questFacts(quest.Id);
            var names = facts?.Maps is { Count: > 0 } m ? m : Reading()?.Maps ?? [];
            _mapHead.Children.Add(MapName(names.Count > 0 ? string.Join(" · ", names) : "No map named"));
            if (facts?.Maps is not { Count: > 0 } && names.Count > 0)
                _mapHead.Children.Add(Note("as the wiki's infobox names them"));
            _mapFrame.Child = Note(ReviewFocus.IsNewQuest(quest.Id) ? "The wiki names no map this window can draw for this quest."
                : objectives.Count == 0 ? "tarkov.dev's data has no record of this quest here: no places to show." : "No objective of this quest has a place on a map in tarkov.dev's data.",
                valign: VerticalAlignment.Center, halign: HorizontalAlignment.Center, margin: new Thickness(12));
            return;
        }
        _mapIndex = Math.Clamp(_mapIndex, 0, keys.Count - 1);
        var key = keys[_mapIndex];
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        head.Children.Add(MapName(_maps.MapName(key)));
        if (keys.Count > 1)
            head.Children.Add(Note($"map {_mapIndex + 1} of {keys.Count} · [ ] the others", valign: VerticalAlignment.Bottom));
        _mapHead.Children.Add(head);

        if (!_scenes.TryGetValue(key, out var scene))
        {
            _mapFrame.Child = Note("Drawing the map…", valign: VerticalAlignment.Center, halign: HorizontalAlignment.Center);
            LoadScene(key);
            return;
        }
        if (scene is null)
        {
            _mapFrame.Child = Note("This map can't be drawn here (no map definition in the data).", valign: VerticalAlignment.Center, halign: HorizontalAlignment.Center,
                margin: new Thickness(12));
            return;
        }
        var map = Map();
        if (!ReferenceEquals(_mapFrame.Child, map))
            _mapFrame.Child = map;
        _shown = ReviewPlaces.Shown(objectives, _session!.PlaceAnswers(quest.Id), key, quest.First.Fingerprint);
        _litObjective ??= objectives.FirstOrDefault(o => o.Places.Any(p => p.MapKey == key))?.Id;
        Dress(scene, quest);
        if (!ReferenceEquals(map.Scene, scene))
        {
            map.SetScene(scene);
            scene.Pulse = false;
        }
        map.Redraw();
        var frame = $"{quest.Id}\u001f{key}";
        if (_framed != frame)
        {
            _framed = frame;
            _framePending = true;
            FrameIfPending();
        }
        PlaceRow(quest, objectives);
    }

    private static TextBlock MapName(string text) => new()
    {
        Text = text, FontSize = 14, FontWeight = FontWeights.SemiBold, FontStretch = FontStretch.SemiCondensed, TextWrapping = TextWrapping.Wrap, Foreground = B("InkBrush"),
    };

    private async void LoadScene(string key)
    {
        if (!_scenesLoading.Add(key))
            return;
        MapScene? scene = null;
        try
        {
            scene = await _maps.SceneFor(key);
        }
        catch (Exception e)
        {
            AppLog.Warn($"Review map: {key} couldn't be drawn", e);
        }
        _scenesLoading.Remove(key);
        _scenes[key] = scene;
        if (_session?.Current is { } quest && _mapQuest == quest.Id && !_showDone)
            RenderMap(quest);
    }

    private bool _framePending;

    // The view framed to the quest's places on this map as the app frames a quest elsewhere (FramingAbove), once the map has
    // its size.
    private void FrameIfPending()
    {
        if (!_framePending || _map?.Scene is not { } scene || _map.ActualWidth < 1 || _map.ActualHeight < 1)
            return;
        _framePending = false;
        var points = _shown.Select(p => p.Position).Concat(_shown.Select(p => p.Old).OfType<WorldPoint>()).ToList();
        _map.DevFrame(scene, points);
    }

    // The markers of the places shown, by marker id.
    private Dictionary<string, ShownPlace> _markerPlaces = [];

    private static string MarkerId(ShownPlace p) => $"objective:{p.Objective.Id}:{(p.Place is { } place ? place.Number.ToString(CultureInfo.InvariantCulture) : AddedMarker)}";

    private WorldPoint PositionOf(ShownPlace p) => p.Key == _selKey && _pending is { } at ? at : p.Position;

    // The scene's markers, zones and marks for the places as they stand, the pending move or added place among them.
    private void Dress(MapScene scene, ReviewQuest quest)
    {
        var places = _shown.ToList();
        if (_adding is { } adding && _pending is { } at && places.All(p => p.Key != _selKey))
            places.Add(new ShownPlace(ReviewPlaces.AddedKey(adding.Id), adding, null, scene.Definition.Key, at, PlaceState.Added, null, false));
        _markerPlaces = places.ToDictionary(MarkerId);
        scene.Markers = places.Select(p => new MapMarker(MarkerId(p),
            p.State == PlaceState.Wrong ? MarkerKind.ObjectiveDone : p.Place is { Possible: true } ? MarkerKind.PossibleLocation : MarkerKind.Objective,
            PositionOf(p), quest.Name, quest.Id, QuestTaxonomy.Classify(p.Objective.Type), p.Objective.Optional)).ToList();
        scene.Zones = places.Where(p => p.State == PlaceState.AsGiven && p.Key != _selKey && p.Place?.Outline is not null)
            .Select(p => new MapZone($"zone:{p.Objective.Id}:{p.Place!.Number}", MarkerKind.Objective, p.Place.Outline!, quest.Id)).ToList();
        scene.DevMoves = places.Where(p => p.Old is { } old && PositionOf(p).HorizontalDistanceTo(old) > 0.05).Select(p => (p.Old!.Value, PositionOf(p))).ToList();
        scene.Focus = new HashSet<string> { quest.Id };
        scene.FocusObjective = _litObjective;
        scene.Kept = places.FirstOrDefault(p => p.Key == _selKey) is { } selected ? new HashSet<string> { MarkerId(selected) } : new HashSet<string>();
        var floorAt = places.FirstOrDefault(p => p.Key == _selKey) ?? places.FirstOrDefault(p => p.Objective.Id == _litObjective);
        scene.Floor = floorAt is null ? null : FloorResolver.LayerFor(scene.Definition, PositionOf(floorAt));
    }

    // Under the map: the lit objective's text and the selected place, or how to select one.
    private void PlaceRow(ReviewQuest quest, IReadOnlyList<ReviewObjective> objectives)
    {
        var selected = _shown.FirstOrDefault(p => p.Key == _selKey);
        var objective = selected?.Objective ?? _adding ?? objectives.FirstOrDefault(o => o.Id == _litObjective);
        if (objective is not null)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            line.Children.Add(Eyebrow($"OBJECTIVE {objective.Index + 1}{(objective.Optional ? " · OPTIONAL" : "")}", B("MutedBrush")));
            if (selected?.Changed == true)
                line.Children.Add(ChangedBadge());
            _placeRow.Children.Add(line);
            _placeRow.Children.Add(new TextBlock
            {
                Text = objective.Text, FontSize = 13, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = B("InkBrush"),
                IsTextSelectionEnabled = true,
            });
        }
        if (_adding is { } adding && selected is null)
        {
            _placeRow.Children.Add(PlaceNote(_pending is { } p
                ? $"Adding a place ({Metres(p)}) · arrows or drag to move it · Enter saves · Esc cancels"
                : "Adding a place"));
            return;
        }
        if (selected is not null)
        {
            var count = _shown.Count(p => p.Objective.Id == selected.Objective.Id);
            var at = PositionOf(selected);
            var floor = _map?.Scene is { } scene ? FloorResolver.LayerFor(scene.Definition, at)?.Name ?? "ground" : "";
            var where = selected.Place is { } place
                ? $"place {place.Number} of {count}{(place.ZoneId is { } zone ? " · zone " + zone : place.Possible ? " · maybe here" : "")} · {floor}"
                : $"added · {floor}";
            _placeRow.Children.Add(PlaceNote(where));
            var state = _pending is not null && selected.Old is { } old
                ? $"moved {at.HorizontalDistanceTo(old):0.0} m from tarkov.dev's place, not saved · Enter saves · Esc cancels"
                : selected.State switch
                {
                    PlaceState.Moved => $"answered: moved {selected.Position.HorizontalDistanceTo(selected.Old!.Value):0.0} m (the ring is tarkov.dev's place)",
                    PlaceState.Wrong => "answered: wrong, no right place known",
                    PlaceState.Added => "answered: added",
                    _ => "as tarkov.dev gives it",
                };
            _placeRow.Children.Add(PlaceNote(state));
            return;
        }
        _placeRow.Children.Add(PlaceNote(_shown.Count == 0
            ? "No place on this map yet · A adds one"
            : $"{_shown.Count} {(_shown.Count == 1 ? "place" : "places")} · M selects one · drag one to move it · A adds a place"));
    }

    private static TextBlock PlaceNote(string text) => new()
    {
        Text = text, FontSize = 12.5, Foreground = B("MutedBrush"), TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis,
    };

    private static string Metres(WorldPoint p) => string.Create(CultureInfo.InvariantCulture, $"x {p.X:0.0}, z {p.Z:0.0}");

    private void ClearSelection()
    {
        _selKey = null;
        _pending = null;
        _adding = null;
    }

    // ---- the keys and the mouse ----

    /// <summary>
    /// A key of the map, from the keyboard or a script (<c>review place …</c>, <c>review map …</c>): m (select the next
    /// place), a (add a place), [ and ] (the quest's other maps), and while a place is selected the arrows (nudge: metres
    /// right and up as the map is drawn), enter (save), esc (cancel) and del (wrong). What it did, said at the foot.
    /// </summary>
    public string PlaceKey(string token, double right = 0, double up = 0)
    {
        if (_session is not { Current: { } quest } s || _showDone)
            return "No card.";
        var said = PlaceStep(s, quest, token, right, up);
        if (said.Length > 0)
            Say(said);
        RenderMap(quest);
        FootKeys();
        return said;
    }

    private string PlaceStep(ReviewSession s, ReviewQuest quest, string token, double right, double up)
    {
        var keys = ReviewPlaces.MapKeys(Objectives(quest.Id), _maps.MapKeyOf);
        switch (token)
        {
            case "[" or "]":
                if (keys.Count < 2)
                    return "This quest has one map.";
                ClearSelection();
                _litObjective = null;
                _mapIndex = (_mapIndex + (token == "]" ? 1 : keys.Count - 1)) % keys.Count;
                return $"Map {_mapIndex + 1} of {keys.Count}: {_maps.MapName(keys[_mapIndex])}.";
            case "m":
                return Select();
            case "a":
                return Add(quest);
            case "nudge" when Selecting:
                if (_map?.Scene is not { } scene || SelectedAt() is not { } at)
                    return "";
                var to = ReviewPlaces.Nudge(scene.Projection, at, right, up);
                _pending = ReviewPlaces.Inside(scene.Definition.Bounds, to);
                var edge = _pending != to ? " It stopped at the map's edge." : "";
                return (_shown.FirstOrDefault(p => p.Key == _selKey)?.Old is { } old
                    ? $"Moved {_pending.Value.HorizontalDistanceTo(old):0.0} m from tarkov.dev's place: Enter saves, Esc cancels."
                    : "Moved: Enter saves, Esc cancels.") + edge;
            case "enter" when Selecting:
                return Save(s, quest);
            case "esc" when Selecting:
                ClearSelection();
                // An objective lit only for the place being added gives the light back to the map's own rule.
                if (_shown.All(p => p.Objective.Id != _litObjective))
                    _litObjective = null;
                return "Cancelled.";
            case "del" when Selecting:
                return Wrong(s, quest);
        }
        return "";
    }

    // Where the selected place stands now: moved but not saved, or as shown.
    private WorldPoint? SelectedAt() =>
        _pending ?? _shown.FirstOrDefault(p => p.Key == _selKey)?.Position;

    private string Select()
    {
        if (_shown.Count == 0)
            return "No place on this map: A adds one.";
        _pending = null;
        _adding = null;
        var at = _shown.ToList().FindIndex(p => p.Key == _selKey);
        var next = at >= 0 ? _shown[(at + 1) % _shown.Count]
            : _shown.FirstOrDefault(p => p.Objective.Id == _litObjective) ?? _shown[0];
        _selKey = next.Key;
        _litObjective = next.Objective.Id;
        return $"Place selected: {next.Objective.Text}.";
    }

    private string Add(ReviewQuest quest)
    {
        var objectives = Objectives(quest.Id);
        var without = objectives.Where(o => o.Places.Count == 0).ToList();
        if (without.Count == 0)
            return "Every objective has a place in tarkov.dev's data: drag one to move it.";
        if (_map?.Scene is null || _map.DevWorldAt(new Windows.Foundation.Point(_map.ActualWidth / 2, _map.ActualHeight / 2)) is not { } centre)
            return "No map to add a place on.";
        var objective = without.FirstOrDefault(o => o.Index > _addAfter) ?? without[0];
        _addAfter = objective.Index;
        _adding = objective;
        _selKey = ReviewPlaces.AddedKey(objective.Id);
        _litObjective = objective.Id;
        var existing = _shown.FirstOrDefault(p => p.Key == _selKey)?.Position;
        _pending = existing ?? ReviewPlaces.Inside(_map.Scene.Definition.Bounds, new WorldPoint(centre.X, 0, centre.Z));
        return $"Adding a place for “{objective.Text}”: move it, Enter saves.";
    }

    private string Save(ReviewSession s, ReviewQuest quest)
    {
        var selected = _shown.FirstOrDefault(p => p.Key == _selKey);
        if (_pending is not { } to || _map?.Scene is not { } scene)
        {
            ClearSelection();
            return "Nothing moved.";
        }
        var objective = selected?.Objective ?? _adding;
        if (objective is null)
            return "";
        var place = selected?.Place;
        var (y, from) = ReviewPlaces.HeightFor(place?.Position, place is null ? scene.Floor : null, to);
        var at = new WorldPoint(to.X, y, to.Z);
        var floor = FloorResolver.LayerFor(scene.Definition, at)?.Name ?? "ground";
        var mapId = place?.MapId ?? objective.MapIds.FirstOrDefault(id => _maps.MapKeyOf(id) == scene.Definition.Key) ?? scene.Definition.Key;
        s.AnswerPlace(ReviewPlaces.Answer(quest.Id, quest.Name, place is null ? ReviewPlaces.Added : ReviewPlaces.Moved, objective, place, mapId,
            scene.Definition.Key, floor, at, from, DateTimeOffset.Now, quest.First.Fingerprint, quest.First.TarkovDevFile));
        ClearSelection();
        return s.Said + (from == "none" ? " (no height known: 0)" : from == "floor" ? " (the height of the floor shown)" : "");
    }

    private string Wrong(ReviewSession s, ReviewQuest quest)
    {
        var selected = _shown.FirstOrDefault(p => p.Key == _selKey);
        if (selected?.Place is not { } place || _map?.Scene is not { } scene)
            return _adding is not null ? "An added place isn't saved yet: Esc cancels it." : "An added place is taken back with Z.";
        var floor = FloorResolver.LayerFor(scene.Definition, place.Position)?.Name ?? "ground";
        s.AnswerPlace(ReviewPlaces.Answer(quest.Id, quest.Name, ReviewPlaces.Wrong, selected.Objective, place, place.MapId, place.MapKey, floor, null, "",
            DateTimeOffset.Now, quest.First.Fingerprint, quest.First.TarkovDevFile));
        ClearSelection();
        return s.Said;
    }

    // A place dragged on the map: selected and moved as the pointer goes; let go, a place of tarkov.dev's is saved at once
    // (an added one waits for Enter).
    private void Dragged(MapMarker marker, (double X, double Z) world, bool released)
    {
        if (_session is not { Current: { } quest } s || !_markerPlaces.TryGetValue(marker.Id, out var place))
            return;
        if (_selKey != place.Key)
        {
            _selKey = place.Key;
            _adding = place.Place is null && _adding?.Id == place.Objective.Id ? _adding : null;
        }
        _litObjective = place.Objective.Id;
        _pending = _map?.Scene is { } bounded
            ? ReviewPlaces.Inside(bounded.Definition.Bounds, new WorldPoint(world.X, place.Position.Y, world.Z))
            : new WorldPoint(world.X, place.Position.Y, world.Z);
        if (!released)
        {
            if (_map?.Scene is { } scene)
            {
                Dress(scene, quest);
                _map.Redraw();
            }
            return;
        }
        Say(_adding is not null ? "Place moved: Enter saves it." : Save(s, quest));
        RenderMap(quest);
        FootKeys();
    }

    /// <summary>A script's <c>review place drag &lt;fx&gt; &lt;fy&gt;</c>: the selected place (else the lit objective's first)
    /// dragged to those fractions of the map and let go, through the code the pointer calls.</summary>
    public string DragPlace(double fx, double fy)
    {
        if (_map?.Scene is null)
            return "No map on the card.";
        var place = _shown.FirstOrDefault(p => p.Key == _selKey) ?? _shown.FirstOrDefault(p => p.Objective.Id == _litObjective);
        var marker = place is null ? null : _map.Scene.Markers.FirstOrDefault(m => m.Id == MarkerId(place));
        if (marker is null)
            return "No place to drag.";
        _map.DevDrag(marker, fx, fy);
        return _said.Text;
    }

    // The card's map as review-map.png beside review.png, drawn as the view shows it now, with where it stands in the window
    // in the app log. Never the screen.
    private void SaveMapSnapshot(string folder)
    {
        if (_map?.Scene is null || !ReferenceEquals(_mapFrame.Child, _map) || _map.ActualWidth < 1 || _viewer.Visibility == Visibility.Visible || _listShown)
            return;
        _map.SaveSnapshot(Path.Combine(folder, "review-map.png"));
        var at = _map.TransformToVisual(_host).TransformPoint(new Windows.Foundation.Point(0, 0));
        AppLog.Info(string.Create(CultureInfo.InvariantCulture, $"Snapshot: review-map.png at {at.X:0},{at.Y:0} DIP of review.png, {_map.ActualWidth:0}×{_map.ActualHeight:0}"));
    }

    // The foot's keys: the place's while one is selected, the card's otherwise.
    private void FootKeys()
    {
        _footKeys.Children.Clear();
        var keys = _listShown
            ? new[] { ("↑ ↓", "move"), ("ENTER", "open card"), ("TYPE", "search"), ("← →", "sort column"), ("SHIFT ← →", "reverse"), ("TAB", "filters"), ("ESC", "back to card") }
            : Selecting
            ? new[] { ("← ↑ ↓ →", "move 1 m"), ("SHIFT", "10 m"), ("ENTER", "save"), ("ESC", "cancel"), ("DEL", "wrong place"), ("M", "next place") }
            : [("1", "tarkov.dev"), ("2", "the wiki"), ("→", "proposal"), ("←", "fix"), ("↓", "skip"), ("SHIFT ↑↓", "rows"), ("G", "group"), ("Z", "undo"), ("N", "next quest"), ("P", "pictures"), ("L", "list")];
        foreach (var (key, words) in keys)
            _footKeys.Children.Add(KeyHint(key, words));
    }
}
#endif
