using System.Buffers.Binary;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Shturmap.Cli.Zones;

/// <summary>Random reads of a file or of bytes in memory: what the readers below take, so tests hand them made-up bytes.</summary>
internal interface IBytes
{
    long Length { get; }

    /// <summary>Fills <paramref name="into"/> from <paramref name="offset"/>; throws past the end.</summary>
    void Read(long offset, Span<byte> into);
}

internal sealed class ArrayBytes(byte[] bytes) : IBytes
{
    public long Length => bytes.Length;

    public void Read(long offset, Span<byte> into)
    {
        if (offset < 0 || offset + into.Length > bytes.Length)
            throw new InvalidDataException($"read of {into.Length} bytes at {offset} runs past the end ({bytes.Length})");
        bytes.AsSpan((int)offset, into.Length).CopyTo(into);
    }
}

/// <summary>
/// A game file opened for reading only, shared for reading, writing and deleting, so it never stands in the way of the
/// game or its updater; nothing is ever written, locked or mapped.
/// </summary>
internal sealed class FileBytes : IBytes, IDisposable
{
    private readonly SafeFileHandle handle;

    public FileBytes(string path)
    {
        handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        Length = RandomAccess.GetLength(handle);
    }

    public long Length { get; }

    public void Read(long offset, Span<byte> into)
    {
        if (offset < 0 || offset + into.Length > Length)
            throw new InvalidDataException($"read of {into.Length} bytes at {offset} runs past the end ({Length})");
        while (into.Length > 0)
        {
            var n = RandomAccess.Read(handle, into, offset);
            if (n <= 0)
                throw new InvalidDataException($"the file ended at {offset}");
            into = into[n..];
            offset += n;
        }
    }

