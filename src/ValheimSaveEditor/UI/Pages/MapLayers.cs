using System.Windows.Media;
using VSE.Core;

namespace VSE.UI.Pages;

/// <summary>One kind of marker that can be switched on and off on the map.</summary>
public sealed class MapLayer
{
    public string Id, Group, Glyph, Name; public Color Color; public bool DefaultOn;
    public List<MapMarker> Markers = new();
    /// <summary>Number shown on the switch (connected portals count as one pair).</summary>
    public int? Count;

    public bool On
    {
        get => MapLayers.Shot != null ? MapLayers.Shot.Contains(Id) : Prefs.Current.MapLayers != null && Prefs.Current.MapLayers.TryGetValue(Id, out var v) ? v : DefaultOn;
        set
        {
            if (MapLayers.Shot != null) { if (value) MapLayers.Shot.Add(Id); else MapLayers.Shot.Remove(Id); return; }
            Prefs.Current.MapLayers ??= new();
            if (value == DefaultOn) Prefs.Current.MapLayers.Remove(Id); else Prefs.Current.MapLayers[Id] = value;
            Prefs.Current.Save();
        }
    }
}

/// <summary>Collects everything the map can show: pins, world objects, bosses, dungeons and deposits.</summary>
public static class MapLayers
{
    /// <summary>Screenshot mode: exactly these layers are on and nothing is written to the settings.</summary>
    public static HashSet<string> Shot;

    public const string LinksId = "links", CheckedId = "pinx";

    // locations worth showing (prefab, glyph, EN, DE, colour, boss pin token)
    public static readonly (string P, string G, string En, string De, string Hex, string Pin)[] Special =
    {
        ("StartTemple", "@rune", "Sacrificial stones", "Opfersteine", "#4FD8FF", null),
        ("Eikthyrnir", "@crown", "Eikthyr", "Eikthyr", "#F2A23A", "$enemy_eikthyr"),
        ("GDKing", "@crown", "The Elder", "Der Uralte", "#F2A23A", "$enemy_gdking"),
        ("Bonemass", "@crown", "Bonemass", "Knochenwanst", "#F2A23A", "$enemy_bonemass"),
        ("Dragonqueen", "@crown", "Moder", "Moder", "#F2A23A", "$enemy_dragon"),
        ("GoblinKing", "@crown", "Yagluth", "Yagluth", "#F2A23A", "$enemy_goblinking"),
        ("Mistlands_DvergrBossEntrance1", "@crown", "The Queen", "Die Königin", "#F2A23A", "$enemy_seekerqueen"),
        ("FaderLocation", "@crown", "Fader", "Fader", "#F2A23A", "$enemy_fader"),
        ("DN_Bossroom", "@crown", "Kall Fimbulbringer", "Kall Fimbulbringer", "#F2A23A", "$enemy_frozenking"),
        ("Vendor_BlackForest", "@star", "Haldor (trader)", "Haldor (Händler)", "#57D68D", "Haldor"),
        ("Hildir_camp", "@star", "Hildir (trader)", "Hildir (Händlerin)", "#57D68D", "Hildir"),
        ("BogWitch_Camp", "@star", "Bog Witch (trader)", "Moorhexe (Händlerin)", "#57D68D", "Bog Witch"),
    };

    private sealed record Def(string Id, string Group, string Glyph, string Hex, Func<string> Name, string[] Locations, string[] Prefabs = null);

