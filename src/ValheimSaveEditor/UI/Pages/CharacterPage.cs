using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using VSE.Core;
using Path = System.Windows.Shapes.Path;
using IOPath = System.IO.Path;

namespace VSE.UI.Pages;

public sealed class CharacterPage : PageBase
{
    public override string Glyph => "@user";
    public override string Title => Loc.T("Charakter", "Character");
    public override string Subtitle => Loc.T("Name, Aussehen, Vitalwerte, aktive Mahlzeiten und Wächterkraft.", "Name, appearance, vitals, active meals and guardian power.");

    public override UIElement Build(Session s)
    {
        var c = s.Char; var p = c.Player;
        var root = new StackPanel();

        // ================= identity & look =================
        var preview = new Grid { Width = 150, Height = 170 };
        void DrawPreview()
        {
            preview.Children.Clear();
            var skin = ToColor(p.SkinColor); var hair = ToColor(p.HairColor);
            // a fresh character has empty names: the game treats that like "None"
            string beard = string.IsNullOrEmpty(p.Beard) ? "BeardNone" : p.Beard, style = string.IsNullOrEmpty(p.Hair) ? "HairNone" : p.Hair;
            // stylised viking bust: shoulders, head, hair, beard, helmet rim
            preview.Children.Add(new Ellipse { Width = 140, Height = 70, Fill = Ui.Radial(Ui.Hex("#2B3A52"), Ui.Hex("#141E2C")), VerticalAlignment = VerticalAlignment.Bottom });
            preview.Children.Add(new Ellipse { Width = 70, Height = 84, Fill = Ui.Radial(Lighten(skin, 0.15), skin), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 22, 0, 0) });
            if (style != "HairNone") preview.Children.Add(new Path { Data = Geometry.Parse("M40,40 C40,8 110,8 110,40 L110,52 C100,36 50,36 40,52 Z"), Fill = Ui.B(hair), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 0) });
            if (beard != "BeardNone")
                preview.Children.Add(new Path { Data = Geometry.Parse("M48,78 C52,128 98,128 102,78 C92,92 58,92 48,78 Z"), Fill = Ui.B(hair), HorizontalAlignment = HorizontalAlignment.Left });
            preview.Children.Add(new Ellipse { Width = 7, Height = 5, Fill = Ui.B(Ui.Hex("#1A2230")), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(60, 62, 0, 0) });
            preview.Children.Add(new Ellipse { Width = 7, Height = 5, Fill = Ui.B(Ui.Hex("#1A2230")), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(83, 62, 0, 0) });
        }
        DrawPreview();

        var styles = GameDb.D.Custom ?? new();
        List<(string, string)> Opts(string key, string none)
        {
            var l = new List<(string, string)> { (none, Loc.T("Keine", "None")) };
            if (styles.TryGetValue(key, out var v))
                foreach (var x in v) if (!x[0].EndsWith("None")) l.Add((x[0], Loc.G(x[1], x[2]) + "  ·  " + x[0]));
            return l;
        }
        var beards = Opts("beard", "BeardNone"); var hairs = Opts("hair", "HairNone");
        string curBeard = string.IsNullOrEmpty(p.Beard) ? "BeardNone" : p.Beard, curHair = string.IsNullOrEmpty(p.Hair) ? "HairNone" : p.Hair;
        if (!beards.Any(b => b.Item1 == curBeard)) beards.Add((curBeard, curBeard));
        if (!hairs.Any(b => b.Item1 == curHair)) hairs.Add((curHair, curHair));

        var ident = Ui.Stack(
            Ui.Field(Loc.T("Name", "Name"), Ui.TextField(c.Name, v => { if (v.Trim().Length > 0) { c.Name = v.Trim(); s.Changed(); } }, 240),
                     Loc.T("Der Dateiname bleibt unverändert.", "The file name stays the same.")),
            Ui.Field(Loc.T("Körperform", "Body type"), Ui.Segmented(new[] { (0, Loc.T("Typ 1 (männlich)", "Type 1 (male)")), (1, Loc.T("Typ 2 (weiblich)", "Type 2 (female)")) }, p.Model, v => { p.Model = v; s.Changed(); })),
            Ui.Field(Loc.T("Bart", "Beard"), Ui.Combo(beards, curBeard, v => { p.Beard = v; s.Changed(); DrawPreview(); }, 240)),
            Ui.Field(Loc.T("Frisur", "Hair style"), Ui.Combo(hairs, curHair, v => { p.Hair = v; s.Changed(); DrawPreview(); }, 240)));

        var colors = Ui.Stack(
            ColorEditor(Loc.T("Hautton", "Skin tone"), p.SkinColor, SkinPresets, v => { p.SkinColor = v; s.Changed(); DrawPreview(); }),
            ColorEditor(Loc.T("Haarfarbe", "Hair colour"), p.HairColor, HairPresets, v => { p.HairColor = v; s.Changed(); DrawPreview(); }).M(0, 14, 0, 0));

        var identCard = Ui.Card(Ui.Columns((Ui.Stack(Ui.Display(Loc.T("IDENTITÄT", "IDENTITY"), 15).M(0, 0, 0, 14), ident), 1),
                                           (Ui.Stack(new Border { Child = preview, CornerRadius = new CornerRadius(90), Padding = new Thickness(8), Background = Ui.Radial(Ui.Hex("#1B2940"), Ui.Hex("#0A0F17")), BorderBrush = Ui.B(Ui.AccentC, 90), BorderThickness = new Thickness(1) }, Ui.Mute(Loc.T("Vorschau (vereinfacht)", "Preview (simplified)"), 10.5).HA(HorizontalAlignment.Center).M(0, 6, 0, 0)).M(18, 0, 18, 0), 0),
                                           (Ui.Stack(Ui.Display(Loc.T("FARBEN", "COLOURS"), 15).M(0, 0, 0, 14), colors), 1)), new Thickness(22));
        root.Children.Add(identCard);

        // ================= vitals =================
        root.Children.Add(Ui.Section(Loc.T("Vitalwerte", "Vitals"), Loc.T("Maximalwerte ergeben sich im Spiel aus Grundwert + Mahlzeiten und werden beim Laden neu berechnet.", "Maximum values come from base + meals and are recalculated by the game on load.")));
        root.Children.Add(Widgets.Grid(300,
            Vital("@heart", Loc.T("Leben", "Health"), p.Health, Math.Max(p.MaxHealth, 1), Ui.DangerC, v => { p.Health = (float)v; s.Changed(); }),
            Vital("@bolt", Loc.T("Ausdauer", "Stamina"), p.Stamina, Math.Max(p.MaxStamina, 1), Ui.GoldC, v => { p.Stamina = (float)v; s.Changed(); }),
            Vital("@sparkle", Loc.T("Eitr", "Eitr"), p.Eitr, p.MaxEitr, Ui.PurpleC, v => { p.Eitr = (float)v; s.Changed(); })));

        // ================= food =================
        root.Children.Add(Ui.Section(Loc.T("Aktive Mahlzeiten", "Active meals"), Loc.T("Bis zu drei Gerichte gleichzeitig – mit verbleibender Wirkdauer.", "Up to three dishes at once – with the time they still last."),
            p.Foods.Count < 3 ? Ui.Btn(Loc.T("Mahlzeit hinzufügen", "Add meal"), () => Dialog.PickItem(Loc.T("Mahlzeit wählen", "Choose a meal"), i => i.IsFood && i.Category == ItemCat.Food, r =>
            {
                p.Foods.RemoveAll(f => f.Name == r.Item.Prefab);
                p.Foods.Add(new Food { Name = r.Item.Prefab, Time = r.Item.FoodBurnTime });
                s.Changed(); s.Refresh();
            }), "") : null));
        var foods = new List<UIElement>();
        foreach (var f in p.Foods.ToList())
        {
            var gi = GameDb.ItemByPrefab(f.Name);
            double max = Math.Max(gi?.FoodBurnTime ?? 1800, f.Time);
            var timeLbl = Ui.Mute(Loc.Duration(f.Time), 11.5);
            var slider = Ui.SliderRow(f.Time, 0, max, v => { f.Time = (float)v; timeLbl.Text = Loc.Duration(v); s.Changed(); }, 0, Loc.T(" s", " s"));
            var head = Ui.Split(Ui.Row(Widgets.ItemIcon(gi, 46).M(0, 0, 12, 0), Ui.Stack(Ui.Text(gi?.Name ?? f.Name, 14, null, FontWeights.SemiBold),
                    Ui.Mute(gi == null ? "" : $"❤ {gi.FoodHealth:0}   ⚡ {gi.FoodStamina:0}" + (gi.FoodEitr > 0 ? $"   ✦ {gi.FoodEitr:0}" : ""), 11.5))),
                Ui.Ghost("", () => { p.Foods.Remove(f); s.Changed(); s.Refresh(); }, "", Loc.T("Entfernen", "Remove")));
            foods.Add(Ui.Card(Ui.Stack(head, slider.M(0, 10, 0, 0), Ui.Row(Ui.Mute(Loc.T("Verbleibend: ", "Remaining: "), 11.5), timeLbl),
                Ui.Btn(Loc.T("Frisch gegessen", "Freshly eaten"), () => { f.Time = (float)max; s.Changed(); s.Refresh(); }, "@food").M(0, 8, 0, 0).HA(HorizontalAlignment.Left))));
        }
        if (foods.Count == 0) foods.Add(Ui.Card(Ui.Dim(Loc.T("Gerade ist keine Mahlzeit aktiv.", "No meal is active right now."), 12.5)));
        root.Children.Add(Widgets.Grid(300, foods.ToArray()));

        // ================= guardian power =================
        root.Children.Add(Ui.Section(Loc.T("Wächterkraft", "Guardian power"), Loc.T("Die Kraft, die du am Opferstein gewählt hast.", "The power you chose at the sacrificial stones.")));
        var order = new[] { "GP_Eikthyr", "GP_TheElder", "GP_Bonemass", "GP_Moder", "GP_Yagluth", "GP_Queen", "GP_Fader" }; // as you meet the bosses in the game
        var gps = GameDb.D.Effects.Where(e => e.Id.StartsWith("GP_")).OrderBy(e => (Array.IndexOf(order, e.Id) + 100) % 100).ToList(); // unknown ones last
        var gpPanel = new WrapPanel();
        void AddGp(string id, string name, FrameworkElement icon)
        {
            bool on = (p.GuardianPower ?? "") == id;
            var inner = Ui.Stack(icon.HA(HorizontalAlignment.Center), Ui.Text(name, 12, on ? Ui.R("Accent") : Ui.R("TextDim"), on ? FontWeights.SemiBold : FontWeights.Normal).HA(HorizontalAlignment.Center).M(0, 6, 0, 0));
            var b = new Border { Width = 122, Padding = new Thickness(8, 12, 8, 10), Margin = new Thickness(0, 0, 10, 10), CornerRadius = new CornerRadius(8), Child = inner,
                Background = on ? Ui.Radial(Color.FromArgb(70, 242, 162, 58), Color.FromArgb(10, 242, 162, 58)) : Ui.B(Ui.Hex("#0D131D")),
                BorderBrush = on ? Ui.R("Accent") : Ui.B(Ui.Hex("#1E2B3F")), BorderThickness = new Thickness(on ? 1.5 : 1) };
            b.Hand(); Ui.OnClick(b, () => { p.GuardianPower = id; s.Changed(); s.Refresh(); });
            gpPanel.Children.Add(b);
        }
        AddGp("", Loc.T("Keine", "None"), Ui.Icon("@x", 30, Ui.R("TextMute")));
        foreach (var g in gps) AddGp(g.Id, g.Name, Widgets.SpriteIcon(g.Icon, 54, "@crown", Ui.R("Accent")));
        var cdMax = Math.Max(1200, p.GuardianCooldown);
        root.Children.Add(Ui.Card(Ui.Stack(gpPanel,
            Ui.SettingRow(Loc.T("Abklingzeit", "Cooldown"), Ui.Row(Ui.Num(p.GuardianCooldown, v => { p.GuardianCooldown = (float)v; s.Changed(); }, 0, 100000, 0, 110, 10).M(0, 0, 8, 0),
                Ui.Mute(Loc.T("Sekunden", "seconds"), 11.5).M(0, 0, 12, 0), Ui.Btn(Loc.T("Sofort bereit", "Ready now"), () => { p.GuardianCooldown = 0; s.Changed(); s.Refresh(); }, "@bolt")),
                Loc.T("0 = Kraft sofort einsetzbar", "0 = power can be used right away"), "@clock"))));

        // ================= misc =================
        root.Children.Add(Ui.Section(Loc.T("Weiteres", "More"), null));
        int rows = p.InventoryRows;
        var misc = Ui.Stack(
            Ui.SettingRow(Loc.T("Inventar-Reihen", "Inventory rows"), Ui.Pips(rows, 9, Ui.AccentC, v => { p.InventoryRows = Math.Max(1, v); s.Changed(); }),
                Loc.T("Standard 4 – das Spiel unterstützt bis zu 9 Reihen à 8 Plätze. Gegenstände außerhalb werden fallen gelassen.", "Default 4 – the game supports up to 9 rows of 8 slots. Items outside are dropped."), "@backpack"),
            Ui.Divider(4, 4),
            Ui.SettingRow(Loc.T("Valkyren-Intro beim nächsten Start", "Valkyrie intro on next spawn"), Ui.Toggle(null, c.FirstSpawn, v => { c.FirstSpawn = v; s.Changed(); }),
                Loc.T("Der Charakter wird wie neu von der Walküre abgesetzt.", "The character is dropped off by the valkyrie like a new one."), "@feather"),
            Ui.Divider(4, 4),
            Ui.SettingRow(Loc.T("Cheat-Markierung", "Cheat flag"), Ui.Toggle(null, c.UsedCheats, v => { c.UsedCheats = v; s.Changed(); }),
                Loc.T("Vom Spiel gesetzt, wenn Konsolen-Cheats benutzt wurden.", "Set by the game when console cheats were used."), "@warning"),
            Ui.Divider(4, 4),
            Ui.SettingRow(Loc.T("Gelesene Runensteine & Texte", "Read rune stones & texts"), Ui.Row(Ui.Text(p.KnownTexts.Count.ToString(), 14, Ui.R("Accent"), FontWeights.SemiBold).M(0, 0, 12, 0),
                Ui.Btn(Loc.T("Leeren", "Clear"), () => { p.KnownTexts.Clear(); s.Changed(); s.Refresh(); }, "")), Loc.T("Erscheinen im Spiel im Kompendium.", "Shown in the game's compendium."), "@book"),
            Ui.Divider(4, 4),
            Ui.SettingRow(Loc.T("Hugin-Tipps", "Hugin tips"), Ui.Row(Ui.Text(p.Tutorials.Count.ToString(), 14, Ui.R("Accent"), FontWeights.SemiBold).M(0, 0, 12, 0),
                Ui.Btn(Loc.T("Zurücksetzen", "Reset"), () => { p.Tutorials.RemoveAll(t => !t.StartsWith("$")); s.Changed(); s.Refresh(); }, "@backup")),
                Loc.T("Der Rabe erzählt seine Tipps erneut.", "The raven tells his tips again."), "@feather"));
        root.Children.Add(Ui.Card(misc));

        // ================= files =================
        root.Children.Add(Ui.Section(Loc.T("Charakter-Datei", "Character file"), Loc.T("Kopieren, teilen oder einen fremden Charakter übernehmen.", "Copy, share or bring in another character.")));
        root.Children.Add(Widgets.Grid(300,
            OverviewPage.ActionTile("\uE8C8", Loc.T("Duplizieren", "Duplicate"), Loc.T("Legt eine Kopie als neuen Charakter an (gleicher Ordner).", "Creates a copy as a new character (same folder)."), Ui.InfoC, () =>
            {
                var dir = IOPath.GetDirectoryName(c.FilePath)!; var bn = IOPath.GetFileNameWithoutExtension(c.FilePath);
                int n = 2; string target; do { target = IOPath.Combine(dir, $"{bn}{n}.fch"); n++; } while (File.Exists(target));
                var copy = Character.Parse(c.Serialize()); copy.Name = c.Name + " " + (n - 1);
                File.WriteAllBytes(target, copy.ToFile());
                s.Toast(Loc.T("Kopie angelegt: ", "Copy created: ") + IOPath.GetFileName(target) + Loc.T(" – oben im Charakter-Menü wählbar (F5)", " – pick it in the character menu (F5)"));
            }),
            OverviewPage.ActionTile("@upload", Loc.T("Exportieren…", "Export…"), Loc.T("Speichert den Charakter (mit Änderungen) als .fch-Datei, z. B. zum Teilen.", "Saves the character (with your edits) as an .fch file, e.g. for sharing."), Ui.AccentC,
                () => Ui.SaveFile(IOPath.GetFileName(c.FilePath), "Valheim character", "*.fch", file => { File.WriteAllBytes(file, c.ToFile()); s.Toast(Loc.T("Exportiert", "Exported")); })),
            OverviewPage.ActionTile("@download", Loc.T("Importieren…", "Import…"), Loc.T("Kopiert eine .fch-Datei in deine lokalen Charaktere.", "Copies an .fch file into your local characters."), Ui.LeafC,
                () => Ui.OpenFile("Valheim character", "*.fch", file =>
                {
                    Character test;
                    try { test = Character.Load(file); } catch (Exception ex) { s.Toast(ex.Message, true); return; }
                    var dir = IOPath.Combine(SavePaths.LocalRoot, "characters_local"); Directory.CreateDirectory(dir);
                    var target = IOPath.Combine(dir, IOPath.GetFileName(file));
                    void Copy()
                    {
                        try
                        {
                            if (File.Exists(target)) Backups.BackupCharacter(target);
                            File.Copy(file, target, true);
                            s.Toast(Loc.T("Importiert: ", "Imported: ") + test.Name + Loc.T(" – mit F5 neu laden", " – reload with F5"));
                        }
                        catch (Exception ex) { s.Toast(ex.Message, true); }
                    }
                    if (File.Exists(target)) Ui.Confirm(Loc.T("Überschreiben?", "Overwrite?"), IOPath.GetFileName(target) + Loc.T(" existiert bereits.", " already exists."), Loc.T("Überschreiben", "Overwrite"), Copy);
                    else Copy();
                }))));

        // ================= expert =================
        root.Children.Add(Ui.Section(Loc.T("Experte", "Expert"), Loc.T("Rohwerte, die das Spiel im Charakter speichert. Nur ändern, wenn du weißt, was sie tun.", "Raw values the game stores in the character. Only change them if you know what they do.")));
        root.Children.Add(Widgets.Grid(420,
            KeyEditor(s, Loc.T("Spieler-Schlüssel", "Player keys"), Loc.T("z. B. „invrows 4“, „DamageTaken 80“", "e.g. “invrows 4”, “DamageTaken 80”"), p.Uniques),
            PairEditor(s, Loc.T("Eigene Daten (Custom Data)", "Custom data"), p.CustomData)));
        return root;
    }

    public static UIElement KeyEditor(Session s, string title, string hint, List<string> list)
    {
        var wrap = new WrapPanel();
        foreach (var k in list.ToList())
        {
            var x = Ui.Ghost("", () => { list.Remove(k); s.Changed(); s.Refresh(); }, "@x", Loc.T("Schlüssel löschen", "Delete key")); x.Padding = new Thickness(3);
            var t = Ui.Text(k, 12); t.FontFamily = Ui.Mono;
            wrap.Children.Add(new Border { Child = Ui.Row(t, x.M(4, 0, 0, 0)), Padding = new Thickness(10, 2, 4, 2), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(12), Background = Ui.B(Ui.Hex("#111A27")), BorderBrush = Ui.B(Ui.Hex("#22324A")), BorderThickness = new Thickness(1) });
        }
        if (list.Count == 0) wrap.Children.Add(Ui.Mute(Loc.T("Leer", "Empty"), 11.5));
        var add = new TextBox { MinWidth = 80 };
        void Add() { var v = (add.Text ?? "").Trim(); if (v.Length > 0 && !list.Contains(v)) { list.Add(v); s.Changed(); s.Refresh(); } }
        Ui.OnEnter(add, Add);
        return Ui.Card(Ui.Stack(Ui.Text(title.ToUpper(Loc.Cur), 11, Ui.R("TextMute"), FontWeights.SemiBold), Ui.Mute(hint, 11).M(0, 2, 0, 10), wrap, Ui.Columns((add.M(0, 0, 8, 0), 1), (Ui.Btn(Loc.T("Hinzufügen", "Add"), Add, "\uE710"), 0)).M(0, 6, 0, 0)));
    }

    public static UIElement PairEditor(Session s, string title, List<KeyValuePair<string, string>> list)
    {
        var rows = new StackPanel();
        foreach (var kv in list.ToList())
        {
            var key = kv.Key;
            void Set(string v) { int i = list.FindIndex(x => x.Key == key); if (i >= 0) list[i] = new(key, v); s.Changed(); }
            var val = Ui.TextField(kv.Value, Set, 150);
            var k = Ui.Text(key, 12); k.FontFamily = Ui.Mono; k.TextTrimming = TextTrimming.CharacterEllipsis;
            var left = Ui.Stack(k, Ui.Mute(CustomDataView.Summary(kv.Value), 10.5));
            var view = Ui.Ghost("", () => Ui.ViewText(key, list.FirstOrDefault(x => x.Key == key).Value ?? "", v => { Set(v); s.Refresh(); }), "@eye", Loc.T("Anzeigen / bearbeiten", "View / edit"));
            rows.Children.Add(Ui.Split(left, Ui.Row(val, view, Ui.Ghost("", () => { list.RemoveAll(x => x.Key == key); s.Changed(); s.Refresh(); }, "@x", Loc.T("Eintrag löschen", "Delete entry"))), 8).M(0, 3, 0, 3));
        }
        if (list.Count == 0) rows.Children.Add(Ui.Mute(Loc.T("Keine Mod-Daten in diesem Charakter – nur Mods (BepInEx-Plugins) schreiben hier etwas hinein. Zum Testen unten einen Eintrag anlegen.",
                                                              "No mod data in this character – only mods (BepInEx plugins) write data here. To try it, add an entry below."), 11.5, true));
        var (nk, nkBox) = Hinted(Loc.T("Schlüssel (Mod-ID)", "Key (e.g. mod id)"));
        var (nv, nvBox) = Hinted(Loc.T("Wert", "Value"));
        void Add()
        {
            var k = (nk.Text ?? "").Trim();
            if (k.Length == 0) { s.Toast(Loc.T("Zuerst einen Schlüssel eingeben (linkes Feld).", "Enter a key first (left field)."), true); nk.Focus(); return; }
            list.RemoveAll(x => x.Key == k); list.Add(new(k, nv.Text ?? "")); s.Changed(); s.Refresh();
            s.Toast(Loc.T("Hinzugefügt: ", "Added: ") + k);
        }
        Ui.OnEnter(nk, Add); Ui.OnEnter(nv, Add);
        var export = Ui.Ghost(Loc.T("Export", "Export"), () => Ui.SaveFile("custom_data.json", "JSON", "*.json", path =>
        {
            try { File.WriteAllText(path, CustomDataView.Export(list, title)); s.Toast(Loc.T("Exportiert: ", "Exported: ") + IOPath.GetFileName(path)); }
            catch (Exception ex) { s.Toast(ex.Message, true); }
        }), "@download", Loc.T("Alle Einträge als JSON speichern (roh + dekodiert)", "Save all entries as JSON (raw + decoded)"));
        if (list.Count == 0) export.IsEnabled = false;
        return Ui.Card(Ui.Stack(Ui.Split(Ui.Text(title.ToUpper(Loc.Cur), 11, Ui.R("TextMute"), FontWeights.SemiBold), export).M(0, 0, 0, 4),
            Ui.Mute(Loc.T("Daten, die Mods im Charakter ablegen. Auge = lesbar anzeigen (JSON, Base64).", "Data mods store in the character. Eye = readable view (JSON, Base64)."), 11, true).M(0, 0, 0, 10), rows,
            Ui.Columns((nkBox.M(0, 0, 6, 0), 1), (nvBox.M(0, 0, 8, 0), 1), (Ui.Btn(Loc.T("Hinzufügen", "Add"), Add, "\uE710"), 0)).M(0, 8, 0, 0)));
    }

    /// <summary>TextBox with a grey placeholder that hides while text is entered.</summary>
    private static (TextBox Box, Grid Host) Hinted(string hint)
    {
        var tb = new TextBox { MinWidth = 60 };
        var h = Ui.Mute(hint, 11.5); h.TextTrimming = TextTrimming.CharacterEllipsis; h.IsHitTestVisible = false; h.Margin = new Thickness(10, 0, 0, 0); h.VerticalAlignment = VerticalAlignment.Center;
        var g = new Grid(); g.Children.Add(tb); g.Children.Add(h);
        tb.TextChanged += (_, _) => Ui.Show(h, string.IsNullOrEmpty(tb.Text));
        return (tb, g);
    }

    private static readonly Color[] SkinPresets = { Ui.Hex("#FFE0CC"), Ui.Hex("#F0C7A8"), Ui.Hex("#D9A27E"), Ui.Hex("#B57C57"), Ui.Hex("#8A5A3C"), Ui.Hex("#5E3B26"), Ui.Hex("#9E9E9E") };
    private static readonly Color[] HairPresets = { Ui.Hex("#F3E3B5"), Ui.Hex("#D9A54B"), Ui.Hex("#A8522A"), Ui.Hex("#6B3E1F"), Ui.Hex("#3A2414"), Ui.Hex("#141010"), Ui.Hex("#B8B8B8"), Ui.Hex("#C23A2A") };

    private static Color ToColor(Vec3 v) => Color.FromRgb(B(v.X), B(v.Y), B(v.Z));
    private static byte B(float f) => (byte)Math.Clamp((int)Math.Round(f * 255), 0, 255);
    private static Color Lighten(Color c, double k) => Color.FromRgb((byte)Math.Min(255, c.R + 255 * k), (byte)Math.Min(255, c.G + 255 * k), (byte)Math.Min(255, c.B + 255 * k));

    private static FrameworkElement ColorEditor(string label, Vec3 v, Color[] presets, Action<Vec3> set)
    {
        var swatch = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(22), BorderBrush = Ui.B(Ui.Hex("#2A3A52")), BorderThickness = new Thickness(2), Background = Ui.B(ToColor(v)) };
        var cur = v;
        var hex = Ui.Mute(ToHex(cur), 11.5); hex.FontFamily = Ui.Mono;
        var sliders = new StackPanel();
        void Upd() { swatch.Background = Ui.B(ToColor(cur)); hex.Text = ToHex(cur); set(cur); }
        Grid Channel(string n, Func<float> get, Action<float> put, Color c)
        {
            var row = Ui.SliderRow(get() * 100, 0, 100, x => { put((float)(x / 100)); Upd(); }, 0, "%");
            return Ui.Columns((Ui.Text(n, 11.5, Ui.B(c), FontWeights.SemiBold).W(16), 0), (row, 1));
        }
        sliders.Children.Add(Channel("R", () => cur.X, x => cur.X = x, Ui.Hex("#FF6B6B")));
        sliders.Children.Add(Channel("G", () => cur.Y, x => cur.Y = x, Ui.Hex("#6BE07A")));
        sliders.Children.Add(Channel("B", () => cur.Z, x => cur.Z = x, Ui.Hex("#6BB5FF")));
        var pre = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        foreach (var pc in presets)
        {
            var dot = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = Ui.B(pc), Margin = new Thickness(0, 0, 6, 0), BorderBrush = Ui.B(Ui.Hex("#2A3A52")), BorderThickness = new Thickness(1) };
            dot.Hand();
            Ui.OnClick(dot, () =>
            {
                cur = new Vec3(pc.R / 255f, pc.G / 255f, pc.B / 255f);
                Upd();
                // refresh slider positions
                var parent = (Panel)sliders; parent.Children.Clear();
                parent.Children.Add(Channel("R", () => cur.X, x => cur.X = x, Ui.Hex("#FF6B6B")));
                parent.Children.Add(Channel("G", () => cur.Y, x => cur.Y = x, Ui.Hex("#6BE07A")));
                parent.Children.Add(Channel("B", () => cur.Z, x => cur.Z = x, Ui.Hex("#6BB5FF")));
            });
            pre.Children.Add(dot);
        }
        return Ui.Stack(Ui.Row(swatch.M(0, 0, 12, 0), Ui.Stack(Ui.Text(label, 13.5, null, FontWeights.SemiBold), hex)), sliders.M(0, 8, 0, 0), pre);
    }

    private static string ToHex(Vec3 v) => $"#{B(v.X):X2}{B(v.Y):X2}{B(v.Z):X2}";

    private static FrameworkElement Vital(string glyph, string label, double v, double max, Color c, Action<double> set)
    {
        var big = Ui.Display(Loc.N(v), 26, Ui.B(c));
        var slider = Ui.SliderRow(Math.Min(v, max), 0, Math.Max(max, 1), x => { big.Text = Loc.N(x); set(x); }, 0);
        var s = Ui.Stack(Ui.Row(Ui.IconTile(glyph, c, 38, 16).M(0, 0, 12, 0), Ui.Stack(Ui.Mute(label.ToUpper(Loc.Cur), 10.5), Ui.Row(big, Ui.Mute("  / " + Loc.N(max), 12).M(0, 8, 0, 0)))),
            slider.M(0, 10, 0, 0),
            Ui.Btn(Loc.T("Auffüllen", "Fill up"), () => { set(max); big.Text = Loc.N(max); ((Slider)((Grid)slider).Children[0]).Value = max; }, glyph).M(0, 6, 0, 0).HA(HorizontalAlignment.Left));
        return Ui.Card(s);
    }
}