    /// <summary>The whole file's SHA-256, read in 1 MiB pieces.</summary>
    public string Sha256()
    {
        using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        var buffer = new byte[1 << 20];
        for (long at = 0; at < Length;)
        {
            var n = (int)Math.Min(buffer.Length, Length - at);
            Read(at, buffer.AsSpan(0, n));
            hash.AppendData(buffer, 0, n);
            at += n;
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    public void Dispose() => handle.Dispose();
}

/// <summary>An object in a serialized file's table: its id, where its bytes are (from the file's start) and its class.</summary>
internal sealed record UnityObject(long PathId, long Offset, uint Size, int ClassId);

/// <summary>
/// A Unity serialized file (format 22 or later, as Unity 6 writes them): the header, the type table (skipped, type trees
/// included), the object table and the external files. Only what the zones command needs; no object is decoded here.
/// </summary>
internal sealed class SerializedFile
{
    public const int GameObject = 1, Transform = 4, BoxCollider = 65, MonoBehaviour = 114, BuildSettings = 141;

    private readonly IBytes source;
    private readonly Dictionary<long, UnityObject> byId;

    private SerializedFile(IBytes source, int format, string unityVersion, List<UnityObject> objects, List<string> externals)
    {
        this.source = source;
        Format = format;
        UnityVersion = unityVersion;
        Objects = objects;
        Externals = externals;
        byId = objects.ToDictionary(o => o.PathId);
    }

    public int Format { get; }
    public string UnityVersion { get; }
    public IReadOnlyList<UnityObject> Objects { get; }

    /// <summary>The external files a pointer's file index names (index 1 is the first).</summary>
    public IReadOnlyList<string> Externals { get; }

    public UnityObject? Find(long pathId) => byId.GetValueOrDefault(pathId);

    public byte[] Bytes(UnityObject o) => Bytes(o, (int)o.Size);

    /// <summary>The first <paramref name="count"/> bytes of an object (all of it when it is smaller).</summary>
    public byte[] Bytes(UnityObject o, int count)
    {
        var bytes = new byte[Math.Min(count, (int)o.Size)];
        source.Read(o.Offset, bytes);
        return bytes;
    }

    public static SerializedFile Read(IBytes source)
    {
        Span<byte> head = stackalloc byte[48];
        if (source.Length < 48)
            throw new InvalidDataException("too short for a serialized file");
        source.Read(0, head);
        var format = (int)BinaryPrimitives.ReadUInt32BigEndian(head[8..]);
        if (format < 22 || format > 23)
            throw new NotSupportedException($"serialized-file format {format}: this reader knows 22 and 23 (Unity 2022 to 6)");
        if (head[16] != 0)
            throw new NotSupportedException("a big-endian serialized file");
        var metadataSize = BinaryPrimitives.ReadUInt32BigEndian(head[20..]);
        var fileSize = BinaryPrimitives.ReadInt64BigEndian(head[24..]);
        var dataOffset = BinaryPrimitives.ReadInt64BigEndian(head[32..]);
        if (fileSize > source.Length || dataOffset > source.Length || 48 + metadataSize > source.Length)
            throw new InvalidDataException("the header's sizes run past the file");

        var meta = new byte[metadataSize];
        source.Read(48, meta);
        var r = new Reader(meta, 48);
        var unityVersion = r.CString();
        r.Int32(); // target platform
        var typeTrees = r.Byte() != 0;
        var types = new int[r.Count()];
        for (var i = 0; i < types.Length; i++)
        {
            var classId = r.Int32();
            r.Byte(); // stripped
            r.Int16(); // script type index
            if (classId == MonoBehaviour)
                r.Skip(16); // script id
            r.Skip(16); // old type hash
            if (typeTrees)
            {
                if (format >= 23)
                {
                    r.Skip(16); // the tree's content hash
                    r.Skip(r.Count()); // the tree, its size given ("mhtt", format, nodes, strings)
                }
                else
                {
                    var nodes = r.Count();
                    var strings = r.Count();
                    r.Skip(nodes * 32 + strings);
                }
                r.Skip(r.Count() * 4); // type dependencies
            }
            types[i] = classId;
        }

        var objects = new List<UnityObject>(r.Count());
        r.Align4();
        for (var i = objects.Capacity; i > 0; i--)
        {
            var pathId = r.Int64();
            var start = r.Int64();
            var size = r.UInt32();
            var type = r.Int32();
            if (type < 0 || type >= types.Length)
                throw new InvalidDataException($"object {pathId} names type {type} of {types.Length}");
            if (dataOffset + start + size > source.Length)
                throw new InvalidDataException($"object {pathId} runs past the file");
            objects.Add(new UnityObject(pathId, dataOffset + start, size, types[type]));
        }

        for (var i = r.Count(); i > 0; i--) // script types
        {
            r.Int32();
            r.Align4();
            r.Int64();
        }

        var externals = new List<string>();
        for (var i = r.Count(); i > 0; i--)
        {
            r.CString();
            r.Skip(16 + 4); // guid, type
            externals.Add(r.CString());
        }
        return new SerializedFile(source, format, unityVersion, objects, externals);
    }

    /// <summary>Little-endian reads over a span, aligned as the file is (<paramref name="origin"/>: the span's place in it).</summary>
    internal ref struct Reader(ReadOnlySpan<byte> bytes, long origin = 0)
    {
        private readonly ReadOnlySpan<byte> bytes = bytes;
        public int Position;

        private ReadOnlySpan<byte> Take(int n)
        {
            if (n < 0 || Position + n > bytes.Length)
                throw new InvalidDataException($"read of {n} bytes at {Position} runs past {bytes.Length}");
            var s = bytes.Slice(Position, n);
            Position += n;
            return s;
        }

        public byte Byte() => Take(1)[0];
        public short Int16() => BinaryPrimitives.ReadInt16LittleEndian(Take(2));
        public int Int32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));
        public uint UInt32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
        public long Int64() => BinaryPrimitives.ReadInt64LittleEndian(Take(8));
        public float Single() => BinaryPrimitives.ReadSingleLittleEndian(Take(4));
        public void Skip(int n) => Take(n);

        /// <summary>A count or length: never negative, never more than the bytes left.</summary>
        public int Count()
        {
            var n = Int32();
            if (n < 0 || n > bytes.Length - Position)
                throw new InvalidDataException($"a count of {n} at {Position - 4}");
            return n;
        }

        public void Align4()
        {
            var at = origin + Position;
            Position += (int)((4 - at % 4) % 4);
        }

        public string CString()
        {
            var end = bytes[Position..].IndexOf((byte)0);
            if (end < 0)
                throw new InvalidDataException("an unterminated string");
            var s = Encoding.UTF8.GetString(bytes.Slice(Position, end));
            Position += end + 1;
            return s;
        }

        /// <summary>A Unity string: its byte length, its UTF-8 bytes (exact: no trimming), aligned to 4.</summary>
        public string String()
        {
            var n = Count();
            var s = new UTF8Encoding(false, true).GetString(Take(n));
            Align4();
            return s;
        }
    }
}

/// <summary>
/// A UnityFS bundle (format 6 to 8) unpacked in memory: its block table and blocks, uncompressed or LZ4 (the map preset
/// bundles are LZ4-HC). LZMA and LZHAM are refused by name.
/// </summary>
internal static class UnityBundle
{
    private const int BlocksInfoAtTheEnd = 0x80, BlockInfoNeedPaddingAtStart = 0x200;

