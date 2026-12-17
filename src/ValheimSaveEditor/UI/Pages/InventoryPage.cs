using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using VSE.Core;

namespace VSE.UI.Pages;

public sealed class InventoryPage : PageBase
{
    public override string Glyph => "@backpack";
    public override string Title => Loc.T("Inventar", "Inventory");
    public override string Subtitle => Loc.T("Ziehen zum Verschieben · Klick zum Bearbeiten · rechts Gegenstände suchen und hinzufügen.", "Drag to move · click to edit · search and add items on the right.");

    private (int x, int y) _sel = (0, 0);
    public void Select(int x, int y) => _sel = (x, y);

    public override UIElement Build(Session s)
    {
        var p = s.P;
        int rows = Math.Max(p.InventoryRows, (p.Inventory.Count == 0 ? 0 : p.Inventory.Max(i => i.Y) + 1));
        var gridHost = new ContentControl();
        var editorHost = new ContentControl();
        var summary = new ContentControl { HorizontalAlignment = HorizontalAlignment.Right };
        const double slot = 62;

        void Rebuild()
        {
            // ----- grid -----
            var grid = new UniformGrid8();
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < 8; x++)
                {
                    int cx = x, cy = y;
                    var it = p.Inventory.FirstOrDefault(i => i.X == cx && i.Y == cy);
                    var b = Widgets.Slot(it, slot, _sel == (cx, cy));
                    b.Hand();
                    if (it != null) b.Tip(Widgets.ItemTip(it));
                    if (cy >= p.InventoryRows) b.Opacity = 0.45;
                    Ui.OnClick(b, () => { _sel = (cx, cy); Rebuild(); });
                    Ui.DragSource(b, () => it == null ? null : (object)(cx, cy));
                    Ui.DropTarget(b, data =>
                    {
                        if (data is not ValueTuple<int, int> from) return;
                        var a = p.Inventory.FirstOrDefault(i => i.X == from.Item1 && i.Y == from.Item2);
                        var t = p.Inventory.FirstOrDefault(i => i.X == cx && i.Y == cy);
                        if (a == null || a == t) return;
                        if (t != null && t.Hash == a.Hash && (a.Info?.MaxStack ?? 1) > 1 && t.Quality == a.Quality)
                        {
                            int max = a.Info.MaxStack, move = Math.Min(a.Stack, max - t.Stack);
                            t.Stack += move; a.Stack -= move;
                            if (a.Stack <= 0) p.Inventory.Remove(a);
                        }
                        else
                        {
                            if (t != null) { t.X = from.Item1; t.Y = from.Item2; }
                            a.X = cx; a.Y = cy;
                        }
                        _sel = (cx, cy);
                        s.Changed(); Rebuild();
                    });
                    grid.Children.Add(b);
                }
            gridHost.Content = grid;
            editorHost.Content = Editor(s, p, rows, Rebuild);
            float weight = p.Inventory.Sum(i => (i.Info?.Weight ?? 0) * i.Stack);
            var chips = new WrapPanel();
            foreach (var chip in new FrameworkElement[]
            {
                Ui.Chip($"{p.Inventory.Count} / {Math.Max(p.InventoryRows, 1) * 8} " + Loc.T("Plätze", "slots"), Ui.InfoC, "@grid"),
                Ui.Chip(Loc.T("Gewicht ", "Weight ") + weight.ToString("0.#", Loc.Cur) + " / 300", weight > 300 ? Ui.DangerC : Ui.LeafC, "@backpack"),
                Ui.Chip(p.Inventory.Count(i => i.Equipped) + Loc.T(" ausgerüstet", " equipped"), Ui.NeonC, "@shield"),
            }) chips.Children.Add(chip.M(0, 0, 8, 4));
            summary.Content = chips;
        }

