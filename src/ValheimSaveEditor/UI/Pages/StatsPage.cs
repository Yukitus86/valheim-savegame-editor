using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VSE.Core;

namespace VSE.UI.Pages;

public sealed class StatsPage : PageBase
{
    public override string Glyph => "@chart";
    public override string Title => Loc.T("Statistik", "Statistics");
    public override string Subtitle => Loc.T("Alle 205 Spielerstatistiken und Kills pro Kreatur – nach Themen sortiert und bearbeitbar.", "All 205 player statistics and kills per creature – grouped by topic and editable.");

    private static int _tab;

    private static readonly (string De, string En, string Glyph, Color Col, Func<string, bool> Match)[] Groups =
    {
        ("Kampf", "Combat", "@sword", Ui.AccentC, n => n.Contains("Hit") || n.Contains("Kill") || n is "ArrowsShot" or "CreatureTamed" or "SkeletonSummons" or "TamedPetting" or "TamedCommand" || n.Contains("Sink") || n.Contains("Power")),
        ("Tode", "Deaths", "@skull", Ui.DangerC, n => n.StartsWith("Death")),
        ("Erkundung", "Exploration", "@compass", Ui.InfoC, n => n.StartsWith("Distance") || n.StartsWith("Explore") || n.StartsWith("Portal") || n.StartsWith("Treasure") || n.StartsWith("Raven") || n is "DeepestDungeon" or "Sleep" or "WorldLoads" or "TimeInBase" or "TimeOutOfBase" or "ConsecutiveDaysSurvived" or "ConsecutiveDaysSurvivedMax" or "PlayerSpawn" or "Jumps"),
        ("Bauen & Handwerk", "Building & crafting", "@hammer", Ui.LeafC, n => n.StartsWith("Craft") || n.StartsWith("Build") || n is "Builds" or "Upgrades" or "MaxBuildingHeight" or "MaxBuildingHeightWorld" or "MaxComfort" or "PlaceStacks" or "DoorsOpened" or "DoorsClosed" or "ItemStandUses" or "ArmorStandUses" or "VillagePointsMax" or "TurretAmmoAdded" or "TurretTrophySet" or "TrapArmed" or "TrapTriggered"),
        ("Sammeln", "Gathering", "@leaf", Ui.GoldC, n => n.StartsWith("Tree") || n.StartsWith("Log") || n.StartsWith("Mine") || n.StartsWith("Harvest") || n.StartsWith("Fish") || n is "BeesHarvested" or "SapHarvested" or "ItemsPickedUp" or "FoodEaten"),
    };

