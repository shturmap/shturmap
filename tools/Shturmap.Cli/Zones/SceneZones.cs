using System.Buffers.Binary;
using System.Text;

namespace Shturmap.Cli.Zones;

internal readonly record struct V3(double X, double Y, double Z)
{
    public static V3 operator +(V3 a, V3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static V3 operator -(V3 a, V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static V3 operator *(V3 a, double k) => new(a.X * k, a.Y * k, a.Z * k);
    public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
    public static double Distance(V3 a, V3 b) => (a - b).Length;
}

/// <summary>A Transform's matrix (rotation and scale in the 3x3 part, position in the last column), composed with its parents'.</summary>
internal readonly struct Affine
{
    private readonly double[] m; // row-major 3x4

    private Affine(double[] m) => this.m = m;

    public static Affine Identity => new([1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0]);

    /// <summary>Unity's local position, rotation (x, y, z, w) and scale: translation · rotation · scale.</summary>
    public static Affine FromTrs(V3 p, (double X, double Y, double Z, double W) q, V3 s)
    {
        var (x, y, z, w) = q;
        double[] r =
        [
            1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w),
            2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w),
            2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y),
        ];
        double[] sc = [s.X, s.Y, s.Z];
        double[] pc = [p.X, p.Y, p.Z];
        var m = new double[12];
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
                m[i * 4 + j] = r[i * 3 + j] * sc[j];
            m[i * 4 + 3] = pc[i];
        }
        return new Affine(m);
    }

    /// <summary>This (the parent) applied after <paramref name="local"/>.</summary>
    public Affine Then(Affine local)
    {
        var o = new double[12];
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 4; j++)
            {
                var v = j == 3 ? m[i * 4 + 3] : 0;
                for (var k = 0; k < 3; k++)
                    v += m[i * 4 + k] * local.m[k * 4 + j];
                o[i * 4 + j] = v;
            }
        }
        return new Affine(o);
    }

    public V3 Apply(V3 p) => new(
        m[0] * p.X + m[1] * p.Y + m[2] * p.Z + m[3],
        m[4] * p.X + m[5] * p.Y + m[6] * p.Z + m[7],
        m[8] * p.X + m[9] * p.Y + m[10] * p.Z + m[11]);

    /// <summary>Where the local axis <paramref name="k"/> (scaled) points in the world.</summary>
    public V3 Column(int k) => new(m[k], m[4 + k], m[8 + k]);
}

/// <summary>
/// One quest zone's box as the game's scene authors it: the zone component's id (exact bytes, spaces kept), the
/// families (script PathIDs) that carry it on that GameObject, and its BoxCollider in world coordinates (Unity's own axes:
/// x not negated, as tarkov.dev's JSON has them).
/// </summary>
internal sealed record ZoneVolume(
    string Bundle,
    int Level,
    string Scene,
    string Id,
    IReadOnlyList<long> Families,
    string GameObject,
    long GameObjectPathId,
    IReadOnlyList<long> Components,
    long Collider,
    V3 Center,
    V3 Size,
    IReadOnlyList<V3> Axes,
    IReadOnlyList<V3> Corners,
    bool IsTrigger)
{
    public double Top => Corners.Max(c => c.Y);
    public double Bottom => Corners.Min(c => c.Y);

    /// <summary>The box's eight corners: the center plus or minus half of each world edge, x varying slowest.</summary>
    public static IReadOnlyList<V3> CornersOf(V3 center, IReadOnlyList<V3> edges)
    {
        var corners = new List<V3>(8);
        foreach (var a in (int[])[-1, 1])
            foreach (var b in (int[])[-1, 1])
                foreach (var c in (int[])[-1, 1])
                    corners.Add(center + edges[0] * (a / 2.0) + edges[1] * (b / 2.0) + edges[2] * (c / 2.0));
        return corners;
    }
}

/// <summary>What a level's reading found besides its zones, for the summary.</summary>
internal sealed record LevelCounts(int ZoneComponents, int BlankIds, int Unreadable, int WithoutCollider);