    // The world file lists the places of the whole map; deposits exist only where someone has already been.
    private static readonly Def[] Places =
    {
        new("crypt", "dungeon", "@skull", "#7FD1A0", () => GameDb.Text("$location_forestcrypt"), new[] { "Crypt2", "Crypt3", "Crypt4" }),
        new("troll", "dungeon", "@mountain", "#6FB3FF", () => GameDb.Text("$location_forestcave"), new[] { "TrollCave", "TrollCave02" }),
        new("bear", "dungeon", "@mountain", "#C89B6A", () => GameDb.Text("$location_bearcave"), new[] { "BearCave" }),
        new("sunken", "dungeon", "@drop", "#A7C957", () => GameDb.Text("$location_sunkencrypt"), new[] { "SunkenCrypt1", "SunkenCrypt2", "SunkenCrypt3", "SunkenCrypt4" }),
        new("frost", "dungeon", "@snow", "#BFE6FF", () => GameDb.Text("$location_mountaincave"), new[] { "MountainCave02" }),
        new("goblin", "dungeon", "@flame", "#F4D35E", () => Loc.T("Fuling-Dorf", "Fuling village"), new[] { "GoblinCamp2" }),
        new("mine", "dungeon", "@hammer", "#E08BFF", () => GameDb.Text("$location_dvergrtown"), new[] { "Mistlands_DvergrTownEntrance1", "Mistlands_DvergrTownEntrance2" }),
        new("putrid", "dungeon", "@drop", "#FF8A5C", () => GameDb.Text("$location_morgenhole"), new[] { "MorgenHole1", "MorgenHole2", "MorgenHole3" }),
        new("fortress", "dungeon", "@shield", "#FF6B4A", () => Loc.T("Verkohlte Festung", "Charred Fortress"), new[] { "CharredFortress" }),
        new("tunnels", "dungeon", "@layers", "#9AD7E8", () => GameDb.Text("$location_thehole"), new[] { "TheHole01", "TheDarkestHole" }),
        new("morkhalla", "dungeon", "@moon", "#8FA3FF", () => GameDb.Text("$location_morkhalla"), new[] { "MorkBorg" }),
        new("hildirq", "dungeon", "@star", "#FF9AD5", () => Loc.T("Hildirs Aufgaben", "Hildir's quests"), new[] { "Hildir_crypt", "Hildir_cave", "Hildir_plainsfortress" }),

        new("giant", "resource", "@skull", "#D9CBB0", () => Loc.T("Jotunn-Überreste", "Jotunn remains"), new[] { "Mistlands_Giant1", "Mistlands_Giant2" }),
        new("tar", "resource", "@drop", "#B08D57", () => Loc.T("Teergrube", "Tar pit"), new[] { "TarPit1", "TarPit2", "TarPit3", "TarPit1_1", "TarPit2_1", "TarPit3_1" }),
        new("drake", "resource", "@feather", "#A6C8FF", () => Loc.T("Drachennest", "Drake nest"), new[] { "DrakeNest01" }),
        new("flametal", "resource", "@flame", "#FF7A3D", () => Loc.T("Flammenmetall", "Flametal"), new[] { "LeviathanLava" }, new[] { "FlametalRockstand", "FlametalRockstand_frac", "MineRock_Meteorite" }),
        new("copper", "resource", "@ore", "#E8915A", () => Loc.T("Kupfervorkommen", "Copper Deposit"), null, new[] { "rock4_copper", "rock4_copper_frac", "MineRock_Copper" }),
        new("tin", "resource", "@ore", "#C9D6DF", () => Loc.T("Zinnvorkommen", "Tin Deposit"), null, new[] { "MineRock_Tin" }),
        new("scrap", "resource", "@ore", "#A88B6A", () => Loc.T("Schlammiger Schrotthaufen", "Muddy Scrap Pile"), null, new[] { "mudpile_beacon", "mudpile", "mudpile_frac", "mudpile2", "mudpile2_frac", "mudpile_old" }),
        new("silver", "resource", "@ore", "#E6F0FF", () => Loc.T("Silberader", "Silver Vein"), null, new[] { "silvervein", "silvervein_frac", "rock3_silver", "rock3_silver_frac" }),
        new("obsidian", "resource", "@ore", "#8C7BD1", () => Loc.T("Obsidianvorkommen", "Obsidian Deposit"), null, new[] { "MineRock_Obsidian" }),
        new("gold", "resource", "@ore", "#FFD84D", () => Loc.T("Versteinerter Gammeltroll", "Petrified Gammeltroll"), null, new[] { "goldvein", "goldvein_frac" }),
        new("leviathan", "resource", "@swim", "#5FD3C4", () => Loc.T("Leviathan (Chitin)", "Leviathan (chitin)"), null, new[] { "Leviathan" }),
    };

    public static string HildirName(string p) => p switch
    {
        "Hildir_crypt" => Loc.T("Hildir: Schwelendes Grab", "Hildir: Smouldering Tomb"),
        "Hildir_cave" => Loc.T("Hildir: Heulende Kaverne", "Hildir: Howling Cavern"),
        _ => Loc.T("Hildir: Versiegelter Turm", "Hildir: Sealed Tower"),
    };