    public override UIElement Build(Session s)
    {
        var c = s.Char; var st = c.Stats[0].Values;
        var root = new StackPanel();
        double play = st[(int)StatId.TimeInBase] + st[(int)StatId.TimeOutOfBase];
        root.Children.Add(Widgets.Grid(200,
            Widgets.StatTile("@clock", Loc.T("Spielzeit (Welt)", "Time in worlds"), Loc.Duration(play), Ui.InfoC, Loc.T("Davon in der Basis: ", "In base: ") + Loc.Duration(st[(int)StatId.TimeInBase])),
            Widgets.StatTile("@sword", Loc.T("Kills", "Kills"), Loc.N(st[(int)StatId.EnemyKills]), Ui.AccentC),
            Widgets.StatTile("@skull", Loc.T("Tode", "Deaths"), Loc.N(st[(int)StatId.Deaths]), Ui.DangerC),
            Widgets.StatTile("@run", Loc.T("Strecke", "Distance"), Loc.Distance(st[(int)StatId.DistanceTraveled]), Ui.LeafC),
            Widgets.StatTile("@moon", Loc.T("Nächte geschlafen", "Nights slept"), Loc.N(st[(int)StatId.Sleep]), Ui.PurpleC)));

        var tabs = new List<(int, string)>();
        for (int i = 0; i < Groups.Length; i++) tabs.Add((i, Loc.T(Groups[i].De, Groups[i].En)));
        tabs.Add((Groups.Length, Loc.T("Sonstiges", "Other")));
        tabs.Add((Groups.Length + 1, Loc.T("Kills pro Kreatur", "Kills per creature")));
        root.Children.Add(Ui.Segmented(tabs, _tab, v => { _tab = v; s.Refresh(); }).M(0, 22, 0, 14));

        if (_tab == Groups.Length + 1) { root.Children.Add(Kills(s)); return root; }

        var names = Enum.GetNames<StatId>();
        IEnumerable<int> ids = _tab < Groups.Length
            ? Enumerable.Range(0, names.Length).Where(i => Groups[_tab].Match(names[i]) && FirstGroup(names[i]) == _tab)
            : Enumerable.Range(0, names.Length).Where(i => FirstGroup(names[i]) < 0);
        var g = _tab < Groups.Length ? Groups[_tab] : ("", "", "@dice", Ui.PurpleC, (Func<string, bool>)null);
        var pie = new ContentControl(); // redrawn when a number changes
        void Pie() => pie.Content = (_tab == 0 ? PowersPie(st) : _tab == 1 ? DeathsPie(st) : null)?.M(0, 0, 0, 14);
        Pie();
        root.Children.Add(pie);
        var rows = new List<UIElement>();
        foreach (var i in ids)
        {
            int id = i;
            string n = names[id];
            var hint = Ui.Mute(Hint(n, st[id]), 11);
            var num = Ui.Num(st[id], v => { foreach (var b in c.Stats.Take(2)) b.Values[id] = (float)v; hint.Text = Hint(n, v); s.Changed(); Pie(); }, 0, 1e9, n.StartsWith("Distance") ? 1 : 0, 130);
            rows.Add(Ui.Card(Ui.Split(Ui.Row(Ui.Icon(g.Item3, 14, Ui.B(g.Item4)).M(0, 0, 10, 0), Ui.Stack(Ui.Text(Label(n), 13, null, null, true), hint.Text.Length > 0 ? hint : null)), num), new Thickness(14, 10, 14, 10)));
        }
        root.Children.Add(Widgets.Grid(340, rows.ToArray()));
        root.Children.Add(Ui.Mute(Loc.T("Änderungen gelten für die Gesamtwerte (Spalte „Gesamt“ des Spiels). Erfolge werden nicht nachträglich vergeben.", "Edits apply to the overall totals. Achievements are not granted retroactively."), 11.5, true).M(2, 12, 0, 0));
        return root;
    }

    // in the order of the bosses
    private static readonly (StatId Id, string Boss)[] Powers =
    {
        (StatId.UsePowerEikthyr, "$enemy_eikthyr"), (StatId.UsePowerElder, "$enemy_gdking"), (StatId.UsePowerBonemass, "$enemy_bonemass"), (StatId.UsePowerModer, "$enemy_dragon"),
        (StatId.UsePowerYagluth, "$enemy_goblinking"), (StatId.UsePowerQueen, "$enemy_seekerqueen"), (StatId.UsePowerAshlands, "$enemy_fader"), (StatId.UsePowerDeepNorth, "$enemy_frozenking"),
    };

    private static FrameworkElement PowersPie(float[] st) => Widgets.PieCard(Loc.T("Benutzte Kräfte", "Powers used"), Loc.T("Wie oft du jede Wächterkraft eingesetzt hast.", "How often you used each guardian power."),
        Powers.Select(p => (GameDb.Text(p.Boss), (double)st[(int)p.Id])), false);

    private static FrameworkElement DeathsPie(float[] st)
    {
        var names = Enum.GetNames<StatId>();
        // "by tree" is counted a second time per kind of tree
        var causes = Enumerable.Range(0, names.Length).Where(i => names[i].StartsWith("DeathBy") && !names[i].StartsWith("DeathByTreeTier"));
        return Widgets.PieCard(Loc.T("Todesursachen", "Causes of death"), Loc.T("Valheim merkt sich nur die Art des Todes, nicht welche Kreatur es war.", "Valheim only remembers the kind of death, not which creature it was."),
            causes.Select(i => (Loc.Code == "en" ? Split(names[i][7..]) : Label(names[i]), (double)st[i])));
    }

    private static int FirstGroup(string n)
    {
        foreach (var i in new[] { 1, 4, 2, 3, 0 }) if (Groups[i].Match(n)) return i;
        return -1;
    }

