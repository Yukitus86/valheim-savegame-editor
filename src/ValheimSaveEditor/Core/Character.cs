using System.Security.Cryptography;

namespace VSE.Core;

/// <summary>One statistics bucket (index 0 = raw totals, 1..9 = per achievement difficulty).</summary>
public sealed class StatBlock
{
    public float[] Values = new float[205];
    public List<KeyValuePair<string, float>> KnownWorlds = new(), KnownWorldKeys = new(), KnownCommands = new();
    public List<KeyValuePair<string, float>>[] Enemy = { new(), new(), new(), new(), new() };
    public List<KeyValuePair<string, float>> Pickups = new(), Crafts = new(), Pickables = new(), Foods = new(), Pieces = new();
}

/// <summary>Per-world data the character remembers (spawn/home/logout/death points and the explored map).</summary>
public sealed class WorldData
{
    public long Uid;
    public bool HaveCustomSpawn; public Vec3 Spawn;
    public bool HaveLogout; public Vec3 Logout;
    public bool HaveDeath; public Vec3 Death;
    public Vec3 Home;
    public byte[] MapRaw;
    private MapData _map;
    public MapData Map
    {
        get
        {
            if (_map == null && MapRaw != null) { try { _map = MapData.Parse(MapRaw); } catch { _map = null; } }
            return _map;
        }
        set { _map = value; }
    }
    public bool MapLoaded => _map != null;
}

public sealed class Pin
{
    public string Name = "";
    public Vec3 Pos;
    public int Type;
    public bool Checked;
    public long OwnerId;
    public string Author = "";
}

/// <summary>The explored minimap and the pins of one world (stored inside the character file).</summary>
public sealed class MapData
{
    public int TexSize = 2048;
    public byte[] Explored, ExploredOthers;
    public List<Pin> Pins = new();
    public bool PublicPosition;

    public static MapData Parse(byte[] data)
    {
        var r = new ZReader(data);
        int ver = r.Int();
        if (ver >= 7) r = new ZReader(Compress.GUnzip(r.ByteArray()));
        var m = new MapData { TexSize = r.Int() };
        int n = m.TexSize * m.TexSize;
        m.Explored = r.Bytes(n);
        m.ExploredOthers = ver >= 5 ? r.Bytes(n) : new byte[n];
        if (ver >= 2)
        {
            int c = r.Int();
            for (int i = 0; i < c; i++)
            {
                var p = new Pin { Name = r.Str(), Pos = r.V3(), Type = r.Int() };
                if (ver >= 3) p.Checked = r.Bool();
                if (ver >= 6) p.OwnerId = r.Long();
                if (ver >= 8) p.Author = r.Str();
                m.Pins.Add(p);
            }
        }
        if (ver >= 4) m.PublicPosition = r.Bool();
        return m;
    }

    public byte[] Serialize()
    {
        var inner = new ZWriter();
        inner.Int(TexSize).Raw(Explored).Raw(ExploredOthers).Int(Pins.Count);
        foreach (var p in Pins) inner.Str(p.Name).V3(p.Pos).Int(p.Type).Bool(p.Checked).Long(p.OwnerId).Str(p.Author);
        inner.Bool(PublicPosition);
        return new ZWriter().Int(8).ByteArray(Compress.GZip(inner.ToArray())).ToArray();
    }

    /// <summary>World position (x,z) → map pixel. The map covers ±(size/2)*12 m (Valheim uses 12 m per pixel at 2048).</summary>
    public const float PixelSize = 12f;
    public double ExploredFraction()
    {
        if (Explored == null) return 0;
        long c = 0; foreach (var b in Explored) if (b != 0) c++;
        return (double)c / Explored.Length;
    }
}

public sealed class Item
{
    public int Hash;
    public int Stack = 1;
    public int DurabilityRaw = 10000;
    public float Durability { get => DurabilityRaw * 0.01f; set => DurabilityRaw = (int)Math.Round(value * 100f); }
    public int X, Y;
    public int WorldLevel;
    public bool PickedUp, Equipped, Cheated;
    public int Quality = 1;
    public int Variant;
    public long CrafterId;
    public string CrafterName = "";
    public List<KeyValuePair<string, string>> Custom = new();

