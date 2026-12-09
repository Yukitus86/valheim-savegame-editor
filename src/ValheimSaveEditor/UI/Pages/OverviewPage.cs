using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VSE.Core;

namespace VSE.UI.Pages;

public sealed class OverviewPage : PageBase
{
    public override string Glyph => "@compass";
    public override string Title => Loc.T("Übersicht", "Overview");
    public override string Subtitle => Loc.T("Dein Wikinger auf einen Blick – mit Schnellaktionen für die häufigsten Änderungen.", "Your viking at a glance – with quick actions for the most common edits.");

    public override UIElement Build(Session s)
    {
        var c = s.Char; var p = c.Player; var st = c.Stats[0].Values;
        var root = new StackPanel();

        // ---------- hero ----------
        var created = DateTimeOffset.FromUnixTimeSeconds(Math.Max(0, c.DateCreated)).LocalDateTime;
        var chips = Ui.Row(Ui.Chip(s.CharEntry?.Cloud == true ? "Steam Cloud" : Loc.T("Lokaler Spielstand", "Local save"), s.CharEntry?.Cloud == true ? Ui.InfoC : Ui.LeafC, "@globe").M(0, 0, 8, 0),
                           Ui.Chip(p.Model == 1 ? Loc.T("Weiblich", "Female") : Loc.T("Männlich", "Male"), Ui.PurpleC, "@user").M(0, 0, 8, 0),
                           c.UsedCheats ? Ui.Chip(Loc.T("Cheats markiert", "Cheats flagged"), Ui.DangerC, "@warning") : null);
        var left = Ui.Stack(
            Ui.Mute(Loc.T("WIKINGER", "VIKING"), 11),
            Ui.Display(c.Name, 40, Ui.R("Accent")).M(0, 2, 0, 2),
            Ui.Dim(Loc.T("Erstellt am ", "Created ") + created.ToString("d", Loc.Cur) + "   ·   ID " + c.PlayerId, 12.5),
            chips.M(0, 12, 0, 0));
        Color GP = Ui.GoldC;
        var rings = Ui.Row(
            Ring("@heart", Loc.T("Leben", "Health"), p.Health, p.MaxHealth, Ui.DangerC),
            Ring("@bolt", Loc.T("Ausdauer", "Stamina"), p.Stamina, p.MaxStamina, GP).M(18, 0, 0, 0),
            Ring("@sparkle", "Eitr", p.Eitr, Math.Max(p.MaxEitr, 1), Ui.PurpleC).M(18, 0, 0, 0));
        var hero = Ui.Card(Ui.Split(left, rings, 24), new Thickness(26, 22, 26, 22), Ui.AccentC);
        root.Children.Add(hero);

        // ---------- stat tiles ----------
        int trophies = p.Trophies.Count, trophiesAll = Actions.Trophies.Count();
        double skills = p.Skills.Sum(x => x.Level);
        root.Children.Add(Widgets.Grid(165,
            Widgets.StatTile("@skull", Loc.T("Tode", "Deaths"), Loc.N(st[(int)StatId.Deaths]), Ui.DangerC),
            Widgets.StatTile("@sword", Loc.T("Besiegte Gegner", "Enemies slain"), Loc.N(st[(int)StatId.EnemyKills]), Ui.AccentC, Loc.T("Bosse: ", "Bosses: ") + Loc.N(st[(int)StatId.BossKills])),
            Widgets.StatTile("@compass", Loc.T("Gereist", "Travelled"), Loc.Distance(st[(int)StatId.DistanceTraveled]), Ui.InfoC, Loc.T("Gesegelt: ", "Sailed: ") + Loc.Distance(st[(int)StatId.DistanceSail])),
            Widgets.StatTile("@hammer", Loc.T("Gebaut", "Built"), Loc.N(st[(int)StatId.Builds] + st[(int)StatId.BuiltPieces]), Ui.LeafC, Loc.T("Hergestellt: ", "Crafted: ") + Loc.N(st[(int)StatId.Crafts])),
            Widgets.StatTile("@trophy", Loc.T("Trophäen", "Trophies"), $"{trophies} / {trophiesAll}", Ui.GoldC),
            Widgets.StatTile("@star", Loc.T("Fertigkeiten", "Skill points"), Loc.N(skills), Ui.PurpleC, $"{p.Skills.Count(x => x.Level >= 100)} " + Loc.T("gemeistert", "mastered"))
        ).M(0, 14, 0, 0));

        // ---------- quick actions ----------
        root.Children.Add(Ui.Section(Loc.T("Schnellaktionen", "Quick actions"), Loc.T("Ein Klick – Änderung wird erst mit „Speichern“ geschrieben.", "One click – nothing is written until you press “Save”.")));
        void Do(string msg, Action a) { a(); s.Changed(); s.Toast(msg); s.Refresh(); }
        root.Children.Add(Widgets.Grid(250,
            ActionTile("@heart", Loc.T("Vitalwerte auffüllen", "Restore vitals"), Loc.T("Leben, Ausdauer und Eitr auf Maximum.", "Health, stamina and eitr to maximum."), Ui.DangerC,
                () => Do(Loc.T("Vitalwerte aufgefüllt", "Vitals restored"), () => Actions.RestoreVitals(p))),
            ActionTile("@wrench", Loc.T("Alles reparieren", "Repair everything"), Loc.T("Volle Haltbarkeit für Waffen, Rüstung & Werkzeuge.", "Full durability for weapons, armor & tools."), Ui.LeafC,
                () => Do(Loc.T("Repariert: ", "Repaired: ") + Actions.RepairAll(p), () => { })),
            ActionTile("@star", Loc.T("Alle Fertigkeiten 100", "Master all skills"), Loc.T("Setzt jede Fertigkeit auf Stufe 100.", "Sets every skill to level 100."), Ui.PurpleC,
                () => Do(Loc.T("Alle Fertigkeiten gemeistert", "All skills mastered"), () => Actions.SetAllSkills(p, 100))),
            ActionTile("@unlock", Loc.T("Alles freischalten", "Unlock everything"), Loc.T("Rezepte, Bauteile, Werkbank-Stufen, Materialien und Trophäen.", "Recipes, build pieces, station levels, materials and trophies."), Ui.AccentC,
                () => Do(Loc.T("Alles freigeschaltet", "Everything unlocked"), () => Actions.UnlockEverything(p))),
            ActionTile("@map", Loc.T("Karten aufdecken", "Reveal maps"), Loc.T("Deckt die Karte in allen besuchten Welten komplett auf.", "Uncovers the whole map in every visited world."), Ui.InfoC,
                () => Do(Loc.T("Karten aufgedeckt: ", "Maps revealed: ") + Actions.RevealAllMaps(c), () => { })),
            ActionTile("@crown", Loc.T("Kraft sofort bereit", "Power ready now"), Loc.T("Setzt die Abklingzeit der Wächterkraft zurück.", "Resets the guardian power cooldown."), Ui.GoldC,
                () => Do(Loc.T("Abklingzeit zurückgesetzt", "Cooldown reset"), () => p.GuardianCooldown = 0))
        ));

        // ---------- equipped + worlds ----------
        var eq = new WrapPanel();
        foreach (var it in p.Inventory.Where(i => i.Equipped)) { var sl = Widgets.Slot(it, 58, false); sl.ToolTip = Widgets.ItemTooltip(it.Info); eq.Children.Add(sl); }
        if (eq.Children.Count == 0) eq.Children.Add(Ui.Dim(Loc.T("Nichts ausgerüstet.", "Nothing equipped."), 12.5));
        var eqCard = Ui.Card(Ui.Stack(Ui.Row(Ui.Icon("@shield", 15, Ui.R("Neon")).M(0, 0, 8, 0), Ui.Display(Loc.T("AUSRÜSTUNG", "EQUIPPED"), 15)), eq.M(0, 10, 0, 0),
            Ui.Btn(Loc.T("Zum Inventar", "Open inventory"), () => s.Go<InventoryPage>(), "@backpack").M(0, 12, 0, 0).HA(HorizontalAlignment.Left)));

        var wl = new StackPanel();
        foreach (var w in c.Worlds)
        {
            var name = s.WorldNameFor(w.Uid) ?? Loc.T("Unbekannte Welt", "Unknown world") + $" ({w.Uid})";
            double ex = w.MapRaw == null ? 0 : (w.Map?.ExploredFraction() ?? 0);
            wl.Children.Add(Ui.Split(Ui.Row(Ui.Icon("@globe", 14, Ui.R("TextDim")).M(0, 0, 10, 0), Ui.Stack(Ui.Text(name, 13.5), Ui.Mute(Loc.T("Erkundet: ", "Explored: ") + ex.ToString("P1", Loc.Cur) + (w.HaveLogout ? Loc.T("  ·  zuletzt hier ausgeloggt", "  ·  last logout here") : ""), 11))),
                Ui.Bar(ex, 1, Ui.R("AccentGrad")).W(120)).M(0, 6, 0, 6));
        }
        if (c.Worlds.Count == 0) wl.Children.Add(Ui.Dim(Loc.T("Noch keine Welt besucht.", "No world visited yet."), 12.5));
        var wCard = Ui.Card(Ui.Stack(Ui.Row(Ui.Icon("@globe", 15, Ui.R("Neon")).M(0, 0, 8, 0), Ui.Display(Loc.T("BESUCHTE WELTEN", "VISITED WORLDS"), 15)), wl.M(0, 8, 0, 0),
            Ui.Btn(Loc.T("Zur Karte", "Open map"), () => s.Go<MapPage>(), "@map").M(0, 10, 0, 0).HA(HorizontalAlignment.Left)));
        root.Children.Add(Widgets.Grid(420, eqCard, wCard).M(0, 26, 0, 0));
        return root;
    }

