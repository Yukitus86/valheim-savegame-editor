using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VSE.Core;

namespace VSE.UI.Pages;

public sealed class ObjectsPage : PageBase
{
    public override string Glyph => "@box";
    public override string Title => Loc.T("Weltobjekte", "World objects");
    public override string Subtitle => Loc.T("Kisten-Inhalte, Portale, gezähmte Tiere, Grabsteine, Schilder und Aufräumen – direkt in der Welt.", "Chest contents, portals, tamed creatures, tombstones, signs and clean-up – right inside the world.");
    public override int Needs => 1;

    private static int _tab, _chestFilter, _chestRows = 120;
    private static string _search = "";
    private static readonly HashSet<Zdo> Open = new();

    /// <summary>Screenshot mode: open the first player-built chest.</summary>
    public static void PrepareShot(Session s)
    {
        _tab = 0; _chestFilter = 0; Open.Clear();
        var z = s.Objects?.All.FirstOrDefault(x => IsContainer(x) && IsBuilt(x));
        if (z != null) Open.Add(z);
    }

    public static bool IsTombstone(Zdo z) => z.PrefabName.StartsWith("Player_tombstone", StringComparison.OrdinalIgnoreCase);
    public static bool IsContainer(Zdo z) => !IsTombstone(z) && (z.GetBytes(ZKeys.Items) != null || GameDb.ContainerSize(z.PrefabName) != null) && z.Info?.Kind != "ship" && z.Info?.Kind != "creature" && z.Info?.Kind != "tameable";
    /// <summary>Ships of the game, and ships added by mods: only ships store a rudder and a speed.</summary>
    public static bool IsShip(Zdo z) => z.Info is { } i ? i.Kind == "ship" : z.Floats.Any(f => f.Key == ZKeys.Rudder) && z.Ints.Any(f => f.Key == ZKeys.Forward);
    public static bool IsPortal(Zdo z) => z.Info == null ? (z.ConnType & 0xF) == 1 : z.Info.Kind == "portal" && (z.ConnType != 0 || z.Strings.Any(s => s.Key == ZKeys.Tag) || z.PrefabName.StartsWith("portal", StringComparison.OrdinalIgnoreCase));
    public static bool IsTamed(Zdo z) => z.GetInt(ZKeys.Tamed) == 1;
    public static bool IsCreature(Zdo z) => z.Info?.Kind is "creature" or "tameable";
    public static bool IsBed(Zdo z) => z.PrefabName.Contains("bed", StringComparison.OrdinalIgnoreCase) && (z.Longs.Any(l => l.Key == ZKeys.Owner) || z.Strings.Any(x => x.Key == ZKeys.OwnerName));
    public static bool IsSign(Zdo z) => z.Strings.Any(x => x.Key == ZKeys.Text) && !IsTombstone(z);
    public static bool IsBuilt(Zdo z) => z.Longs.Any(l => l.Key == ZKeys.Creator && l.Value != 0);
    public static string Where(Zdo z) => $"X {z.X:0}  ·  Z {z.Z:0}";

    /// <summary>Coordinates with buttons: show this place on the map, set a pin there.</summary>
    private static FrameworkElement Place(Session s, Zdo z, string name, string before = "")
    {
        var row = Ui.Row(Ui.Mute(before + Where(z), 11));
        var map = s.Char?.WorldByUid(s.World.Uid)?.Map;
        if (map == null) return row; // no character, or it has never been to this world
        name = name.ReplaceLineEndings(" ").Trim();
        if (name.Length > 40) name = name[..40];
        row.Children.Add(Widgets.MiniBtn("@map", Loc.T("Auf der Karte zeigen", "Show on the map"), () => MapPage.Show(s, z.Pos, name)).M(9, 0, 0, 0));
        var pin = new ContentControl();
        void Paint()
        {
            bool has = map.Pins.Any(p => Math.Abs(p.Pos.X - z.X) < 2 && Math.Abs(p.Pos.Z - z.Z) < 2);
            pin.Content = has
                ? new Border { Child = Ui.Icon("@pin", 12, Ui.R("Accent")), Padding = new Thickness(6, 5, 6, 5), Background = Brushes.Transparent, Margin = new Thickness(5, 0, 0, 0) }.Tip(Loc.T("Markierung ist auf der Karte", "There is a pin on the map"))
                : Widgets.MiniBtn("@pin", Loc.T("Markierung auf der Karte setzen", "Add a pin to the map"), () =>
                {
                    map.Pins.Add(new Pin { Name = name, Pos = z.Pos, Type = 3, OwnerId = 0 });
                    s.Changed(); s.Toast(Loc.F("Markierung „{0}“ gesetzt", "Pin “{0}” added", name)); Paint();
                });
        }
        Paint();
        row.Children.Add(pin);
        return row;
    }

