using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;
using Shturmap.Cli.Zones;

namespace Shturmap.Data.Tests;

// The developer CLI's zones command (tools\Shturmap.Cli\Zones): its reader of Unity's serialized files and bundles, the
// transform composition, the comparisons and the cache decision. Every file here is made up by the test itself (UnityFile
// below); no byte of the game's files is in the repository. The one test that reads a real install skips without it.
public class ZonesTests
{
    private const string Scripts = SceneZones.ScriptFile;

    // ---- LZ4 and bundles ----

    [Fact]
    public void Lz4_decodes_matches_and_long_literal_runs()
    {
        // "abc" then a match 3 back, 9 long.
        Assert.Equal("abcabcabcabc", Encoding.ASCII.GetString(Lz4.Decode([0x35, (byte)'a', (byte)'b', (byte)'c', 3, 0], 12)));
        var text = Enumerable.Range(0, 600).Select(i => (byte)('a' + i % 26)).ToArray();
        Assert.Equal(text, Lz4.Decode(UnityFile.Lz4Literals(text), text.Length));
        Assert.Throws<InvalidDataException>(() => Lz4.Decode([0x05, 9, 0], 9)); // a match before anything was written
    }

    [Fact]
    public void A_preset_bundle_names_its_scenes_once_each_in_order()
    {
        var preset = UnityFile.MonoBehaviour(0, 1, 11, "test_map.ScenesPreset",
            "aaaa", "Assets/Test/Map_Main.unity", "Assets/Test/Map_Main.unity", "Assets/Test/Map_Quests.unity", "Assets/Test/readme.txt");
        var child = UnityFile.MonoBehaviour(0, 1, 11, "test_map_child.ScenesPreset", "Assets/Test/Map_Lights.unity");
        var inner = UnityFile.Serialized([(10, SerializedFile.MonoBehaviour, preset), (11, SerializedFile.MonoBehaviour, child), (12, 142, new byte[40])],
            ["Library/test.assets"], typeTrees: true);
        var scenes = SceneZones.PresetScenes(UnityFile.Bundle(inner));
        Assert.Equal(["Assets/Test/Map_Main.unity", "Assets/Test/Map_Quests.unity", "Assets/Test/Map_Lights.unity"], scenes);
    }

    [Fact]
    public void An_lzma_bundle_is_refused_by_name()
    {
        var bundle = UnityFile.Bundle(UnityFile.Serialized([], []), blockCompression: 1);
        var e = Assert.Throws<NotSupportedException>(() => SceneZones.PresetScenes(bundle));
        Assert.Contains("LZMA", e.Message);
    }

    [Fact]
    public void Build_settings_list_the_scenes_by_level_number()
    {
        var file = SerializedFile.Read(new ArrayBytes(UnityFile.Serialized([(1, SerializedFile.BuildSettings, UnityFile.Strings("Assets/A.unity", "Assets/B ü.unity"))], [])));
        Assert.Equal(["Assets/A.unity", "Assets/B ü.unity"], SceneZones.SceneList(file));
    }

