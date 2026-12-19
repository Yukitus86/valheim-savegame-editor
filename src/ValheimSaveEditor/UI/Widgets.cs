using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VSE.Core;

namespace VSE.UI;

/// <summary>Valheim-specific building blocks shared by several pages.</summary>
public static class Widgets
{
    public static FrameworkElement ItemIcon(GameItem gi, double size, Brush fallbackFg = null)
    {
        if (gi == null) return Ui.Icon("@box", size * 0.7, fallbackFg ?? Ui.R("TextMute"));
        if (GameAssets.IconPath(gi.Icon) != null) return Ui.Icon("$" + gi.Icon, size / 1.3);
        return Ui.Icon(GameDb.CategoryGlyph(gi.Category), size * 0.55, fallbackFg ?? Ui.R("TextDim"));
    }

    public static FrameworkElement SpriteIcon(string sprite, double size, string fallback = "@box", Brush fg = null)
    {
        if (sprite != null && GameAssets.IconPath(sprite) != null) return Ui.Icon("$" + sprite, size / 1.3);
        return Ui.Icon(fallback, size * 0.55, fg ?? Ui.R("TextDim"));
    }

    /// <summary>Round switch for a map layer: coloured when on, grey when off.</summary>
    public static Border LayerChip(string glyph, string label, int count, Color c, Func<bool> on, Action<bool> set)
    {
        var b = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(9, 4, 10, 4), Margin = new Thickness(0, 0, 6, 6), HorizontalAlignment = HorizontalAlignment.Left };
        void Paint()
        {
            bool v = on();
            var fg = v ? Ui.B(c) : Ui.R("TextMute");
            b.Background = v ? Ui.B(c, 30) : Ui.B(Ui.Hex("#0B111A"));
            b.BorderBrush = v ? Ui.B(c, 130) : Ui.B(Ui.Hex("#22324A"));
            b.Child = Ui.Row(Ui.Icon(v ? glyph : "@eyeoff", 11, fg).M(0, 0, 7, 0), Ui.Text(label, 11.5, v ? Ui.R("Text") : fg, FontWeights.SemiBold), Ui.Text(Loc.N(count), 10.5, fg).M(7, 0, 0, 0));
        }
        Paint();
        Ui.OnClick(b, () => { set(!on()); Paint(); });
        return b.Hand();
    }

    public static Color QualityColor(int q) => q switch { <= 1 => Ui.Hex("#9AA8BE"), 2 => Ui.LeafC, 3 => Ui.InfoC, 4 => Ui.PurpleC, _ => Ui.GoldC };

    /// <summary>Level of an item as pills plus a number: the Forge of Potential goes beyond the normal maximum.
    /// An item in perfect condition stays so, a worn one keeps its durability.</summary>
    public static FrameworkElement LevelEditor(Item it, Action done)
    {
        void set(int level)
        {
            if (it.Info is { UseDurability: 1 } gi)
            {
                float max = gi.DurabilityAt(level);
                it.Durability = it.Durability >= gi.DurabilityAt(it.Quality) ? max : Math.Min(it.Durability, max);
            }
            it.Quality = level; done();
        }
        int shown = Math.Min(20, Math.Max(it.Info?.MaxQuality ?? 1, it.Quality));
        return Ui.Row(Ui.Pips(it.Quality, shown, QualityColor(it.Quality), v => set(Math.Max(1, v))).M(0, 0, 9, 0),
            Ui.Num(it.Quality, v => set((int)v), 1, Math.Max(100, it.Quality), 0, 58));
    }

    /// <summary>Colour of a value from 0 to 1: blue, green, orange, gold without steps in between.</summary>
    public static Color ScaleColor(double t)
    {
        var stops = new[] { (0.0, Ui.InfoC), (0.4, Ui.LeafC), (0.75, Ui.AccentC), (1.0, Ui.GoldC) };
        t = Math.Clamp(t, 0, 1);
        int i = 1; while (i < stops.Length - 1 && t > stops[i].Item1) i++;
        var (a, ca) = stops[i - 1]; var (b, cb) = stops[i];
        double k = (t - a) / (b - a);
        byte Mix(byte x, byte y) => (byte)Math.Round(x + (y - x) * k);
        return Color.FromArgb(255, Mix(ca.R, cb.R), Mix(ca.G, cb.G), Mix(ca.B, cb.B));
    }

    // checked for colour-blind readers on the dark cards; the order matters (neighbours must differ)
    private static readonly Color[] PieColors = new[] { "#338CED", "#E76624", "#00A888", "#D28E05", "#E24D8B", "#0AAC23", "#9887EF", "#EB6263" }.Select(Ui.Hex).ToArray();

    /// <summary>Donut chart with a legend. At most eight parts, smaller ones are added up as “Other”. Null when there is nothing to show.</summary>
    public static FrameworkElement PieCard(string title, string sub, IEnumerable<(string Name, double Value)> data, bool sort = true)
    {
        var all = data.Select((d, i) => (d.Name, d.Value, Color: PieColors[i % PieColors.Length])).Where(d => d.Value > 0).ToList();
        if (all.Count == 0) return null;
        if (sort)
        {
            var big = all.OrderByDescending(d => d.Value).ToList();
            int keep = big.Count > 8 ? 7 : big.Count;
            all = big.Take(keep).Select((d, i) => (d.Name, d.Value, PieColors[i])).ToList();
            if (big.Count > keep) all.Add((Loc.F("Andere ({0})", "Other ({0})", big.Count - keep), big.Skip(keep).Sum(d => d.Value), Ui.Hex("#66748C")));
        }
        double sum = all.Sum(d => d.Value);
        string Pct(double v) => (v / sum).ToString(v / sum < 0.1 ? "P1" : "P0", Loc.Cur);
        var middle = Ui.Stack(Ui.Display(Loc.N(sum), 24).HA(HorizontalAlignment.Center), Ui.Mute(Loc.T("gesamt", "total"), 11).HA(HorizontalAlignment.Center));
        middle.VerticalAlignment = VerticalAlignment.Center; middle.IsHitTestVisible = false;
        var donut = Ui.Donut(all.Select(d => (d.Value, d.Color, $"{d.Name}: {Loc.N(d.Value)}  ·  {Pct(d.Value)}")).ToList(), 168, 26, middle);
        donut.VerticalAlignment = VerticalAlignment.Center;
        var legend = new List<UIElement>();
        foreach (var d in all)
            legend.Add(Ui.Split(Ui.Row(new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(3), Background = Ui.B(d.Color), Margin = new Thickness(0, 0, 9, 0) }, Ui.Text(d.Name, 12.5, null, null, true)),
                Ui.Row(Ui.Text(Loc.N(d.Value), 12.5, null, FontWeights.SemiBold), Ui.Mute(Pct(d.Value), 11.5).M(10, 0, 0, 0))).M(0, 4, 18, 4));
        var right = Ui.Stack(Ui.Text(title, 15, null, FontWeights.SemiBold), sub == null ? null : Ui.Mute(sub, 11.5, true).M(0, 2, 0, 0), Grid(230, legend.ToArray()).M(0, 10, 0, 0));
        right.VerticalAlignment = VerticalAlignment.Center;
        return Ui.Card(Ui.Columns((donut.M(4, 2, 28, 2), 0), (right, 1)), new Thickness(18, 16, 18, 16));
    }

    /// <summary>Number tile that also selects a tab.</summary>
    public static Border TabTile(string glyph, string label, string value, Color c, bool on, Action click)
    {
        var card = Ui.Card(Ui.Row(Ui.IconTile(glyph, c, 34, 14).M(0, 0, 11, 0), Ui.Stack(Ui.Mute(label.ToUpper(Loc.Cur), 10.5), Ui.Display(value, 18, Ui.B(c)).M(0, 2, 0, 0))), new Thickness(13, 11, 13, 11), on ? c : null);
        if (on) card.Background = Ui.B(c, 38);
        else Ui.OnHover(card, () => card.Opacity = 0.8, () => card.Opacity = 1);
        Ui.OnClick(card, click);
        return card.Hand();
    }

    /// <summary>Small icon button that fits into a line of text.</summary>
    public static Border MiniBtn(string glyph, string tip, Action click)
    {
        var b = new Border { Child = Ui.Icon(glyph, 12, Ui.R("Neon")), Padding = new Thickness(6, 5, 6, 5), CornerRadius = new CornerRadius(5), Background = Ui.B(Ui.NeonC, 18), Margin = new Thickness(5, 0, 0, 0) };
        Ui.OnHover(b, () => b.Background = Ui.B(Ui.NeonC, 60), () => b.Background = Ui.B(Ui.NeonC, 18));
        Ui.OnClick(b, click);
        return b.Hand().Tip(tip);
    }

    /// <summary>Inventory slot: icon, stack, quality, durability bar, equipped glow.</summary>
    public static Border Slot(Item it, double size, bool selected, bool hover = false)
    {
        double inner = size - (selected ? 4 : 2); // inside the border
        var g = new Grid { Width = inner, Height = inner };
        if (it != null)
        {
            var gi = it.Info;
            var icon = ItemIcon(gi, size * 0.78);
            icon.HorizontalAlignment = HorizontalAlignment.Center; icon.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(icon);
            if (it.Stack > 1 || (gi?.MaxStack ?? 1) > 1)
            {
                var t = Ui.Text(Loc.N(it.Stack), 11.5, Brushes.White, FontWeights.Bold);
                t.HorizontalAlignment = HorizontalAlignment.Right; t.VerticalAlignment = VerticalAlignment.Bottom; t.Margin = new Thickness(0, 0, 5, 3);
                t.Glow(Colors.Black, 3);
                g.Children.Add(t);
            }
            if ((gi?.MaxQuality ?? 1) > 1 || it.Quality > 1)
            {
                var q = Ui.Text("★" + it.Quality, 10.5, Ui.B(QualityColor(it.Quality)), FontWeights.Bold);
                q.HorizontalAlignment = HorizontalAlignment.Left; q.VerticalAlignment = VerticalAlignment.Top; q.Margin = new Thickness(5, 3, 0, 0);
                q.Glow(Colors.Black, 3);
                g.Children.Add(q);
            }
            if (gi != null && gi.UseDurability == 1)
            {
                double max = Math.Max(1, gi.DurabilityAt(it.Quality));
                double f = Math.Clamp(it.Durability / max, 0, 1);
                var col = f > 0.5 ? Ui.LeafC : f > 0.2 ? Ui.GoldC : Ui.DangerC;
                var track = new Border { Height = 3, Margin = new Thickness(6, 0, 6, 4), VerticalAlignment = VerticalAlignment.Bottom, Background = Ui.B(Ui.Hex("#000000"), 140), CornerRadius = new CornerRadius(2) };
                var bar = new Border { Height = 3, Margin = new Thickness(6, 0, 6, 4), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(1, (size - 12) * f), Background = Ui.B(col), CornerRadius = new CornerRadius(2) };
                g.Children.Add(track); g.Children.Add(bar);
            }
            if (it.Equipped)
            {
                var eq = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = Ui.B(Ui.NeonC), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, 5, 0) };
                eq.Glow(Ui.NeonC, 8);
                g.Children.Add(eq);
            }
        }
        var border = new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(6), Child = g, Margin = new Thickness(3),
            Background = it == null ? Ui.B(Ui.Hex("#0B111A")) : Ui.Radial(Ui.Hex("#1E2A3C"), Ui.Hex("#0D141F")),
            BorderBrush = selected ? Ui.R("Accent") : it?.Equipped == true ? Ui.B(Ui.NeonC, 150) : Ui.B(Ui.Hex("#22324A")),
            BorderThickness = new Thickness(selected ? 2 : 1),
        };
        if (selected) border.Glow(Ui.AccentC, 14, 0.7);
        return border;
    }

    /// <summary>Tooltip for a slot: game data, or name and origin of a mod item.</summary>
    public static string ItemTip(Item it)
    {
        var t = ItemTooltip(it.Info); if (t != null) return t;
        var m = it.Mod;
        if (m != null) return m.Title + "\n" + Loc.T("Mod-Gegenstand", "Mod item") + "  ·  " + m.Name + "\n" + m.Mod;
        return it.Prefab + "\n" + Loc.T("Nicht in der Spieldatenbank – vermutlich aus einem Mod.", "Not in the game database – probably from a mod.");
    }

    /// <summary>Where an unknown (mod) item comes from, or why that is not known.</summary>
    public static FrameworkElement ModInfo(Item it)
    {
        var m = it.Mod;
        if (m != null)
            return Ui.Row(Ui.Icon("@wand", 13, Ui.R("Neon")).M(0, 0, 6, 0), Ui.Mute(Loc.F("Aus dem Mod „{0}“  ·  {1}", "From the mod “{0}”  ·  {1}", m.Mod, m.File), 11.5, true));
        if (!ModItems.Searched(it.Hash))
            return Ui.Mute(Loc.T("Installierte Mods werden durchsucht…", "Searching installed mods…"), 11.5, true);
        int n = ModItems.LastRoots.Count;
        return Ui.Stack(
            Ui.Mute(n == 0
                ? Loc.T("Nicht in der Spieldatenbank – vermutlich aus einem Mod. Kein Mod-Ordner (BepInEx) gefunden.", "Not in the game database – probably from a mod. No mod folder (BepInEx) found.")
                : Loc.F("Nicht in der Spieldatenbank und in keinem installierten Mod gefunden ({0} Plugin-Ordner durchsucht).", "Not in the game database and not found in any installed mod ({0} plugin folders searched).", n), 11.5, true),
            Ui.Row(Ui.Btn(Loc.T("Mod-Ordner wählen…", "Choose mod folder…"), () => Ui.Host?.ChooseModFolder(), "@folder")).M(0, 8, 0, 0));
    }

    public static string ItemTooltip(GameItem gi)
    {
        if (gi == null) return null;
        var lines = new List<string> { gi.Name, GameDb.CategoryName(gi.Category) + "  ·  " + gi.Prefab };
        if (gi.MaxStack > 1) lines.Add(Loc.T("Max. Stapel: ", "Max stack: ") + gi.MaxStack);
        if (gi.MaxQuality > 1) lines.Add(Loc.T("Max. Qualität: ", "Max quality: ") + gi.MaxQuality);
        if (gi.IsFood) lines.Add($"❤ {gi.FoodHealth:0}  ⚡ {gi.FoodStamina:0}" + (gi.FoodEitr > 0 ? $"  ✦ {gi.FoodEitr:0}" : "") + $"  ·  {Loc.Duration(gi.FoodBurnTime)}");
        if (gi.Armor > 0 && gi.Category == ItemCat.Armor) lines.Add(Loc.T("Rüstung: ", "Armor: ") + gi.Armor);
        if (gi.Damage != null && gi.Damage.Count > 0) lines.Add(Loc.T("Schaden: ", "Damage: ") + string.Join(", ", gi.Damage.Where(d => d.Key is not ("chop" or "pickaxe")).Select(d => $"{DamageName(d.Key)} {d.Value:0}")));
        lines.Add(Loc.T("Gewicht: ", "Weight: ") + gi.Weight.ToString("0.#", Loc.Cur) + (gi.Teleportable == 0 ? Loc.T("  ·  nicht teleportierbar", "  ·  not teleportable") : ""));
        if (!string.IsNullOrWhiteSpace(gi.Desc)) lines.Add("\n" + gi.Desc);
        return string.Join("\n", lines);
    }

    private static string DamageName(string key) => key switch
    {
        "damage" => Loc.T("Allgemein", "Generic"), "slash" => Loc.T("Hieb", "Slash"), "blunt" => Loc.T("Wucht", "Blunt"), "pierce" => Loc.T("Stich", "Pierce"), "fire" => Loc.T("Feuer", "Fire"), "frost" => Loc.T("Frost", "Frost"),
        "lightning" => Loc.T("Blitz", "Lightning"), "poison" => Loc.T("Gift", "Poison"), "spirit" => Loc.T("Geist", "Spirit"), "nonPlayer" => Loc.T("Kreaturen", "Creatures"), _ => key,
    };

    /// <summary>Searchable, filterable item grid. Click picks the item (Shift = full stack).</summary>
    public static FrameworkElement ItemBrowser(Action<GameItem, bool> pick, Func<GameItem, bool> filter = null, double tile = 52, double height = 520, Func<GameItem, bool> highlight = null)
    {
        var items = GameDb.Items.Where(i => filter == null || filter(i)).OrderBy(i => i.Category).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        var search = new TextBox { Width = double.NaN, Margin = new Thickness(0, 0, 0, 10) };
        var hint = Ui.Mute(Loc.T("🔍  Suchen (Name oder Prefab)…", "🔍  Search (name or prefab)…"), 12.5);
        hint.IsHitTestVisible = false; hint.Margin = new Thickness(12, 0, 0, 10); hint.VerticalAlignment = VerticalAlignment.Center;
        var searchGrid = new Grid(); searchGrid.Children.Add(search); searchGrid.Children.Add(hint);
        search.TextChanged += (_, _) => Ui.Show(hint, string.IsNullOrEmpty(search.Text));

        ItemCat? cat = null;
        var cats = items.Select(i => i.Category).Distinct().OrderBy(c => c).ToList();
        var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        var wrap = new WrapPanel();
        var tiles = new List<(GameItem gi, FrameworkElement el)>();
        foreach (var gi in items)
        {
            var b = new Border
            {
                Width = tile, Height = tile, Margin = new Thickness(2), CornerRadius = new CornerRadius(6),
                Background = Ui.B(Ui.Hex("#0E1520")), BorderBrush = Ui.B(Ui.Hex("#1C2A3E")), BorderThickness = new Thickness(1),
                Child = ItemIcon(gi, tile * 0.82),
            };
            if (highlight != null && highlight(gi)) b.BorderBrush = Ui.B(Ui.AccentC, 160);
            b.Hand().Tip(ItemTooltip(gi) + Loc.T("\n\nKlick: hinzufügen · Shift+Klick: voller Stapel", "\n\nClick: add · Shift+click: full stack"));
            Ui.OnHover(b, () => b.Background = Ui.B(Ui.Hex("#1A2638")), () => b.Background = Ui.B(Ui.Hex("#0E1520")));
            Ui.OnClickShift(b, shift => pick(gi, shift));
            wrap.Children.Add(b);
            tiles.Add((gi, b));
        }
        var count = Ui.Mute("", 11);
        void Apply()
        {
            var q = (search.Text ?? "").Trim();
            int n = 0;
            foreach (var (gi, el) in tiles)
            {
                bool ok = (cat == null || gi.Category == cat) && (q.Length == 0 || gi.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase) || gi.Prefab.Contains(q, StringComparison.OrdinalIgnoreCase) || gi.En.Contains(q, StringComparison.OrdinalIgnoreCase));
                Ui.Show(el, ok);
                if (ok) n++;
            }
            count.Text = n + Loc.T(" Gegenstände", " items");
        }
        void Chips()
        {
            chips.Children.Clear();
            void Add(ItemCat? c, string label, string glyph)
            {
                bool on = cat == c;
                var row = Ui.Row(Ui.Icon(glyph, 11, on ? Ui.B(Ui.Hex("#1A0E05")) : Ui.R("TextDim")).M(0, 0, 6, 0), Ui.Text(label, 11.5, on ? Ui.B(Ui.Hex("#1A0E05")) : Ui.R("TextDim"), on ? FontWeights.SemiBold : FontWeights.Normal));
                var b = new Border { Child = row, Padding = new Thickness(10, 5, 11, 5), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(14),
                    Background = on ? Ui.R("AccentGrad") : Ui.B(Ui.Hex("#101824")), BorderBrush = Ui.B(Ui.Hex("#23324A")), BorderThickness = new Thickness(on ? 0 : 1) };
                b.Hand(); Ui.OnClick(b, () => { cat = c; Chips(); Apply(); });
                chips.Children.Add(b);
            }
            Add(null, Loc.T("Alle", "All"), "@grid");
            foreach (var c in cats) Add(c, GameDb.CategoryName(c), GameDb.CategoryGlyph(c));
        }
        Chips();
        search.TextChanged += (_, _) => Apply();
        Apply();
        var sv = new ScrollViewer { Content = wrap, Height = height, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        return Ui.Stack(searchGrid, chips, sv, count.M(2, 6, 0, 0));
    }

    /// <summary>Small icon tile that can be toggled (owned / not owned).</summary>
    public static Border ToggleTile(FrameworkElement icon, bool on, string tip, Action<bool> set, double size = 46, Color? accent = null)
    {
        var c = accent ?? Ui.AccentC;
        var b = new Border { Width = size, Height = size, Margin = new Thickness(2), CornerRadius = new CornerRadius(6), Child = icon, BorderThickness = new Thickness(1) };
        b.Hand().Tip(tip);
        void Paint()
        {
            b.Background = on ? Ui.Radial(Color.FromArgb(70, c.R, c.G, c.B), Color.FromArgb(18, c.R, c.G, c.B)) : Ui.B(Ui.Hex("#0B111A"));
            b.BorderBrush = on ? Ui.B(c, 150) : Ui.B(Ui.Hex("#1A2638"));
            icon.Opacity = on ? 1 : 0.28;
        }
        Paint();
        Ui.OnClick(b, () => { on = !on; Paint(); set(on); });
        return b;
    }

    /// <summary>Big number tile for dashboards.</summary>
    public static Border StatTile(string glyph, string label, string value, Color c, string sub = null)
    {
        var s = Ui.Stack(
            Ui.Row(Ui.IconTile(glyph, c, 34, 14).M(0, 0, 10, 0), Ui.Mute(label.ToUpper(Loc.Cur), 10.5, true)),
            Ui.Display(value, 24, Ui.B(c)).M(0, 8, 0, 0),
            sub != null ? Ui.Mute(sub, 11, true).M(0, 2, 0, 0) : null);
        return Ui.Card(s, new Thickness(16, 14, 16, 14));
    }

    public static AdaptiveGrid Grid(double min, params UIElement[] kids)
    {
        var g = new AdaptiveGrid { MinItemWidth = min };
        foreach (var k in kids) if (k != null) g.Children.Add(k);
        return g;
    }
}