    public GameItem Info => GameDb.ItemByHash(Hash);
    /// <summary>Prefab name; for mod items found via <see cref="ModItems"/>, else "#hash".</summary>
    public string Prefab => Info?.Prefab ?? ModItems.Find(Hash)?.Name ?? ("#" + Hash);
    /// <summary>Origin of an item that is not in the game database (null = vanilla or not found).</summary>
    public ModItems.Hit Mod => Info == null ? ModItems.Find(Hash) : null;
    /// <summary>Name to show: game name, the mod's in-game name, or the prefab name.</summary>
    public string DisplayName => Info?.Name ?? Mod?.Title ?? Prefab;
    public Item Clone() { var c = (Item)MemberwiseClone(); c.Custom = new(Custom); return c; }
}

public sealed class Food { public string Name = ""; public float Time; }
public sealed class Skill { public int Id; public float Level; public float Accumulator; }

/// <summary>The Player component data (inventory, appearance, skills…) saved inside the character file.</summary>
public sealed class PlayerData
{
    public float MaxHealth = 25, Health = 25, MaxStamina = 50, TimeSinceDeath = 999999, GuardianCooldown;
    public string GuardianPower = "";
    public List<Item> Inventory = new();
    public List<string> KnownRecipes = new(), KnownMaterials = new(), Tutorials = new(), Uniques = new(), Trophies = new(), KnownBiomes = new();
    public List<KeyValuePair<string, int>> KnownStations = new();
    public List<KeyValuePair<string, string>> KnownTexts = new();
    public string Beard = "BeardNone", Hair = "HairNone";
    public Vec3 SkinColor = new(1, 1, 1), HairColor = new(1, 1, 1);
    public int Model;
    public List<Food> Foods = new();
    public List<Skill> Skills = new();
    public List<KeyValuePair<string, string>> CustomData = new();
    public float Stamina = 50, MaxEitr, Eitr;
    public byte[] BuildUi = Array.Empty<byte>();
    public List<KeyValuePair<int, int>> PseudoCounter = new(), UpgradeSeeds = new();
    public int LoadedVersion;

    public int InventoryRows
    {
        get
        {
            foreach (var u in Uniques)
                if (u.StartsWith("invrows ", StringComparison.OrdinalIgnoreCase) && int.TryParse(u[8..], out var r)) return r;
            return 4;
        }
        set
        {
            Uniques.RemoveAll(u => u.StartsWith("invrows ", StringComparison.OrdinalIgnoreCase));
            Uniques.Add("invrows " + Math.Clamp(value, 1, 9));
        }
    }