    public override UIElement Build(Session s)
    {
        var root = new StackPanel();
        if (!s.World.Chunked) { root.Children.Add(Ui.Card(Ui.Dim(Loc.T("Nur für Welten im neuen Format (Valheim 1.0). Lade die Welt einmal im Spiel, dann ist alles bearbeitbar.", "Only for worlds in the new format (Valheim 1.0). Load the world once in the game and everything becomes editable."), 13, true))); return root; }
        var o = s.Objects;
        if (o == null) { root.Children.Add(Ui.Card(Ui.Text(Loc.T("Weltobjekte konnten nicht gelesen werden.", "World objects could not be read."), 13, Ui.R("Danger")))); return root; }
        var all = o.All.ToList();

        var containers = all.Where(IsContainer).ToList();
        var portals = all.Where(IsPortal).ToList();
        var tamed = all.Where(IsTamed).ToList();
        var tombs = all.Where(IsTombstone).ToList();
        root.Children.Add(Widgets.Grid(170,
            Widgets.StatTile("@layers", Loc.T("Objekte", "Objects"), Loc.N(all.Count), Ui.InfoC, $"{o.Chunks.Count} " + Loc.T("Chunk-Dateien", "chunk files")),
            Widgets.StatTile("@box", Loc.T("Behälter", "Containers"), Loc.N(containers.Count), Ui.AccentC, containers.Count(IsBuilt) + Loc.T(" selbst gebaut", " built by players")),
            Widgets.StatTile("@teleport", Loc.T("Portale", "Portals"), Loc.N(portals.Count), Ui.PurpleC),
            Widgets.StatTile("@horse", Loc.T("Gezähmt", "Tamed"), Loc.N(tamed.Count), Ui.LeafC),
            Widgets.StatTile("@skull", Loc.T("Grabsteine", "Tombstones"), Loc.N(tombs.Count), Ui.DangerC),
            Widgets.StatTile("@hammer", Loc.T("Bauteile", "Build pieces"), Loc.N(all.Count(z => z.Info?.Kind == "piece" && IsBuilt(z))), Ui.GoldC)));

        root.Children.Add(Ui.Segmented(new[] { (0, Loc.T("Behälter", "Containers")), (1, Loc.T("Portale", "Portals")), (2, Loc.T("Kreaturen", "Creatures")), (3, Loc.T("Grabsteine, Betten & Schilder", "Tombstones, beds & signs")), (4, Loc.T("Statistik & Aufräumen", "Stats & clean-up")) },
            _tab, v => { _tab = v; s.Refresh(); }).M(0, 22, 0, 6));

        switch (_tab)
        {
            case 0: Containers(s, root, containers); break;
            case 1: Portals(s, root, portals); break;
            case 2: Creatures(s, root, all); break;
            case 3: Markers(s, root, all, tombs); break;
            default: Cleanup(s, root, o, all); break;
        }
        return root;
    }

