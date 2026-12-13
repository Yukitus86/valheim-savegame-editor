using System.IO.Compression;
using System.Text;

namespace VSE.Core;

// Minimal, read-only readers for the Unity 6 files of Valheim.
// Used at runtime to take map, icons and texts from the player's own game installation,
// so the editor itself does not ship any of the game's assets.

public sealed class UObj
{
    public long PathId; public long Start; public uint Size; public int ClassId; public SerializedFile F;
    public byte[] Data => F.Read(this);
}

/// <summary>Unity SerializedFile (format 22+), object table only.</summary>
public sealed class SerializedFile
{
    public string Path; public byte[] B; public int Version; public long DataOffset;
    public List<UObj> Objects = new(); public List<string> Externals = new();

    public SerializedFile(string path) : this(path, File.ReadAllBytes(path)) { }

    public SerializedFile(string path, byte[] b)
    {
        Path = path; B = b;
        Version = BE(8);
        if (Version < 22) throw new InvalidDataException("Unsupported Unity file version " + Version);
        DataOffset = (long)BE64(32);
        int p = 48;
        CStr(ref p); p += 4; bool typeTree = B[p++] != 0;
        int tc = I(p); p += 4;
        var classIds = new int[tc];
        for (int i = 0; i < tc; i++)
        {
            int cid = I(p); p += 4; p += 1; p += 2;
            if (cid == 114) p += 16;
            p += 16; classIds[i] = cid;
            if (typeTree)
            {
                int nn = I(p), sb = I(p + 4); p += 8 + nn * 32 + sb;
                if (Version >= 21) { int dc = I(p); p += 4 + dc * 4; }
            }
        }
        int oc = I(p); p += 4;
        for (int i = 0; i < oc; i++)
        {
            p = (p + 3) & ~3;
            Objects.Add(new UObj { F = this, PathId = BitConverter.ToInt64(B, p), Start = BitConverter.ToInt64(B, p + 8), Size = BitConverter.ToUInt32(B, p + 16), ClassId = classIds[I(p + 20)] });
            p += 24;
        }
        int sc = I(p); p += 4;
        for (int i = 0; i < sc; i++) { p += 4; p = (p + 3) & ~3; p += 8; }
        int ec = I(p); p += 4;
        for (int i = 0; i < ec; i++) { CStr(ref p); p += 20; Externals.Add(CStr(ref p)); }
    }

    public byte[] Read(UObj o) { var r = new byte[o.Size]; Array.Copy(B, DataOffset + o.Start, r, 0, o.Size); return r; }
    public static string NameOf(UObj o) { try { return new BinReader(o.Data).Str(); } catch { return ""; } }

    int I(int o) => BitConverter.ToInt32(B, o);
    int BE(int o) => B[o] << 24 | B[o + 1] << 16 | B[o + 2] << 8 | B[o + 3];
    ulong BE64(int o) { ulong v = 0; for (int i = 0; i < 8; i++) v = v << 8 | B[o + i]; return v; }
    string CStr(ref int p) { int s = p; while (B[p] != 0) p++; var r = Encoding.UTF8.GetString(B, s, p - s); p++; return r; }
}

public sealed class BinReader
{
    public byte[] B; public int P;
    public BinReader(byte[] b, int p = 0) { B = b; P = p; }
    public int Int() { var v = BitConverter.ToInt32(B, P); P += 4; return v; }
    public void Align() => P = (P + 3) & ~3;
    public string Str() { int l = Int(); if (l < 0 || P + l > B.Length) throw new InvalidDataException("string"); var s = Encoding.UTF8.GetString(B, P, l); P += l; Align(); return s; }
}

/// <summary>Decoded image, 32-bit BGRA, top row first.</summary>
public sealed class Rgba
{
    public int W, H; public byte[] Px;
    public Rgba(int w, int h, byte[] px) { W = w; H = h; Px = px; }