    public static PlayerData Parse(byte[] data)
    {
        var r = new ZReader(data);
        var p = new PlayerData();
        int v = p.LoadedVersion = r.Int();
        if (v >= 7) p.MaxHealth = r.Float();
        p.Health = r.Float();
        if (v >= 10) { p.MaxStamina = r.Float(); p.Stamina = p.MaxStamina; }
        if (v >= 8 && v < 28) r.Bool();
        if (v >= 20) p.TimeSinceDeath = r.Float();
        if (v >= 23) p.GuardianPower = r.Str();
        if (v >= 24) p.GuardianCooldown = r.Float();
        if (v == 2) { r.Long(); r.UInt(); }
        p.Inventory = ReadInventory(r);
        p.KnownRecipes = r.StrList();
        if (v < 15) { int c = r.Int(); for (int i = 0; i < c; i++) r.Str(); }
        else { int c = r.Int(); for (int i = 0; i < c; i++) { var k = r.Str(); p.KnownStations.Add(new(k, r.Int())); } }
        p.KnownMaterials = r.StrList();
        if (v < 19 || v >= 21) p.Tutorials = r.StrList();
        if (v >= 6) p.Uniques = r.StrList();
        if (v >= 9) p.Trophies = r.StrList();
        if (v >= 33 || v == 31) p.KnownBiomes = r.StrList();
        else if (v >= 18) { int c = r.Int(); for (int i = 0; i < c; i++) p.KnownBiomes.Add(BiomeToken(r.Int())); }
        if (v >= 22) { int c = r.Int(); for (int i = 0; i < c; i++) { var k = r.Str(); p.KnownTexts.Add(new(k, r.Str())); } }
        if (v >= 4) { p.Beard = r.Str(); p.Hair = r.Str(); }
        if (v >= 5) { p.SkinColor = r.V3(); p.HairColor = r.V3(); }
        if (v >= 11) p.Model = r.Int();
        if (v >= 12)
        {
            int c = r.Int();
            for (int i = 0; i < c; i++)
            {
                if (v >= 14)
                {
                    var f = new Food { Name = r.Str() };
                    if (v >= 25) f.Time = r.Float();
                    else { r.Float(); if (v >= 16) r.Float(); f.Time = 600; }
                    p.Foods.Add(f);
                }
                else { r.Str(); for (int k = 0; k < 6; k++) r.Float(); if (v >= 13) r.Float(); }
            }
        }
        if (v >= 17)
        {
            int sv = r.Int(); int c = r.Int();
            for (int i = 0; i < c; i++) p.Skills.Add(new Skill { Id = r.Int(), Level = r.Float(), Accumulator = sv >= 2 ? r.Float() : 0 });
        }
        if (v >= 26)
        {
            int c = r.Int(); for (int i = 0; i < c; i++) { var k = r.Str(); p.CustomData.Add(new(k, r.Str())); }
            p.Stamina = r.Float(); p.MaxEitr = r.Float(); p.Eitr = r.Float();
        }
        if (v < 27)
        {
            int i1 = p.KnownMaterials.IndexOf("$item_flametal"); if (i1 >= 0) p.KnownMaterials[i1] = "$item_flametal_old";
            int i2 = p.KnownMaterials.IndexOf("$item_flametalore"); if (i2 >= 0) p.KnownMaterials[i2] = "$item_flametalore_old";
        }
        if (v >= 33 || v == 31) p.BuildUi = r.ByteArray();
        if (v >= 34)
        {
            int c = r.Int(); for (int i = 0; i < c; i++) { var k = r.Int(); p.PseudoCounter.Add(new(k, r.Int())); }
            c = r.Int(); for (int i = 0; i < c; i++) { var k = r.Int(); p.UpgradeSeeds.Add(new(k, r.Int())); }
        }
        return p;
    }

    private static string BiomeToken(int b) => "$biome_" + (b switch
    {
        1 => "meadows", 2 => "swamp", 4 => "mountain", 8 => "blackforest", 16 => "plains", 32 => "ashlands", 64 => "deepnorth", 256 => "ocean", 512 => "mistlands", _ => "none",
    });

    public static List<Item> ReadInventoryPublic(ZReader r) => ReadInventory(r);

    public static void WriteInventory(ZWriter w, List<Item> items)
    {
        w.Int(110).UShort((ushort)items.Count);
        foreach (var it in items)
        {
            int f = 0;
            if (it.PickedUp) f |= 1;
            if (it.Equipped) f |= 2;
            if (it.Quality != 1) f |= 4;
            if (it.Stack != 1) f |= 8;
            if (it.Variant != 0) f |= 16;
            if (it.CrafterId != 0) f |= 32;
            if (it.Hash != 0) f |= 64;
            if (it.Custom.Count != 0) f |= 128;
            w.Int(it.DurabilityRaw).Byte((byte)it.X).Byte((byte)it.Y).Byte((byte)it.WorldLevel).Byte((byte)f);
            if ((f & 4) != 0) w.UShort((ushort)it.Quality);
            if ((f & 8) != 0) w.UShort((ushort)it.Stack);
            if ((f & 16) != 0) w.Int(it.Variant);
            if ((f & 32) != 0) { w.Long(it.CrafterId); w.Str(it.CrafterName); }
            if ((f & 64) != 0) w.Int(it.Hash);
            if ((f & 128) != 0) w.NumItems(it.Custom.Count);
            foreach (var kv in it.Custom) { w.Str(kv.Key); w.Str(kv.Value); }
            w.Byte((byte)(it.Cheated ? 1 : 0));
        }
    }

