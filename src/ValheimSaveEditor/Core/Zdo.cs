namespace VSE.Core;

/// <summary>One network object of a world (chest, portal, building piece, creature…), as stored in the chunk files.</summary>
public sealed class Zdo
{
    public ushort Flags;
    public bool Small;
    public short SX, SZ;
    public Vec3 Pos;
    public int Prefab;
    public byte[] RotRaw;
    public byte ConnType;
    public int ConnHash;
    public List<KeyValuePair<int, float>> Floats = new();
    public List<KeyValuePair<int, Vec3>> Vec3s = new();
    public List<KeyValuePair<int, float[]>> Quats = new();
    public List<KeyValuePair<int, int>> Ints = new();
    public List<KeyValuePair<int, long>> Longs = new();
    public List<KeyValuePair<int, string>> Strings = new();
    public List<KeyValuePair<int, byte[]>> Bytes = new();
    public ChunkFile Chunk;
    public bool Deleted;

    public float X => Small ? SX : Pos.X;
    public float Z => Small ? SZ : Pos.Z;
    public float Y => Small ? 0 : Pos.Y;
    public Vec3 Position => new(X, Y, Z);

    public static Zdo Read(ZReader r)
    {
        var z = new Zdo { Flags = r.UShort() };
        z.Small = (z.Flags & 0x2000) != 0;
        if (z.Small) { z.SX = r.Short(); z.SZ = r.Short(); }
        else z.Pos = r.V3();
        z.Prefab = r.Int();
        if ((z.Flags & 0x1000) != 0)
        {
            ushort a = r.UShort();
            if ((a & 0x8000) != 0) z.RotRaw = BitConverter.GetBytes(a);
            else { ushort b = r.UShort(); z.RotRaw = new byte[4]; BitConverter.GetBytes(a).CopyTo(z.RotRaw, 0); BitConverter.GetBytes(b).CopyTo(z.RotRaw, 2); }
        }
        if ((z.Flags & 0xFF) != 0)
        {
            if ((z.Flags & 1) != 0) { z.ConnType = r.Byte(); z.ConnHash = r.Int(); }
            if ((z.Flags & 2) != 0) { int n = r.NumItems(); for (int i = 0; i < n; i++) { var k = r.Int(); z.Floats.Add(new(k, r.Float())); } }
            if ((z.Flags & 4) != 0) { int n = r.NumItems(); for (int i = 0; i < n; i++) { var k = r.Int(); z.Vec3s.Add(new(k, r.V3())); } }
            if ((z.Flags & 8) != 0) { int n = r.NumItems(); for (int i = 0; i < n; i++) { var k = r.Int(); z.Quats.Add(new(k, new[] { r.Float(), r.Float(), r.Float(), r.Float() })); } }
            if ((z.Flags & 16) != 0) { int n = r.NumItems(); for (int i = 0; i < n; i++) { var k = r.Int(); z.Ints.Add(new(k, r.Int())); } }
            if ((z.Flags & 32) != 0) { int n = r.NumItems(); for (int i = 0; i < n; i++) { var k = r.Int(); z.Longs.Add(new(k, r.Long())); } }
            if ((z.Flags & 64) != 0) { int n = r.NumItems(); for (int i = 0; i < n; i++) { var k = r.Int(); z.Strings.Add(new(k, r.Str())); } }
            if ((z.Flags & 128) != 0) { int n = r.NumItems(); for (int i = 0; i < n; i++) { var k = r.Int(); z.Bytes.Add(new(k, r.ByteArray())); } }
        }
        return z;
    }

