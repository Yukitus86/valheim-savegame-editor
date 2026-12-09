using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VSE.Core;

namespace VSE.UI.Pages;

public sealed class ProgressPage : PageBase
{
    public override string Glyph => "@book";
    public override string Title => Loc.T("Entdeckungen", "Discoveries");
    public override string Subtitle => Loc.T("Trophäen, bekannte Rezepte, Bauteile, Handwerksstationen und Biome – anklicken zum Umschalten.", "Trophies, known recipes, build pieces, crafting stations and biomes – click to toggle.");

    private static int _tab;

    public override UIElement Build(Session s)
    {
        var p = s.P;
        var root = new StackPanel();
        var known = new HashSet<string>(p.KnownRecipes);
        var recipeItems = GameDb.D.Recipes.Select(r => GameDb.ItemByPrefab(r.Item)).Where(i => i != null).DistinctBy(i => i.Token).OrderBy(i => i.Category).ThenBy(i => i.Name).ToList();
        var pieces = GameDb.D.Pieces.DistinctBy(x => x.Token).ToList();
        var trophies = Actions.Trophies.ToList();

        int rk = recipeItems.Count(i => known.Contains(i.Token)), pk = pieces.Count(x => known.Contains(x.Token));
        root.Children.Add(Widgets.Grid(190,
            Widgets.StatTile("@trophy", Loc.T("Trophäen", "Trophies"), $"{p.Trophies.Count(t => trophies.Any(x => x.Prefab == t))} / {trophies.Count}", Ui.GoldC),
            Widgets.StatTile("@scroll", Loc.T("Rezepte", "Recipes"), $"{rk} / {recipeItems.Count}", Ui.AccentC),
            Widgets.StatTile("@hammer", Loc.T("Bauteile", "Build pieces"), $"{pk} / {pieces.Count}", Ui.LeafC),
            Widgets.StatTile("@ore", Loc.T("Entdeckte Gegenstände", "Items discovered"), $"{p.KnownMaterials.Count}", Ui.InfoC),
            Widgets.StatTile("@mountain", Loc.T("Biome", "Biomes"), $"{p.KnownBiomes.Count}", Ui.PurpleC)));

        var tabs = Ui.Segmented(new[] { (0, Loc.T("Trophäen", "Trophies")), (1, Loc.T("Rezepte", "Recipes")), (2, Loc.T("Bauteile", "Build pieces")), (3, Loc.T("Stationen & Biome", "Stations & biomes")) }, _tab,
            v => { _tab = v; s.Refresh(); });
        root.Children.Add(tabs.M(0, 22, 0, 4));

        switch (_tab)
        {
            case 0: Trophies(s, p, root, trophies); break;
            case 1: Recipes(s, p, root, recipeItems); break;
            case 2: Pieces(s, p, root, pieces); break;
            default: Stations(s, p, root); break;
        }
        return root;
    }

    private static void Trophies(Session s, PlayerData p, StackPanel root, List<GameItem> trophies)
    {
        root.Children.Add(Ui.Section(Loc.T("Trophäenwand", "Trophy wall"), Loc.T("Gesammelte Trophäen erscheinen im Kompendium.", "Collected trophies appear in the compendium."),
            Ui.Row(Ui.Accent(Loc.T("Alle sammeln", "Collect all"), () => { Actions.AllTrophies(p); s.Changed(); s.Refresh(); }, "@trophy").M(0, 0, 8, 0),
                   Ui.Btn(Loc.T("Alle entfernen", "Remove all"), () => { p.Trophies.Clear(); s.Changed(); s.Refresh(); }, ""))));
        var wrap = new WrapPanel();
        var set = new HashSet<string>(p.Trophies);
        foreach (var t in trophies)
        {
            var tile = Widgets.ToggleTile(Widgets.ItemIcon(t, 60), set.Contains(t.Prefab), t.Name, on =>
            {
                p.Trophies.Remove(t.Prefab);
                if (on) p.Trophies.Add(t.Prefab);
                s.Changed();
            }, 70, Ui.GoldC);
            wrap.Children.Add(tile);
        }
        root.Children.Add(Ui.Card(wrap, new Thickness(14)));
    }