    private static List<Item> ReadInventory(ZReader r)
    {
        var list = new List<Item>();
        int ver = r.Int();
        if (ver >= 108)
        {
            int n = r.UShort();
            for (int i = 0; i < n; i++)
            {
                var it = new Item { DurabilityRaw = r.Int(), X = r.Byte(), Y = r.Byte(), WorldLevel = r.Byte() };
                byte f = r.Byte();
                it.PickedUp = (f & 1) != 0; it.Equipped = (f & 2) != 0;
                it.Quality = (f & 4) != 0 ? r.UShort() : 1;
                it.Stack = (f & 8) != 0 ? r.UShort() : 1;
                it.Variant = (f & 16) != 0 ? r.Int() : 0;
                if ((f & 32) != 0) { it.CrafterId = r.Long(); it.CrafterName = r.Str(); }
                it.Hash = (f & 64) != 0 ? r.Int() : 0;
                int cd = (f & 128) != 0 ? r.NumItems() : 0;
                for (int k = 0; k < cd; k++) { var key = r.Str(); it.Custom.Add(new(key, r.Str())); }
                if (ver >= 109 || ver == 107) { byte b2 = r.Byte(); if (ver >= 110) it.Cheated = (b2 & 1) != 0; }
                if (it.Hash != 0) list.Add(it);
            }
        }
        else
        {
            int n = r.Int();
            for (int i = 0; i < n; i++)
            {
                string name = r.Str();
                var it = new Item { Stack = r.Int(), Durability = r.Float() };
                it.X = r.Int(); it.Y = r.Int();
                it.Equipped = r.Bool();
                if (ver >= 101) it.Quality = r.Int();
                if (ver >= 102) it.Variant = r.Int();
                if (ver >= 103) { it.CrafterId = r.Long(); it.CrafterName = r.Str(); }
                if (ver >= 104) { int c = r.Int(); for (int k = 0; k < c; k++) { var key = r.Str(); it.Custom.Add(new(key, r.Str())); } }
                if (ver >= 105) it.WorldLevel = r.Int();
                if (ver >= 106) it.PickedUp = r.Bool();
                if (ver == 107 || ver >= 109) it.Cheated = r.Bool();
                if (name.Length > 0) { it.Hash = Hashing.Stable(name); list.Add(it); }
            }
        }
        return list;
    }

    public byte[] Serialize()
    {
        var w = new ZWriter();
        w.Int(34).Float(MaxHealth).Float(Health).Float(MaxStamina).Float(TimeSinceDeath).Str(GuardianPower).Float(GuardianCooldown);
        w.Int(110).UShort((ushort)Inventory.Count);
        foreach (var it in Inventory)
        {
            int f = 0;
            if (it.PickedUp) f |= 1;
            if (it.Equipped) f |= 2;
            if (it.Quality != 1) f |= 4;
            if (it.Stack != 1) f |= 8;
            if (it.Variant != 0) f |= 16;
            if (it.CrafterId != 0) f |= 32;
            if (it.Hash != 0) f |= 64;
            if (it.Custom.Count != 0) f |= 128;
            w.Int(it.DurabilityRaw).Byte((byte)it.X).Byte((byte)it.Y).Byte((byte)it.WorldLevel).Byte((byte)f);
            if ((f & 4) != 0) w.UShort((ushort)it.Quality);
            if ((f & 8) != 0) w.UShort((ushort)it.Stack);
            if ((f & 16) != 0) w.Int(it.Variant);
            if ((f & 32) != 0) { w.Long(it.CrafterId); w.Str(it.CrafterName); }
            if ((f & 64) != 0) w.Int(it.Hash);
            if ((f & 128) != 0) w.NumItems(it.Custom.Count);
            foreach (var kv in it.Custom) { w.Str(kv.Key); w.Str(kv.Value); }
            w.Byte((byte)(it.Cheated ? 1 : 0));
        }
        w.StrList(KnownRecipes);
        w.Int(KnownStations.Count); foreach (var kv in KnownStations) { w.Str(kv.Key); w.Int(kv.Value); }
        w.StrList(KnownMaterials).StrList(Tutorials).StrList(Uniques).StrList(Trophies).StrList(KnownBiomes);
        w.Int(KnownTexts.Count); foreach (var kv in KnownTexts) { w.Str(kv.Key.Replace("\u0016", "")); w.Str(kv.Value.Replace("\u0016", "")); }
        w.Str(Beard).Str(Hair).V3(SkinColor).V3(HairColor).Int(Model);
        w.Int(Foods.Count); foreach (var f in Foods) { w.Str(f.Name); w.Float(f.Time); }
        w.Int(2).Int(Skills.Count); foreach (var s in Skills) { w.Int(s.Id); w.Float(s.Level); w.Float(s.Accumulator); }
        w.Int(CustomData.Count); foreach (var kv in CustomData) { w.Str(kv.Key); w.Str(kv.Value); }
        w.Float(Stamina).Float(MaxEitr).Float(Eitr);
        w.ByteArray(BuildUi ?? Array.Empty<byte>());
        w.Int(PseudoCounter.Count); foreach (var kv in PseudoCounter) { w.Int(kv.Key); w.Int(kv.Value); }
        w.Int(UpgradeSeeds.Count); foreach (var kv in UpgradeSeeds) { w.Int(kv.Key); w.Int(kv.Value); }
        return w.ToArray();
    }