    private static string Hint(string n, double v)
    {
        if (n.StartsWith("Distance")) return Loc.Distance(v);
        if (n.StartsWith("Time")) return Loc.Duration(v);
        if (n.StartsWith("MaxBuildingHeight")) return Loc.N(v, 1) + " m";
        return "";
    }

    private static readonly Dictionary<string, string> De = new()
    {
        ["Deaths"] = "Tode", ["CraftsOrUpgrades"] = "Hergestellt oder verbessert", ["Builds"] = "Gebaut", ["Jumps"] = "Sprünge", ["EnemyHits"] = "Treffer an Gegnern", ["EnemyKills"] = "Gegner getötet",
        ["EnemyKillsLastHits"] = "Todesstöße", ["PlayerHits"] = "Treffer an Spielern", ["PlayerKills"] = "Spieler getötet", ["HitsTakenEnemies"] = "Treffer von Gegnern", ["HitsTakenPlayers"] = "Treffer von Spielern",
        ["ItemsPickedUp"] = "Gegenstände aufgehoben", ["Crafts"] = "Hergestellt", ["Upgrades"] = "Verbessert", ["PortalsUsed"] = "Portale benutzt", ["DistanceTraveled"] = "Strecke gesamt", ["DistanceWalk"] = "Gelaufen",
        ["DistanceRun"] = "Gerannt", ["DistanceSail"] = "Gesegelt", ["DistanceAir"] = "In der Luft", ["TimeInBase"] = "Zeit in der Basis", ["TimeOutOfBase"] = "Zeit außerhalb", ["Sleep"] = "Geschlafen", ["WorldLoads"] = "Welt geladen",
        ["TreeChops"] = "Baumschläge", ["Tree"] = "Bäume gefällt", ["LogChops"] = "Stammschläge", ["Logs"] = "Stämme zerlegt", ["MineHits"] = "Abbauschläge", ["Mines"] = "Abgebaut", ["RavenHits"] = "Raben geschlagen",
        ["RavenTalk"] = "Mit Raben gesprochen", ["RavenAppear"] = "Rabe erschienen", ["CreatureTamed"] = "Tiere gezähmt", ["FoodEaten"] = "Gegessen", ["SkeletonSummons"] = "Skelette beschworen", ["ArrowsShot"] = "Pfeile geschossen",
        ["TombstonesOpenedOwn"] = "Eigene Gräber geöffnet", ["TombstonesOpenedOther"] = "Fremde Gräber geöffnet", ["BossKills"] = "Bosse besiegt", ["BossLastHits"] = "Boss-Todesstöße", ["DoorsOpened"] = "Türen geöffnet",
        ["DoorsClosed"] = "Türen geschlossen", ["BeesHarvested"] = "Honig geerntet", ["SapHarvested"] = "Saft geerntet", ["ConsecutiveDaysSurvived"] = "Tage am Stück überlebt", ["ConsecutiveDaysSurvivedMax"] = "Rekord: Tage am Stück",
        ["MaxBuildingHeight"] = "Höchstes Bauwerk", ["MaxComfort"] = "Höchster Komfort", ["FishCaught"] = "Fische gefangen", ["FishHooked"] = "Fische am Haken", ["FishLost"] = "Fische verloren", ["BuiltPieces"] = "Bauteile platziert",
        ["BuildPiecesRemoved"] = "Bauteile entfernt", ["DeepestDungeon"] = "Tiefster Dungeon", ["LeviathanSink"] = "Leviathane versenkt", ["PlayerSpawn"] = "Gespawnt", ["UseGuardianPower"] = "Kraft benutzt", ["SetGuardianPower"] = "Kraft gewählt",
        ["Cheats"] = "Cheats benutzt", ["ItemStandUses"] = "Gegenstandshalter benutzt", ["ArmorStandUses"] = "Rüstungsständer benutzt", ["TombstonesFit"] = "Grab komplett eingesammelt",
        ["TurretAmmoAdded"] = "Geschütz nachgeladen", ["TurretTrophySet"] = "Geschütz-Trophäe gesetzt", ["TrapArmed"] = "Fallen gespannt", ["TrapTriggered"] = "Fallen ausgelöst", ["PlaceStacks"] = "Stapel abgelegt",
        ["PortalDungeonIn"] = "Dungeons betreten", ["PortalDungeonOut"] = "Dungeons verlassen", ["CraftFood"] = "Essen gekocht", ["CraftFoodBonus"] = "Essen: Bonus", ["CraftGrill"] = "Gegrillt", ["CraftGrillBurnt"] = "Beim Grillen verbrannt",
        ["CraftGrillBonus"] = "Gegrillt: Bonus", ["CraftWeapon"] = "Waffen hergestellt", ["CraftArmor"] = "Rüstungen hergestellt", ["CraftTrinket"] = "Schmuck hergestellt", ["CraftAmmo"] = "Munition hergestellt",
        ["CraftMaterial"] = "Materialien hergestellt", ["CraftTool"] = "Werkzeuge hergestellt", ["CraftTorch"] = "Fackeln hergestellt", ["CraftBait"] = "Köder hergestellt", ["CraftOther"] = "Sonstiges hergestellt",
        ["HarvestCrop"] = "Feldfrüchte geerntet", ["HarvestBerry"] = "Beeren gepflückt", ["HarvestMushroom"] = "Pilze gepflückt", ["HarvestVine"] = "Ranken geerntet", ["HarvestBonus"] = "Ernte: Bonus",
        ["MaxBuildingHeightWorld"] = "Höchstes Bauwerk (Welt)", ["TreasureBuriedFound"] = "Vergrabene Schätze gefunden", ["TreasureDungeonFound"] = "Dungeon-Schätze gefunden", ["TreasureLocationFound"] = "Schätze an Orten gefunden",
        ["LavaLeviathanSink"] = "Lava-Leviathane versenkt", ["ExploreNorth"] = "Erkundet: Norden", ["ExploreSouth"] = "Erkundet: Süden", ["ExploreEast"] = "Erkundet: Osten", ["ExploreWest"] = "Erkundet: Westen",
        ["ExploreNorthNoMap"] = "Erkundet: Norden (ohne Karte)", ["ExploreSouthNoMap"] = "Erkundet: Süden (ohne Karte)", ["ExploreEastNoMap"] = "Erkundet: Osten (ohne Karte)", ["ExploreWestNoMap"] = "Erkundet: Westen (ohne Karte)",
        ["BossKillMultiplayer"] = "Bosse im Team besiegt", ["BossKillSolo"] = "Bosse allein besiegt", ["VillagePointsMax"] = "Dorfpunkte (Maximum)", ["DistanceSailHelm"] = "Am Steuer gesegelt", ["BuiltPiecesNoDebt"] = "Bauteile ohne Schulden",
        ["BuildClusterMisc"] = "Gebaut: Verschiedenes", ["BuildClusterCrafting"] = "Gebaut: Handwerk", ["BuildClusterBuilding"] = "Gebaut: Bauteile", ["BuildClusterFloor"] = "Gebaut: Böden", ["BuildClusterWall"] = "Gebaut: Wände",
        ["BuildClusterRoof"] = "Gebaut: Dächer", ["BuildClusterArchitecture"] = "Gebaut: Architektur", ["BuildClusterFurniture"] = "Gebaut: Möbel", ["BuildClusterLighting"] = "Gebaut: Beleuchtung", ["BuildClusterDecor"] = "Gebaut: Deko",
        ["BuildClusterStorage"] = "Gebaut: Lager", ["BuildClusterTransport"] = "Gebaut: Transport", ["BuildClusterFood"] = "Gebaut: Essen", ["BuildClusterMeads"] = "Gebaut: Met", ["BuildClusterFeasts"] = "Gebaut: Festmahle",
        ["BuildClusterDefense"] = "Gebaut: Verteidigung", ["BuildClusterStacks"] = "Gebaut: Stapel", ["BuildClusterStairs"] = "Gebaut: Treppen", ["BuildClusterDoors"] = "Gebaut: Türen", ["BuildClusterSeasonal"] = "Gebaut: Saisonales",
        ["TamedPetting"] = "Tiere gestreichelt", ["TamedCommand"] = "Tieren Befehle gegeben", ["TreeFir"] = "Fichten gefällt", ["TreeOak"] = "Eichen gefällt", ["TreePine"] = "Kiefern gefällt", ["TreeAshlands"] = "Aschenland-Bäume gefällt",
        ["TreeYggdrasilShoot"] = "Yggdrasil-Triebe gefällt", ["TreeSwamp"] = "Sumpfbäume gefällt", ["TreeBeech"] = "Buchen gefällt", ["TreeBirch"] = "Birken gefällt", ["TreeSnowFir"] = "Schneefichten gefällt", ["TreeSnowPine"] = "Schneekiefern gefällt",
    };