        void Bulk(string msg, Action a) { a(); s.Changed(); s.Toast(msg); Rebuild(); }
        var tools = new WrapPanel();
        tools.Children.Add(Ui.Btn(Loc.T("Alles reparieren", "Repair all"), () => Bulk(Loc.T("Repariert: ", "Repaired: ") + Actions.RepairAll(p), () => { }), "@wrench").M(0, 0, 8, 8));
        tools.Children.Add(Ui.Btn(Loc.T("Stapel füllen", "Fill stacks"), () => Bulk(Loc.T("Stapel gefüllt", "Stacks filled"), () =>
        {
            foreach (var it in p.Inventory) if (it.Info is { MaxStack: > 1 } gi) it.Stack = gi.MaxStack;
        }), "@stack").M(0, 0, 8, 8));
        tools.Children.Add(Ui.Btn(Loc.T("Max. Qualität", "Max quality"), () => Bulk(Loc.T("Alles auf höchster Stufe", "Everything at max level"), () =>
        {
            foreach (var it in p.Inventory) if (it.Info is { MaxQuality: > 1 } gi) { it.Quality = gi.MaxQuality; if (gi.UseDurability == 1) it.Durability = gi.DurabilityAt(it.Quality); }
        }), "@star").M(0, 0, 8, 8));
        tools.Children.Add(Ui.Btn(Loc.T("Sortieren", "Sort"), () => Bulk(Loc.T("Sortiert", "Sorted"), () =>
        {
            var keep = p.Inventory.Where(i => i.Equipped).ToList();
            var order = p.Inventory.OrderByDescending(i => i.Equipped).ThenBy(i => i.Info?.Category ?? ItemCat.Misc).ThenBy(i => i.Info?.Name ?? i.Prefab).ToList();
            int k = 0;
            foreach (var it in order) { it.X = k % 8; it.Y = k / 8; k++; }
        }), "@sort").M(0, 0, 8, 8));
        tools.Children.Add(Ui.Btn(Loc.T("Ausrüstung speichern…", "Save loadout…"), () => Ui.SaveFile(s.Char.Name + ".vloadout.json", "Loadout", "*.vloadout.json", file =>
        {
            var data = p.Inventory.Select(i => new LoadoutItem { Prefab = i.Prefab, Stack = i.Stack, Quality = i.Quality, Durability = i.Durability, X = i.X, Y = i.Y, Variant = i.Variant, Equipped = i.Equipped, WorldLevel = i.WorldLevel, Custom = i.Custom.ToDictionary(k => k.Key, k => k.Value) }).ToList();
            File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(data, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            s.Toast(Loc.T("Ausrüstung gespeichert", "Loadout saved"));
        }), "@upload").M(0, 0, 8, 8));
        tools.Children.Add(Ui.Btn(Loc.T("Ausrüstung laden…", "Load loadout…"), () => Ui.OpenFile("Loadout", "*.json", file =>
        {
            List<LoadoutItem> data;
            try { data = System.Text.Json.JsonSerializer.Deserialize<List<LoadoutItem>>(File.ReadAllText(file)) ?? new(); }
            catch (Exception ex) { s.Toast(ex.Message, true); return; }
            Ui.Confirm(Loc.T("Ausrüstung laden?", "Load loadout?"), Loc.T("Das aktuelle Inventar wird ersetzt.", "The current inventory is replaced."), Loc.T("Ersetzen", "Replace"), () =>
            {
                p.Inventory.Clear(); int skipped = 0;
                foreach (var d in data)
                {
                    var gi = GameDb.ItemByPrefab(d.Prefab);
                    int hash = gi?.Hash ?? (string.IsNullOrEmpty(d.Prefab) ? 0 : d.Prefab.StartsWith("#") ? (int.TryParse(d.Prefab[1..], out var h) ? h : 0) : Hashing.Stable(d.Prefab));
                    if (hash == 0) { skipped++; continue; }
                    var it = new Item { Hash = hash, Stack = d.Stack, Quality = d.Quality, X = d.X, Y = d.Y, Variant = d.Variant, Equipped = d.Equipped, WorldLevel = d.WorldLevel, PickedUp = true, Custom = (d.Custom ?? new()).Select(k => new KeyValuePair<string, string>(k.Key, k.Value)).ToList() };
                    it.Durability = d.Durability; p.Inventory.Add(it);
                }
                s.Changed(); s.Toast(Loc.T("Ausrüstung geladen", "Loadout loaded") + (skipped > 0 ? $" ({skipped} " + Loc.T("unbekannt", "unknown") + ")" : "")); Rebuild();
            });
        }), "@download").M(0, 0, 8, 8));
        tools.Children.Add(Ui.Btn(Loc.T("Leeren", "Clear"), () =>
            Ui.Confirm(Loc.T("Inventar leeren?", "Clear inventory?"), Loc.T("Alle Gegenstände (auch ausgerüstete) werden entfernt.", "All items (including equipped ones) are removed."), Loc.T("Leeren", "Clear"),
                () => Bulk(Loc.T("Inventar geleert", "Inventory cleared"), () => p.Inventory.Clear())), "").M(0, 0, 8, 8));

        Rebuild();
        var left = Ui.Stack(
            Ui.Card(Ui.Stack(Ui.Columns((Ui.Display(Loc.T("RUCKSACK", "BACKPACK"), 15).M(0, 0, 12, 0), 0), (summary, 1)), new Border { Height = 12 },
                new Viewbox { Child = gridHost, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left },
                Ui.Mute(Loc.T("Obere Reihe = Schnellleiste (1–8). Gedimmte Reihen liegen außerhalb der eingestellten Inventargröße.", "Top row = hotbar (1–8). Dimmed rows are outside the configured inventory size."), 11, true).M(2, 10, 0, 0)), new Thickness(18)),
            tools.M(0, 12, 0, 0),
            editorHost.M(0, 4, 0, 0));
        var browser = Ui.Card(Ui.Stack(
            Ui.Row(Ui.Icon("@plus", 15, Ui.R("Neon")).M(0, 0, 8, 0), Ui.Display(Loc.T("GEGENSTAND HINZUFÜGEN", "ADD ITEM"), 15)),
            Ui.Mute(Loc.T("Landet im ausgewählten Platz (falls frei), sonst im ersten freien.", "Goes into the selected slot (if empty), otherwise the first free one."), 11.5, true).M(0, 2, 0, 12),
            Widgets.ItemBrowser((gi, max) =>
            {
                (int, int)? at = p.Inventory.Any(i => i.X == _sel.x && i.Y == _sel.y) || _sel.y >= rows ? null : _sel;
                if (!Actions.AddItem(p, gi, max ? gi.MaxStack : 1, rows, at)) { s.Toast(Loc.T("Inventar ist voll", "Inventory is full"), true); return; }
                var added = p.Inventory[^1]; _sel = (added.X, added.Y);
                s.Changed(); Rebuild();
            }, null, 50, 560)));
        return Ui.Columns((left, 1.25), (new Border { Width = 16 }, 0), (browser, 1));
    }

