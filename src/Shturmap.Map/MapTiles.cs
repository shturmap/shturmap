using SkiaSharp;
using Shturmap.Core.Maps;

namespace Shturmap.Map;

/// <summary>Whether a map's tile render can be shown.</summary>
public enum TileStatus
{
    /// <summary>No tile has arrived yet, and none has failed for good.</summary>
    Loading,

    /// <summary>At least one tile arrived: the render is shown.</summary>
    Showing,

    /// <summary>
    /// Every tile asked for so far failed (offline without a saved copy, or tarkov.dev has none): the grid sheet stands
    /// in. It stays so while the tiles are asked for again, until one arrives.
    /// </summary>
    Unavailable,
}

/// <summary>
/// A map's top-down tile render from tarkov.dev's image service (The Lab, Labyrinth, Icebreaker; docs/DESIGN.md §3,
/// "Maps without SVG artwork"): the tiles a view needs, at the zoom level that matches the screen, loaded in the
/// background a few at a time, kept decoded in memory (least recently used go first) and on disk by the fetcher.
/// While a tile loads, the nearest coarser tile that is loaded stands in, stretched. A tile that couldn't be had is
/// asked for again by itself while the view still needs it, so a render that failed offline appears once the
/// network is back.
/// </summary>
public sealed class MapTiles : IDisposable
{
    /// <summary>Gets a tile's image file, or null when tarkov.dev has no such tile (404). Throws when it can't be had now.</summary>
    public delegate Task<byte[]?> Fetch(TileKey tile, CancellationToken ct);

    private readonly Fetch _fetch;
    private readonly int _capacity;
    private readonly TimeSpan _retryAfter;
    private readonly Lock _gate = new();
    private readonly Dictionary<TileKey, LinkedListNode<(TileKey Key, SKImage Image)>> _images = [];
    // Most recently used first.
    private readonly LinkedList<(TileKey Key, SKImage Image)> _order = new();
    private readonly HashSet<TileKey> _missing = [];
    private readonly Dictionary<TileKey, DateTime> _failedAt = [];
    private readonly Dictionary<TileKey, Task> _pending = [];
    // What the view last asked for, per layer (its URL template): what is asked for again after a failure, and what
    // never leaves memory while it is the view (a 4K view needs more tiles than the capacity).
    private readonly Dictionary<string, HashSet<TileKey>> _view = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _slots = new(4);
    private readonly CancellationTokenSource _stop = new();
    private int _imagePixels = 256;
    private int _arrived;
    private int _failed;
    private bool _unavailable;
    private bool _retrying;

    /// <summary>A tile that couldn't be had is asked for again after this long (the network may be back).</summary>
    public static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(30);

    /// <param name="capacity">How many decoded tiles stay in memory (a 256 px tile takes 256 KB), beyond what the view
    /// on screen needs: its own tiles always stay, however many they are.</param>
    /// <param name="retryAfter">How long a tile that couldn't be had waits before it is asked for again;
    /// <see cref="RetryAfter"/> unless a test gives another.</param>
    /// <param name="undecodable">Told when a tile's file was there but isn't an image (a download cut short): the
    /// saved copy shouldn't be trusted, so whoever keeps it can throw it away before the tile is asked for again.</param>
    /// <param name="lab">The Lab's fit (<see cref="LabFit"/>) for a map drawn flat, or null: the recoloured tiles.</param>
    /// <param name="drawing">Gets the community drawing's file (the SVG) for the fit; it may throw (offline).</param>
    public MapTiles(MapDefinition definition, Fetch fetch, int capacity = 192, TimeSpan? retryAfter = null, Action<TileKey>? undecodable = null,
        LabFit? lab = null, Func<CancellationToken, Task<byte[]>>? drawing = null)
    {
        _lab = lab;
        _drawing = drawing;
        Definition = definition;
        _fetch = fetch;
        _capacity = Math.Max(16, capacity);
        _retryAfter = retryAfter ?? RetryAfter;
        _undecodable = undecodable;
        _flat = TilePalette.AppliesTo(definition);
    }

    private readonly Action<TileKey>? _undecodable;
    private readonly bool _flat;
    private readonly LabFit? _lab;
    private readonly Func<CancellationToken, Task<byte[]>>? _drawing;
    private Task<byte[]>? _drawingBytes;
    private readonly HashSet<string> _problems = [];
    private volatile bool _hybrid;

    /// <summary>
    /// Whether a floor is drawn from the community drawing on the tile frame (<see cref="LabFit"/>); false while every
    /// floor so far is the recoloured tiles.
    /// </summary>
    public bool Hybrid => _hybrid;