    private static readonly Dictionary<string, string> PowerDe = new() { ["Elder"] = "Der Uralte", ["Bonemass"] = "Knochenwanst", ["Queen"] = "Die Königin", ["Ashlands"] = "Fader", ["DeepNorth"] = "Kall Fimbulbringer" };
    private static readonly Dictionary<string, string> DeathDe = new()
    {
        ["Undefined"] = "Tod: unbekannt", ["EnemyHit"] = "Tod durch Gegner", ["PlayerHit"] = "Tod durch Spieler", ["Fall"] = "Tod durch Sturz", ["Drowning"] = "Ertrunken", ["Burning"] = "Verbrannt", ["Freezing"] = "Erfroren",
        ["Poisoned"] = "Vergiftet", ["Smoke"] = "Im Rauch erstickt", ["Water"] = "Tod durch Wasser", ["EdgeOfWorld"] = "Über den Weltrand gefallen", ["Impact"] = "Tod durch Aufprall", ["Cart"] = "Tod durch Karren",
        ["Tree"] = "Tod durch Baum", ["Self"] = "Selbst verursacht", ["Structural"] = "Tod durch Einsturz", ["Turret"] = "Tod durch Geschütz", ["Boat"] = "Tod durch Boot", ["Stalagtite"] = "Tod durch Stalaktit",
        ["Catapult"] = "Tod durch Katapult", ["CinderFire"] = "Tod durch Glutfeuer", ["AshlandsOcean"] = "Tod im Aschenland-Ozean", ["Incinerator"] = "Tod durch Verbrennungsofen", ["DrawBridge"] = "Tod durch Zugbrücke",
        ["AshlandsLava"] = "Tod durch Lava",
    };

