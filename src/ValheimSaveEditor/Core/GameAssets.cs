using System.Text;
using System.Text.RegularExpressions;

namespace VSE.Core;

/// <summary>
/// Reads item/piece icons from the player's own Valheim installation (the IconAtlas sprite atlas) and caches them as PNGs.
/// The editor itself ships no game artwork.
/// </summary>
public static class GameAssets
{
    public static string GameDir { get; private set; }
    public static string CacheDir { get; private set; }
    public static bool Ready { get; private set; }
    public static string Error { get; private set; }
    public static event Action Changed;

    public static string IconPath(string sprite)
    {
        if (!Ready || string.IsNullOrEmpty(sprite)) return null;
        var p = Path.Combine(CacheDir, Safe(sprite) + ".png");
        return File.Exists(p) ? p : null;
    }

    private static string Safe(string s) => string.Concat(s.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

    public static string FindGameDir(string preferred = null)
    {
        static bool Ok(string d) => !string.IsNullOrEmpty(d) && Directory.Exists(Path.Combine(d, "valheim_Data"));
        if (Ok(preferred)) return preferred;
        var candidates = new List<string>();
        var steam = SavePaths.SteamRoot;
        if (steam != null)
        {
            candidates.Add(Path.Combine(steam, "steamapps", "common", "Valheim"));
            var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    candidates.Add(Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), "steamapps", "common", "Valheim"));
        }
        if (OperatingSystem.IsWindows()) candidates.Add(@"C:\Program Files (x86)\Steam\steamapps\common\Valheim");
        return candidates.FirstOrDefault(Ok);
    }

    /// <summary>Finds the game and makes sure the icon cache exists. Safe to call on a background thread.</summary>
    public static void Load(string preferredGameDir = null)
    {
        Ready = false; Error = null;
        try
        {
            GameDir = FindGameDir(preferredGameDir);
            if (GameDir == null) { Error = "Valheim not found"; return; }
            var softRef = Path.Combine(GameDir, "valheim_Data", "StreamingAssets", "SoftRef");
            var bundleName = FindBundle(Path.Combine(softRef, "manifest_extended"), "Assets/UI/IconAtlas.spriteatlas");
            if (bundleName == null) { Error = "Icon atlas not found"; return; }
            var bundle = Path.Combine(softRef, "Bundles", bundleName);
            var fi = new FileInfo(bundle);
            CacheDir = Path.Combine(SavePaths.EditorDataDir, "cache", $"icons_{bundleName}_{fi.Length}");
            if (!File.Exists(Path.Combine(CacheDir, ".done")))
            {
                Extract(bundle, CacheDir);
                File.WriteAllText(Path.Combine(CacheDir, ".done"), DateTime.Now.ToString("O"));
            }
            Ready = true;
        }
        catch (Exception ex) { Error = ex.Message; }
        finally { Changed?.Invoke(); }
    }

    private static string FindBundle(string manifest, string assetPath)
    {
        if (!File.Exists(manifest)) return null;
        string bundle = null;
        foreach (var line in File.ReadLines(manifest))
        {
            var t = line.Trim();
            if (t.StartsWith("bundle: ")) bundle = t[8..].Trim();
            else if (t.StartsWith("path in bundle: ") && t[16..].Trim() == assetPath) return bundle;
        }
        return null;
    }

    private static void Extract(string bundlePath, string outDir)
    {
        var nodes = AssetBundle.Open(bundlePath);
        var sfNode = nodes.First(n => !n.Path.EndsWith(".resS") && !n.Path.EndsWith(".resource"));
        var sf = new SerializedFile(sfNode.Path, sfNode.Data);
        byte[] ResS(string path)
        {
            var name = path.Split('/').Last();
            return nodes.FirstOrDefault(n => n.Path == name || n.Path.EndsWith(name)).Data;
        }

        // sprites: name + render data key
        var keyToName = new Dictionary<string, string>();
        foreach (var o in sf.Objects.Where(o => o.ClassId == 213))
        {
            var r = new BinReader(o.Data);
            var name = r.Str();
            r.P += 16 + 8 + 16 + 4 + 8 + 4; // rect, offset, border, ppu, pivot, extrude
            r.P += 1; r.Align();             // isPolygon
            var key = Convert.ToHexString(o.Data, r.P, 24);
            keyToName[key] = name;
        }
        // atlas: render data map
        var atlas = sf.Objects.First(o => o.ClassId == 687078895);
        var a = new BinReader(atlas.Data);
        a.Str();
        int ps = a.Int(); a.P += ps * 12;
        int pn = a.Int(); for (int i = 0; i < pn; i++) a.Str();
        int rc = a.Int();
        var entries = new List<(string key, long tex, float x, float y, float w, float h, uint settings)>();
        for (int i = 0; i < rc; i++)
        {
            var key = Convert.ToHexString(atlas.Data, a.P, 24); a.P += 24;
            a.P += 4; long tex = BitConverter.ToInt64(atlas.Data, a.P); a.P += 8;
            a.P += 12; // alpha texture
            float x = F(), y = F(), w = F(), h = F();
            a.P += 8 + 8 + 16 + 4; // rect offset, atlas offset, uv transform, downscale
            uint settings = (uint)a.Int();
            int sc = a.Int(); for (int k = 0; k < sc; k++) { a.P += 12; a.Str(); }
            entries.Add((key, tex, x, y, w, h, settings));
        }
        float F() { var v = BitConverter.ToSingle(atlas.Data, a.P); a.P += 4; return v; }

        Directory.CreateDirectory(outDir);
        foreach (var grp in entries.GroupBy(e => e.tex))
        {
            var texObj = sf.Objects.FirstOrDefault(o => o.PathId == grp.Key);
            if (texObj == null) continue;
            var img = LoadTexture(texObj, ResS);
            foreach (var e in grp)
            {
                if (!keyToName.TryGetValue(e.key, out var name)) continue;
                int x = (int)Math.Round(e.x), w = (int)Math.Round(e.w), h = (int)Math.Round(e.h);
                int y = img.H - (int)Math.Round(e.y) - h;
                var crop = img.Crop(x, y, w, h);
                int rot = (int)((e.settings >> 2) & 0xF);
                if (rot != 0) crop = Rotate(crop, rot);
                Png.Save(crop, Path.Combine(outDir, Safe(name) + ".png"));
            }
        }
    }

    private static Rgba Rotate(Rgba s, int rot)
    {
        // SpritePackingRotation: 1 = FlipH, 2 = FlipV, 3 = Rotate180, 4 = Rotate90
        var o = new byte[s.Px.Length];
        int W = s.W, H = s.H;
        if (rot == 4)
        {
            var r = new Rgba(H, W, o);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) Buffer.BlockCopy(s.Px, (y * W + x) * 4, o, ((W - 1 - x) * H + y) * 4, 4);
            return r;
        }
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int sx = rot == 1 || rot == 3 ? W - 1 - x : x, sy = rot == 2 || rot == 3 ? H - 1 - y : y;
                Buffer.BlockCopy(s.Px, (sy * W + sx) * 4, o, (y * W + x) * 4, 4);
            }
        return new Rgba(W, H, o);
    }

    private static Rgba LoadTexture(UObj o, Func<string, byte[]> resS)
    {
        var d = o.Data;
        var t = Textures.Header(o);
        int pathPos = -1;
        for (int p = d.Length - 4; p > 0 && d.Length - p <= 300; p -= 4)
        {
            int l = BitConverter.ToInt32(d, p);
            if (l > 0 && l < 260 && p + 4 + l <= d.Length && ((p + 4 + l + 3) & ~3) == d.Length) { pathPos = p; break; }
        }
        byte[] raw;
        if (pathPos > 0)
        {
            string path = Encoding.UTF8.GetString(d, pathPos + 4, BitConverter.ToInt32(d, pathPos));
            uint size = BitConverter.ToUInt32(d, pathPos - 4); long off = BitConverter.ToInt64(d, pathPos - 12);
            var src = resS(path);
            raw = new byte[size]; Buffer.BlockCopy(src, (int)off, raw, 0, (int)size);
        }
        else
        {
            int n = t.Size, p = d.Length - 16 - ((n + 3) & ~3) - 4;
            raw = d[(p + 4)..(p + 4 + n)];
        }
        return Textures.Decode(raw, t.W, t.H, t.Fmt);
    }
}