    public Rgba Crop(int x, int y, int w, int h)
    {
        x = Math.Clamp(x, 0, W); y = Math.Clamp(y, 0, H); w = Math.Clamp(w, 0, W - x); h = Math.Clamp(h, 0, H - y);
        var o = new byte[w * h * 4];
        for (int j = 0; j < h; j++) Buffer.BlockCopy(Px, ((y + j) * W + x) * 4, o, j * w * 4, w * 4);
        return new Rgba(w, h, o);
    }

    /// <summary>Box-filter downscale by an integer factor (keeps the cache small, quality is plenty for UI).</summary>
    public Rgba Downscale(int f)
    {
        if (f <= 1) return this;
        int w = W / f, h = H / f; var o = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int b = 0, g = 0, r = 0, a = 0;
                for (int dy = 0; dy < f; dy++)
                    for (int dx = 0; dx < f; dx++)
                    {
                        int q = ((y * f + dy) * W + x * f + dx) * 4;
                        b += Px[q]; g += Px[q + 1]; r += Px[q + 2]; a += Px[q + 3];
                    }
                int n = f * f, d = (y * w + x) * 4;
                o[d] = (byte)(b / n); o[d + 1] = (byte)(g / n); o[d + 2] = (byte)(r / n); o[d + 3] = (byte)(a / n);
            }
        return new Rgba(w, h, o);
    }
}

public static class Textures
{
    public sealed class Info { public string Name; public int W, H, Fmt, Size; }

    public static Info Header(UObj o)
    {
        var d = o.Data; var r = new BinReader(d); var t = new Info { Name = r.Str() }; int b = r.P;
        t.W = BitConverter.ToInt32(d, b + 4); t.H = BitConverter.ToInt32(d, b + 8); t.Size = BitConverter.ToInt32(d, b + 12); t.Fmt = BitConverter.ToInt32(d, b + 20);
        return t;
    }

    /// <summary>Loads and decodes the first mip of a Texture2D (inline data or .resS stream).</summary>
    public static Rgba Load(UObj o, string dataDir)
    {
        var d = o.Data; var t = Header(o);
        byte[] raw;
        int pathPos = -1;
        for (int p = d.Length - 4; p > 0 && d.Length - p <= 260; p -= 4)
        {
            int l = BitConverter.ToInt32(d, p);
            if (l > 0 && l < 200 && p + 4 + l <= d.Length && ((p + 4 + l + 3) & ~3) == d.Length) { pathPos = p; break; }
        }
        if (pathPos > 0)
        {
            string path = Encoding.UTF8.GetString(d, pathPos + 4, BitConverter.ToInt32(d, pathPos));
            uint size = BitConverter.ToUInt32(d, pathPos - 4); long off = BitConverter.ToInt64(d, pathPos - 12);
            using var fs = File.OpenRead(System.IO.Path.Combine(dataDir, System.IO.Path.GetFileName(path)));
            fs.Position = off; raw = new byte[size]; fs.ReadExactly(raw);
        }
        else
        {
            int n = t.Size, p = d.Length - 16 - ((n + 3) & ~3) - 4;
            if (p < 0 || BitConverter.ToInt32(d, p) != n) throw new InvalidDataException("texture data " + t.Name);
            raw = d[(p + 4)..(p + 4 + n)];
        }
        return Decode(raw, t.W, t.H, t.Fmt);
    }