/// <summary>
/// Reading quest zones out of the game's scene files, by their native layouts (the scenes carry no type trees): the
/// build's scene list, the map preset bundles' scene paths, and per level the zone components, their GameObject,
/// Transform chain and BoxCollider. The families and the id's place are as the feasibility check of 2026-12-11 found
/// them for this game build; a patch can move them, and the summary then shows no or fewer zones.
/// </summary>
internal static class SceneZones
{
    /// <summary>The zone components' scripts: MonoBehaviours whose script is one of these PathIDs in globalgamemanagers.assets.</summary>
    public static readonly IReadOnlyList<long> Families = [530, 4563, 7856, 8161];

    public const string ScriptFile = "globalgamemanagers.assets";

    /// <summary>globalgamemanagers' BuildSettings scene paths: index N is the file levelN.</summary>
    public static IReadOnlyList<string> SceneList(SerializedFile globalGameManagers)
    {
        var settings = globalGameManagers.Objects.FirstOrDefault(o => o.ClassId == SerializedFile.BuildSettings)
                       ?? throw new InvalidDataException("globalgamemanagers holds no BuildSettings");
        var bytes = globalGameManagers.Bytes(settings);
        var r = new SerializedFile.Reader(bytes);
        var scenes = new string[r.Count()];
        for (var i = 0; i < scenes.Length; i++)
            scenes[i] = r.String();
        return scenes;
    }

