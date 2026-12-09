using System.Text.RegularExpressions;

namespace VSE.Core;

public sealed class LocationInstance { public int Hash; public Vec3 Pos; public bool Placed; }

/// <summary>
/// A Valheim world. New worlds (1.0+) are folders with _main.N.fwl2 (meta) and _main.N.db2 (time, keys, events)
/// next to the chunk files; old worlds are a .fwl/.db pair. The editor only rewrites meta and db2 — chunks stay untouched.
/// </summary>
public sealed class WorldSave
{
    public string Id;            // folder (chunked) or .fwl path (old)
    public bool Chunked;
    public uint SaveNumber;
    public string FwlPath, DbPath;
    public bool Cloud;

    // ---- meta (.fwl / .fwl2)
    public int FwlVersion;
    public string Name = "", SeedName = "";
    public int Seed;
    public long Uid;
    public int WorldGenVersion;
    public bool NeedsDb;
    public List<string> StartingKeys = new();
    public byte[] FwlTail = Array.Empty<byte>();

    // ---- db2
    public bool DbLoaded;
    public int DbVersion;
    public double NetTime;
    public byte[] GeneratedZones = Array.Empty<byte>();
    public int ZoneCount;
    public int LocationVersion;
    public List<string> GlobalKeys = new();
    public bool LocationsGenerated;
    public List<LocationInstance> Locations = new();
    public float EventTimer;
    public string EventName = "";
    public float EventTime;
    public Vec3 EventPos;
    public byte[] PersistentEvents = Array.Empty<byte>();
    public bool OldDb; // old .db: only net time is editable

    public DateTime LastWrite;
    public string DisplayName => string.IsNullOrEmpty(Name) ? Path.GetFileName(Id.TrimEnd('\\', '/')) : Name;

    public static WorldSave LoadFolder(string folder, bool cloud)
    {
        var w = new WorldSave { Id = folder, Chunked = true, Cloud = cloud };
        // pick the newest complete save number (an .ok file marks a finished save)
        var nums = Directory.GetFiles(folder, "_main.*.fwl2").Select(f => Regex.Match(Path.GetFileName(f), @"_main\.(\d+)\.fwl2")).Where(m => m.Success).Select(m => uint.Parse(m.Groups[1].Value)).OrderDescending().ToList();
        if (nums.Count == 0) throw new InvalidDataException("No world meta file (_main.N.fwl2) in " + folder);
        var ok = nums.Where(n => File.Exists(Path.Combine(folder, $"_main.{n}.ok"))).ToList();
        w.SaveNumber = ok.Count > 0 ? ok[0] : nums[0];
        w.FwlPath = Path.Combine(folder, $"_main.{w.SaveNumber}.fwl2");
        w.DbPath = Path.Combine(folder, $"_main.{w.SaveNumber}.db2");
        w.ReadMeta();
        w.LastWrite = File.GetLastWriteTime(w.FwlPath);
        if (File.Exists(w.DbPath)) w.ReadDb2();
        return w;
    }

    public static WorldSave LoadOld(string fwl, bool cloud)
    {
        var w = new WorldSave { Id = fwl, FwlPath = fwl, DbPath = Path.ChangeExtension(fwl, ".db"), Cloud = cloud };
        w.ReadMeta();
        w.LastWrite = File.GetLastWriteTime(fwl);
        if (File.Exists(w.DbPath))
        {
            using var fs = File.OpenRead(w.DbPath);
            var head = new byte[12];
            if (fs.Read(head, 0, 12) == 12)
            {
                w.DbVersion = BitConverter.ToInt32(head, 0);
                if (w.DbVersion >= 4) { w.NetTime = BitConverter.ToDouble(head, 4); w.OldDb = true; }
            }
        }
        return w;
    }

    private void ReadMeta()
    {
        var b = File.ReadAllBytes(FwlPath);
        var outer = new ZReader(b);
        var r = new ZReader(outer.Bytes(outer.Int()));
        FwlVersion = r.Int();
        if (FwlVersion > 42) throw new InvalidDataException($"World version {FwlVersion} is newer than this editor supports.");
        Name = r.Str(); SeedName = r.Str(); Seed = r.Int(); Uid = r.Long();
        if (FwlVersion >= 26) WorldGenVersion = r.Int();
        if (FwlVersion >= 30) NeedsDb = r.Bool();
        if (FwlVersion >= 32) StartingKeys = r.StrList();
        FwlTail = r.Rest();
    }