    [Fact]
    public void An_older_serialized_format_is_refused()
    {
        var bytes = UnityFile.Serialized([], []);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(8), 21);
        Assert.Throws<NotSupportedException>(() => SerializedFile.Read(new ArrayBytes(bytes)));
    }

    // ---- a level's zones ----

    // A parent at (10, 0, 5), turned 90° about y and twice as long on its x; a child 1 right and 2 up of it; the child's
    // box 0.5 along its x from its origin, 1 x 2 x 3 m.
    private static SerializedFile Level(string id = "test_zone_a ")
    {
        var s = Math.Sqrt(0.5);
        return SerializedFile.Read(new ArrayBytes(UnityFile.Serialized(
        [
            (1, SerializedFile.GameObject, UnityFile.GameObject("Parent", 2)),
            (2, SerializedFile.Transform, UnityFile.Transform(1, (0, s, 0, s), (10, 0, 5), (2, 1, 1), father: 0)),
            (3, SerializedFile.GameObject, UnityFile.GameObject("Zone object", 4, 5, 6, 7, 8, 9)),
            (4, SerializedFile.Transform, UnityFile.Transform(3, (0, 0, 0, 1), (1, 2, 0), (1, 1, 1), father: 2)),
            (5, SerializedFile.BoxCollider, UnityFile.BoxCollider(3, isTrigger: true, size: (1, 2, 3), center: (0.5, 0, 0))),
            (6, SerializedFile.MonoBehaviour, UnityFile.MonoBehaviour(3, 1, 4563, "", id)),
            (7, SerializedFile.MonoBehaviour, UnityFile.MonoBehaviour(3, 1, 530, "", id)), // a second family, the same id
            (8, SerializedFile.MonoBehaviour, UnityFile.MonoBehaviour(3, 1, 999, "", "not_a_zone")), // another script
            (9, SerializedFile.MonoBehaviour, UnityFile.MonoBehaviour(3, 2, 4563, "", "other_file")), // a script of another file
            (10, SerializedFile.MonoBehaviour, UnityFile.MonoBehaviour(3, 1, 7856, "", "")), // a blank collector
        ], [Scripts, "other.assets"])));
    }

    [Fact]
    public void A_zone_is_its_collider_through_the_whole_transform_chain()
    {
        var (zones, counts) = SceneZones.ReadLevel(Level(), 7, "Assets/Test/Map_Quests.unity");
        var z = Assert.Single(zones);
        Assert.Equal("test_zone_a ", z.Id); // the trailing space kept
        Assert.Equal([530L, 4563L], z.Families);
        Assert.Equal([6L, 7L], z.Components);
        Assert.Equal(("Zone object", 3L, 5L, 7), (z.GameObject, z.GameObjectPathId, z.Collider, z.Level));
        Assert.True(z.IsTrigger);
        Near(new V3(10, 2, 2), z.Center);
        Near(new V3(2, 2, 3), z.Size); // the child's x runs along the parent's doubled x, now the world's -z
        Near(new V3(0, 0, -1), z.Axes[0]);
        Near(new V3(1, 0, 0), z.Axes[2]);
        Assert.Equal(3, z.Top, 4);
        Assert.Equal(1, z.Bottom, 4);
        Assert.Equal(8, z.Corners.Count);
        Assert.Equal(8.5, z.Corners.Min(c => c.X), 4);
        Assert.Equal(11.5, z.Corners.Max(c => c.X), 4);
        Assert.Equal(1, z.Corners.Min(c => c.Z), 4);
        Assert.Equal((2, 1, 0, 0), (counts.ZoneComponents, counts.BlankIds, counts.Unreadable, counts.WithoutCollider));
    }

    [Fact]
    public void An_id_that_runs_past_its_object_counts_as_unreadable()
    {
        var mb = UnityFile.MonoBehaviour(1, 1, 4563, "", "cut");
        BinaryPrimitives.WriteInt32LittleEndian(mb.AsSpan(32), 4000);
        var level = SerializedFile.Read(new ArrayBytes(UnityFile.Serialized([(1, SerializedFile.GameObject, UnityFile.GameObject("A")), (2, SerializedFile.MonoBehaviour, mb)], [Scripts])));
        var (zones, counts) = SceneZones.ReadLevel(level, 0, "");
        Assert.Empty(zones);
        Assert.Equal(1, counts.Unreadable);
    }

    // ---- comparisons ----

    private static ZoneVolume Box(string id, V3 center, V3? size = null, string bundle = "test_map.bundle", int level = 7)
    {
        var s = size ?? new V3(2, 2, 2);
        IReadOnlyList<V3> edges = [new V3(s.X, 0, 0), new V3(0, s.Y, 0), new V3(0, 0, s.Z)];
        return new ZoneVolume(bundle, level, "Assets/Test/Map.unity", id, [4563], "Zone", 3, [6], 5, center, s,
            [new V3(1, 0, 0), new V3(0, 1, 0), new V3(0, 0, 1)], ZoneVolume.CornersOf(center, edges), true);
    }

    private static JsonObject TdZone(string id, double x, double y, double z, double half = 1) => new()
    {
        ["id"] = id, ["map"] = "map0000000000000000000001",
        ["position"] = new JsonObject { ["x"] = x, ["y"] = y, ["z"] = z },
        ["outline"] = new JsonArray(
            new JsonObject { ["x"] = x - half, ["y"] = y, ["z"] = z - half }, new JsonObject { ["x"] = x + half, ["y"] = y, ["z"] = z - half },
            new JsonObject { ["x"] = x + half, ["y"] = y, ["z"] = z + half }, new JsonObject { ["x"] = x - half, ["y"] = y, ["z"] = z + half }),
        ["top"] = y + 1, ["bottom"] = y - 1,
    };

    private static (IReadOnlyList<TdMap>, IReadOnlyList<TdZone>) TarkovDev()
    {
        var maps = JsonNode.Parse("""{"data":{"maps":{"map0000000000000000000001":{"id":"map0000000000000000000001","normalizedName":"test-map","scenePath":"maps/test_map.bundle"}}}}""")!;
        var tasks = new JsonObject
        {
            ["data"] = new JsonObject
            {
                ["tasks"] = new JsonObject
                {
                    ["task000000000000000000001"] = new JsonObject
                    {
                        ["id"] = "task000000000000000000001",
                        ["objectives"] = new JsonArray(new JsonObject { ["zones"] = new JsonArray(TdZone("same", 1, 2, 3), TdZone("moved", 10.5, 0, 0)) }),
                    },
                    ["task000000000000000000002"] = new JsonObject
                    {
                        ["id"] = "task000000000000000000002",
                        ["objectives"] = new JsonArray(new JsonObject { ["zones"] = new JsonArray(TdZone("same", 1, 2, 3), TdZone("missing", 0, 0, 0), TdZone("wider", 20, 0, 0, 1.5)) }),
                    },
                },
            },
        };
        return (ZoneCompare.Maps(maps), ZoneCompare.Zones(tasks));
    }

    [Fact]
    public void The_game_zones_compare_with_tarkov_devs_by_map_id_and_place()
    {
        var (maps, td) = TarkovDev();
        Assert.Equal("test_map.bundle", maps[0].Bundle);
        Assert.Equal(4, td.Count); // "same" twice, once with both tasks
        Assert.Equal(2, td.Single(z => z.Id == "same").Tasks.Count);

        var game = new[] { Box("same", new V3(1.004, 2, 3)), Box("moved", new V3(10, 0, 0)), Box("wider", new V3(20, 0, 0)), Box("extra", new V3(5, 5, 5)) };
        var (lines, stats) = ZoneCompare.AgainstTarkovDev("pve", game, maps, td);
        Assert.Equal("same place", lines.Single(l => l.Id == "same").Kind);
        var moved = lines.Single(l => l.Id == "moved");
        Assert.Equal("position or shape differs", moved.Kind);
        Assert.Equal(0.5, moved.Detail["centerMetres"]!.GetValue<double>(), 4);
        var wider = lines.Single(l => l.Id == "wider");
        Assert.Equal(0, wider.Detail["centerMetres"]!.GetValue<double>(), 4);
        Assert.Equal(Math.Sqrt(0.5), wider.Detail["footprintMetres"]!.GetValue<double>(), 4); // corner to corner
        Assert.Equal("only in the game files", lines.Single(l => l.Id == "extra").Kind);
        Assert.Equal("only in tarkov.dev", lines.Single(l => l.Id == "missing").Kind);
        var s = Assert.Single(stats);
        Assert.Equal(("test-map", 4, 3, 3, 1, 2, 2, 1), (s.Map, s.Pairs, s.PairsFound, s.Compared, s.Same, s.CentersWithin, s.FootprintsDiffer, s.GameOnlyIds));
        Assert.Equal(["missing"], s.TarkovDevOnlyIds);
    }

    [Fact]
    public void Against_the_previous_run_zones_are_new_moved_or_gone()
    {
        var before = new[] { Box("a", new V3(0, 0, 0)), Box("a", new V3(50, 0, 0)), Box("b", new V3(1, 1, 1)), Box("c", new V3(2, 2, 2)) };
        var after = new[] { Box("a", new V3(0.002, 0, 0), level: 9), Box("a", new V3(52, 0, 0)), Box("b", new V3(1, 1, 1), size: new V3(2, 3, 2)), Box("d", new V3(3, 3, 3)) };
        var lines = ZoneCompare.AgainstPrevious(before, after, b => b == "test_map.bundle" ? "test-map" : b);
        Assert.Equal(["gone c", "moved a", "moved b", "new d"], lines.Select(l => $"{l.Kind} {l.Id}").Order().ToList());
        Assert.Equal(2, lines.Single(l => l.Id == "a").Detail["movedMetres"]!.GetValue<double>(), 4);
        Assert.Equal(1, lines.Single(l => l.Id == "b").Detail["sizeChangedMetres"]!.GetValue<double>(), 4);
        Assert.All(lines, l => Assert.Equal("test-map", l.Map));
    }

    [Fact]
    public void A_zone_line_reads_back_as_written()
    {
        var z = Box("zone with ü and a space ", new V3(1.25, -2.5, 3));
        var back = ZoneJson.Read(JsonNode.Parse(ZoneJson.Line(z, new TdMap("map0000000000000000000001", "test-map", "test_map.bundle")).ToJsonString())!);
        Assert.Equal((z.Id, z.Bundle, z.Level, z.Center, z.Size, z.IsTrigger), (back.Id, back.Bundle, back.Level, back.Center, back.Size, back.IsTrigger));
        Assert.Equal(z.Corners, back.Corners);
        Assert.Equal(z.Families, back.Families);
    }

    // ---- reuse ----

    private static readonly DateTime When = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static JsonObject Manifest(int reader = ZoneCache.ReaderVersion) => new()
    {
        ["reader"] = reader,
        ["bundles"] = new JsonArray("maps\\a.bundle"),
        ["files"] = new JsonArray(new FileStamp("maps\\a.bundle", 100, When, "aa").ToJson(), new FileStamp("level7", 2000, When, "bb").ToJson()),
        ["tarkovDev"] = new JsonArray(new JsonObject { ["mode"] = "pve", ["path"] = "pve_tasks.json", ["sha256"] = "cc" }),
    };

    [Fact]
    public void Unchanged_files_reuse_the_previous_zones_and_any_change_reads_again()
    {
        FileStamp? Same(string p) => p == "level7" ? new FileStamp(p, 2000, When, null) : new FileStamp(p, 100, When, null);
        string[] bundles = ["maps\\a.bundle"];

        Assert.False(ZoneCache.GameFiles(null, bundles, Same).Reuse);
        Assert.True(ZoneCache.GameFiles(Manifest(), bundles, Same).Reuse);
        Assert.False(ZoneCache.GameFiles(Manifest(reader: 0), bundles, Same).Reuse);
        Assert.Contains("map bundles", ZoneCache.GameFiles(Manifest(), ["maps\\a.bundle", "maps\\b.bundle"], Same).Why);
        Assert.Contains("level7", ZoneCache.GameFiles(Manifest(), bundles, p => p == "level7" ? Same(p)! with { LastWriteUtc = When.AddSeconds(1) } : Same(p)).Why);
        Assert.Contains("level7 is gone", ZoneCache.GameFiles(Manifest(), bundles, p => p == "level7" ? null : Same(p)).Why);

        // --verify: the same size and time, another content.
        Assert.True(ZoneCache.GameFiles(Manifest(), bundles, Same, p => p == "level7" ? "bb" : "aa").Reuse);
        var (reuse, why) = ZoneCache.GameFiles(Manifest(), bundles, Same, p => p == "level7" ? "ff" : "aa");
        Assert.False(reuse);
        Assert.Contains("SHA-256", why);
    }

    [Fact]
    public void The_comparison_is_redone_only_when_tarkov_devs_files_changed()
    {
        Assert.True(ZoneCache.SameTarkovDev(Manifest(), [("pve", new FileStamp("pve_tasks.json", 1, When, "cc"))]));
        Assert.False(ZoneCache.SameTarkovDev(Manifest(), [("pve", new FileStamp("pve_tasks.json", 1, When, "dd"))]));
        Assert.False(ZoneCache.SameTarkovDev(Manifest(), [("pve", new FileStamp("pve_tasks.json", 1, When, "cc")), ("regular", new FileStamp("regular_tasks.json", 1, When, "ee"))]));
        Assert.False(ZoneCache.SameTarkovDev(null, [("pve", new FileStamp("pve_tasks.json", 1, When, "cc"))]));
    }

    // ---- the real install, where there is one ----

    [Fact]
    public void A_real_install_reads_without_error()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Skip("The game is installed on Windows only.");
        var data = new[]
        {
            Environment.GetEnvironmentVariable("SHTURMAP_GAME_FOLDER"),
            @"C:\Program Files (x86)\Steam\steamapps\common\Escape from Tarkov\build",
            @"C:\Battlestate Games\EFT",
        }.Where(f => !string.IsNullOrEmpty(f)).Select(f => Path.Combine(f!, "EscapeFromTarkov_Data")).FirstOrDefault(Directory.Exists);
        if (data is null)
            Assert.Skip("No game install on this PC (SHTURMAP_GAME_FOLDER names one elsewhere).");
        var running = System.Diagnostics.Process.GetProcessesByName("EscapeFromTarkov");
        foreach (var p in running)
            p.Dispose();
        if (running.Length > 0)
            Assert.Skip("The game is running: its files are read only while it is closed.");

        using var ggm = new FileBytes(Path.Combine(data, "globalgamemanagers"));
        var scenes = SceneZones.SceneList(SerializedFile.Read(ggm));
        Assert.NotEmpty(scenes);
        var index = scenes.Select((s, i) => (s, i)).GroupBy(x => x.s).ToDictionary(g => g.Key, g => g.First().i);
        var levels = Directory.EnumerateFiles(Path.Combine(data, "StreamingAssets", "Windows", "maps"), "*.bundle")
            .Select(b => SceneZones.PresetScenes(File.ReadAllBytes(b)).Where(index.ContainsKey).Select(s => index[s]).ToList())
            .ToList();
        Assert.Contains(levels, l => l.Count > 0); // a developer's preset may name scenes the build left out
        var smallest = levels.Where(l => l.Count > 0).MinBy(l => l.Count)!;
        foreach (var level in smallest)
        {
            using var f = new FileBytes(Path.Combine(data, $"level{level}"));
            var (_, counts) = SceneZones.ReadLevel(SerializedFile.Read(f), level, scenes[level]);
            Assert.Equal(0, counts.Unreadable);
        }
    }

    private static void Near(V3 expected, V3 actual) => Assert.True(V3.Distance(expected, actual) < 1e-5, $"expected {expected}, was {actual}");

    /// <summary>Made-up Unity files: a serialized file (format 23) and a UnityFS bundle (format 8, LZ4), with the native layouts the reader expects.</summary>
    private static class UnityFile
    {
        public static byte[] Serialized(IReadOnlyList<(long PathId, int ClassId, byte[] Data)> objects, IReadOnlyList<string> externals, bool typeTrees = false)
        {
            var classes = objects.Select(o => o.ClassId).Distinct().ToList();
            var meta = new Writer(48);
            meta.CString("6000.0.0f1");
            meta.Int32(19);
            meta.Byte(typeTrees ? (byte)1 : (byte)0);
            meta.Int32(classes.Count);
            foreach (var c in classes)
            {
                meta.Int32(c);
                meta.Byte(0);
                meta.Int16(-1);
                if (c == SerializedFile.MonoBehaviour)
                    meta.Zeros(16);
                meta.Zeros(16);
                if (typeTrees)
                {
                    meta.Zeros(16); // content hash
                    meta.Int32(4 + 4 + 4 + 4 + 32 + 4);
                    meta.Raw("mhtt"u8);
                    meta.Int32(23);
                    meta.Int32(1);
                    meta.Int32(4);
                    meta.Zeros(32 + 4);
                    meta.Int32(0); // dependencies
                }
            }
            meta.Int32(objects.Count);
            meta.Align4();
            var data = new MemoryStream();
            var starts = new List<long>();
            foreach (var o in objects)
            {
                while (data.Length % 8 != 0)
                    data.WriteByte(0);
                starts.Add(data.Length);
                data.Write(o.Data);
            }
            for (var i = 0; i < objects.Count; i++)
            {
                meta.Int64(objects[i].PathId);
                meta.Int64(starts[i]);
                meta.Int32(objects[i].Data.Length);
                meta.Int32(classes.IndexOf(objects[i].ClassId));
            }
            meta.Int32(0); // script types
            meta.Int32(externals.Count);
            foreach (var e in externals)
            {
                meta.CString("");
                meta.Zeros(16 + 4);
                meta.CString(e);
            }
            meta.Int32(0); // ref types
            var metaBytes = meta.ToArray();
            var dataOffset = (48 + metaBytes.Length + 15) & ~15;
            var file = new byte[dataOffset + data.Length];
            BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(8), 23);
            BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(20), (uint)metaBytes.Length);
            BinaryPrimitives.WriteInt64BigEndian(file.AsSpan(24), file.Length);
            BinaryPrimitives.WriteInt64BigEndian(file.AsSpan(32), dataOffset);
            metaBytes.CopyTo(file, 48);
            data.ToArray().CopyTo(file, dataOffset);
            return file;
        }

        public static byte[] Bundle(byte[] inner, int blockCompression = 3)
        {
            var info = new MemoryStream();
            void BE32(MemoryStream m, int v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32BigEndian(b, v); m.Write(b); }
            void BE64(MemoryStream m, long v) { Span<byte> b = stackalloc byte[8]; BinaryPrimitives.WriteInt64BigEndian(b, v); m.Write(b); }
            var block = blockCompression == 0 ? inner : Lz4Literals(inner);
            info.Write(new byte[16]);
            BE32(info, 1);
            BE32(info, inner.Length);
            BE32(info, block.Length);
            info.Write([0, (byte)blockCompression]);
            BE32(info, 1);
            BE64(info, 0);
            BE64(info, inner.Length);
            BE32(info, 4);
            info.Write("CAB-test\0"u8);
            var infoBytes = info.ToArray();
            var packedInfo = Lz4Literals(infoBytes);

            var head = new MemoryStream();
            head.Write("UnityFS\0"u8);
            BE32(head, 8);
            head.Write("5.x.x\0"u8);
            head.Write("6000.0.0f1\0"u8);
            BE64(head, 0);
            BE32(head, packedInfo.Length);
            BE32(head, infoBytes.Length);
            BE32(head, 0x200 | 0x40 | 3);
            while (head.Length % 16 != 0)
                head.WriteByte(0);
            head.Write(packedInfo);
            while (head.Length % 16 != 0)
                head.WriteByte(0);
            head.Write(block);
            return head.ToArray();
        }

        /// <summary>An LZ4 block of literals only (valid, if no smaller).</summary>
        public static byte[] Lz4Literals(byte[] bytes)
        {
            var m = new MemoryStream();
            var n = bytes.Length;
            m.WriteByte((byte)(Math.Min(n, 15) << 4));
            if (n >= 15)
            {
                var rest = n - 15;
                for (; rest >= 255; rest -= 255)
                    m.WriteByte(255);
                m.WriteByte((byte)rest);
            }
            m.Write(bytes);
            return m.ToArray();
        }

        public static byte[] Strings(params string[] values)
        {
            var w = new Writer();
            w.Int32(values.Length);
            foreach (var v in values)
                w.String(v);
            return w.ToArray();
        }

        public static byte[] GameObject(string name, params long[] components)
        {
            var w = new Writer();
            w.Int32(components.Length);
            foreach (var c in components)
            {
                w.Int32(0);
                w.Int64(c);
            }
            w.Int32(0); // layer
            w.String(name);
            w.Int16(0); // tag
            w.Byte(1); // active
            return w.ToArray();
        }

        public static byte[] Transform(long go, (double X, double Y, double Z, double W) q, (double X, double Y, double Z) p, (double X, double Y, double Z) s, long father)
        {
            var w = new Writer();
            w.Int32(0);
            w.Int64(go);
            foreach (var v in new[] { q.X, q.Y, q.Z, q.W, p.X, p.Y, p.Z, s.X, s.Y, s.Z })
                w.Single((float)v);
            w.Int32(0); // children
            w.Int32(0);
            w.Int64(father);
            return w.ToArray();
        }

        public static byte[] BoxCollider(long go, bool isTrigger, (double X, double Y, double Z) size, (double X, double Y, double Z) center)
        {
            var b = new byte[64];
            BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(4), go);
            b[12] = 1;
            b[36] = isTrigger ? (byte)1 : (byte)0;
            var at = 40;
            foreach (var v in new[] { size.X, size.Y, size.Z, center.X, center.Y, center.Z })
            {
                BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(at), (float)v);
                at += 4;
            }
            return b;
        }

        public static byte[] MonoBehaviour(long go, int scriptFile, long script, string name, params string[] strings)
        {
            var w = new Writer();
            w.Int32(0);
            w.Int64(go);
            w.Byte(1);
            w.Align4();
            w.Int32(scriptFile);
            w.Int64(script);
            w.String(name);
            foreach (var s in strings)
                w.String(s);
            w.Int32(0);
            return w.ToArray();
        }

        private sealed class Writer(long origin = 0)
        {
            private readonly MemoryStream m = new();

            public void Byte(byte v) => m.WriteByte(v);
            public void Zeros(int n) => m.Write(new byte[n]);
            public void Raw(ReadOnlySpan<byte> b) => m.Write(b);
            public void Int16(short v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteInt16LittleEndian(b, v); m.Write(b); }
            public void Int32(int v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, v); m.Write(b); }
            public void Int64(long v) { Span<byte> b = stackalloc byte[8]; BinaryPrimitives.WriteInt64LittleEndian(b, v); m.Write(b); }
            public void Single(float v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteSingleLittleEndian(b, v); m.Write(b); }
            public void CString(string s) { m.Write(Encoding.UTF8.GetBytes(s)); m.WriteByte(0); }

            public void String(string s)
            {
                var bytes = Encoding.UTF8.GetBytes(s);
                Int32(bytes.Length);
                m.Write(bytes);
                Align4();
            }

            public void Align4()
            {
                while ((origin + m.Length) % 4 != 0)
                    m.WriteByte(0);
            }

            public byte[] ToArray() => m.ToArray();
        }
    }
}