/// <summary>Renders the world map from the minimap cache the game writes into worlds_local\&lt;world&gt;\.</summary>
public static class MapRenderer
{
    public sealed class MapImage { public int Size; public byte[] Bgra; public float[] Height; public int Seed; }

    private static readonly Dictionary<string, (DateTime Time, MapImage Img)> Cache = new();

    /// <summary>World seed the cache in this folder belongs to.</summary>
    public static int? SeedOf(string dir)
    {
        try { var b = File.ReadAllBytes(Path.Combine(dir, "cacheMinimapMeta")); return b.Length >= 4 ? BitConverter.ToInt32(b, 0) : null; }
        catch { return null; }
    }

    public static MapImage Load(string dir)
    {
        if (dir == null) return null;
        var time = File.GetLastWriteTimeUtc(Path.Combine(dir, "cacheMinimapBiome"));
        lock (Cache)
            if (Cache.TryGetValue(dir, out var c) && c.Time == time) return c.Img;
        try
        {
            var biome = Compress.GUnzip(File.ReadAllBytes(Path.Combine(dir, "cacheMinimapBiome")));
            var mask = Compress.GUnzip(File.ReadAllBytes(Path.Combine(dir, "cacheMinimapMask")));
            var hraw = Compress.GUnzip(File.ReadAllBytes(Path.Combine(dir, "cacheMinimapHeight")));
            int n = hraw.Length / 2, size = (int)Math.Sqrt(n);
            var h = new float[n];
            for (int i = 0; i < n; i++) h[i] = (float)BitConverter.ToHalf(hraw, i * 2);
            var meta = File.ReadAllBytes(Path.Combine(dir, "cacheMinimapMeta"));
            var img = new MapImage { Size = size, Height = h, Bgra = new byte[n * 4], Seed = meta.Length >= 4 ? BitConverter.ToInt32(meta, 0) : 0 };
            const float water = 30f;
            for (int y = 0; y < size; y++)
            {
                int sy = size - 1 - y; // game rows start in the south
                for (int x = 0; x < size; x++)
                {
                    int si = sy * size + x, di = (y * size + x) * 4;
                    float hh = h[si];
                    float r, g, b;
                    if (hh < water)
                    {
                        float depth = Math.Clamp((water - hh) / 45f, 0, 1);
                        r = Lerp(0.20f, 0.05f, depth); g = Lerp(0.42f, 0.13f, depth); b = Lerp(0.55f, 0.25f, depth);
                        float ash = mask[si * 4 + 2] / 255f;
                        float ox = x - size / 2f, oy = y - size / 2f; // outside the round world there is nothing
                        float outside = Math.Clamp((MathF.Sqrt(ox * ox + oy * oy) * GameDb.MapPixelSize - 10500f) / 150f, 0, 1);
                        r = Lerp(r, 0.35f, ash * 0.7f); g = Lerp(g, 0.12f, ash * 0.7f); b = Lerp(b, 0.08f, ash * 0.7f);
                        r = Lerp(r, 0.027f, outside); g = Lerp(g, 0.063f, outside); b = Lerp(b, 0.098f, outside);
                    }
                    else
                    {
                        r = biome[si * 4] / 255f; g = biome[si * 4 + 1] / 255f; b = biome[si * 4 + 2] / 255f;
                        float forest = mask[si * 4] / 255f, mist = mask[si * 4 + 1] / 255f;
                        if (forest > 0) { r *= 1 - 0.28f * forest; g *= 1 - 0.12f * forest; b *= 1 - 0.30f * forest; }
                        if (mist > 0) { r = Lerp(r, 0.55f, mist * 0.25f); g = Lerp(g, 0.55f, mist * 0.25f); b = Lerp(b, 0.62f, mist * 0.25f); }
                        // hill shading from the height gradient (light from the north-west)
                        float hl = h[sy * size + Math.Max(0, x - 1)], hr = h[sy * size + Math.Min(size - 1, x + 1)];
                        float hu = h[Math.Min(size - 1, sy + 1) * size + x], hd = h[Math.Max(0, sy - 1) * size + x];
                        float shade = Math.Clamp(1f + ((hl - hr) + (hu - hd)) * 0.035f, 0.55f, 1.35f);
                        float coast = Math.Clamp((hh - water) / 3f, 0, 1);
                        r = Lerp(0.78f, r, coast) * shade; g = Lerp(0.72f, g, coast) * shade; b = Lerp(0.55f, b, coast) * shade;
                        if (hh > 140) { float snow = Math.Clamp((hh - 140) / 60f, 0, 0.6f); r = Lerp(r, 0.95f, snow); g = Lerp(g, 0.96f, snow); b = Lerp(b, 1f, snow); }
                    }
                    img.Bgra[di] = B(b); img.Bgra[di + 1] = B(g); img.Bgra[di + 2] = B(r); img.Bgra[di + 3] = 255;
                }
            }
            lock (Cache) Cache[dir] = (time, img);
            return img;
        }
        catch { return null; }
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    private static byte B(float v) => (byte)Math.Clamp((int)(v * 255), 0, 255);
}