    private UIElement Editor(Session s, PlayerData p, int rows, Action rebuild)
    {
        var it = p.Inventory.FirstOrDefault(i => i.X == _sel.x && i.Y == _sel.y);
        if (it == null)
        {
            return Ui.Card(Ui.Stack(
                Ui.Row(Ui.Icon("@grid", 16, Ui.R("TextMute")).M(0, 0, 10, 0), Ui.Text(Loc.T("Leerer Platz", "Empty slot") + $"  ({_sel.x + 1}, {_sel.y + 1})", 14, Ui.R("TextDim"))),
                Ui.Row(Ui.Accent(Loc.T("Gegenstand wählen…", "Choose item…"), () => Dialog.PickItem(Loc.T("Gegenstand wählen", "Choose an item"), null, r =>
                {
                    Actions.AddItem(p, r.Item, r.Max ? r.Item.MaxStack : 1, rows, _sel);
                    s.Changed(); rebuild();
                }), "")).M(0, 12, 0, 0)));
        }
        var gi = it.Info;
        var head = Ui.Row(new Border { Child = Widgets.ItemIcon(gi, 64), Width = 76, Height = 76, CornerRadius = new CornerRadius(10), Background = Ui.Radial(Ui.Hex("#22324A"), Ui.Hex("#0C121B")), Margin = new Thickness(0, 0, 16, 0) },
            Ui.Stack(Ui.Display(gi?.Name ?? it.Mod?.Title ?? Loc.T("Unbekannter Gegenstand", "Unknown item"), 22),
                     Ui.Row(gi != null ? Ui.Chip(GameDb.CategoryName(gi.Category), Ui.AccentC, GameDb.CategoryGlyph(gi.Category)).M(0, 0, 8, 0)
                                       : Ui.Chip(Loc.T("Mod-Gegenstand", "Mod item"), Ui.NeonC, "@wand").M(0, 0, 8, 0),
                            Ui.Mute(it.Prefab, 11.5).M(0, 0, 0, 0)).M(0, 6, 0, 0),
                     gi?.Desc is { Length: > 0 } d ? Ui.Mute(d, 11.5, true).M(0, 6, 0, 0) : gi == null ? Widgets.ModInfo(it).M(0, 8, 0, 0) : null));
        var fields = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
        void Ch() { s.Changed(); rebuild(); }

        if ((gi?.MaxStack ?? 1) > 1 || it.Stack > 1)
            fields.Children.Add(Ui.SettingRow(Loc.T("Anzahl", "Stack"), Ui.Row(Ui.Num(it.Stack, v => { it.Stack = (int)v; Ch(); }, 1, Math.Max(gi?.MaxStack ?? 1, it.Stack), 0, 110).M(0, 0, 8, 0),
                gi == null ? null : Ui.Btn(Loc.T("Max", "Max"), () => { it.Stack = gi.MaxStack; Ch(); })), gi == null ? null : Loc.T("Maximal ", "Maximum ") + gi.MaxStack, "@stack"));
        if ((gi?.MaxQuality ?? 1) > 1)
            fields.Children.Add(Ui.SettingRow(Loc.T("Qualitätsstufe", "Quality level"), Ui.Pips(it.Quality, gi.MaxQuality, Widgets.QualityColor(it.Quality), v =>
            {
                it.Quality = Math.Max(1, v);
                if (gi.UseDurability == 1) it.Durability = Math.Min(it.Durability, gi.DurabilityAt(it.Quality));
                Ch();
            }), Loc.T("Wie oft an der Werkbank aufgewertet", "How often it was upgraded at a station"), "@star"));
        if (gi?.UseDurability == 1)
        {
            float max = gi.DurabilityAt(it.Quality);
            fields.Children.Add(Ui.SettingRow(Loc.T("Haltbarkeit", "Durability"), Ui.Row(Ui.SliderRow(it.Durability, 0, Math.Max(max, it.Durability), v => { it.Durability = (float)v; s.Changed(); }, 0).W(200).M(0, 0, 8, 0),
                Ui.Btn(Loc.T("Reparieren", "Repair"), () => { it.Durability = max; Ch(); }, "@wrench")), Loc.T("Maximum bei dieser Stufe: ", "Maximum at this level: ") + max.ToString("0"), "@wrench"));
        }
        if ((gi?.Variants ?? 0) > 1)
            fields.Children.Add(Ui.SettingRow(Loc.T("Variante", "Style variant"), Ui.Num(it.Variant, v => { it.Variant = (int)v; Ch(); }, 0, gi.Variants - 1, 0, 90), Loc.T("Z. B. Schildbemalung", "E.g. shield paint"), "@palette"));
        if (gi != null && gi.Category is ItemCat.Weapons or ItemCat.Armor or ItemCat.Tools or ItemCat.Ammo)
        {
            fields.Children.Add(Ui.SettingRow(Loc.T("Ausgerüstet", "Equipped"), Ui.Toggle(null, it.Equipped, v => { it.Equipped = v; Ch(); }), null, "@shield"));
            fields.Children.Add(Ui.SettingRow(Loc.T("Weltstufe", "World level"), Ui.Num(it.WorldLevel, v => { it.WorldLevel = (int)v; Ch(); }, 0, 10, 0, 90), Loc.T("Nur relevant mit dem Weltmodifikator „Weltstufe“.", "Only relevant with the “world level” world modifier."), "@globe"));
            fields.Children.Add(Ui.SettingRow(Loc.T("Hergestellt von", "Crafted by"), Ui.TextField(it.CrafterName, v => { it.CrafterName = v; if (it.CrafterId == 0 && v.Length > 0) it.CrafterId = s.Char.PlayerId; s.Changed(); }, 180), null, "@hammer"));
        }
        // custom data (e.g. dyes, inscriptions from mods/updates)
        var cust = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        foreach (var kv in it.Custom.ToList())
        {
            var key = kv.Key;
            void Set(string v) { int i = it.Custom.FindIndex(x => x.Key == key); if (i >= 0) it.Custom[i] = new(key, v); s.Changed(); }
            var k = Ui.Text(key, 11.5); k.FontFamily = Ui.Mono; k.TextTrimming = TextTrimming.CharacterEllipsis;
            var view = Ui.Ghost("", () => Ui.ViewText(key, it.Custom.FirstOrDefault(x => x.Key == key).Value ?? "", v => { Set(v); Ch(); }), "@eye", Loc.T("Anzeigen / bearbeiten", "View / edit"));
            cust.Children.Add(Ui.Split(k, Ui.Row(Ui.TextField(kv.Value, Set, 140), view,
                Ui.Ghost("", () => { it.Custom.RemoveAll(x => x.Key == key); Ch(); }, "@x", Loc.T("Eintrag löschen", "Delete entry"))), 8));
        }
        if (it.Custom.Count > 0) fields.Children.Add(Ui.Stack(Ui.Mute(Loc.T("EIGENE DATEN", "CUSTOM DATA"), 10.5).M(0, 8, 0, 0), cust));
        var actions = Ui.WrapRow(
            Ui.Btn(Loc.T("Ersetzen…", "Replace…"), () => Dialog.PickItem(Loc.T("Ersetzen durch", "Replace with"), null, r =>
            {
                it.Hash = r.Item.Hash; it.Quality = 1; it.Variant = 0;
                it.Stack = Math.Clamp(r.Max ? r.Item.MaxStack : it.Stack, 1, Math.Max(1, r.Item.MaxStack));
                it.Durability = r.Item.DurabilityAt(1);
                Ch();
            }), "@backup").M(0, 0, 8, 6),
            Ui.Btn(Loc.T("Duplizieren", "Duplicate"), () =>
            {
                var free = Actions.FreeSlot(p, rows);
                if (free == null) { s.Toast(Loc.T("Kein freier Platz", "No free slot"), true); return; }
                var c = it.Clone(); c.X = free.Value.x; c.Y = free.Value.y; c.Equipped = false; p.Inventory.Add(c);
                _sel = free.Value; Ch();
            }, "").M(0, 0, 8, 6),
            Ui.Btn(Loc.T("Entfernen", "Remove"), () => { p.Inventory.Remove(it); Ch(); }, ""));
        return Ui.Card(Ui.Stack(head, fields, actions.M(0, 14, 0, 0)), new Thickness(20), Ui.AccentC);
    }

    public sealed class LoadoutItem
    {
        public string Prefab { get; set; } public int Stack { get; set; } = 1; public int Quality { get; set; } = 1; public float Durability { get; set; }
        public int X { get; set; } public int Y { get; set; } public int Variant { get; set; } public bool Equipped { get; set; } public int WorldLevel { get; set; }
        public Dictionary<string, string> Custom { get; set; }
    }

    /// <summary>8-column slot grid.</summary>
    private sealed class UniformGrid8 : UniformGrid
    {
        public UniformGrid8() { Columns = 8; HorizontalAlignment = HorizontalAlignment.Left; }
    }
}