    private static void Recipes(Session s, PlayerData p, StackPanel root, List<GameItem> items)
    {
        root.Children.Add(Ui.Section(Loc.T("Bekannte Rezepte", "Known recipes"), Loc.T("Welche Gegenstände an Werkbank, Schmiede & Co. herstellbar sind.", "Which items can be crafted at workbench, forge & co."),
            Ui.Row(Ui.Accent(Loc.T("Alle lernen", "Learn all"), () => { Actions.UnlockRecipes(p); Actions.MaxStations(p); s.Changed(); s.Refresh(); }, "@unlock").M(0, 0, 8, 0),
                   Ui.Btn(Loc.T("Alle vergessen", "Forget all"), () => { var tok = new HashSet<string>(items.Select(i => i.Token)); p.KnownRecipes.RemoveAll(tok.Contains); s.Changed(); s.Refresh(); }, "@lock"))));
        var known = new HashSet<string>(p.KnownRecipes);
        foreach (var grp in items.GroupBy(i => i.Category))
        {
            var wrap = new WrapPanel();
            foreach (var gi in grp)
            {
                var recipe = GameDb.D.Recipes.FirstOrDefault(r => r.Item == gi.Prefab);
                string tip = gi.Name + (recipe?.Station != null ? "\n" + GameDb.Text(recipe.Station) + " " + Loc.T("Stufe ", "level ") + recipe.Level : "");
                wrap.Children.Add(Widgets.ToggleTile(Widgets.ItemIcon(gi, 44), known.Contains(gi.Token), tip, on =>
                {
                    p.KnownRecipes.Remove(gi.Token);
                    if (on) p.KnownRecipes.Add(gi.Token);
                    s.Changed();
                }, 50));
            }
            root.Children.Add(Ui.Card(Ui.Stack(Ui.Row(Ui.Icon(GameDb.CategoryGlyph(grp.Key), 14, Ui.R("Neon")).M(0, 0, 8, 0), Ui.Text(GameDb.CategoryName(grp.Key), 13.5, null, FontWeights.SemiBold), Ui.Mute($"  ·  {grp.Count()}", 12)), wrap.M(0, 8, 0, 0)), new Thickness(14)).M(0, 0, 0, 10));
        }
    }

    private static void Pieces(Session s, PlayerData p, StackPanel root, List<GamePiece> pieces)
    {
        root.Children.Add(Ui.Section(Loc.T("Bauteile", "Build pieces"), Loc.T("Was Hammer, Hacke, Kultivator und Festtisch bauen können.", "What hammer, hoe, cultivator and feast table can build."),
            Ui.Row(Ui.Accent(Loc.T("Alle freischalten", "Unlock all"), () => { Actions.UnlockPieces(p); s.Changed(); s.Refresh(); }, "@unlock").M(0, 0, 8, 0),
                   Ui.Btn(Loc.T("Alle sperren", "Lock all"), () => { var tok = new HashSet<string>(pieces.Select(x => x.Token)); p.KnownRecipes.RemoveAll(tok.Contains); s.Changed(); s.Refresh(); }, "@lock"))));
        var known = new HashSet<string>(p.KnownRecipes);
        string ToolName(string t) => t switch
        {
            "_HammerPieceTable" => Loc.T("Hammer", "Hammer"), "_HoePieceTable" => Loc.T("Hacke", "Hoe"),
            "_CultivatorPieceTable" => Loc.T("Kultivator", "Cultivator"), "_FeasterPieceTable" => Loc.T("Festtisch & Kochstelle", "Feasts & cooking"), _ => t.Trim('_'),
        };
        string CatName(int c) => c switch
        {
            0 => Loc.T("Sonstiges", "Misc"), 1 => Loc.T("Handwerk", "Crafting"), 2 => Loc.T("Bauen (Werkbank)", "Building (workbench)"), 3 => Loc.T("Bauen (Steinmetz)", "Building (stonecutter)"),
            4 => Loc.T("Möbel", "Furniture"), 5 => Loc.T("Tiefer Norden", "Deep North"), 6 => Loc.T("Festmahle", "Feasts"), 7 => Loc.T("Essen", "Food"), 8 => Loc.T("Met", "Meads"), _ => "#" + c,
        };
        foreach (var tool in pieces.GroupBy(x => x.Tool).OrderByDescending(g => g.Count()))
        {
            root.Children.Add(Ui.Text(ToolName(tool.Key).ToUpper(Loc.Cur), 12, Ui.R("Neon"), FontWeights.SemiBold).M(4, 10, 0, 6));
            foreach (var cat in tool.GroupBy(x => x.Category).OrderBy(g => g.Key))
            {
                var wrap = new WrapPanel();
                foreach (var pc in cat)
                    wrap.Children.Add(Widgets.ToggleTile(Widgets.SpriteIcon(pc.Icon, 44, "@hammer"), known.Contains(pc.Token), pc.Name, on =>
                    {
                        p.KnownRecipes.Remove(pc.Token);
                        if (on) p.KnownRecipes.Add(pc.Token);
                        s.Changed();
                    }, 50, Ui.LeafC));
                root.Children.Add(Ui.Card(Ui.Stack(Ui.Row(Ui.Text(CatName(cat.Key), 13.5, null, FontWeights.SemiBold), Ui.Mute($"  ·  {cat.Count()}", 12)), wrap.M(0, 8, 0, 0)), new Thickness(14)).M(0, 0, 0, 10));
            }
        }
    }

