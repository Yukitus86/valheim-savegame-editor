using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VSE.Core;

public sealed class GameItem
{
    [JsonPropertyName("p")] public string Prefab { get; set; }
    [JsonPropertyName("h")] public int Hash { get; set; }
    [JsonPropertyName("t")] public string Token { get; set; }
    [JsonPropertyName("en")] public string En { get; set; }
    [JsonPropertyName("de")] public string De { get; set; }
    [JsonPropertyName("ty")] public int Type { get; set; }
    [JsonPropertyName("st")] public int MaxStack { get; set; }
    [JsonPropertyName("q")] public int MaxQuality { get; set; }
    [JsonPropertyName("w")] public float Weight { get; set; }
    [JsonPropertyName("v")] public int Value { get; set; }
    [JsonPropertyName("tp")] public int Teleportable { get; set; }
    [JsonPropertyName("d")] public float MaxDurability { get; set; }
    [JsonPropertyName("dl")] public float DurabilityPerLevel { get; set; }
    [JsonPropertyName("ud")] public int UseDurability { get; set; }
    [JsonPropertyName("var")] public int Variants { get; set; }
    [JsonPropertyName("fh")] public float FoodHealth { get; set; }
    [JsonPropertyName("fs")] public float FoodStamina { get; set; }
    [JsonPropertyName("fe")] public float FoodEitr { get; set; }
    [JsonPropertyName("fb")] public float FoodBurnTime { get; set; }
    [JsonPropertyName("fr")] public float FoodRegen { get; set; }
    [JsonPropertyName("ar")] public float Armor { get; set; }
    [JsonPropertyName("al")] public float ArmorPerLevel { get; set; }
    [JsonPropertyName("bp")] public float BlockPower { get; set; }
    [JsonPropertyName("sk")] public int Skill { get; set; }
    [JsonPropertyName("set")] public string Set { get; set; }
    [JsonPropertyName("ic")] public string Icon { get; set; }
    [JsonPropertyName("dlc")] public string Dlc { get; set; }
    [JsonPropertyName("dmg")] public Dictionary<string, float> Damage { get; set; }
    [JsonPropertyName("desc_en")] public string DescEn { get; set; }
    [JsonPropertyName("desc_de")] public string DescDe { get; set; }

    [JsonIgnore] public string Name => Loc.G(En, De);
    [JsonIgnore] public string Desc => Loc.G(DescEn, DescDe);
    [JsonIgnore] public bool IsFood => FoodHealth > 0 || FoodStamina > 0 || FoodEitr > 0;
    [JsonIgnore] public bool Stackable => MaxStack > 1;
    [JsonIgnore] public ItemCat Category => GameDb.CategoryOf(this);
    public float DurabilityAt(int quality) => MaxDurability + Math.Max(0, quality - 1) * DurabilityPerLevel;
}

public enum ItemCat { Weapons, Armor, Tools, Food, Potions, Materials, Trophies, Ammo, Misc }

public sealed class GameRecipe
{
    [JsonPropertyName("i")] public string Item { get; set; }
    [JsonPropertyName("a")] public int Amount { get; set; }
    [JsonPropertyName("s")] public string Station { get; set; }
    [JsonPropertyName("l")] public int Level { get; set; }
    [JsonPropertyName("r")] public List<List<JsonElement>> Resources { get; set; }
    [JsonPropertyName("n")] public string Name { get; set; }
}

public sealed class GamePiece
{
    [JsonPropertyName("t")] public string Token { get; set; }
    [JsonPropertyName("en")] public string En { get; set; }
    [JsonPropertyName("de")] public string De { get; set; }
    [JsonPropertyName("cat")] public int Category { get; set; }
    [JsonPropertyName("ic")] public string Icon { get; set; }
    [JsonPropertyName("tool")] public string Tool { get; set; }
    [JsonPropertyName("s")] public string Station { get; set; }
    [JsonPropertyName("p")] public string Prefab { get; set; }
    [JsonIgnore] public string Name => Loc.G(En, De);
}

public sealed class GameStation
{
    [JsonPropertyName("t")] public string Token { get; set; }
    [JsonPropertyName("en")] public string En { get; set; }
    [JsonPropertyName("de")] public string De { get; set; }
    [JsonPropertyName("max")] public int MaxLevel { get; set; }
    [JsonPropertyName("ic")] public string Icon { get; set; }
    [JsonIgnore] public string Name => Loc.G(En, De);
}