    public static Rgba Decode(byte[] s, int w, int h, int fmt)
    {
        var o = new byte[w * h * 4];
        switch (fmt)
        {
            case 4: for (int i = 0; i < w * h; i++) { o[i * 4] = s[i * 4 + 2]; o[i * 4 + 1] = s[i * 4 + 1]; o[i * 4 + 2] = s[i * 4]; o[i * 4 + 3] = s[i * 4 + 3]; } break;
            case 3: for (int i = 0; i < w * h; i++) { o[i * 4] = s[i * 3 + 2]; o[i * 4 + 1] = s[i * 3 + 1]; o[i * 4 + 2] = s[i * 3]; o[i * 4 + 3] = 255; } break;
            case 5: for (int i = 0; i < w * h; i++) { o[i * 4] = s[i * 4 + 3]; o[i * 4 + 1] = s[i * 4 + 2]; o[i * 4 + 2] = s[i * 4 + 1]; o[i * 4 + 3] = s[i * 4]; } break;
            case 1: for (int i = 0; i < w * h; i++) { o[i * 4] = o[i * 4 + 1] = o[i * 4 + 2] = 255; o[i * 4 + 3] = s[i]; } break;
            case 10: case 12: Bc(s, o, w, h, fmt == 12); break;
            case 25: Bc7.Decode(s, o, w, h); break;
            default: throw new NotSupportedException("texture format " + fmt);
        }
        // Unity stores rows bottom-up
        var f = new byte[o.Length]; int row = w * 4;
        for (int y = 0; y < h; y++) Buffer.BlockCopy(o, y * row, f, (h - 1 - y) * row, row);
        return new Rgba(w, h, f);
    }

    private static void Bc(byte[] s, byte[] o, int w, int h, bool dxt5)
    {
        int bw = (w + 3) / 4, bh = (h + 3) / 4, p = 0;
        var al = new byte[8]; int[] r = new int[4], g = new int[4], b = new int[4], a = new int[4];
        for (int by = 0; by < bh; by++)
            for (int bx = 0; bx < bw; bx++)
            {
                ulong abits = 0;
                if (dxt5)
                {
                    al[0] = s[p]; al[1] = s[p + 1];
                    if (al[0] > al[1]) for (int i = 1; i < 7; i++) al[i + 1] = (byte)(((7 - i) * al[0] + i * al[1]) / 7);
                    else { for (int i = 1; i < 5; i++) al[i + 1] = (byte)(((5 - i) * al[0] + i * al[1]) / 5); al[6] = 0; al[7] = 255; }
                    for (int i = 0; i < 6; i++) abits |= (ulong)s[p + 2 + i] << (8 * i);
                    p += 8;
                }
                int c0 = s[p] | s[p + 1] << 8, c1 = s[p + 2] | s[p + 3] << 8; uint bits = BitConverter.ToUInt32(s, p + 4); p += 8;
                void U(int cc, int i) { r[i] = (cc >> 11 & 31) * 255 / 31; g[i] = (cc >> 5 & 63) * 255 / 63; b[i] = (cc & 31) * 255 / 31; a[i] = 255; }
                U(c0, 0); U(c1, 1);
                if (c0 > c1 || dxt5) { r[2] = (2 * r[0] + r[1]) / 3; g[2] = (2 * g[0] + g[1]) / 3; b[2] = (2 * b[0] + b[1]) / 3; a[2] = 255; r[3] = (r[0] + 2 * r[1]) / 3; g[3] = (g[0] + 2 * g[1]) / 3; b[3] = (b[0] + 2 * b[1]) / 3; a[3] = 255; }
                else { r[2] = (r[0] + r[1]) / 2; g[2] = (g[0] + g[1]) / 2; b[2] = (b[0] + b[1]) / 2; a[2] = 255; r[3] = g[3] = b[3] = 0; a[3] = 0; }
                for (int i = 0; i < 16; i++)
                {
                    int x = bx * 4 + (i & 3), y = by * 4 + (i >> 2); if (x >= w || y >= h) continue;
                    int ci = (int)(bits >> (2 * i) & 3), q = (y * w + x) * 4;
                    o[q] = (byte)b[ci]; o[q + 1] = (byte)g[ci]; o[q + 2] = (byte)r[ci];
                    o[q + 3] = dxt5 ? al[(int)(abits >> (3 * i) & 7)] : (byte)a[ci];
                }
            }
    }
}