    // ------------------------------------------------------------ containers
    private static void Containers(Session s, StackPanel root, List<Zdo> list)
    {
        var search = Ui.TextField(_search, v => { _search = v.Trim(); _chestRows = 120; s.Refresh(); }, 260);
        search.Tip(Loc.T("Enter drücken", "Press Enter"));
        root.Children.Add(Ui.Section(Loc.T("Behälter", "Containers"), Loc.T("Truhen, Fässer, Schatzkisten und Laderaum von Schiffen. „Bearbeiten“ öffnet den Inhalt.", "Chests, barrels, treasure chests and ship cargo. “Edit” opens the contents."),
            Ui.Row(Ui.Mute(Loc.T("Gegenstand suchen  ", "Find item  "), 11.5), search)));
        root.Children.Add(Ui.Segmented(new[] { (0, Loc.T("Alle", "All")), (1, Loc.T("Selbst gebaut", "Built by players")), (2, Loc.T("Schätze & Beute", "Treasure & loot")), (3, Loc.T("Nicht leer", "Not empty")) }, _chestFilter, v => { _chestFilter = v; _chestRows = 120; s.Refresh(); }).M(0, 0, 0, 12));

        var items = list.Select(z => (z, inv: InventoryCodec.Read(z.GetBytes(ZKeys.Items)))).ToList();
        IEnumerable<(Zdo z, List<Item> inv)> q = items;
        if (_chestFilter == 1) q = q.Where(x => IsBuilt(x.z));
        if (_chestFilter == 2) q = q.Where(x => !IsBuilt(x.z));
        if (_chestFilter == 3) q = q.Where(x => x.inv.Count > 0);
        if (_search.Length > 0) q = q.Where(x => x.inv.Any(i => i.DisplayName.Contains(_search, StringComparison.CurrentCultureIgnoreCase)));
        var shown = q.OrderByDescending(x => IsBuilt(x.z)).ThenByDescending(x => x.inv.Count).ToList();
        if (shown.Count == 0) { root.Children.Add(Ui.Card(Ui.Dim(Loc.T("Keine passenden Behälter.", "No matching containers."), 12.5))); return; }

        var cards = new List<UIElement>();
        foreach (var (z, inv) in shown.Take(_chestRows))
        {
            var size = GameDb.ContainerSize(z.PrefabName) ?? (8, Math.Max(1, inv.Count == 0 ? 1 : inv.Max(i => i.Y) + 1));
            var piece = GameDb.D.Pieces.FirstOrDefault(p => p.Prefab == z.PrefabName);
            var icon = piece != null ? Widgets.SpriteIcon(piece.Icon, 42, "@box") : Ui.Icon(IsBuilt(z) ? "@box" : "@star", 18, Ui.R("Accent"));
            var thumbs = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            foreach (var it in inv.Take(10)) { var t = Widgets.ItemIcon(it.Info, 30); t.Tip(it.DisplayName + " ×" + it.Stack); thumbs.Children.Add(new Border { Child = t, Margin = new Thickness(0, 0, 3, 3) }); }
            if (inv.Count > 10) thumbs.Children.Add(Ui.Mute($"+{inv.Count - 10}", 11).M(4, 6, 0, 0));
            var zz = z; var invv = inv;
            string chest = piece?.Name ?? z.Info?.Name ?? z.PrefabName;
            // after a search the pin gets the name of the item that was found
            string pinName = _search.Length == 0 ? chest : inv.FirstOrDefault(i => i.DisplayName.Contains(_search, StringComparison.CurrentCultureIgnoreCase))?.DisplayName ?? chest;
            var body = new StackPanel();
            var head = Ui.Split(Ui.Row(icon.M(0, 0, 12, 0), Ui.Stack(Ui.Text(chest, 14, null, FontWeights.SemiBold, true),
                    Ui.Mute($"{inv.Count} / {size.Item1 * size.Item2} " + Loc.T("Plätze", "slots") + (IsBuilt(zz) ? "  ·  " + zz.GetString(ZKeys.CreatorName) : ""), 11), Place(s, zz, pinName))),
                Ui.Btn(Open.Contains(zz) ? Loc.T("Schließen", "Close") : Loc.T("Bearbeiten", "Edit"), () => { if (!Open.Remove(zz)) Open.Add(zz); s.Refresh(); }, "@backpack"));
            body.Children.Add(head);
            if (Open.Contains(zz))
            {
                void Commit() { zz.SetBytes(ZKeys.Items, InventoryCodec.Write(invv)); s.WorldChanged(); }
                body.Children.Add(new ItemGrid(invv, size.Item1, size.Item2, Commit, 48).M(0, 12, 0, 0));
                var tools = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
                tools.Children.Add(Ui.Btn(Loc.T("Stapel füllen", "Fill stacks"), () => { foreach (var it in invv) if (it.Info is { MaxStack: > 1 } gi) it.Stack = gi.MaxStack; Commit(); s.Refresh(); }, "@stack").M(0, 0, 6, 6));
                tools.Children.Add(Ui.Btn(Loc.T("Leeren", "Empty"), () => { invv.Clear(); Commit(); s.Refresh(); }, "").M(0, 0, 6, 6));
                if (s.P != null)
                    tools.Children.Add(Ui.Btn(Loc.T("Alles ins Inventar", "Take all into inventory"), () =>
                    {
                        int moved = TakeAll(s, invv);
                        Commit(); s.Changed(); s.Toast(moved + Loc.T(" Gegenstände übernommen", " items taken")); s.Refresh();
                    }, "@backpack").M(0, 0, 6, 6));
                body.Children.Add(tools);
            }
            else body.Children.Add(thumbs);
            cards.Add(Ui.Card(body, new Thickness(16, 14, 16, 12), Open.Contains(zz) ? Ui.AccentC : null));
        }
        root.Children.Add(Widgets.Grid(Open.Count > 0 ? 520 : 380, cards.ToArray()));
        if (shown.Count > _chestRows) root.Children.Add(Ui.Btn(Loc.F("Weitere anzeigen ({0})", "Show more ({0})", shown.Count - _chestRows), () => { _chestRows += 120; s.Refresh(); }).M(0, 10, 0, 0).HA(HorizontalAlignment.Left));
    }