public sealed class GameEffect
{
    [JsonPropertyName("n")] public string Id { get; set; }
    [JsonPropertyName("t")] public string Token { get; set; }
    [JsonPropertyName("en")] public string En { get; set; }
    [JsonPropertyName("de")] public string De { get; set; }
    [JsonPropertyName("ic")] public string Icon { get; set; }
    [JsonPropertyName("cd")] public float Cooldown { get; set; }
    [JsonPropertyName("ttl")] public float Ttl { get; set; }
    [JsonIgnore] public string Name => Loc.G(En, De);
}

public sealed class GameSkill
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("n")] public string Key { get; set; }
    [JsonPropertyName("en")] public string En { get; set; }
    [JsonPropertyName("de")] public string De { get; set; }
    [JsonPropertyName("den")] public string DescEn { get; set; }
    [JsonPropertyName("dde")] public string DescDe { get; set; }
    [JsonIgnore] public string Name => Loc.G(En, De);
    [JsonIgnore] public string Desc => Loc.G(DescEn, DescDe);
}

public sealed class GameLocation
{
    [JsonPropertyName("p")] public string Prefab { get; set; }
    [JsonPropertyName("h")] public int Hash { get; set; }
    [JsonPropertyName("b")] public int Biome { get; set; }
    [JsonPropertyName("u")] public int Unique { get; set; }
    [JsonPropertyName("q")] public int Quantity { get; set; }
}

public sealed class GameEvent
{
    [JsonPropertyName("n")] public string Id { get; set; }
    [JsonPropertyName("en")] public string En { get; set; }
    [JsonPropertyName("de")] public string De { get; set; }
    [JsonIgnore] public string Name => Loc.G(En, De);
}

public sealed class ModSetting
{
    [JsonPropertyName("opt")] public int Option { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; }
    [JsonPropertyName("keys")] public List<string> Keys { get; set; }
}
public sealed class ModSlider
{
    [JsonPropertyName("mod")] public int Modifier { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; }
    [JsonPropertyName("settings")] public List<ModSetting> Settings { get; set; }
}
public sealed class ModToggle
{
    [JsonPropertyName("key")] public string Key { get; set; }
    [JsonPropertyName("on")] public int DefaultOn { get; set; }
    [JsonPropertyName("tip")] public string Tip { get; set; }
}
public sealed class ModPreset
{
    [JsonPropertyName("preset")] public int Preset { get; set; }
    [JsonPropertyName("keys")] public List<string> Keys { get; set; }
}
public sealed class GameModifiers
{
    [JsonPropertyName("sliders")] public List<ModSlider> Sliders { get; set; }
    [JsonPropertyName("toggles")] public List<ModToggle> Toggles { get; set; }
    [JsonPropertyName("presets")] public List<ModPreset> Presets { get; set; }
}

public sealed class GamePrefab
{
    [JsonPropertyName("p")] public string Prefab { get; set; }
    [JsonPropertyName("h")] public int Hash { get; set; }
    [JsonPropertyName("k")] public string Kind { get; set; }
    [JsonPropertyName("t")] public string Token { get; set; }
    [JsonPropertyName("en")] public string En { get; set; }
    [JsonPropertyName("de")] public string De { get; set; }
    [JsonIgnore] public string Name => string.IsNullOrEmpty(Loc.G(En, De)) ? ChestName() ?? GameDb.Pretty(Prefab.Replace("piece_", "")) : (Loc.G(En, De));