    /// <summary>World layers (without the character's own pins).</summary>
    public static List<MapLayer> ForWorld(WorldSave ws, WorldObjects objects, List<MapLink> links)
    {
        var list = new List<MapLayer>();
        if (ws == null) return list;
        MapLayer Add(string id, string group, string glyph, string name, Color color, bool on) { var l = new MapLayer { Id = id, Group = group, Glyph = glyph, Name = name, Color = color, DefaultOn = on }; list.Add(l); return l; }

        // ---- objects
        var portals = Add("portals", "world", "@teleport", Loc.T("Portale", "Portals"), Ui.PurpleC, true);
        var linkLayer = Add(LinksId, "world", "@compass", Loc.T("Portal-Verbindungen", "Portal links"), Ui.PurpleC, true);
        var ships = Add("ships", "world", "@ship", Loc.T("Schiffe", "Ships"), Ui.InfoC, true);
        var beds = Add("beds", "world", "@bed", Loc.T("Betten", "Beds"), Ui.LeafC, true);
        var tamed = Add("tamed", "world", "@horse", Loc.T("Tiere", "Animals"), Ui.LeafC, true);
        var graves = Add("graves", "world", "@skull", Loc.T("Grabsteine", "Tombstones"), Ui.DangerC, true);

        // ---- places
        var bosses = Add("bosses", "place", "@crown", Loc.T("Bosse", "Bosses"), Ui.AccentC, false);
        var traders = Add("traders", "place", "@star", Loc.T("Händler", "Traders"), Ui.Hex("#57D68D"), false);
        var start = Add("start", "place", "@rune", Loc.T("Opfersteine", "Sacrificial stones"), Ui.NeonC, false);
        var special = Special.ToDictionary(x => Hashing.Stable(x.P));
        var placeDefs = new Dictionary<int, (Def D, MapLayer L, string P)>(); var prefabDefs = new Dictionary<int, MapLayer>();
        foreach (var d in Places)
        {
            var l = Add(d.Id, d.Group, d.Glyph, d.Name(), Ui.Hex(d.Hex), false);
            foreach (var p in d.Locations ?? Array.Empty<string>()) placeDefs[Hashing.Stable(p)] = (d, l, p);
            foreach (var p in d.Prefabs ?? Array.Empty<string>()) prefabDefs[Hashing.Stable(p)] = l;
        }
        foreach (var l in ws.Locations)
        {
            if (special.TryGetValue(l.Hash, out var sp))
            {
                var target = sp.G == "@crown" ? bosses : sp.G == "@star" ? traders : start;
                // traders settle at the first of several possible places that somebody visits
                bool maybe = target == traders && !l.Placed && ws.Locations.Count(o => o.Hash == l.Hash) > 1;
                target.Markers.Add(new MapMarker { Pos = l.Pos, Glyph = sp.G, Label = Loc.T(sp.De, sp.En), Color = Ui.Hex(sp.Hex), Detail = maybe ? Loc.T("möglicher Ort", "possible place") : null });
            }
            else if (placeDefs.TryGetValue(l.Hash, out var pd))
                pd.L.Markers.Add(new MapMarker { Pos = l.Pos, Glyph = pd.L.Glyph, Label = pd.D.Id == "hildirq" ? HildirName(pd.P) : pd.L.Name, Color = pd.L.Color, Small = true });
        }

        // ---- objects
        var doors = new List<(Zdo Z, MapMarker M)>();
        foreach (var z in objects?.All ?? Enumerable.Empty<Zdo>())
        {
            if (prefabDefs.TryGetValue(z.Prefab, out var res)) { if (z.Y < 4000) res.Markers.Add(new MapMarker { Pos = z.Position, Glyph = res.Glyph, Label = res.Name, Color = res.Color, Small = true }); } // above 4000 m: inside a dungeon
            else if (ObjectsPage.IsPortal(z))
            {
                var m = new MapMarker { Pos = z.Position, Glyph = "@teleport", Label = z.GetString(ZKeys.Tag) is { Length: > 0 } tg ? tg : Loc.T("Portal", "Portal"), Color = Ui.PurpleC };
                portals.Markers.Add(m); doors.Add((z, m));
            }
            else if (ObjectsPage.IsShip(z))
            {
                var mod = z.Info == null ? ModItems.Find(z.Prefab) : null;
                ships.Markers.Add(new MapMarker { Pos = z.Position, Glyph = "@ship", Label = z.Info?.Name ?? (mod != null ? ModName(mod) : Loc.T("Schiff (Mod)", "Ship (mod)")), Color = Ui.InfoC, Detail = mod == null ? null : "Mod: " + mod.Mod });
            }
            else if (z.Info == null && z.Strings.Count == 0 && z.Ints.Count == 0) { }
            else if (ObjectsPage.IsTombstone(z)) graves.Markers.Add(new MapMarker { Pos = z.Position, Glyph = "@skull", Label = Loc.T("Grab: ", "Grave: ") + z.GetString(ZKeys.OwnerName), Color = Ui.DangerC });
            else if (ObjectsPage.IsBed(z)) beds.Markers.Add(new MapMarker { Pos = z.Position, Glyph = "@bed", Label = Loc.T("Bett ", "Bed ") + z.GetString(ZKeys.OwnerName), Color = Ui.LeafC });
            else if (ObjectsPage.IsTamed(z)) tamed.Markers.Add(new MapMarker { Pos = z.Position, Glyph = "@horse", Label = z.GetString(ZKeys.TamedName) is { Length: > 0 } tn ? tn : z.Info?.Name ?? Loc.T("Tier", "Animal"), Color = Ui.LeafC });
        }
        foreach (var l in list)
        {
            if (l.Group == "world") foreach (var m in l.Markers) m.Over = true;
            if (l != tamed && l.Group != "resource") continue;
            l.Count = l.Markers.Count; l.Markers = Merge(l.Markers, l == tamed ? 24 : 40);
        }

        // ---- portal pairs: both ends carry the same connection number
        var open = new Dictionary<int, (Zdo Z, MapMarker M)>(); var linked = new HashSet<MapMarker>(); int pairs = 0;
        void Link(MapMarker a, MapMarker b)
        {
            links.Add(new MapLink { A = a.Pos, B = b.Pos }); pairs++;
            linked.Add(a); linked.Add(b);
            a.Detail = b.Detail = "⇄ " + Loc.Distance(Dist(a.Pos, b.Pos));
        }
        foreach (var d in doors.Where(d => (d.Z.ConnType & 0xF) == 1))
            if (!open.Remove(d.Z.ConnHash, out var o)) open[d.Z.ConnHash] = d;
            else if (o.Z.GetString(ZKeys.Tag) == d.Z.GetString(ZKeys.Tag)) Link(o.M, d.M); // renamed in the editor: the game cuts the old connection
        // just built or renamed and not yet paired by the game: two ends with the same name
        foreach (var g in doors.Where(d => !linked.Contains(d.M) && d.Z.GetString(ZKeys.Tag).Length > 0).GroupBy(d => d.Z.GetString(ZKeys.Tag)).Where(g => g.Count() == 2).ToList())
            Link(g.First().M, g.Last().M);
        foreach (var d in doors) if (!linked.Contains(d.M)) { d.M.Detail = Loc.T("nicht verbunden", "not connected"); d.M.Color = Ui.Hex("#8E7BA8"); }
        linkLayer.Count = pairs;
        return list;
    }