    private static FrameworkElement Ring(string glyph, string label, double v, double max, Color c)
    {
        double f = max <= 0 ? 0 : v / max;
        var center = Ui.Stack(Ui.Icon(glyph, 14, Ui.B(c)).HA(HorizontalAlignment.Center), Ui.Display(Loc.N(v), 15).HA(HorizontalAlignment.Center));
        center.VerticalAlignment = VerticalAlignment.Center;
        return Ui.Stack(Ui.Ring(f, 92, c, center), Ui.Mute(label.ToUpper(Loc.Cur) + "  ·  " + Loc.N(max), 10.5).HA(HorizontalAlignment.Center).M(0, 6, 0, 0));
    }

    public static FrameworkElement ActionTile(string glyph, string title, string desc, Color c, Action click)
    {
        var s = Ui.Columns((Ui.IconTile(glyph, c, 44, 18).M(0, 0, 14, 0), 0), (Ui.Stack(Ui.Text(title, 14, null, FontWeights.SemiBold), Ui.Mute(desc, 11.5, true).M(0, 2, 0, 0)), 1));
        var card = Ui.Card(s, new Thickness(14, 12, 14, 12));
        card.Cursor = Cursors.Hand;
        var normal = card.Background;
        card.MouseEnter += (_, _) => card.Background = new LinearGradientBrush(Color.FromArgb(60, c.R, c.G, c.B), Color.FromArgb(235, 12, 17, 26), 0);
        card.MouseLeave += (_, _) => card.Background = normal;
        card.MouseLeftButtonUp += (_, _) => click();
        return card;
    }
}