    /// <summary>Moves items into free slots of the character's inventory. Returns how many were moved.</summary>
    public static int TakeAll(Session s, List<Item> from)
    {
        int moved = 0, rows = s.P.InventoryRows;
        foreach (var it in from.ToList())
        {
            var free = Actions.FreeSlot(s.P, rows);
            if (free == null) break;
            var c = it.Clone(); c.X = free.Value.x; c.Y = free.Value.y; c.Equipped = false;
            s.P.Inventory.Add(c); from.Remove(it); moved++;
        }
        return moved;
    }

    // ------------------------------------------------------------ portals
    private static void Portals(Session s, StackPanel root, List<Zdo> portals)
    {
        root.Children.Add(Ui.Section(Loc.T("Portale", "Portals"), Loc.T("Portale mit gleichem Namen sind verbunden. Grün = Paar, Gelb = allein, Rot = mehr als zwei.", "Portals with the same name are linked. Green = pair, yellow = alone, red = more than two.")));
        if (portals.Count == 0) { root.Children.Add(Ui.Card(Ui.Dim(Loc.T("Noch keine Portale gebaut.", "No portals built yet."), 12.5))); return; }
        var byTag = portals.GroupBy(p => p.GetString(ZKeys.Tag)).ToDictionary(g => g.Key, g => g.Count());
        var cards = new List<UIElement>();
        foreach (var p in portals.OrderBy(p => p.GetString(ZKeys.Tag)))
        {
            var tag = p.GetString(ZKeys.Tag);
            int n = byTag[tag];
            var col = n == 2 ? Ui.LeafC : n == 1 ? Ui.GoldC : Ui.DangerC;
            var pp = p;
            var tf = Ui.TextField(tag, v => { pp.SetString(ZKeys.Tag, v); s.WorldChanged(); s.Refresh(); }, 200);
            var piece = GameDb.D.Pieces.FirstOrDefault(x => x.Prefab == p.PrefabName);
            cards.Add(Ui.Card(Ui.Split(Ui.Row(Widgets.SpriteIcon(piece?.Icon, 40, "@teleport", Ui.B(col)).M(0, 0, 12, 0),
                    Ui.Stack(Ui.Row(Ui.Text(piece?.Name ?? p.PrefabName, 13.5, null, FontWeights.SemiBold), Ui.Chip(n == 2 ? Loc.T("verbunden", "linked") : n == 1 ? Loc.T("allein", "alone") : n + "×", col).M(8, 0, 0, 0)),
                             Place(s, p, tag.Length > 0 ? tag : piece?.Name ?? p.PrefabName))), tf), new Thickness(14, 12, 14, 12)));
        }
        root.Children.Add(Widgets.Grid(440, cards.ToArray()));
    }