    /// <summary>Readable names for the game's treasure chests, which only have a technical name ("TreasureChest_meadows_buried").</summary>
    private string ChestName()
    {
        if (Prefab.StartsWith("loot_chest")) return Loc.T("Beutetruhe", "Loot chest");
        if (Prefab.StartsWith("shipwreck_")) return Loc.T("Truhe im Schiffswrack", "Shipwreck chest");
        if (Prefab == "stonechest") return Loc.T("Steintruhe", "Stone chest");
        if (!Prefab.StartsWith("TreasureChest")) return null;
        var where = new List<string>();
        foreach (var w in Prefab.Split('_').Skip(1))
        {
            var n = w switch
            {
                "meadows" => GameDb.Text("$biome_meadows"), "blackforest" => GameDb.Text("$biome_blackforest"), "swamp" => GameDb.Text("$biome_swamp"), "mountains" => GameDb.Text("$biome_mountain"),
                "heath" or "plains" => GameDb.Text("$biome_plains"), "ashland" => GameDb.Text("$biome_ashlands"), "deepnorth" => GameDb.Text("$biome_deepnorth"),
                "fCrypt" or "forestcrypt" => Loc.T("Grabkammer", "Burial chambers"), "sunkencrypt" => Loc.T("Versunkene Krypta", "Sunken crypt"), "trollcave" => Loc.T("Trollhöhle", "Troll cave"),
                "mountaincave" => Loc.T("Frosthöhle", "Frost cave"), "plainsfortress" => Loc.T("Fuling-Festung", "Fuling fortress"), "dvergrtower" => Loc.T("Dvergr-Turm", "Dvergr tower"),
                "dvergrtown" => Loc.T("Dvergr-Mine", "Infested mine"), "dvergr" => "Dvergr", "village" => Loc.T("Dorf", "Village"), "memorial" => Loc.T("Gedenkstätte", "Memorial"), "morkhalla" => "Morkhalla",
                "buried" => Loc.T("vergraben", "buried"), "hildir" => "Hildir", _ => null,
            };
            if (n != null) where.Add(n);
        }
        return Loc.T("Schatztruhe", "Treasure chest") + (where.Count > 0 ? " · " + string.Join(", ", where) : "");
    }
}

public sealed class GameData
{
    [JsonPropertyName("version")] public string Version { get; set; }
    [JsonPropertyName("items")] public List<GameItem> Items { get; set; }
    [JsonPropertyName("recipes")] public List<GameRecipe> Recipes { get; set; }
    [JsonPropertyName("pieces")] public List<GamePiece> Pieces { get; set; }
    [JsonPropertyName("stations")] public List<GameStation> Stations { get; set; }
    [JsonPropertyName("statusEffects")] public List<GameEffect> Effects { get; set; }
    [JsonPropertyName("skills")] public List<GameSkill> Skills { get; set; }
    [JsonPropertyName("modifiers")] public GameModifiers Modifiers { get; set; }
    [JsonPropertyName("loc")] public Dictionary<string, List<string>> LocTokens { get; set; }
    [JsonPropertyName("locations")] public List<GameLocation> Locations { get; set; }
    [JsonPropertyName("events")] public List<GameEvent> Events { get; set; }
    [JsonPropertyName("consts")] public Dictionary<string, double> Consts { get; set; }
    [JsonPropertyName("custom")] public Dictionary<string, List<List<string>>> Custom { get; set; }
    [JsonPropertyName("prefabs")] public List<GamePrefab> Prefabs { get; set; }
    [JsonPropertyName("containers")] public Dictionary<string, List<JsonElement>> Containers { get; set; }
}

/// <summary>Embedded game database (generated from the game files by tools/gen_gamedata.py).</summary>
public static class GameDb
{
    private static GameData _d;
    private static Dictionary<int, GameItem> _byHash;
    private static Dictionary<string, GameItem> _byPrefab, _byToken;
    private static Dictionary<string, GamePiece> _pieceByToken;

    public static GameData D { get { Init(); return _d; } }

    public static void Init()
    {
        if (_d != null) return;
        using var s = typeof(GameDb).Assembly.GetManifestResourceStream("gamedata.json.gz")!;
        using var gz = new GZipStream(s, CompressionMode.Decompress);
        _d = JsonSerializer.Deserialize<GameData>(gz)!;
        _byHash = new(); _byPrefab = new(StringComparer.OrdinalIgnoreCase); _byToken = new();
        foreach (var i in _d.Items)
        {
            _byHash.TryAdd(i.Hash, i);
            _byPrefab.TryAdd(i.Prefab, i);
            _byToken.TryAdd(i.Token, i);
        }
        _pieceByToken = new();
        foreach (var p in _d.Pieces) _pieceByToken.TryAdd(p.Token, p);
    }