    public void Write(ZWriter w)
    {
        int f = Flags & ~0xFF;
        if ((Flags & 1) != 0 && ConnType != 0) f |= 1;
        if (Floats.Count > 0) f |= 2;
        if (Vec3s.Count > 0) f |= 4;
        if (Quats.Count > 0) f |= 8;
        if (Ints.Count > 0) f |= 16;
        if (Longs.Count > 0) f |= 32;
        if (Strings.Count > 0) f |= 64;
        if (Bytes.Count > 0) f |= 128;
        w.UShort((ushort)f);
        if (Small) { w.Short(SX); w.Short(SZ); } else w.V3(Pos);
        w.Int(Prefab);
        if ((f & 0x1000) != 0) w.Raw(RotRaw);
        if ((f & 1) != 0) { w.Byte(ConnType); w.Int(ConnHash); }
        if (Floats.Count > 0) { w.NumItems(Floats.Count); foreach (var kv in Floats) { w.Int(kv.Key); w.Float(kv.Value); } }
        if (Vec3s.Count > 0) { w.NumItems(Vec3s.Count); foreach (var kv in Vec3s) { w.Int(kv.Key); w.V3(kv.Value); } }
        if (Quats.Count > 0) { w.NumItems(Quats.Count); foreach (var kv in Quats) { w.Int(kv.Key); foreach (var q in kv.Value) w.Float(q); } }
        if (Ints.Count > 0) { w.NumItems(Ints.Count); foreach (var kv in Ints) { w.Int(kv.Key); w.Int(kv.Value); } }
        if (Longs.Count > 0) { w.NumItems(Longs.Count); foreach (var kv in Longs) { w.Int(kv.Key); w.Long(kv.Value); } }
        if (Strings.Count > 0) { w.NumItems(Strings.Count); foreach (var kv in Strings) { w.Int(kv.Key); w.Str(kv.Value); } }
        if (Bytes.Count > 0) { w.NumItems(Bytes.Count); foreach (var kv in Bytes) { w.Int(kv.Key); w.ByteArray(kv.Value); } }
    }

    // ---------------- typed access ----------------
    private static T Get<T>(List<KeyValuePair<int, T>> l, int k, T def) { foreach (var kv in l) if (kv.Key == k) return kv.Value; return def; }
    private static void Set<T>(List<KeyValuePair<int, T>> l, int k, T v)
    {
        int i = l.FindIndex(kv => kv.Key == k);
        if (i >= 0) l[i] = new(k, v); else l.Add(new(k, v));
    }
    public string GetString(int k, string def = "") => Get(Strings, k, def);
    public int GetInt(int k, int def = 0) => Get(Ints, k, def);
    public long GetLong(int k, long def = 0) => Get(Longs, k, def);
    public float GetFloat(int k, float def = 0) => Get(Floats, k, def);
    public byte[] GetBytes(int k) => Get(Bytes, k, null);
    public bool Has(int k) => Ints.Any(x => x.Key == k) || Strings.Any(x => x.Key == k) || Floats.Any(x => x.Key == k) || Longs.Any(x => x.Key == k) || Bytes.Any(x => x.Key == k);
    public void SetString(int k, string v) { if (string.IsNullOrEmpty(v)) Strings.RemoveAll(x => x.Key == k); else Set(Strings, k, v); MarkDirty(); }
    public void SetInt(int k, int v) { Set(Ints, k, v); MarkDirty(); }
    public void SetFloat(int k, float v) { Set(Floats, k, v); MarkDirty(); }
    public void SetBytes(int k, byte[] v) { Set(Bytes, k, v); MarkDirty(); }
    public void MarkDirty() { if (Chunk != null) Chunk.Dirty = true; }

    public GamePrefab Info => GameDb.Prefab(Prefab);
    public string PrefabName => Info?.Prefab ?? ("#" + Prefab);
}

public static class ZKeys
{
    public static readonly int Items = Hashing.Stable("items"), Tag = Hashing.Stable("tag"), Text = Hashing.Stable("text"),
        Owner = Hashing.Stable("owner"), OwnerName = Hashing.Stable("ownerName"), Tamed = Hashing.Stable("tamed"), TamedName = Hashing.Stable("TamedName"),
        Level = Hashing.Stable("level"), Health = Hashing.Stable("health"), Creator = Hashing.Stable("creator"), CreatorName = Hashing.Stable("creatorName"),
        Stack = Hashing.Stable("stack"), Quality = Hashing.Stable("quality"), Durability = Hashing.Stable("durability"), Fuel = Hashing.Stable("fuel"),
        AddedDefaultItems = Hashing.Stable("addedDefaultItems"), InUse = Hashing.Stable("InUse"), Rudder = Hashing.Stable("rudder"), Forward = Hashing.Stable("forward"), SpawnTime = Hashing.Stable("spawntime");
}