    /// <summary>Whose drawing a hybrid floor is (the credit line), or null while none is.</summary>
    public string? DrawingAuthor => _hybrid ? _lab?.SvgAuthor : null;

    /// <summary>
    /// The fit couldn't be used for a floor (the drawing or the tiles changed since it was made, or the drawing couldn't
    /// be loaded) and the recoloured tiles stand in: why, in a line for the developer; once for each reason. Raised on
    /// a pool thread.
    /// </summary>
    public event Action<string>? FitProblem;
    // A flat map's floors (by layer template), each flattened whole once: its tiles' flat pictures by column and row.
    private readonly Dictionary<string, Task<Dictionary<(int X, int Y), SKBitmap>>> _floors = new(StringComparer.Ordinal);
    // The map's bounds in map units, as the view gives them: where a flat floor's tiles lie.
    private MapRect _bounds;

    public MapDefinition Definition { get; }

    public TileStatus Status
    {
        get
        {
            lock (_gate)
                return _arrived > 0 ? TileStatus.Showing : _unavailable ? TileStatus.Unavailable : TileStatus.Loading;
        }
    }

    /// <summary>A tile arrived or a load ended; raised on a background thread. The map view redraws.</summary>
    public event Action? Changed;

    public int TileSize => Definition.TileSize > 0 ? Definition.TileSize : 256;

    // A map drawn flat (TilePalette) is drawn from one zoom level at every scale.
    private int MinZoom => _flat ? TilePalette.FlatZoom : (int)Math.Ceiling(Definition.MinZoom);

    private int MaxZoom => _flat ? TilePalette.FlatZoom : (int)Math.Floor(Definition.MaxZoom);

    /// <summary>How many decoded tiles are in memory now.</summary>
    public int Cached
    {
        get
        {
            lock (_gate)
                return _images.Count;
        }
    }

    /// <summary>The zoom level drawn at <paramref name="screenPerUnit"/> screen pixels per map unit.</summary>
    public int ZoomFor(double screenPerUnit) => TileGrid.ZoomFor(screenPerUnit, TileSize, _imagePixels, MinZoom, MaxZoom);

    /// <summary>
    /// Hands each tile a view of one layer needs to <paramref name="draw"/> (its image, the part of the image to use,
    /// and where it goes in map units) and starts loading the ones that aren't here yet. <paramref name="draw"/> runs
    /// while no tile can be thrown out of memory, so it must only draw.
    /// </summary>
    public void Draw(string template, MapRect view, MapRect bounds, double screenPerUnit, Action<SKImage, SKRect, MapRect> draw) =>
        Visit(template, view, bounds, screenPerUnit, draw);

    /// <summary>
    /// Asks for the tiles a view of one layer needs without drawing any: what the renderer does while the sheet stands
    /// in for a render that couldn't be had. A tile that failed is asked for again only once its wait is over, so
    /// asking with every frame starts no more requests than one round per <see cref="RetryAfter"/>.
    /// </summary>
    public void Ask(string template, MapRect view, MapRect bounds, double screenPerUnit) =>
        Visit(template, view, bounds, screenPerUnit, null);

    private void Visit(string template, MapRect view, MapRect bounds, double screenPerUnit, Action<SKImage, SKRect, MapRect>? draw)
    {
        var z = ZoomFor(screenPerUnit);
        var wanted = new HashSet<TileKey>();
        lock (_gate)
        {
            _bounds = bounds;
            foreach (var (x, y) in TileGrid.Visible(view, bounds, TileSize, z))
            {
                var key = new TileKey(template, z, x, y);
                wanted.Add(key);
                if (Touch(key) is { } image)
                {
                    draw?.Invoke(image, SKRect.Create(image.Width, image.Height), TileGrid.TileRect(TileSize, z, x, y));
                    continue;
                }
                Request(key);
                // Until it is here, the nearest coarser tile that is: the part of it that covers this one.
                var depth = 1;
                for (var parent = key.Parent; parent.Z >= MinZoom; parent = parent.Parent, depth++)
                {
                    if (Touch(parent) is not { } coarse)
                        continue;
                    // It stands in for this frame, so it stays for this view like the tiles themselves.
                    wanted.Add(parent);
                    var cells = 1 << depth;
                    var size = coarse.Width / (float)cells;
                    var source = SKRect.Create((x - (parent.X << depth)) * size, (y - (parent.Y << depth)) * size, size, size);
                    draw?.Invoke(coarse, source, TileGrid.TileRect(TileSize, z, x, y));
                    break;
                }
            }
            // A coarse level for the whole view, so something shows at once when zooming or panning into new ground.
            var coarseZoom = Math.Max(MinZoom, z - 3);
            if (coarseZoom < z)
            {
                foreach (var (x, y) in TileGrid.Visible(view, bounds, TileSize, coarseZoom))
                {
                    var key = new TileKey(template, coarseZoom, x, y);
                    wanted.Add(key);
                    Request(key);
                }
            }
            _view[template] = wanted;
            Trim();
        }
    }