    /// <summary>
    /// The scene paths a map preset bundle's presets name (EFT.ScenesPreset's resource keys, its root preset and the
    /// children stored with it), in order, each once: every length-prefixed string in its MonoBehaviours that starts
    /// "Assets/" and ends ".unity".
    /// </summary>
    public static IReadOnlyList<string> PresetScenes(byte[] bundle)
    {
        var scenes = new List<string>();
        foreach (var (_, bytes) in UnityBundle.Files(bundle))
        {
            SerializedFile file;
            try
            {
                file = SerializedFile.Read(new ArrayBytes(bytes));
            }
            catch (Exception e) when (e is InvalidDataException or NotSupportedException)
            {
                continue; // a resource file beside the serialized one
            }
            foreach (var o in file.Objects.Where(o => o.ClassId == SerializedFile.MonoBehaviour))
            {
                var data = file.Bytes(o);
                for (var p = 0; p + 4 <= data.Length; p += 4)
                {
                    var n = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(p));
                    if (n < 14 || n > 1024 || p + 4 + n > data.Length)
                        continue;
                    var s = data.AsSpan(p + 4, n);
                    if (!s.StartsWith("Assets/"u8) || !s.EndsWith(".unity"u8))
                        continue;
                    var path = Encoding.UTF8.GetString(s);
                    if (!scenes.Contains(path))
                        scenes.Add(path);
                    p += (n + 3) & ~3;
                }
            }
        }
        return scenes;
    }

    /// <summary>A level's zones: one per zone id on a GameObject and BoxCollider of it.</summary>
    public static (IReadOnlyList<ZoneVolume> Zones, LevelCounts Counts) ReadLevel(SerializedFile level, int index, string scene)
    {
        var script = level.Externals.Select((path, i) => (path, i)).Where(e => e.path == ScriptFile).Select(e => e.i + 1).ToHashSet();
        var found = new List<(long Component, long GameObject, long Family, string Id)>();
        int blank = 0, unreadable = 0;
        foreach (var o in level.Objects)
        {
            if (o.ClassId != SerializedFile.MonoBehaviour || o.Size < 36)
                continue;
            var head = level.Bytes(o, 32);
            var file = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(16));
            var family = BinaryPrimitives.ReadInt64LittleEndian(head.AsSpan(20));
            if (!script.Contains(file) || !Families.Contains(family))
                continue;
            try
            {
                var r = new SerializedFile.Reader(level.Bytes(o, 4096));
                r.Int32();
                var go = r.Int64();
                r.Byte(); // enabled
                r.Align4();
                r.Int32();
                r.Int64();
                r.String(); // m_Name
                var id = r.String();
                if (id.Length == 0)
                    blank++;
                else
                    found.Add((o.PathId, go, family, id));
            }
            catch (Exception e) when (e is InvalidDataException or DecoderFallbackException)
            {
                unreadable++;
            }
        }

        var worlds = new Dictionary<long, Affine>();
        var zones = new List<ZoneVolume>();
        var withoutCollider = 0;
        foreach (var g in found.GroupBy(f => (f.GameObject, f.Id)).OrderBy(g => g.Min(f => f.Component)))
        {
            var (name, components) = ReadGameObject(level, g.Key.GameObject);
            var transform = components.Select(level.Find).FirstOrDefault(c => c?.ClassId == SerializedFile.Transform);
            var colliders = components.Select(level.Find).Where(c => c?.ClassId == SerializedFile.BoxCollider).Select(c => c!).ToList();
            if (transform is null || colliders.Count == 0)
            {
                withoutCollider++;
                continue;
            }
            var world = World(level, transform.PathId, worlds);
            foreach (var c in colliders)
            {
                var bytes = level.Bytes(c);
                if (bytes.Length < 64)
                    throw new InvalidDataException($"BoxCollider {c.PathId} of {bytes.Length} bytes");
                var size = Vec(bytes, bytes.Length - 24);
                var center = world.Apply(Vec(bytes, bytes.Length - 12));
                double[] local = [size.X, size.Y, size.Z];
                var edges = Enumerable.Range(0, 3).Select(k => world.Column(k) * local[k]).ToList();
                var lengths = edges.Select(e => e.Length).ToList();
                var axes = Enumerable.Range(0, 3).Select(k =>
                {
                    var col = world.Column(k);
                    return col.Length == 0 ? col : col * (1 / col.Length);
                }).ToList();
                zones.Add(new ZoneVolume("", index, scene, g.Key.Id, g.Select(f => f.Family).Distinct().Order().ToList(), name, g.Key.GameObject,
                    g.Select(f => f.Component).Order().ToList(), c.PathId, center, new V3(lengths[0], lengths[1], lengths[2]), axes,
                    ZoneVolume.CornersOf(center, edges), bytes[36] != 0));
            }
        }
        return (zones, new LevelCounts(found.Count, blank, unreadable, withoutCollider));
    }

    private static V3 Vec(byte[] b, int at) => new(
        BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(at)),
        BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(at + 4)),
        BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(at + 8)));

    private static (string Name, IReadOnlyList<long> Components) ReadGameObject(SerializedFile level, long pathId)
    {
        var o = level.Find(pathId) ?? throw new InvalidDataException($"GameObject {pathId} is not in the level");
        var r = new SerializedFile.Reader(level.Bytes(o));
        var components = new List<long>();
        for (var n = r.Count(); n > 0; n--)
        {
            var file = r.Int32();
            var id = r.Int64();
            if (file == 0)
                components.Add(id);
        }
        r.UInt32(); // layer
        return (r.String(), components);
    }

    /// <summary>A Transform's world matrix: its parents' (m_Father, up to the root) applied after its own.</summary>
    internal static Affine World(SerializedFile level, long transform, Dictionary<long, Affine> known)
    {
        var chain = new List<(long Id, Affine Local)>();
        var at = transform;
        while (at != 0 && !known.ContainsKey(at))
        {
            if (chain.Count > 4096)
                throw new InvalidDataException($"Transform {transform}'s parents run in a circle");
            var o = level.Find(at) ?? throw new InvalidDataException($"Transform {at} is not in the level");
            var r = new SerializedFile.Reader(level.Bytes(o));
            r.Int32();
            r.Int64(); // m_GameObject
            var q = (r.Single(), r.Single(), r.Single(), r.Single());
            var p = new V3(r.Single(), r.Single(), r.Single());
            var s = new V3(r.Single(), r.Single(), r.Single());
            r.Skip(r.Count() * 12); // m_Children
            var fatherFile = r.Int32();
            var father = r.Int64();
            if (fatherFile != 0)
                throw new InvalidDataException($"Transform {at}'s parent is in another file");
            chain.Add((at, Affine.FromTrs(p, q, s)));
            at = father;
        }
        var world = at == 0 ? Affine.Identity : known[at];
        for (var i = chain.Count - 1; i >= 0; i--)
        {
            world = world.Then(chain[i].Local);
            known[chain[i].Id] = world;
        }
        return known[transform];
    }
}