public static class Bc7
{
    static readonly int[] W2 = { 0, 21, 43, 64 }, W3 = { 0, 9, 18, 27, 37, 46, 55, 64 }, W4 = { 0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64 };
    static readonly ushort[] P2 = { 0xcccc,0x8888,0xeeee,0xecc8,0xc880,0xfeec,0xfec8,0xec80,0xc800,0xffec,0xfe80,0xe800,0xffe8,0xff00,0xfff0,0xf000,0xf710,0x008e,0x7100,0x08ce,0x008c,0x7310,0x3100,0x8cce,0x088c,0x3110,0x6666,0x366c,0x17e8,0x0ff0,0x718e,0x399c,0xaaaa,0xf0f0,0x5a5a,0x33cc,0x3c3c,0x55aa,0x9696,0xa55a,0x73ce,0x13c8,0x324c,0x3bdc,0x6996,0xc33c,0x9966,0x0660,0x0272,0x04e4,0x4e40,0x2720,0xc936,0x936c,0x39c6,0x639c,0x9336,0x9cc6,0x817e,0xe718,0xccf0,0x0fcc,0x7744,0xee22 };
    static readonly string[] P3 = {
"0011001122112221","0001001122112221","0000200122112211","0222002200110111","0000000011221122","0011001100220022","0022002211111111","0011001122112211","0000000011112222","0000111111112222","0000111122222222","0012001200120012","0112011201120112","0122012201220122","0011011211221222","0011200122002220",
"0001001101121122","0111001120012200","0000112211221122","0022002200221111","0111011102220222","0001000122212221","0000001101220122","0000110022102210","0122012200110000","0012001211222222","0110122112210110","0000011012211221","0022110211020022","0110011020022222","0011012201220011","0000200022112221",
"0000000211221222","0222002200120011","0011001200220222","0120012001200120","0000111122220000","0120120120120120","0120201212010120","0011220011220011","0011112222000011","0101010122222222","0000000021212121","0022112200221122","0022001100220011","0220122102201221","0101222222220101","0000212121212121",
"0101010101012222","0222011102220111","0002111200021112","0000211221122112","0222011101110222","0002111211120002","0110011001102222","0000000021122112","0110011022222222","0022001100110022","0022112211220022","0000000000002112","0002000100020001","0222122202221222","0101222222222222","0111201122012220" };
    static readonly byte[] A2 = { 15,15,15,15,15,15,15,15,15,15,15,15,15,15,15,15,15,2,8,2,2,8,8,15,2,8,2,2,8,8,2,2,15,15,6,8,2,8,15,15,2,8,2,2,2,15,15,6,6,2,6,8,15,15,2,2,15,15,15,15,15,2,2,15 };
    static readonly byte[] A3a = { 3,3,15,15,8,3,15,15,8,8,6,6,6,5,3,3,3,3,8,15,3,3,6,10,5,8,8,6,8,5,15,15,8,15,3,5,6,10,8,15,15,3,15,5,15,15,15,15,3,15,5,5,5,8,5,10,5,10,8,13,15,12,3,3 };
    static readonly byte[] A3b = { 15,8,8,3,15,15,3,8,15,15,15,15,15,15,15,8,15,8,15,3,15,8,15,8,3,15,6,10,15,15,10,8,15,3,15,10,10,8,9,10,6,15,8,15,3,6,6,8,15,3,15,15,15,15,15,15,15,15,15,15,3,15,15,8 };

    ref struct Bits { public ulong lo, hi; public int pos; public int Get(int n) { int v = 0; for (int i = 0; i < n; i++) { int p = pos++; ulong w = p < 64 ? lo >> p : hi >> (p - 64); v |= (int)(w & 1) << i; } return v; } }