    private static void Stations(Session s, PlayerData p, StackPanel root)
    {
        root.Children.Add(Ui.Section(Loc.T("Handwerksstationen", "Crafting stations"), Loc.T("Bekannte Stufe jeder Station – bestimmt, welche Rezepte angezeigt werden.", "Known level of each station – decides which recipes are shown."),
            Ui.Accent(Loc.T("Alle auf Maximum", "All to maximum"), () => { Actions.MaxStations(p); s.Changed(); s.Refresh(); }, "@star")));
        var cards = new List<UIElement>();
        foreach (var st in GameDb.D.Stations.OrderBy(x => x.Name))
        {
            int lvl = p.KnownStations.FirstOrDefault(k => k.Key == st.Token).Value;
            var lbl = Ui.Mute(lvl == 0 ? Loc.T("unbekannt", "unknown") : Loc.T("Stufe ", "Level ") + lvl, 11.5);
            var pips = Ui.Pips(lvl, st.MaxLevel, Ui.AccentC, v =>
            {
                p.KnownStations.RemoveAll(k => k.Key == st.Token);
                if (v > 0) p.KnownStations.Add(new(st.Token, v));
                lbl.Text = v == 0 ? Loc.T("unbekannt", "unknown") : Loc.T("Stufe ", "Level ") + v;
                s.Changed();
            });
            cards.Add(Ui.Card(Ui.Row(Widgets.SpriteIcon(st.Icon, 48, "@hammer").M(0, 0, 14, 0), Ui.Stack(Ui.Text(st.Name, 14, null, FontWeights.SemiBold), lbl, pips.M(0, 6, 0, 0))), new Thickness(14)));
        }
        root.Children.Add(Widgets.Grid(280, cards.ToArray()));

        root.Children.Add(Ui.Section(Loc.T("Entdeckte Gegenstände", "Discovered items"), Loc.T("Einmal aufgehobene Gegenstände schalten passende Rezepte frei.", "Items you picked up once unlock matching recipes."),
            Ui.Row(Ui.Accent(Loc.T("Alle entdecken", "Discover all"), () => { var n = Actions.DiscoverMaterials(p); s.Changed(); s.Toast("+" + n); s.Refresh(); }, "@eye").M(0, 0, 8, 0),
                   Ui.Btn(Loc.T("Alle vergessen", "Forget all"), () => { p.KnownMaterials.Clear(); s.Changed(); s.Refresh(); }, "@eyeoff"))));
        root.Children.Add(Ui.Card(Ui.Row(Ui.Display(p.KnownMaterials.Count.ToString(), 26, Ui.B(Ui.InfoC)).M(0, 0, 12, 0), Ui.Dim(Loc.T("von ", "of ") + GameDb.Items.Count + Loc.T(" Gegenständen bekannt", " items known"), 13))));

        root.Children.Add(Ui.Section(Loc.T("Entdeckte Biome", "Discovered biomes"), Loc.T("Vom Spiel gespeicherte Namen – ein Klick auf × entfernt einen Eintrag.", "Names as stored by the game – click × to remove an entry.")));
        var wrap = new WrapPanel();
        foreach (var b in p.KnownBiomes.ToList())
        {
            var name = b.StartsWith('$') ? GameDb.Text(b) : b;
            var x = Ui.Ghost("", () => { p.KnownBiomes.Remove(b); s.Changed(); s.Refresh(); }, "@x", Loc.T("Entfernen", "Remove"));
            x.Padding = new Thickness(4);
            wrap.Children.Add(new Border { Child = Ui.Row(Ui.Icon("@mountain", 12, Ui.B(Ui.PurpleC)).M(0, 0, 6, 0), Ui.Text(name, 12.5), x.M(4, 0, 0, 0)), Padding = new Thickness(10, 3, 4, 3), Margin = new Thickness(0, 0, 8, 8),
                CornerRadius = new CornerRadius(14), Background = Ui.B(Ui.PurpleC, 26), BorderBrush = Ui.B(Ui.PurpleC, 80), BorderThickness = new Thickness(1) });
        }
        if (wrap.Children.Count == 0) wrap.Children.Add(Ui.Dim(Loc.T("Noch kein Biom entdeckt.", "No biome discovered yet."), 12.5));
        root.Children.Add(Ui.Card(wrap));
    }
}