    /// <summary>
    /// The layers the view shows now (their URL templates): what earlier views asked for on any other layer, a floor
    /// no longer shown, may leave memory again.
    /// </summary>
    public void Shows(params string?[] templates)
    {
        lock (_gate)
        {
            foreach (var gone in _view.Keys.Where(t => !templates.Contains(t, StringComparer.Ordinal)).ToList())
                _view.Remove(gone);
            Trim();
        }
    }

    /// <summary>Loads every tile a view needs at its zoom and waits for them (the CLI's renders and snapshots).</summary>
    public Task LoadAsync(string template, MapRect view, MapRect bounds, double screenPerUnit)
    {
        var z = ZoomFor(screenPerUnit);
        var waits = new List<Task>();
        var wanted = new HashSet<TileKey>();
        lock (_gate)
        {
            _bounds = bounds;
            foreach (var (x, y) in TileGrid.Visible(view, bounds, TileSize, z))
            {
                var key = new TileKey(template, z, x, y);
                wanted.Add(key);
                Request(key);
                if (_pending.TryGetValue(key, out var task))
                    waits.Add(task);
            }
            _view[template] = wanted;
            Trim();
        }
        return Task.WhenAll(waits);
    }

    // Under _gate.
    private SKImage? Touch(TileKey key)
    {
        if (!_images.TryGetValue(key, out var node))
            return null;
        _order.Remove(node);
        _order.AddFirst(node);
        return node.Value.Image;
    }

    // Under _gate.
    private void Request(TileKey key)
    {
        if (_images.ContainsKey(key) || _pending.ContainsKey(key) || _missing.Contains(key) || _stop.IsCancellationRequested)
            return;
        if (_failedAt.TryGetValue(key, out var at) && DateTime.UtcNow - at < _retryAfter)
            return;
        _pending[key] = Task.Run(() => LoadAsync(key));
    }

    // Under _gate. Over the capacity, the least recently used tiles go, but never one the view on screen needs: a view
    // that needs more than the capacity (a 4K window; a floor's layer over the base) would otherwise throw out a tile
    // with each one that arrives, ask for it again at the next frame, and never finish loading (the review of
    // 2026-10-04).
    private void Trim()
    {
        var node = _order.Last;
        while (_images.Count > _capacity && node is not null)
        {
            var previous = node.Previous;
            if (!_view.Values.Any(keys => keys.Contains(node.Value.Key)))
            {
                _order.Remove(node);
                _images.Remove(node.Value.Key);
                node.Value.Image.Dispose();
            }
            node = previous;
        }
    }