    public static void Decode(byte[] s, byte[] o, int w, int h)
    {
        int bw = (w + 3) / 4, bh = (h + 3) / 4;
        var px = new byte[64];
        for (int by = 0; by < bh; by++)
            for (int bx = 0; bx < bw; bx++)
            {
                Block(s, (by * bw + bx) * 16, px);
                for (int i = 0; i < 16; i++) { int x = bx * 4 + (i & 3), y = by * 4 + (i >> 2); if (x >= w || y >= h) continue; int q = (y * w + x) * 4; o[q] = px[i * 4 + 2]; o[q + 1] = px[i * 4 + 1]; o[q + 2] = px[i * 4]; o[q + 3] = px[i * 4 + 3]; }
            }
    }

    static void Block(byte[] s, int off, byte[] px)
    {
        var b = new Bits { lo = BitConverter.ToUInt64(s, off), hi = BitConverter.ToUInt64(s, off + 8) };
        int mode = 0; while (mode < 8 && b.Get(1) == 0) mode++;
        if (mode == 8) { Array.Clear(px); return; }
        int[] ns = { 3, 2, 3, 2, 1, 1, 1, 2 }, pb = { 4, 6, 6, 6, 0, 0, 0, 6 }, rb = { 0, 0, 0, 0, 2, 2, 0, 0 }, isb = { 0, 0, 0, 0, 1, 0, 0, 0 }, cb = { 4, 6, 5, 7, 5, 7, 7, 5 }, ab = { 0, 0, 0, 0, 6, 8, 7, 5 }, epb = { 1, 0, 0, 1, 0, 0, 1, 1 }, spb = { 0, 1, 0, 0, 0, 0, 0, 0 }, ib = { 3, 3, 2, 2, 2, 2, 4, 2 }, ib2 = { 0, 0, 0, 0, 3, 2, 0, 0 };
        int n = ns[mode], part = b.Get(pb[mode]), rot = b.Get(rb[mode]), isel = b.Get(isb[mode]);
        var e = new int[6, 4]; int ne = n * 2;
        for (int c = 0; c < 3; c++) for (int i = 0; i < ne; i++) e[i, c] = b.Get(cb[mode]);
        for (int i = 0; i < ne; i++) e[i, 3] = ab[mode] > 0 ? b.Get(ab[mode]) : 255;
        int cbits = cb[mode], abits = ab[mode];
        if (epb[mode] == 1) { for (int i = 0; i < ne; i++) { int p = b.Get(1); for (int c = 0; c < 3; c++) e[i, c] = e[i, c] << 1 | p; if (abits > 0) e[i, 3] = e[i, 3] << 1 | p; } cbits++; if (abits > 0) abits++; }
        if (spb[mode] == 1) { for (int k = 0; k < 2; k++) { int p = b.Get(1); for (int j = 0; j < 2; j++) { int i = k * 2 + j; for (int c = 0; c < 3; c++) e[i, c] = e[i, c] << 1 | p; } } cbits++; }
        for (int i = 0; i < ne; i++) { for (int c = 0; c < 3; c++) e[i, c] = Ex(e[i, c], cbits); if (abits > 0) e[i, 3] = Ex(e[i, 3], abits); }
        var sub = new int[16]; for (int i = 0; i < 16; i++) sub[i] = n == 1 ? 0 : n == 2 ? (P2[part] >> i & 1) : P3[part][i] - '0';
        bool Anchor(int i) => i == 0 || (n == 2 && i == A2[part]) || (n == 3 && (i == A3a[part] || i == A3b[part]));
        int ib1 = ib[mode], ib2b = ib2[mode];
        var idx = new int[16]; var idx2 = new int[16];
        for (int i = 0; i < 16; i++) idx[i] = b.Get(ib1 - (Anchor(i) ? 1 : 0));
        if (ib2b > 0) for (int i = 0; i < 16; i++) idx2[i] = b.Get(ib2b - (i == 0 ? 1 : 0));
        var c4 = new int[4];
        for (int i = 0; i < 16; i++)
        {
            int sb = sub[i], ci, ai, cbn, abn;
            if (ib2b > 0) { if (isel == 0) { ci = idx[i]; cbn = ib1; ai = idx2[i]; abn = ib2b; } else { ci = idx2[i]; cbn = ib2b; ai = idx[i]; abn = ib1; } }
            else { ci = ai = idx[i]; cbn = abn = ib1; }
            static int Wt(int bits, int v) => bits == 2 ? W2[v] : bits == 3 ? W3[v] : W4[v];
            int wc = Wt(cbn, ci), wa = Wt(abn, ai);
            for (int c = 0; c < 3; c++) c4[c] = (e[sb * 2, c] * (64 - wc) + e[sb * 2 + 1, c] * wc + 32) >> 6;
            c4[3] = (e[sb * 2, 3] * (64 - wa) + e[sb * 2 + 1, 3] * wa + 32) >> 6;
            if (rot > 0) (c4[3], c4[rot - 1]) = (c4[rot - 1], c4[3]);
            for (int c = 0; c < 4; c++) px[i * 4 + c] = (byte)c4[c];
        }
    }
    static int Ex(int v, int bits) { v <<= 8 - bits; return v | v >> bits; }
}