    private static string Label(string n)
    {
        if (Loc.De && De.TryGetValue(n, out var d)) return d;
        if (Loc.De)
        {
            if (n.StartsWith("DeathByTreeTier")) return "Tod durch Baum (Stufe " + n[15..] + ")";
            if (n.StartsWith("DeathBy")) return DeathDe.TryGetValue(n[7..], out var by) ? by : "Tod durch " + Split(n[7..]);
            foreach (var (pre, post) in new[] { ("SetPower", " gewählt"), ("UsePower", " benutzt") })
                if (n.StartsWith(pre)) return "Kraft: " + (PowerDe.TryGetValue(n[8..], out var b) ? b : n[8..]) + post;
            if (n.StartsWith("TreeTier")) return "Bäume gefällt (Stufe " + n[8..] + ")";
            if (n.StartsWith("MineTier")) return "Abgebaut (Stufe " + n[8..] + ")";
            if (n.StartsWith("FishCaughtTier")) return "Fische gefangen (Stufe " + n[14..] + ")";
        }
        var en = Split(n);
        return Loc.Ru ? Loc.T(en, en) : en;
    }

    private static string Split(string n) => Regex.Replace(n, "(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ");

    // creatures whose trophy has another name, or that borrow the picture of a close relative
    private static readonly Dictionary<string, string> Trophy = new(StringComparer.OrdinalIgnoreCase)
    {
        ["drake"] = "Hatchling", ["troll"] = "ForestTroll", ["summonedtroll"] = "ForestTroll", ["trollfrost"] = "FrostTroll", ["fenringcultist"] = "Cultist", ["fenringcultist_hildir"] = "Cultist_Hildir",
        ["blobelite"] = "Blob", ["blobtar"] = "Growth", ["blobfrost"] = "Blob_Frost", ["bloblava"] = "Blob_Lava", ["blobmork"] = "Blob_Morkhalla", ["blobmorkmini"] = "Blob_Morkhalla",
        ["unbjorn"] = "BjornUndead", ["stonegolem"] = "SGolem", ["greyling"] = "Greydwarf", ["babyseeker"] = "Seeker", ["dvergr_mage"] = "Dvergr", ["dvergr_deepnorth"] = "Dvergr",
        ["gdking"] = "TheElder", ["dragon"] = "DragonQueen", ["boarpiggy"] = "Boar", ["loxcalf"] = "Lox", ["wolfcub"] = "Wolf", ["moosecalf"] = "Moose", ["seal_baby"] = "Seal", ["asksvin_hatchling"] = "Asksvin",
        ["charred_melee_Fader"] = "CharredMelee", ["charred_melee_Dyrnwyn"] = "CharredMelee", ["charred_twitcher"] = "CharredMelee", ["charred_twitcher_summoned"] = "CharredMelee",
        ["ghost_void"] = "Ghost", ["gemgoblin"] = "Goblin", ["goblin_deepnorth"] = "Goblin", ["goblin_hildir"] = "GoblinBruteBrosShaman", ["goblinbrute_hildir"] = "GoblinBruteBrosBrute", ["goblinbrute_hildircombined"] = "GoblinBruteBrosBrute",
        ["skeleton_summoned"] = "Skeleton", ["skeletonfire"] = "SkeletonHildir", ["elakingmole"] = "Mole", ["root"] = "TheElder", ["summonedroot"] = "TheElder",
        ["aspect_eikthyr"] = "Eikthyr", ["aspect_gdking"] = "TheElder", ["aspect_bonemass"] = "Bonemass", ["aspect_dragon"] = "DragonQueen", ["aspect_goblinking"] = "GoblinKing", ["aspect_seekerqueen"] = "SeekerQueen", ["aspect_fader"] = "Fader",
    };

