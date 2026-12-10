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
        var rows = new List<UIElement>();
        foreach (var i in ids)
        {
            int id = i;
            string n = names[id];
            var hint = Ui.Mute(Hint(n, st[id]), 11);
            var num = Ui.Num(st[id], v => { foreach (var b in c.Stats.Take(2)) b.Values[id] = (float)v; hint.Text = Hint(n, v); s.Changed(); }, 0, 1e9, n.StartsWith("Distance") ? 1 : 0, 130);
            rows.Add(Ui.Card(Ui.Split(Ui.Row(Ui.Icon(g.Item3, 14, Ui.B(g.Item4)).M(0, 0, 10, 0), Ui.Stack(Ui.Text(Label(n), 13), hint)), num), new Thickness(14, 10, 14, 10)));
        }
        root.Children.Add(Widgets.Grid(340, rows.ToArray()));
        root.Children.Add(Ui.Mute(Loc.T("Änderungen gelten für die Gesamtwerte (Spalte „Gesamt“ des Spiels). Erfolge werden nicht nachträglich vergeben.", "Edits apply to the overall totals. Achievements are not granted retroactively."), 11.5, true).M(2, 12, 0, 0));
        return root;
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
    };

    private static string Label(string n)
    {
        if (Loc.De && De.TryGetValue(n, out var d)) return d;
        if (Loc.De && n.StartsWith("DeathBy")) return "Tod durch " + Split(n[7..]);
        var en = Split(n);
        return Loc.Ru ? Loc.T(en, en) : en;
    }

    private static string Split(string n) => Regex.Replace(n, "(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ");

    private static UIElement Kills(Session s)
    {
        var c = s.Char; var list = c.Stats[0].Enemy[0];
        if (list.Count == 0) return Ui.Card(Ui.Dim(Loc.T("Noch keine Kreatur besiegt.", "No creature slain yet."), 13));
        double max = list.Max(k => k.Value);
        var rows = new List<UIElement>();
        foreach (var kv in list.OrderByDescending(k => k.Value).ToList())
        {
            var key = kv.Key;
            var trophy = GameDb.Items.FirstOrDefault(i => i.Type == 13 && i.Prefab.Equals("Trophy" + GameDb.Pretty(key.TrimStart('$')).Replace(" ", ""), StringComparison.OrdinalIgnoreCase));
            var bar = Ui.Bar(kv.Value, max, Ui.R("AccentGrad"), 5);
            var num = Ui.Num(kv.Value, v =>
            {
                int i = list.FindIndex(x => x.Key == key);
                if (i >= 0) list[i] = new(key, (float)v);
                bar.Value = v; s.Changed();
            }, 0, 1e7, 0, 100);
            rows.Add(Ui.Card(Ui.Stack(Ui.Split(Ui.Row((trophy != null ? Widgets.ItemIcon(trophy, 34) : Ui.Icon("@skull", 16, Ui.R("TextDim"))).M(0, 0, 10, 0), Ui.Text(GameDb.Text(key), 13.5)), num), bar.M(0, 8, 0, 0)), new Thickness(14, 10, 14, 12)));
        }
        return Widgets.Grid(320, rows.ToArray());
    }
}