    public static IReadOnlyList<GameItem> Items => D.Items;
    public static GameItem ItemByHash(int h) { Init(); return _byHash.GetValueOrDefault(h); }
    public static GameItem ItemByPrefab(string p) { Init(); return p == null ? null : _byPrefab.GetValueOrDefault(p); }
    public static GameItem ItemByToken(string t) { Init(); return t == null ? null : _byToken.GetValueOrDefault(t); }
    public static GamePiece PieceByToken(string t) { Init(); return _pieceByToken.GetValueOrDefault(t); }
    public static GameStation Station(string token) => D.Stations.FirstOrDefault(s => s.Token == token);
    public static GameSkill Skill(int id) => D.Skills.FirstOrDefault(s => s.Id == id);
    public static GameEffect Effect(string id) => D.Effects.FirstOrDefault(e => e.Id == id);
    public static GameLocation Location(int hash) => D.Locations.FirstOrDefault(l => l.Hash == hash);
    private static Dictionary<int, GamePrefab> _prefabs;
    public static GamePrefab Prefab(int hash)
    {
        _prefabs ??= (D.Prefabs ?? new()).GroupBy(p => p.Hash).ToDictionary(g => g.Key, g => g.First());
        return _prefabs.GetValueOrDefault(hash);
    }
    /// <summary>Container grid size (width, height) for a prefab, or null.</summary>
    public static (int W, int H)? ContainerSize(string prefab)
        => D.Containers != null && prefab != null && D.Containers.TryGetValue(prefab, out var v) && v.Count >= 2 ? (v[0].GetInt32(), v[1].GetInt32()) : null;

    public static int DayLength => D.Consts != null && D.Consts.TryGetValue("dayLength", out var v) ? (int)v : 1800;
    public static float MapPixelSize => D.Consts != null && D.Consts.TryGetValue("pixelSize", out var v) ? (float)v : 12f;

    /// <summary>Without the colour tags the game puts around some names.</summary>
    private static string Plain(string s) => s.Contains('<') ? System.Text.RegularExpressions.Regex.Replace(s, "</?color[^>]*>", "").Trim() : s;

    /// <summary>Localised text for a $token from the embedded subset (biomes, enemies, modifiers…), falling back to items/pieces/stations.</summary>
    public static string Text(string token)
    {
        if (string.IsNullOrEmpty(token)) return token;
        var key = token.StartsWith('$') ? token[1..] : token;
        if (D.LocTokens != null && D.LocTokens.TryGetValue(key, out var v) && v.Count >= 2 && !string.IsNullOrEmpty(v[0])) return Plain(Loc.G(v[0], v[1]));
        var it = ItemByToken(token); if (it != null) return it.Name;
        var pc = PieceByToken(token); if (pc != null) return pc.Name;
        var st = Station(token); if (st != null) return st.Name;
        return Pretty(key);
    }

    public static string Pretty(string key)
    {
        foreach (var pre in new[] { "item_", "piece_", "biome_", "enemy_", "se_", "location_" })
            if (key.StartsWith(pre)) { key = key[pre.Length..]; break; }
        key = key.Replace('_', ' ');
        return key.Length > 0 ? char.ToUpperInvariant(key[0]) + key[1..] : key;
    }

    public static ItemCat CategoryOf(GameItem i)
    {
        switch (i.Type)
        {
            case 3: case 4: case 14: case 22: case 5: return ItemCat.Weapons;           // weapons, bows, shields
            case 6: case 7: case 11: case 17: case 18: case 12: case 24: return ItemCat.Armor; // armor, capes, utility, trinkets
            case 19: case 15: return ItemCat.Tools;
            case 9: case 23: return ItemCat.Ammo;
            case 13: return ItemCat.Trophies;
            case 2:
                if (i.IsFood) return ItemCat.Food;
                return ItemCat.Potions;
            case 21: return ItemCat.Food;
            case 1: return ItemCat.Materials;
            default: return ItemCat.Misc;
        }
    }

    public static string CategoryName(ItemCat c) => c switch
    {
        ItemCat.Weapons => Loc.T("Waffen", "Weapons"),
        ItemCat.Armor => Loc.T("Rüstung", "Armor"),
        ItemCat.Tools => Loc.T("Werkzeuge", "Tools"),
        ItemCat.Food => Loc.T("Nahrung", "Food"),
        ItemCat.Potions => Loc.T("Tränke & Met", "Meads & potions"),
        ItemCat.Materials => Loc.T("Materialien", "Materials"),
        ItemCat.Trophies => Loc.T("Trophäen", "Trophies"),
        ItemCat.Ammo => Loc.T("Munition", "Ammo"),
        _ => Loc.T("Sonstiges", "Misc"),
    };

    public static string CategoryGlyph(ItemCat c) => c switch
    {
        ItemCat.Weapons => "@sword",
        ItemCat.Armor => "@shield",
        ItemCat.Tools => "@hammer",
        ItemCat.Food => "@food",
        ItemCat.Potions => "@potion",
        ItemCat.Materials => "@ore",
        ItemCat.Trophies => "@trophy",
        ItemCat.Ammo => "@arrow",
        _ => "@box",
    };
}