    public Skill GetSkill(int id, bool create = false)
    {
        var s = Skills.FirstOrDefault(x => x.Id == id);
        if (s == null && create) { s = new Skill { Id = id }; Skills.Add(s); }
        return s;
    }
}

/// <summary>A Valheim character file (.fch).</summary>
public sealed class Character
{
    public string FilePath;
    public int Version;
    public StatBlock[] Stats = Enumerable.Range(0, 10).Select(_ => new StatBlock()).ToArray();
    public bool FirstSpawn = true;
    public List<WorldData> Worlds = new();
    public string Name = "Stranger";
    public long PlayerId;
    public string StartSeed = "";
    public bool UsedCheats;
    public long DateCreated;
    public PlayerData Player;
    public byte[] PlayerRaw;

    public const int CurrentVersion = 47;
    public string FileName => Path.GetFileNameWithoutExtension(FilePath);

    public static Character Load(string path)
    {
        var file = File.ReadAllBytes(path);
        var fr = new ZReader(file);
        int len = fr.Int();
        if (len <= 0 || len > file.Length - 4) throw new InvalidDataException("Not a Valheim character file");
        var data = fr.Bytes(len);
        var c = Parse(data);
        c.FilePath = path;
        return c;
    }

    public static Character Parse(byte[] data)
    {
        var r = new ZReader(data);
        var c = new Character { Version = r.Int() };
        int v = c.Version;
        if (v > CurrentVersion) throw new InvalidDataException($"Character version {v} is newer than this editor supports ({CurrentVersion}).");
        if (v < 27) throw new InvalidDataException($"Character version {v} is too old.");
        if (v >= 46 || v == 44)
        {
            int ns = r.Int(), nd = r.Int();
            for (int d = 0; d < nd; d++)
            {
                var sb = d < 10 ? c.Stats[d] : new StatBlock();
                for (int j = 0; j < ns; j++) { float f = r.Float(); if (j < sb.Values.Length) sb.Values[j] = f; }
                sb.KnownWorlds = r.StrFloatList(); sb.KnownWorldKeys = r.StrFloatList(); sb.KnownCommands = r.StrFloatList();
                int ne = r.Int();
                for (int e = 0; e < ne; e++) { var l = r.StrFloatList(); if (e < 5) sb.Enemy[e] = l; }
                sb.Pickups = r.StrFloatList(); sb.Crafts = r.StrFloatList(); sb.Pickables = r.StrFloatList(); sb.Foods = r.StrFloatList(); sb.Pieces = r.StrFloatList();
            }
        }
        else if (v >= 38)
        {
            int n = r.Int();
            for (int j = 0; j < n; j++) { float f = r.Float(); if (j < 205) c.Stats[0].Values[j] = f; }
        }
        else if (v >= 28)
        {
            c.Stats[0].Values[(int)StatId.EnemyKills] = r.Int();
            c.Stats[0].Values[(int)StatId.Deaths] = r.Int();
            c.Stats[0].Values[(int)StatId.CraftsOrUpgrades] = r.Int();
            c.Stats[0].Values[(int)StatId.Builds] = r.Int();
        }
        if (v >= 40) c.FirstSpawn = r.Bool();
        int nw = r.Int();
        for (int i = 0; i < nw; i++)
        {
            var w = new WorldData { Uid = r.Long(), HaveCustomSpawn = r.Bool(), Spawn = r.V3(), HaveLogout = r.Bool(), Logout = r.V3() };
            if (v >= 30) { w.HaveDeath = r.Bool(); w.Death = r.V3(); }
            w.Home = r.V3();
            if (v >= 29 && r.Bool()) w.MapRaw = r.ByteArray();
            c.Worlds.Add(w);
        }
        c.Name = r.Str();
        c.PlayerId = r.Long();
        c.StartSeed = r.Str();
        if (v >= 38)
        {
            c.UsedCheats = r.Bool();
            c.DateCreated = r.Long();
            if (v < 46 && v != 44)
            {
                var s = c.Stats[0];
                s.KnownWorlds = r.StrFloatList(); s.KnownWorldKeys = r.StrFloatList(); s.KnownCommands = r.StrFloatList();
                if (v >= 42) { s.Enemy[0] = r.StrFloatList(); s.Pickups = r.StrFloatList(); s.Crafts = r.StrFloatList(); }
            }
        }
        else c.DateCreated = new DateTimeOffset(2021, 2, 2, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        if (r.Bool())
        {
            c.PlayerRaw = r.ByteArray();
            c.Player = PlayerData.Parse(c.PlayerRaw);
        }
        if (v < 40 && c.Player != null) c.FirstSpawn = false;
        return c;
    }

    public byte[] Serialize()
    {
        var w = new ZWriter();
        w.Int(CurrentVersion).Int(205).Int(10);
        foreach (var sb in Stats)
        {
            for (int j = 0; j < 205; j++) w.Float(sb.Values[j]);
            w.StrFloatList(sb.KnownWorlds).StrFloatList(sb.KnownWorldKeys).StrFloatList(sb.KnownCommands);
            w.Int(5); foreach (var e in sb.Enemy) w.StrFloatList(e);
            w.StrFloatList(sb.Pickups).StrFloatList(sb.Crafts).StrFloatList(sb.Pickables).StrFloatList(sb.Foods).StrFloatList(sb.Pieces);
        }
        w.Bool(FirstSpawn);
        w.Int(Worlds.Count);
        foreach (var wd in Worlds)
        {
            w.Long(wd.Uid).Bool(wd.HaveCustomSpawn).V3(wd.Spawn).Bool(wd.HaveLogout).V3(wd.Logout).Bool(wd.HaveDeath).V3(wd.Death).V3(wd.Home);
            var map = wd.MapLoaded ? wd.Map.Serialize() : wd.MapRaw;
            w.Bool(map != null);
            if (map != null) w.ByteArray(map);
        }
        w.Str(Name).Long(PlayerId).Str(StartSeed).Bool(UsedCheats).Long(DateCreated);
        var pd = Player?.Serialize() ?? PlayerRaw;
        w.Bool(pd != null);
        if (pd != null) w.ByteArray(pd);
        return w.ToArray();
    }

    /// <summary>File bytes exactly like the game writes them: length, data, SHA-512 length, SHA-512.</summary>
    public byte[] ToFile()
    {
        var data = Serialize();
        var hash = SHA512.HashData(data);
        var w = new ZWriter();
        w.Int(data.Length).Raw(data).Int(hash.Length).Raw(hash);
        return w.ToArray();
    }

    public WorldData WorldByUid(long uid) => Worlds.FirstOrDefault(w => w.Uid == uid);
}

/// <summary>Player statistics (PlayerStatType in the game).</summary>
public enum StatId
{
    Deaths, CraftsOrUpgrades, Builds, Jumps, Cheats, EnemyHits, EnemyKills, EnemyKillsLastHits, PlayerHits, PlayerKills, HitsTakenEnemies, HitsTakenPlayers, ItemsPickedUp, Crafts, Upgrades, PortalsUsed, DistanceTraveled, DistanceWalk, DistanceRun, DistanceSail, DistanceAir, TimeInBase, TimeOutOfBase, Sleep, ItemStandUses, ArmorStandUses, WorldLoads, TreeChops, Tree, TreeTier0, TreeTier1, TreeTier2, TreeTier3, TreeTier4, TreeTier5, LogChops, Logs, MineHits, Mines, MineTier0, MineTier1, MineTier2, MineTier3, MineTier4, MineTier5, RavenHits, RavenTalk, RavenAppear, CreatureTamed, FoodEaten, SkeletonSummons, ArrowsShot, TombstonesOpenedOwn, TombstonesOpenedOther, TombstonesFit, DeathByUndefined, DeathByEnemyHit, DeathByPlayerHit, DeathByFall, DeathByDrowning, DeathByBurning, DeathByFreezing, DeathByPoisoned, DeathBySmoke, DeathByWater, DeathByEdgeOfWorld, DeathByImpact, DeathByCart, DeathByTree, DeathBySelf, DeathByStructural, DeathByTurret, DeathByBoat, DeathByStalagtite, DoorsOpened, DoorsClosed, BeesHarvested, SapHarvested, TurretAmmoAdded, TurretTrophySet, TrapArmed, TrapTriggered, PlaceStacks, PortalDungeonIn, PortalDungeonOut, BossKills, BossLastHits, SetGuardianPower, SetPowerEikthyr, SetPowerElder, SetPowerBonemass, SetPowerModer, SetPowerYagluth, SetPowerQueen, SetPowerAshlands, SetPowerDeepNorth, UseGuardianPower, UsePowerEikthyr, UsePowerElder, UsePowerBonemass, UsePowerModer, UsePowerYagluth, UsePowerQueen, UsePowerAshlands, UsePowerDeepNorth, DeathByCatapult, DeathByCinderFire, DeathByAshlandsOcean, DeathByIncinerator, CraftFood, CraftFoodBonus, CraftGrill, CraftGrillBurnt, CraftGrillBonus, CraftWeapon, CraftArmor, CraftTrinket, CraftAmmo, CraftMaterial, CraftTool, CraftTorch, CraftBait, CraftOther, HarvestCrop, HarvestBerry, HarvestMushroom, HarvestVine, HarvestBonus, ConsecutiveDaysSurvived, ConsecutiveDaysSurvivedMax, MaxBuildingHeight, MaxBuildingHeightWorld, MaxComfort, TreasureBuriedFound, TreasureDungeonFound, TreasureLocationFound, LeviathanSink, LavaLeviathanSink, ExploreNorth, ExploreSouth, ExploreEast, ExploreWest, ExploreNorthNoMap, ExploreSouthNoMap, ExploreEastNoMap, ExploreWestNoMap, BossKillMultiplayer, BossKillSolo, VillagePointsMax, DeepestDungeon, DistanceSailHelm, PlayerSpawn, DeathByTreeTier0, DeathByTreeTier1, DeathByTreeTier2, DeathByTreeTier3, DeathByTreeTier4, DeathByTreeTier5, FishHooked, FishLost, FishCaught, FishCaughtTier0, FishCaughtTier1, FishCaughtTier2, FishCaughtTier3, FishCaughtTier4, FishCaughtTier5, FishCaughtTier6, BuiltPieces, BuiltPiecesNoDebt, BuildPiecesRemoved, BuildClusterMisc, BuildClusterCrafting, BuildClusterBuilding, BuildClusterFloor, BuildClusterWall, BuildClusterRoof, BuildClusterArchitecture, BuildClusterFurniture, BuildClusterLighting, BuildClusterDecor, BuildClusterStorage, BuildClusterTransport, BuildClusterFood, BuildClusterMeads, BuildClusterFeasts, BuildClusterDefense, BuildClusterStacks, BuildClusterStairs, BuildClusterDoors, BuildClusterSeasonal, TamedPetting, TamedCommand, TreeFir, TreeOak, TreePine, TreeAshlands, TreeYggdrasilShoot, TreeSwamp, TreeBeech, TreeBirch, TreeSnowFir, TreeSnowPine, DeathByDrawBridge, DeathByAshlandsLava,
}