public sealed class ChunkFile
{
    public ushort Index; public byte Size; public uint Version; public int Count;
    public short FileVersion;
    public string Name => $"{Index >> 8:x2}_{Index & 0xFF:x2}__{Size}_{Version}.chunk";
    public List<Zdo> Zdos = new();
    public bool Dirty;
}

/// <summary>All objects of a chunked (1.0) world. Only chunk files that were changed are rewritten.</summary>
public sealed class WorldObjects
{
    public string Folder; public uint SaveNumber;
    public ushort MetaVersion;
    public List<ChunkFile> Chunks = new();
    public IEnumerable<Zdo> All => Chunks.SelectMany(c => c.Zdos).Where(z => !z.Deleted);
    public string MetaPath => Path.Combine(Folder, $"_main.{SaveNumber}.chunks");
    public bool Dirty => Chunks.Any(c => c.Dirty);

    public static WorldObjects Load(WorldSave w)
    {
        if (!w.Chunked) return null;
        var o = new WorldObjects { Folder = w.Id, SaveNumber = w.SaveNumber };
        if (!File.Exists(o.MetaPath)) return null;
        var r = new ZReader(File.ReadAllBytes(o.MetaPath));
        o.MetaVersion = r.UShort(); r.Int();
        int n = r.Int();
        for (int i = 0; i < n; i++) o.Chunks.Add(new ChunkFile { Index = r.UShort(), Size = r.Byte(), Version = r.UInt(), Count = r.Int() });
        foreach (var c in o.Chunks)
        {
            var p = Path.Combine(o.Folder, c.Name);
            if (!File.Exists(p)) continue;
            var cr = new ZReader(File.ReadAllBytes(p));
            c.FileVersion = cr.Short();
            int cnt = cr.Int();
            for (int i = 0; i < cnt; i++) { var z = Zdo.Read(cr); z.Chunk = c; c.Zdos.Add(z); }
        }
        return o;
    }

    public byte[] ChunkBytes(ChunkFile c)
    {
        var w = new ZWriter();
        var live = c.Zdos.Where(z => !z.Deleted).ToList();
        w.Short(c.FileVersion).Int(live.Count);
        foreach (var z in live) z.Write(w);
        return w.ToArray();
    }

    public byte[] MetaBytes()
    {
        var w = new ZWriter();
        w.UShort(MetaVersion).Int(Chunks.Sum(c => c.Count)).Int(Chunks.Count);
        foreach (var c in Chunks) { w.UShort(c.Index); w.Byte(c.Size); w.UInt(c.Version); w.Int(c.Count); }
        return w.ToArray();
    }

    public void Save()
    {
        bool countChanged = false;
        foreach (var c in Chunks.Where(c => c.Dirty))
        {
            File.WriteAllBytes(Path.Combine(Folder, c.Name), ChunkBytes(c));
            c.Zdos.RemoveAll(z => z.Deleted);
            if (c.Count != c.Zdos.Count) { c.Count = c.Zdos.Count; countChanged = true; }
            c.Dirty = false;
        }
        if (countChanged) File.WriteAllBytes(MetaPath, MetaBytes());
    }

    public void Delete(Zdo z) { z.Deleted = true; z.MarkDirty(); }
}

/// <summary>Inventory blob shared by the player and containers (Inventory.Save / Load).</summary>
public static class InventoryCodec
{
    public static List<Item> Read(byte[] data) => data == null || data.Length < 4 ? new List<Item>() : PlayerData.ReadInventoryPublic(new ZReader(data));
    public static byte[] Write(List<Item> items) { var w = new ZWriter(); PlayerData.WriteInventory(w, items); return w.ToArray(); }
}