/// <summary>UnityFS asset bundle (LZ4 / LZMA / uncompressed) → contained files.</summary>
public static class AssetBundle
{
    public static List<(string Path, byte[] Data)> Open(string fn) => Open(File.ReadAllBytes(fn), 0);

    /// <summary>Reads a bundle that starts at <paramref name="start"/> (bundles can be embedded in other files, e.g. mod DLLs).</summary>
    public static List<(string Path, byte[] Data)> Open(byte[] b, int start)
    {
        int p = start;
        string CS() { int s = p; while (b[p] != 0) p++; var r = Encoding.UTF8.GetString(b, s, p - s); p++; return r; }
        uint BE32() { uint v = (uint)(b[p] << 24 | b[p + 1] << 16 | b[p + 2] << 8 | b[p + 3]); p += 4; return v; }
        long BE64() { long v = 0; for (int i = 0; i < 8; i++) v = v << 8 | b[p++]; return v; }
        if (CS() != "UnityFS") throw new InvalidDataException("not UnityFS");
        uint ver = BE32(); CS(); CS(); long total = BE64(); uint cbi = BE32(), ubi = BE32(), flags = BE32();
        if (total <= 0 || start + total > b.Length) throw new InvalidDataException("bundle size");
        if (ver >= 7) p = start + ((p - start + 15) & ~15);
        byte[] biRaw; int dataStart;
        if ((flags & 0x80) != 0) { int end = (int)(start + total); biRaw = b[(int)(end - cbi)..end]; dataStart = p; }
        else { biRaw = b[p..(int)(p + cbi)]; p += (int)cbi; dataStart = p; }
        if ((flags & 0x200) != 0) dataStart = start + ((dataStart - start + 15) & ~15);
        var bi = Dec(biRaw, (int)ubi, (int)(flags & 0x3f));
        var file = b; b = bi; p = 16;
        int bc = (int)BE32(); var blocks = new List<(uint u, uint c, ushort f)>();
        for (int i = 0; i < bc; i++) { uint u = BE32(), c = BE32(); ushort f = (ushort)(b[p] << 8 | b[p + 1]); p += 2; blocks.Add((u, c, f)); }
        int nc = (int)BE32(); var nodes = new List<(long off, long size, string path)>();
        for (int i = 0; i < nc; i++) { long off = BE64(), sz = BE64(); BE32(); nodes.Add((off, sz, CS())); }
        b = file;
        var ms = new MemoryStream(); int q = dataStart;
        foreach (var bl in blocks) { var chunk = b[q..(int)(q + bl.c)]; q += (int)bl.c; ms.Write(Dec(chunk, (int)bl.u, bl.f & 0x3f)); }
        var all = ms.ToArray();
        return nodes.Select(n => (n.path, all[(int)n.off..(int)(n.off + n.size)])).ToList();
    }