    // Under _gate. One wait at a time: when it is over, the view's tiles that couldn't be had are asked for again,
    // whether or not a frame is drawn meanwhile (a map nobody touches is drawn only when something changes).
    private void RetryLater()
    {
        if (_retrying || _stop.IsCancellationRequested)
            return;
        _retrying = true;
        _ = Task.Delay(_retryAfter, _stop.Token).ContinueWith(_ => Retry(), _stop.Token,
            TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
    }

    private void Retry()
    {
        lock (_gate)
        {
            _retrying = false;
            var waiting = false;
            foreach (var key in _view.Values.SelectMany(keys => keys))
            {
                Request(key);
                // Failed a little later than the tile this wait began with: its own wait isn't over yet.
                waiting |= _failedAt.ContainsKey(key) && !_pending.ContainsKey(key);
            }
            if (waiting)
                RetryLater();
        }
    }

    private async Task LoadAsync(TileKey key)
    {
        var ct = _stop.Token;
        try
        {
            await _slots.WaitAsync(ct);
            try
            {
                // Decoded here, off the drawing thread (an encoded image would decode on its first draw), with the
                // artwork's colour treatment (ArtworkColors: receded, amber-like colours muted) applied once, so a
                // frame only copies pixels. A flat map's tile is cut from its floor, flattened whole (TilePalette).
                SKImage? image = null;
                using var encoded = _flat ? await FlatTileAsync(key, ct) : await DecodedAsync(key, ct);
                if (encoded is not null)
                {
                    using var surface = SKSurface.Create(new SKImageInfo(encoded.Width, encoded.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
                    using var paint = new SKPaint { ColorFilter = ArtworkColors.Filter };
                    surface.Canvas.Clear(SKColors.Transparent);
                    surface.Canvas.DrawImage(encoded, 0, 0, paint);
                    image = surface.Snapshot();
                }
                lock (_gate)
                {
                    // Closed while this tile was on its way: nothing is kept (it would never be let go).
                    if (ct.IsCancellationRequested)
                    {
                        image?.Dispose();
                        return;
                    }
                    _failedAt.Remove(key);
                    if (image is null)
                    {
                        _missing.Add(key);
                    }
                    else
                    {
                        _imagePixels = image.Width;
                        _images[key] = _order.AddFirst((key, image));
                        _arrived++;
                        Trim();
                    }
                }
            }
            finally
            {
                _slots.Release();
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }
        catch (Exception)
        {
            lock (_gate)
            {
                _failedAt[key] = DateTime.UtcNow;
                _failed++;
                RetryLater();
            }
        }
        finally
        {
            lock (_gate)
            {
                _pending.Remove(key);
                // Nothing arrived and nothing is on its way: the sheet stands in, and stays through later tries
                // until a tile arrives (a try that fails again must not blank the map while it runs).
                if (_arrived == 0 && _pending.Count == 0 && _failed + _missing.Count > 0)
                    _unavailable = true;
            }
        }
        if (!ct.IsCancellationRequested)
            Changed?.Invoke();
    }

    // The tile as tarkov.dev serves it, or null when it has none there.
    private async Task<SKImage?> DecodedAsync(TileKey key, CancellationToken ct)
    {
        var bytes = await _fetch(key, ct);
        if (bytes is null)
            return null;
        using var data = SKData.CreateCopy(bytes);
        return SKImage.FromEncodedData(data) ?? throw Undecodable(key);
    }

    // A file that isn't an image (a download cut short) is a failure to try again, not a tile tarkov.dev doesn't have:
    // counted as missing, it left a hole there for the whole session.
    private InvalidDataException Undecodable(TileKey key)
    {
        _undecodable?.Invoke(key);
        return new InvalidDataException($"Tile {key.Z}/{key.X}/{key.Y} is not an image.");
    }

    // A flat map's tile: its part of the floor, flattened whole. A floor that failed (a tile that couldn't be had) is
    // built again when one of its tiles is asked for again.
    private async Task<SKImage?> FlatTileAsync(TileKey key, CancellationToken ct)
    {
        Task<Dictionary<(int X, int Y), SKBitmap>> floor;
        lock (_gate)
        {
            if (!_floors.TryGetValue(key.Template, out floor!) || floor.IsFaulted || floor.IsCanceled)
            {
                var bounds = _bounds;
                _floors[key.Template] = floor = Task.Run(() => FlattenFloorAsync(key.Template, bounds, ct), ct);
            }
        }
        var tiles = await floor;
        return tiles.TryGetValue((key.X, key.Y), out var flat) ? SKImage.FromBitmap(flat) : null;
    }

    // Every tile of a floor at TilePalette.FlatZoom within the bounds, four downloads at a time, stitched, flattened
    // (TilePalette.Flatten) and cut into tiles again: rooms span tiles, so only the whole floor gives each room one
    // colour on both sides of a tile border. For The Lab: at most 48 tiles a floor (0.8–2 MB), a picture of 2048 px.
    private async Task<Dictionary<(int X, int Y), SKBitmap>> FlattenFloorAsync(string template, MapRect bounds, CancellationToken ct)
    {
        var z = TilePalette.FlatZoom;
        var keys = TileGrid.Visible(bounds, bounds, TileSize, z).Select(t => new TileKey(template, z, t.X, t.Y)).ToList();
        var sources = new SKBitmap?[keys.Count];
        var raws = new byte[]?[keys.Count];
        try
        {
            using var downloads = new SemaphoreSlim(4);
            await Task.WhenAll(keys.Select(async (key, k) =>
            {
                await downloads.WaitAsync(ct);
                try
                {
                    if (await _fetch(key, ct) is { } bytes)
                    {
                        sources[k] = SKBitmap.Decode(bytes) ?? throw Undecodable(key);
                        raws[k] = bytes;
                    }
                }
                finally
                {
                    downloads.Release();
                }
            }));
            var tiles = new Dictionary<(int X, int Y), SKBitmap>();
            if (keys.Count == 0 || sources.All(b => b is null))
                return tiles;
            var size = sources.First(b => b is not null)!.Width;
            int left = keys.Min(k => k.X), top = keys.Min(k => k.Y);
            int columns = keys.Max(k => k.X) - left + 1, rows = keys.Max(k => k.Y) - top + 1;
            using var mosaic = new SKBitmap(new SKImageInfo(columns * size, rows * size, SKColorType.Rgba8888, SKAlphaType.Premul));
            using (var canvas = new SKCanvas(mosaic))
            {
                canvas.Clear(SKColors.Transparent);
                for (var k = 0; k < keys.Count; k++)
                {
                    if (sources[k] is not { } source)
                        continue;
                    using var image = SKImage.FromBitmap(source);
                    canvas.DrawImage(image, SKRect.Create((keys[k].X - left) * size, (keys[k].Y - top) * size, size, size));
                }
            }
            using var flat = new SKBitmap(mosaic.Info);
            flat.Pixels = await HybridAsync(template, keys, raws, left, top, mosaic, ct) ?? TilePalette.Flatten(mosaic.Pixels, mosaic.Width, mosaic.Height);
            using var flatImage = SKImage.FromBitmap(flat);
            for (var k = 0; k < keys.Count; k++)
            {
                if (sources[k] is null)
                    continue;
                var tile = new SKBitmap(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul));
                using (var canvas = new SKCanvas(tile))
                {
                    canvas.Clear(SKColors.Transparent);
                    canvas.DrawImage(flatImage, SKRect.Create((keys[k].X - left) * size, (keys[k].Y - top) * size, size, size), SKRect.Create(size, size));
                }
                tiles[(keys[k].X, keys[k].Y)] = tile;
            }
            return tiles;
        }
        finally
        {
            foreach (var source in sources)
                source?.Dispose();
        }
    }

    // The floor as the community drawing on the tile frame (LabFit), or null (and why, once, to FitProblem) when the fit
    // doesn't hold: no fit for this floor's map, the drawing or the floor's tiles are not those it was made on, or the
    // drawing can't be had. The mosaic's pixels are the tiles', stitched.
    private async Task<SKColor[]?> HybridAsync(string template, List<TileKey> keys, byte[]?[] raws, int left, int top, SKBitmap mosaic, CancellationToken ct)
    {
        if (_lab is not { } fit || _drawing is null || LabFit.FloorOf(template) is not { } name || !fit.Floors.TryGetValue(name, out var floor))
            return null;
        if (TilePalette.FlatZoom != fit.Zoom || left != fit.FirstColumn || top != fit.FirstRow
            || mosaic.Width != fit.FrameWidth || mosaic.Height != fit.FrameHeight)
        {
            Problem($"The Lab's {name} tiles don't lie as the fit expects (zoom, extent or size); recoloured tiles shown");
            return null;
        }
        if (LabFit.TileSetHash(keys.Select((k, i) => (k.X, k.Y, raws[i]))) != floor.TilesHash)
        {
            Problem($"The Lab's {name} tiles changed since the fit; recoloured tiles shown (docs/UPDATES.md: redo tools/lab-fit)");
            return null;
        }
        try
        {
            Task<byte[]> bytes;
            lock (_gate)
            {
                if (_drawingBytes is not { } known || known.IsFaulted || known.IsCanceled)
                    _drawingBytes = _drawing(ct);
                bytes = _drawingBytes;
            }
            var svg = await bytes;
            using var input = new MemoryStream(svg);
            if (LabFit.CanonicalSvgHash(System.Xml.Linq.XDocument.Load(input)) != fit.SvgHash)
            {
                Problem("The Lab's drawing (Labs.svg) changed since the fit; recoloured tiles shown (docs/UPDATES.md: redo tools/lab-fit)");
                return null;
            }
            using var drawing = LabHybrid.RenderDrawing(svg, fit, floor);
            var result = LabHybrid.Compose(LabHybrid.Place(drawing, fit, floor), mosaic.Pixels,
                LabHybrid.Mask(floor.Regions, fit.FrameWidth, fit.FrameHeight));
            _hybrid = true;
            return result;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            Problem($"The Lab's drawing (Labs.svg) couldn't be loaded ({e.GetType().Name}: {e.Message}); recoloured tiles shown");
            return null;
        }
    }

    private void Problem(string text)
    {
        bool first;
        lock (_gate)
            first = _problems.Add(text);
        if (first)
            FitProblem?.Invoke(text);
    }

    public void Dispose()
    {
        _stop.Cancel();
        lock (_gate)
        {
            foreach (var (_, image) in _order)
                image.Dispose();
            _order.Clear();
            _images.Clear();
            foreach (var floor in _floors.Values.Where(f => f.IsCompletedSuccessfully))
                foreach (var tile in floor.Result.Values)
                    tile.Dispose();
            _floors.Clear();
        }
    }
}
