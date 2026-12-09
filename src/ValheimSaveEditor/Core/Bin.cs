using System.IO.Compression;
using System.Text;

namespace VSE.Core;

public struct Vec3
{
    public float X, Y, Z;
    public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
    public static readonly Vec3 Zero = new(0, 0, 0);
    public override string ToString() => $"{X:0.0} / {Y:0.0} / {Z:0.0}";
}

/// <summary>Reader with the same encoding as Valheim's ZPackage (little endian, .NET 7-bit length strings).</summary>
public sealed class ZReader
{
    private readonly byte[] _b;
    public int Pos;
    public ZReader(byte[] b, int pos = 0) { _b = b; Pos = pos; }
    public int Length => _b.Length;
    public bool End => Pos >= _b.Length;
    public int Remaining => _b.Length - Pos;

    private void Need(int n) { if (n < 0 || Pos + n > _b.Length) throw new InvalidDataException($"Unexpected end of data at {Pos} (+{n})"); }
    public int Int() { Need(4); var v = BitConverter.ToInt32(_b, Pos); Pos += 4; return v; }
    public uint UInt() { Need(4); var v = BitConverter.ToUInt32(_b, Pos); Pos += 4; return v; }
    public short Short() { Need(2); var v = BitConverter.ToInt16(_b, Pos); Pos += 2; return v; }
    public ushort UShort() { Need(2); var v = BitConverter.ToUInt16(_b, Pos); Pos += 2; return v; }
    public long Long() { Need(8); var v = BitConverter.ToInt64(_b, Pos); Pos += 8; return v; }
    public float Float() { Need(4); var v = BitConverter.ToSingle(_b, Pos); Pos += 4; return v; }
    public double Double() { Need(8); var v = BitConverter.ToDouble(_b, Pos); Pos += 8; return v; }
    public byte Byte() { Need(1); return _b[Pos++]; }
    public bool Bool() => Byte() != 0;
    public Vec3 V3() => new(Float(), Float(), Float());

    public string Str()
    {
        int len = 0, shift = 0;
        while (true)
        {
            byte c = Byte();
            len |= (c & 0x7F) << shift;
            if (c < 0x80) break;
            shift += 7;
            if (shift > 28) throw new InvalidDataException("Bad string length");
        }
        Need(len);
        var s = Encoding.UTF8.GetString(_b, Pos, len);
        Pos += len;
        return s;
    }

    public byte[] Bytes(int n) { Need(n); var r = new byte[n]; Buffer.BlockCopy(_b, Pos, r, 0, n); Pos += n; return r; }
    public byte[] ByteArray() => Bytes(Int());
    public byte[] Rest() => Bytes(Remaining);

    public int NumItems()
    {
        int n = Byte();
        if ((n & 0x80) != 0) n = ((n & 0x7F) << 8) | Byte();
        return n;
    }

    public List<KeyValuePair<string, float>> StrFloatList()
    {
        int c = Int();
        if (c < 0 || c > 1_000_000) throw new InvalidDataException("Bad list count " + c);
        var l = new List<KeyValuePair<string, float>>(c);
        for (int i = 0; i < c; i++) { var k = Str(); l.Add(new(k, Float())); }
        return l;
    }

    public List<string> StrList()
    {
        int c = Int();
        if (c < 0 || c > 1_000_000) throw new InvalidDataException("Bad list count " + c);
        var l = new List<string>(c);
        for (int i = 0; i < c; i++) l.Add(Str());
        return l;
    }
}

public sealed class ZWriter
{
    private readonly MemoryStream _ms = new();
    private readonly BinaryWriter _w;
    public ZWriter() { _w = new BinaryWriter(_ms, new UTF8Encoding(false)); }
    public ZWriter Int(int v) { _w.Write(v); return this; }
    public ZWriter UInt(uint v) { _w.Write(v); return this; }
    public ZWriter Short(short v) { _w.Write(v); return this; }
    public ZWriter UShort(ushort v) { _w.Write(v); return this; }
    public ZWriter Long(long v) { _w.Write(v); return this; }
    public ZWriter Float(float v) { _w.Write(v); return this; }
    public ZWriter Double(double v) { _w.Write(v); return this; }
    public ZWriter Byte(byte v) { _w.Write(v); return this; }
    public ZWriter Bool(bool v) { _w.Write(v); return this; }
    public ZWriter Str(string v) { _w.Write(v ?? ""); return this; }
    public ZWriter V3(Vec3 v) { Float(v.X); Float(v.Y); Float(v.Z); return this; }
    public ZWriter Raw(byte[] b) { _w.Write(b); return this; }
    public ZWriter ByteArray(byte[] b) { _w.Write(b.Length); _w.Write(b); return this; }

    public ZWriter NumItems(int n)
    {
        if (n < 128) Byte((byte)n);
        else { Byte((byte)((n >> 8) | 0x80)); Byte((byte)n); }
        return this;
    }

    public ZWriter StrFloatList(List<KeyValuePair<string, float>> l)
    {
        Int(l.Count);
        foreach (var kv in l) { Str(kv.Key); Float(kv.Value); }
        return this;
    }

    public ZWriter StrList(IList<string> l)
    {
        Int(l.Count);
        foreach (var s in l) Str(s);
        return this;
    }

    public byte[] ToArray() { _w.Flush(); return _ms.ToArray(); }
}

public static class Compress
{
    public static byte[] GUnzip(byte[] data)
    {
        using var src = new MemoryStream(data);
        using var gz = new GZipStream(src, CompressionMode.Decompress);
        using var dst = new MemoryStream();
        gz.CopyTo(dst);
        return dst.ToArray();
    }

    public static byte[] GZip(byte[] data)
    {
        using var dst = new MemoryStream();
        using (var gz = new GZipStream(dst, CompressionLevel.SmallestSize)) gz.Write(data, 0, data.Length);
        return dst.ToArray();
    }
}

public static class Hashing
{
    /// <summary>Valheim's string.GetStableHashCode().</summary>
    public static int Stable(string str)
    {
        unchecked
        {
            int n1 = 5381, n2 = n1;
            for (int i = 0; i < str.Length && str[i] != '\0'; i += 2)
            {
                n1 = ((n1 << 5) + n1) ^ str[i];
                if (i == str.Length - 1 || str[i + 1] == '\0') break;
                n2 = ((n2 << 5) + n2) ^ str[i + 1];
            }
            return n1 + n2 * 1566083941;
        }
    }
}