    /// <summary>Picture for an enemy token like "$enemy_drake", or null.</summary>
    private static string CreatureIcon(string token)
    {
        var key = token.TrimStart('$');
        if (key.StartsWith("enemy_")) key = key[6..];
        if (key.StartsWith("frozenking")) return "frozenkingdrop";
        var name = "Trophy" + (Trophy.TryGetValue(key, out var t) ? t : key).Replace("_", "");
        return GameDb.Items.FirstOrDefault(i => i.Type == 13 && i.Prefab.Replace("_", "").Equals(name, StringComparison.OrdinalIgnoreCase))?.Icon;
    }

    private static UIElement Kills(Session s)
    {
        var c = s.Char; var list = c.Stats[0].Enemy[0];
        if (list.Count == 0) return Ui.Card(Ui.Dim(Loc.T("Noch keine Kreatur besiegt.", "No creature slain yet."), 13));
        double max = list.Max(k => k.Value);
        var pie = new ContentControl();
        void Pie() => pie.Content = Widgets.PieCard(Loc.T("Deine häufigsten Opfer", "Your favourite prey"), null, list.Select(k => (GameDb.Text(k.Key), (double)k.Value)))?.M(0, 0, 0, 14);
        Pie();
        var rows = new List<UIElement>();
        foreach (var kv in list.OrderByDescending(k => k.Value).ToList())
        {
            var key = kv.Key;
            var icon = CreatureIcon(key);
            var bar = Ui.Bar(kv.Value, max, Ui.R("AccentGrad"), 5);
            var num = Ui.Num(kv.Value, v =>
            {
                int i = list.FindIndex(x => x.Key == key);
                if (i >= 0) list[i] = new(key, (float)v);
                bar.Value = v; s.Changed(); Pie();
            }, 0, 1e7, 0, 100);
            rows.Add(Ui.Card(Ui.Stack(Ui.Split(Ui.Row((icon != null ? Widgets.SpriteIcon(icon, 34, "@skull") : Ui.Icon("@skull", 16, Ui.R("TextDim"))).M(0, 0, 10, 0), Ui.Text(GameDb.Text(key), 13.5, null, null, true)), num), bar.M(0, 8, 0, 0)), new Thickness(14, 10, 14, 12)));
        }
        return Ui.Stack(pie, Widgets.Grid(320, rows.ToArray()));
    }
}