    private static byte[] Dec(byte[] src, int usize, int comp)
    {
        if (comp == 0) return src;
        if (comp == 1) return Lzma.Decode(src, usize);
        if (comp != 2 && comp != 3) throw new NotSupportedException("bundle compression " + comp);
        var dst = new byte[usize]; int sp = 0, dp = 0;
        while (sp < src.Length)
        {
            int tok = src[sp++], lit = tok >> 4;
            if (lit == 15) { int x; do { x = src[sp++]; lit += x; } while (x == 255); }
            Buffer.BlockCopy(src, sp, dst, dp, lit); sp += lit; dp += lit;
            if (sp >= src.Length) break;
            int off = src[sp] | src[sp + 1] << 8; sp += 2;
            int ml = tok & 15; if (ml == 15) { int x; do { x = src[sp++]; ml += x; } while (x == 255); } ml += 4;
            for (int i = 0; i < ml; i++) dst[dp + i] = dst[dp - off + i];
            dp += ml;
        }
        return dst;
    }

    /// <summary>(id → string) pairs of Unity Localization tables, found by their binary layout.</summary>
    public static Dictionary<long, string> ScanStrings(byte[] d)
    {
        var res = new Dictionary<long, string>();
        var utf8 = new UTF8Encoding(false, true);
        for (int p = 8; p + 4 < d.Length; p += 4)
        {
            int l = BitConverter.ToInt32(d, p); if (l <= 0 || l > 4000 || p + 4 + l > d.Length) continue;
            long id = BitConverter.ToInt64(d, p - 8); if (id < (1L << 24) || id > (1L << 62)) continue;
            string s; try { s = utf8.GetString(d, p + 4, l); } catch { continue; }
            if (s.Any(c => c < 9)) continue;
            res.TryAdd(id, s);
        }
        return res;
    }
}

/// <summary>Tiny PNG writer (RGBA, zlib) so cached images can be loaded by any UI toolkit.</summary>
public static class Png
{
    private static readonly uint[] Crc = Enumerable.Range(0, 256).Select(n => { uint c = (uint)n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; return c; }).ToArray();

    public static void Save(Rgba img, string path)
    {
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var ihdr = new byte[13];
        WriteBE(ihdr, 0, (uint)img.W); WriteBE(ihdr, 4, (uint)img.H); ihdr[8] = 8; ihdr[9] = 6;
        Chunk(ms, "IHDR", ihdr);
        using (var raw = new MemoryStream())
        {
            using (var z = new ZLibStream(raw, CompressionLevel.Fastest, true))
            {
                var row = new byte[img.W * 4 + 1];
                for (int y = 0; y < img.H; y++)
                {
                    row[0] = 0;
                    for (int x = 0; x < img.W; x++)
                    {
                        int s = (y * img.W + x) * 4, d = 1 + x * 4;
                        row[d] = img.Px[s + 2]; row[d + 1] = img.Px[s + 1]; row[d + 2] = img.Px[s]; row[d + 3] = img.Px[s + 3];
                    }
                    z.Write(row);
                }
            }
            Chunk(ms, "IDAT", raw.ToArray());
        }
        Chunk(ms, "IEND", Array.Empty<byte>());
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, ms.ToArray());
    }

    private static void WriteBE(byte[] b, int o, uint v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4]; WriteBE(len, 0, (uint)data.Length); s.Write(len);
        var t = Encoding.ASCII.GetBytes(type); s.Write(t); s.Write(data);
        uint c = 0xFFFFFFFF;
        foreach (var x in t) c = Crc[(c ^ x) & 0xFF] ^ (c >> 8);
        foreach (var x in data) c = Crc[(c ^ x) & 0xFF] ^ (c >> 8);
        var crc = new byte[4]; WriteBE(crc, 0, c ^ 0xFFFFFFFF); s.Write(crc);
    }
}