    /// <summary>Readable name of a mod object: "DM_FastKarve" becomes "Fast Karve" if the mod has no text file.</summary>
    private static string ModName(ModItems.Hit h)
    {
        if (!string.IsNullOrWhiteSpace(h.Display)) return h.Display;
        var n = System.Text.RegularExpressions.Regex.Replace(h.Name, "^[A-Z]{1,4}_", "");
        return GameDb.Pretty(System.Text.RegularExpressions.Regex.Replace(n, "(?<=[a-z])(?=[A-Z])", " "));
    }

    /// <summary>Where the character lives, logged out and died.</summary>
    public static List<MapLayer> ForPositions(WorldData wd)
    {
        var home = new MapLayer { Id = "home", Group = "position", Glyph = "@bed", Name = Loc.T("Zuhause", "Home"), Color = Ui.LeafC, DefaultOn = true };
        home.Markers.Add(new MapMarker { Pos = wd.Home, Glyph = "@bed", Label = Loc.T("Zuhause / Bett", "Home / bed"), Color = Ui.LeafC, Big = true });
        if (wd.HaveCustomSpawn) home.Markers.Add(new MapMarker { Pos = wd.Spawn, Glyph = "@bed", Label = Loc.T("Spawnpunkt", "Spawn point"), Color = Ui.LeafC });
        var logout = new MapLayer { Id = "logout", Group = "position", Glyph = "@user", Name = Loc.T("Logout-Position", "Logout position"), Color = Ui.NeonC, DefaultOn = true };
        if (wd.HaveLogout) logout.Markers.Add(new MapMarker { Pos = wd.Logout, Glyph = "@user", Label = logout.Name, Color = Ui.NeonC, Big = true });
        var death = new MapLayer { Id = "death", Group = "position", Glyph = "@skull", Name = Loc.T("Letzter Tod", "Last death"), Color = Ui.DangerC, DefaultOn = true };
        if (wd.HaveDeath) death.Markers.Add(new MapMarker { Pos = wd.Death, Glyph = "@skull", Label = Loc.T("Grab", "Tombstone"), Color = Ui.DangerC });
        return new() { home, logout, death };
    }