    // ------------------------------------------------------------ creatures
    private static void Creatures(Session s, StackPanel root, List<Zdo> all)
    {
        var creatures = all.Where(IsCreature).ToList();
        var tamed = creatures.Where(IsTamed).ToList();
        var wildTameable = creatures.Where(z => !IsTamed(z) && z.Info?.Kind == "tameable").ToList();
        root.Children.Add(Ui.Section(Loc.T("Gezähmte Tiere", "Tamed creatures"), Loc.T("Name, Sterne und Zähmung deiner Tiere.", "Name, stars and taming of your animals."),
            wildTameable.Count > 0 ? Ui.Btn(Loc.F("Alle {0} wilden zähmen", "Tame all {0} wild ones", wildTameable.Count), () => { foreach (var z in wildTameable) z.SetInt(ZKeys.Tamed, 1); s.WorldChanged(); s.Refresh(); }, "@horse") : null));
        if (tamed.Count == 0) root.Children.Add(Ui.Card(Ui.Dim(Loc.T("Keine gezähmten Tiere in dieser Welt.", "No tamed creatures in this world."), 12.5)));
        var cards = new List<UIElement>();
        foreach (var z in tamed)
        {
            var zz = z;
            int level = Math.Max(1, z.GetInt(ZKeys.Level, 1));
            cards.Add(Ui.Card(Ui.Stack(
                Ui.Split(Ui.Row(Ui.IconTile("@horse", Ui.LeafC, 40, 16).M(0, 0, 12, 0), Ui.Stack(Ui.Text(z.Info?.Name ?? z.PrefabName, 14, null, FontWeights.SemiBold), Place(s, z, z.GetString(ZKeys.TamedName) is { Length: > 0 } pet ? pet : z.Info?.Name ?? z.PrefabName))),
                    Ui.Toggle(Loc.T("Zahm", "Tamed"), true, v => { zz.SetInt(ZKeys.Tamed, v ? 1 : 0); s.WorldChanged(); })),
                Ui.SettingRow(Loc.T("Name", "Name"), Ui.TextField(z.GetString(ZKeys.TamedName), v => { zz.SetString(ZKeys.TamedName, v); s.WorldChanged(); }, 170), null, "@feather"),
                Ui.SettingRow(Loc.T("Sterne", "Stars"), Ui.Pips(level - 1, 4, Ui.GoldC, v => { zz.SetInt(ZKeys.Level, v + 1); s.WorldChanged(); }), Loc.T("Mehr Sterne = stärker, mehr Beute", "More stars = stronger, more loot"), "@star")), new Thickness(16, 14, 16, 10)));
        }
        if (cards.Count > 0) root.Children.Add(Widgets.Grid(360, cards.ToArray()));

        root.Children.Add(Ui.Section(Loc.T("Alle Kreaturen", "All creatures"), Loc.T("Gerade gespeicherte (aktive) Kreaturen nach Art.", "Creatures currently saved in the world, by type.")));
        var wrap = new WrapPanel();
        foreach (var g in creatures.GroupBy(z => z.Info?.Name ?? z.PrefabName).OrderByDescending(g => g.Count()))
            wrap.Children.Add(Ui.Chip($"{g.Key}  ×{g.Count()}", g.Any(IsTamed) ? Ui.LeafC : Ui.InfoC, "@skull").M(0, 0, 8, 8));
        root.Children.Add(Ui.Card(wrap));
    }