    /// <summary>The bundle's files (path and bytes).</summary>
    public static IReadOnlyList<(string Path, byte[] Bytes)> Files(byte[] bundle)
    {
        var at = 0;
        string CString()
        {
            var end = Array.IndexOf(bundle, (byte)0, at);
            if (end < 0)
                throw new InvalidDataException("an unterminated string in the bundle's header");
            var s = Encoding.UTF8.GetString(bundle, at, end - at);
            at = end + 1;
            return s;
        }

        if (CString() != "UnityFS")
            throw new NotSupportedException("not a UnityFS bundle");
        var version = BinaryPrimitives.ReadUInt32BigEndian(bundle.AsSpan(at));
        at += 4;
        if (version is < 6 or > 8)
            throw new NotSupportedException($"UnityFS format {version}: this reader knows 6 to 8");
        CString();
        CString();
        at += 8; // size
        var packedInfo = (int)BinaryPrimitives.ReadUInt32BigEndian(bundle.AsSpan(at));
        var infoSize = (int)BinaryPrimitives.ReadUInt32BigEndian(bundle.AsSpan(at + 4));
        var flags = (int)BinaryPrimitives.ReadUInt32BigEndian(bundle.AsSpan(at + 8));
        at += 12;
        if (version >= 7)
            at = (at + 15) & ~15;

        byte[] info;
        if ((flags & BlocksInfoAtTheEnd) != 0)
            info = Unpack(bundle.AsSpan(bundle.Length - packedInfo, packedInfo), infoSize, flags);
        else
        {
            info = Unpack(bundle.AsSpan(at, packedInfo), infoSize, flags);
            at += packedInfo;
        }
        if ((flags & BlockInfoNeedPaddingAtStart) != 0)
            at = (at + 15) & ~15;

        var p = 16; // hash
        int Next() { var v = BinaryPrimitives.ReadInt32BigEndian(info.AsSpan(p)); p += 4; return v; }
        var blocks = new List<(int Size, int Packed, int Flags)>();
        for (var n = Next(); n > 0; n--)
        {
            var size = Next();
            var packed = Next();
            var blockFlags = BinaryPrimitives.ReadUInt16BigEndian(info.AsSpan(p));
            p += 2;
            blocks.Add((size, packed, blockFlags));
        }
        using var data = new MemoryStream();
        foreach (var b in blocks)
        {
            if (at + b.Packed > bundle.Length)
                throw new InvalidDataException("a block runs past the bundle");
            data.Write(Unpack(bundle.AsSpan(at, b.Packed), b.Size, b.Flags));
            at += b.Packed;
        }
        var all = data.ToArray();

        var files = new List<(string, byte[])>();
        for (var n = Next(); n > 0; n--)
        {
            var offset = BinaryPrimitives.ReadInt64BigEndian(info.AsSpan(p));
            var size = BinaryPrimitives.ReadInt64BigEndian(info.AsSpan(p + 8));
            p += 20; // offset, size, flags
            var end = Array.IndexOf(info, (byte)0, p);
            var path = Encoding.UTF8.GetString(info, p, end - p);
            p = end + 1;
            if (offset + size > all.Length)
                throw new InvalidDataException($"the bundle's file {path} runs past its data");
            files.Add((path, all.AsSpan((int)offset, (int)size).ToArray()));
        }
        return files;
    }

    private static byte[] Unpack(ReadOnlySpan<byte> packed, int size, int flags) => (flags & 0x3F) switch
    {
        0 => packed.ToArray(),
        2 or 3 => Lz4.Decode(packed, size),
        1 => throw new NotSupportedException("an LZMA-compressed bundle: this reader unpacks LZ4 only"),
        var c => throw new NotSupportedException($"a bundle compressed with method {c}: this reader unpacks LZ4 only"),
    };
}

/// <summary>LZ4's block format, decoded (the bundles' compression; no package needed for a few dozen lines).</summary>
internal static class Lz4
{
    public static byte[] Decode(ReadOnlySpan<byte> src, int size)
    {
        var dst = new byte[size];
        int s = 0, d = 0;
        int Length(int n, ReadOnlySpan<byte> src)
        {
            if (n != 15)
                return n;
            byte b;
            do
            {
                b = src[s++];
                n += b;
            } while (b == 255);
            return n;
        }

        while (s < src.Length)
        {
            var token = src[s++];
            var literals = Length(token >> 4, src);
            if (s + literals > src.Length || d + literals > dst.Length)
                throw new InvalidDataException("LZ4 literals run past the block");
            src.Slice(s, literals).CopyTo(dst.AsSpan(d));
            s += literals;
            d += literals;
            if (s >= src.Length)
                break;
            var offset = src[s] | (src[s + 1] << 8);
            s += 2;
            var match = Length(token & 15, src) + 4;
            if (offset == 0 || offset > d || d + match > dst.Length)
                throw new InvalidDataException("an LZ4 match outside the block");
            for (var i = 0; i < match; i++, d++)
                dst[d] = dst[d - offset];
        }
        if (d != size)
            throw new InvalidDataException($"LZ4 block gave {d} bytes, not {size}");
        return dst;
    }
}