    /// <summary>The character's pins, one layer per symbol like in the game.</summary>
    public static List<MapLayer> ForPins(MapData map)
    {
        var list = new List<MapLayer>();
        foreach (var g in map.Pins.GroupBy(p => PinGroup(p.Type)).OrderBy(g => g.Key))
        {
            var l = new MapLayer { Id = "pin" + g.Key, Group = "pin", Glyph = MapPage.PinGlyph(g.Key), Name = PinTypeName(g.Key), Color = Ui.Hex("#FFFFFF"), DefaultOn = true };
            foreach (var pin in g)
                l.Markers.Add(new MapMarker { Pos = pin.Pos, Glyph = MapPage.PinGlyph(pin.Type), Label = MapPage.PinLabel(pin), Color = pin.Checked ? Ui.Hex("#7D8BA3") : Ui.Hex("#FFFFFF"), Detail = pin.Checked ? Loc.T("abgehakt", "crossed off") : null, Pin = pin });
            list.Add(l);
        }
        int done = map.Pins.Count(p => p.Checked);
        if (done > 0) list.Add(new MapLayer { Id = CheckedId, Group = "pin", Glyph = "@x", Name = Loc.T("Abgehakte", "Crossed off"), Color = Ui.Hex("#7D8BA3"), DefaultOn = true, Count = done });
        return list;
    }

    private static int PinGroup(int type) => type is 14 or 15 or 16 ? 14 : type is 0 or 1 or 2 or 3 or 4 or 5 or 6 or 9 ? type : 99;
    private static string PinTypeName(int g) => g switch
    {
        0 => Loc.T("Feuer", "Fire"), 1 => Loc.T("Haus", "House"), 2 => Loc.T("Hammer", "Hammer"), 3 => Loc.T("Kugel", "Dot"), 4 => Loc.T("Tod", "Death"), 5 => Loc.T("Bett", "Bed"),
        6 => Loc.T("Portal", "Portal"), 9 => Loc.T("Boss", "Boss"), 14 => "Hildir", _ => Loc.T("Andere", "Other"),
    };

    public static double Dist(Vec3 a, Vec3 b) => Math.Sqrt((a.X - b.X) * (double)(a.X - b.X) + (a.Z - b.Z) * (double)(a.Z - b.Z));

    /// <summary>Puts markers with the same name that stand close together into one ("Boar ×12").</summary>
    private static List<MapMarker> Merge(List<MapMarker> src, float metres)
    {
        var res = new List<MapMarker>();
        foreach (var g in src.GroupBy(m => (m.Label, (int)Math.Round(m.Pos.X / metres), (int)Math.Round(m.Pos.Z / metres))))
        {
            var first = g.First(); int n = g.Count();
            if (n > 1) first.Label += " ×" + n;
            res.Add(first);
        }
        return res;
    }
}
