using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace Shturmap.Game.Screenshots;

/// <summary>
/// A few of Windows' recognition engines of one language, read with side by side (the speed round, owner, 2026-11-04,
/// decision page: D3 A; docs/DESIGN.md §2, "Reading speed"). One engine refuses a second reading while one runs ("Another
/// RecognizeAsync operation is already running"), so each reading takes an engine of its own for its time; a band's
/// preparation (cut, enlarged, framed, copied for the recognition) is done on the same worker, and PaddleOCR's readings
/// take a place too (<see cref="RunAsync{T}"/>), so the readings keep to <see cref="Capacity"/> threads at once (the cells'
/// own steps run beside them on one more), the game running on the same PC. The engines are made as the readings ask for them, the first at once (it says
/// whether the language has a recognition at all).
/// </summary>
internal sealed class OcrPool
{
    /// <summary>
    /// How many engines read at once: two (measured with shturmap-cli desk, Release, on the layout round's eighteen
    /// pictures, 2026-11-04). Windows' recognitions slow each other almost in proportion: one took 2.4 to 2.8 ms with one
    /// engine, 3.6 to 4.3 ms with two, 5.4 to 6.8 with three, 6.9 to 7.9 with four, so a second engine wins only what is
    /// done beside the recognition (the bands' preparation, PaddleOCR's reading, the pixel checks; the cells' median 808 →
    /// 716 ms a picture) and a third or fourth nothing, while each takes another core from the game on the same PC
    /// (docs/DESIGN.md §2, "Reading speed").
    /// </summary>
    internal const int DefaultSize = 2;

    /// <summary>The size a pool made from now on has (shturmap-cli desk --ocr-engines, for measuring; the app's is
    /// <see cref="DefaultSize"/>).</summary>
    internal static int Size { get; set; } = DefaultSize;

    private readonly Language _language;
    private readonly Stack<OcrEngine> _free = new();
    private readonly SemaphoreSlim _slots;
    private readonly object _gate = new();
    private long _reads;

    private OcrPool(OcrEngine first, int size)
    {
        First = first;
        _language = first.RecognizerLanguage;
        _free.Push(first);
        Capacity = Math.Max(1, size);
        _slots = new SemaphoreSlim(Capacity, Capacity);
    }

    /// <summary>A pool of the given engine's language (null for none).</summary>
    public static OcrPool? Of(OcrEngine? first) => first is null ? null : new OcrPool(first, Size);

    /// <summary>The first engine (its language says the pool's).</summary>
    public OcrEngine First { get; }

    /// <summary>How many engines this pool reads with at once.</summary>
    public int Capacity { get; }

    /// <summary>How many readings the pool has made since it was made (a measuring aid: shturmap-cli desk prints the
    /// readings a picture took; never shown to a player).</summary>
    public long Reads => Interlocked.Read(ref _reads);

    /// <summary>
    /// The recognition of what <paramref name="prepare"/> gives, on an engine of its own and on a worker of the pool (never
    /// the caller's thread, whatever it is): the band's preparation and the recognition together take one of the pool's
    /// places.
    /// </summary>
    public Task<OcrResult> RecognizeAsync(Func<SoftwareBitmap> prepare, CancellationToken ct) =>
        UseAsync(async recognize =>
        {
            using var soft = prepare();
            return await recognize(soft).ConfigureAwait(false);
        }, ct);

    /// <summary>
    /// <paramref name="work"/> on a worker of the pool with an engine of its own, which it may read with more than once (a
    /// count band read plain and then by its brightest channel, from one enlargement): one of the pool's places for its time.
    /// </summary>
    public async Task<T> UseAsync<T>(Func<Func<SoftwareBitmap, Task<OcrResult>>, Task<T>> work, CancellationToken ct)
    {
        await _slots.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await Task.Run(async () =>
            {
                var engine = Rent();
                try
                {
                    return await work(soft =>
                    {
                        Interlocked.Increment(ref _reads);
                        return engine.RecognizeAsync(soft).AsTask(ct);
                    }).ConfigureAwait(false);
                }
                finally
                {
                    Return(engine);
                }
            }, ct).ConfigureAwait(false);
        }
        finally
        {
            _slots.Release();
        }
    }

    /// <summary>Another reader's work (PaddleOCR's reading of a band) in one of the pool's places, so the reading as a whole
    /// keeps to <see cref="Capacity"/> threads.</summary>
    public async Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken ct)
    {
        await _slots.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await Task.Run(work, ct).ConfigureAwait(false);
        }
        finally
        {
            _slots.Release();
        }
    }

    // An engine no reading is using; a new one when all are (never more than the places, which the slots keep).
    private OcrEngine Rent()
    {
        lock (_gate)
        {
            if (_free.TryPop(out var engine))
                return engine;
        }
        return OcrEngine.TryCreateFromLanguage(_language) ?? throw new InvalidOperationException("The recognition's language is gone");
    }

    private void Return(OcrEngine engine)
    {
        lock (_gate)
            _free.Push(engine);
    }
}