    private void ReadDb2()
    {
        var r = new ZReader(File.ReadAllBytes(DbPath));
        DbVersion = r.Int();
        NetTime = r.Double();
        var zone = new ZReader(Compress.GUnzip(r.ByteArray()));
        ZoneCount = zone.Int();
        GeneratedZones = zone.Bytes(ZoneCount * 4);
        LocationVersion = zone.Int();
        GlobalKeys = zone.StrList();
        LocationsGenerated = zone.Bool();
        int lc = zone.Int();
        for (int i = 0; i < lc; i++) Locations.Add(new LocationInstance { Hash = zone.Int(), Pos = zone.V3(), Placed = zone.Bool() });
        EventTimer = r.Float();
        if (DbVersion >= 25)
        {
            EventName = r.Str(); EventTime = r.Float(); EventPos = r.V3();
        }
        PersistentEvents = r.Rest();
        DbLoaded = true;
    }

    public byte[] MetaBytes()
    {
        var w = new ZWriter();
        w.Int(FwlVersion).Str(Name).Str(SeedName).Int(Seed).Long(Uid);
        if (FwlVersion >= 26) w.Int(WorldGenVersion);
        if (FwlVersion >= 30) w.Bool(NeedsDb);
        if (FwlVersion >= 32) w.StrList(StartingKeys);
        w.Raw(FwlTail);
        var data = w.ToArray();
        return new ZWriter().Int(data.Length).Raw(data).ToArray();
    }

    public byte[] Db2Bytes()
    {
        var zone = new ZWriter();
        zone.Int(ZoneCount).Raw(GeneratedZones).Int(LocationVersion).StrList(GlobalKeys).Bool(LocationsGenerated).Int(Locations.Count);
        foreach (var l in Locations) zone.Int(l.Hash).V3(l.Pos).Bool(l.Placed);
        var w = new ZWriter();
        w.Int(DbVersion).Double(NetTime).ByteArray(Compress.GZip(zone.ToArray())).Float(EventTimer);
        if (DbVersion >= 25) w.Str(EventName).Float(EventTime).V3(EventPos);
        w.Raw(PersistentEvents);
        return w.ToArray();
    }

    /// <summary>Files this world consists of (for backups).</summary>
    public IEnumerable<string> Files()
    {
        if (Chunked) return Directory.GetFiles(Id);
        return new[] { FwlPath, DbPath }.Where(File.Exists);
    }

    public void Save()
    {
        File.WriteAllBytes(FwlPath, MetaBytes());
        if (Chunked && DbLoaded) File.WriteAllBytes(DbPath, Db2Bytes());
        else if (OldDb && File.Exists(DbPath))
        {
            using var fs = new FileStream(DbPath, FileMode.Open, FileAccess.ReadWrite);
            fs.Position = 4;
            fs.Write(BitConverter.GetBytes(NetTime));
        }
    }

    // ---------------- helpers ----------------

    public int DayLength => GameDb.DayLength;
    public int Day { get => (int)(NetTime / DayLength); }
    public double DayFraction => NetTime % DayLength / DayLength;

    public bool HasKey(string key) => GlobalKeys.Any(k => string.Equals(KeyName(k), key, StringComparison.OrdinalIgnoreCase));
    public void SetKey(string key, bool on)
    {
        GlobalKeys.RemoveAll(k => string.Equals(KeyName(k), key, StringComparison.OrdinalIgnoreCase));
        if (on) GlobalKeys.Add(key.ToLowerInvariant());
    }
    public static string KeyName(string k) { int i = k.IndexOf(' '); return i < 0 ? k : k[..i]; }

    // ---- world modifiers live in the meta's starting keys as "key value" or "key"
    public string ModValue(string key)
    {
        foreach (var k in StartingKeys)
        {
            var parts = k.Split(' ', 2);
            if (string.Equals(parts[0], key, StringComparison.OrdinalIgnoreCase)) return parts.Length > 1 ? parts[1] : "";
        }
        return null;
    }
    public void SetMod(string key, string value)
    {
        StartingKeys.RemoveAll(k => string.Equals(k.Split(' ', 2)[0], key, StringComparison.OrdinalIgnoreCase));
        if (value != null) StartingKeys.Add(value.Length == 0 ? key.ToLowerInvariant() : key.ToLowerInvariant() + " " + value);
        StartingKeys.RemoveAll(k => k.StartsWith("preset ", StringComparison.OrdinalIgnoreCase));
    }
}