    // ------------------------------------------------------------ tombstones, beds, signs
    private static void Markers(Session s, StackPanel root, List<Zdo> all, List<Zdo> tombs)
    {
        root.Children.Add(Ui.Section(Loc.T("Grabsteine", "Tombstones"), Loc.T("Deine verlorenen Sachen – bearbeiten, ins Inventar holen oder Grab entfernen.", "Your lost belongings – edit, take into your inventory or remove the grave.")));
        if (tombs.Count == 0) root.Children.Add(Ui.Card(Ui.Dim(Loc.T("Keine Grabsteine – gut gemacht!", "No tombstones – well done!"), 12.5)));
        foreach (var t in tombs)
        {
            var tt = t;
            var inv = InventoryCodec.Read(t.GetBytes(ZKeys.Items));
            void Commit() { tt.SetBytes(ZKeys.Items, InventoryCodec.Write(inv)); s.WorldChanged(); }
            var tools = Ui.Row(
                s.P != null ? Ui.Accent(Loc.T("Alles ins Inventar", "Take all into inventory"), () => { int n = TakeAll(s, inv); Commit(); s.Changed(); s.Toast(n + Loc.T(" Gegenstände übernommen", " items taken")); s.Refresh(); }, "@backpack").M(0, 0, 8, 0) : null,
                Ui.Btn(Loc.T("Grab entfernen", "Remove grave"), () => Ui.Confirm(Loc.T("Grab entfernen?", "Remove grave?"), Loc.T("Der Grabstein und alle Gegenstände darin werden gelöscht.", "The tombstone and every item in it are deleted."), Loc.T("Entfernen", "Remove"),
                    () => { s.Objects.Delete(tt); s.WorldChanged(); s.Refresh(); }), ""));
            root.Children.Add(Ui.Card(Ui.Stack(
                Ui.Split(Ui.Row(Ui.IconTile("@skull", Ui.DangerC, 40, 16).M(0, 0, 12, 0), Ui.Stack(Ui.Text(t.GetString(ZKeys.OwnerName, "?"), 14, null, FontWeights.SemiBold), Place(s, t, Loc.T("Grabstein", "Tombstone"), inv.Count + Loc.T(" Gegenstände  ·  ", " items  ·  ")))), tools),
                new ItemGrid(inv, 8, Math.Max(4, inv.Count == 0 ? 1 : inv.Max(i => i.Y) + 1), Commit, 46).M(0, 12, 0, 0)), new Thickness(16), Ui.DangerC).M(0, 0, 0, 12));
        }

        var beds = all.Where(IsBed).ToList();
        root.Children.Add(Ui.Section(Loc.T("Betten", "Beds"), Loc.T("Wem gehört welches Bett (Spawnpunkt).", "Who owns which bed (spawn point).")));
        var bedCards = beds.Select(b => (UIElement)Ui.Card(Ui.Row(Ui.IconTile("@bed", Ui.LeafC, 36, 15).M(0, 0, 12, 0), Ui.Stack(Ui.Text(b.GetString(ZKeys.OwnerName, Loc.T("(frei)", "(unclaimed)")), 13.5, null, FontWeights.SemiBold), Place(s, b, Loc.T("Bett", "Bed")))), new Thickness(14, 10, 14, 10))).ToArray();
        root.Children.Add(bedCards.Length > 0 ? Widgets.Grid(300, bedCards) : Ui.Card(Ui.Dim(Loc.T("Keine Betten.", "No beds."), 12.5)));

        var signs = all.Where(IsSign).ToList();
        root.Children.Add(Ui.Section(Loc.T("Schilder", "Signs"), Loc.T("Text auf Schildern direkt ändern.", "Change the text on signs directly.")));
        var signCards = signs.Select(z =>
        {
            var zz = z;
            return (UIElement)Ui.Card(Ui.Stack(Ui.Row(Ui.Icon("@scroll", 14, Ui.R("Accent")).M(0, 0, 8, 0), Place(s, z, z.GetString(ZKeys.Text) is { Length: > 0 } txt ? txt : Loc.T("Schild", "Sign"))),
                Ui.TextField(z.GetString(ZKeys.Text), v => { zz.SetString(ZKeys.Text, v); s.WorldChanged(); }, 300).M(0, 6, 0, 0)), new Thickness(14, 10, 14, 12));
        }).ToArray();
        root.Children.Add(signCards.Length > 0 ? Widgets.Grid(340, signCards) : Ui.Card(Ui.Dim(Loc.T("Keine beschrifteten Schilder.", "No signs with text."), 12.5)));
    }

    // ------------------------------------------------------------ stats & clean-up
    private static void Cleanup(Session s, StackPanel root, WorldObjects o, List<Zdo> all)
    {
        var drops = all.Where(z => z.Info?.Kind == "item").ToList();
        root.Children.Add(Ui.Section(Loc.T("Aufräumen", "Clean-up"), Loc.T("Entfernt Objekte dauerhaft aus der Welt (Backup wird beim Speichern angelegt).", "Removes objects permanently from the world (a backup is made when saving).")));
        root.Children.Add(Widgets.Grid(360,
            OverviewPage.ActionTile("@trash", Loc.F("Herumliegende Gegenstände entfernen ({0})", "Remove dropped items ({0})", drops.Count), Loc.T("Alles, was lose auf dem Boden liegt.", "Everything lying loose on the ground."), Ui.AccentC,
                () => Ui.Confirm(Loc.T("Gegenstände entfernen?", "Remove items?"), drops.Count + Loc.T(" lose Gegenstände werden gelöscht.", " loose items are deleted."), Loc.T("Entfernen", "Remove"),
                    () => { foreach (var z in drops) o.Delete(z); s.WorldChanged(); s.Toast(Loc.T("Entfernt: ", "Removed: ") + drops.Count); s.Refresh(); })),
            OverviewPage.ActionTile("@skull", Loc.T("Alle Grabsteine entfernen", "Remove all tombstones"), Loc.T("Löscht Gräber samt Inhalt.", "Deletes graves including their contents."), Ui.DangerC,
                () => Ui.Confirm(Loc.T("Alle Grabsteine entfernen?", "Remove all tombstones?"), Loc.T("Alle Gegenstände darin gehen verloren.", "All items inside are lost."), Loc.T("Entfernen", "Remove"),
                    () => { foreach (var z in all.Where(IsTombstone)) o.Delete(z); s.WorldChanged(); s.Refresh(); }))));

        root.Children.Add(Ui.Section(Loc.T("Häufigste Bauteile", "Most used build pieces"), Loc.T("Von Spielern gebaut.", "Built by players.")));
        var top = all.Where(z => z.Info?.Kind == "piece" && IsBuilt(z)).GroupBy(z => z.PrefabName).OrderByDescending(g => g.Count()).Take(24).ToList();
        if (top.Count == 0) root.Children.Add(Ui.Card(Ui.Dim(Loc.T("Noch nichts gebaut.", "Nothing built yet."), 12.5)));
        else
        {
            int max = top[0].Count();
            root.Children.Add(Widgets.Grid(300, top.Select(g =>
            {
                var piece = GameDb.D.Pieces.FirstOrDefault(p => p.Prefab == g.Key);
                return (UIElement)Ui.Card(Ui.Stack(Ui.Split(Ui.Row(Widgets.SpriteIcon(piece?.Icon, 34, "@hammer").M(0, 0, 10, 0), Ui.Text(piece?.Name ?? g.Key, 13)), Ui.Display(Loc.N(g.Count()), 16, Ui.R("Accent"))),
                    Ui.Bar(g.Count(), max, Ui.R("AccentGrad"), 4).M(0, 8, 0, 0)), new Thickness(14, 10, 14, 12));
            }).ToArray()));
        }

        root.Children.Add(Ui.Section(Loc.T("Objekte nach Art", "Objects by kind"), null));
        var kinds = all.GroupBy(z => z.Info?.Kind ?? "?").OrderByDescending(g => g.Count());
        var wrap = new WrapPanel();
        foreach (var g in kinds) wrap.Children.Add(Ui.Chip($"{KindName(g.Key)}  ·  {Loc.N(g.Count())}", Ui.InfoC).M(0, 0, 8, 8));
        root.Children.Add(Ui.Card(wrap));
    }

    private static string KindName(string k) => k switch
    {
        "piece" => Loc.T("Bauteile", "Build pieces"), "item" => Loc.T("Lose Gegenstände", "Dropped items"), "creature" => Loc.T("Kreaturen", "Creatures"),
        "tameable" => Loc.T("Zähmbare Tiere", "Tameable animals"), "ship" => Loc.T("Schiffe", "Ships"), "portal" => Loc.T("Portale", "Portals"), "bed" => Loc.T("Betten", "Beds"),
        "other" => Loc.T("Natur & Sonstiges", "Nature & misc"), _ => k,
    };
}
