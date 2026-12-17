using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VSE.Core;

namespace VSE.UI.Pages;

public sealed class WorldPage : PageBase
{
    public override string Glyph => "@globe";
    public override string Title => Loc.T("Welt", "World");
    public override string Subtitle => Loc.T("Tag & Uhrzeit, besiegte Bosse, Weltmodifikatoren und Überfälle der gewählten Welt.", "Day & time, defeated bosses, world modifiers and raids of the selected world.");
    public override int Needs => 1;

    private static readonly (string Key, string Enemy, string Trophy, string Sprite)[] Bosses =
    {
        ("defeated_eikthyr", "$enemy_eikthyr", "TrophyEikthyr", null),
        ("defeated_gdking", "$enemy_gdking", "TrophyTheElder", null),
        ("defeated_bonemass", "$enemy_bonemass", "TrophyBonemass", null),
        ("defeated_dragon", "$enemy_dragon", "TrophyDragonQueen", null),
        ("defeated_goblinking", "$enemy_goblinking", "TrophyGoblinKing", null),
        ("defeated_queen", "$enemy_seekerqueen", "TrophySeekerQueen", null),
        ("defeated_fader", "$enemy_fader", "TrophyFader", null),
        ("defeated_frozenking", "$enemy_frozenking", null, "frozenkingdrop"),
    };

    private static readonly (string Key, string De, string En)[] Milestones =
    {
        ("killedtroll", "Troll besiegt", "Troll slain"), ("killed_surtling", "Surtling besiegt", "Surtling slain"), ("killedbat", "Fledermaus besiegt", "Bat slain"),
        ("ashlandsocean", "Aschenland-Ozean erreicht", "Ashlands ocean reached"), ("stonecircle", "Steinkreis entdeckt", "Stone circle found"),
    };

    private static readonly (string Key, string De, string En, double Min, double Max)[] Rates =
    {
        ("playerdamage", "Spielerschaden", "Player damage", 10, 500), ("enemydamage", "Gegnerschaden", "Enemy damage", 10, 500),
        ("enemyspeedsize", "Gegnertempo & -größe", "Enemy speed & size", 50, 200), ("enemyleveluprate", "Gegner-Sternchance", "Enemy star chance", 0, 500),
        ("resourcerate", "Ressourcen", "Resources", 25, 1000), ("eventrate", "Überfall-Abstand", "Raid interval", 0, 1000),
        ("staminarate", "Ausdauerverbrauch", "Stamina use", 10, 300), ("movestaminarate", "Bewegungs-Ausdauer", "Movement stamina", 10, 300),
        ("staminaregenrate", "Ausdauer-Regeneration", "Stamina regen", 10, 500), ("eitrrate", "Eitr-Verbrauch", "Eitr use", 10, 300),
        ("skillgainrate", "Fertigkeitsgewinn", "Skill gain", 10, 1000), ("skillreductionrate", "Fertigkeitsverlust (Tod)", "Skill loss (death)", 0, 300),
        ("carryweightrate", "Traglast", "Carry weight", 50, 500), ("foodrate", "Nahrungsdauer", "Food duration", 25, 500),
        ("durabilityrate", "Verschleiß", "Durability loss", 0, 300), ("adrenalinerate", "Adrenalin", "Adrenaline", 0, 500),
    };

    public override UIElement Build(Session s)
    {
        var w = s.World;
        var root = new StackPanel();

        // ---------- header ----------
        var seed = Ui.Text(w.SeedName, 15, Ui.R("Neon"), FontWeights.SemiBold); seed.FontFamily = Ui.Mono;
        var copy = Ui.Ghost("", () => { Ui.CopyText(w.SeedName); s.Toast(Loc.T("Seed kopiert", "Seed copied")); }, "", Loc.T("Kopieren", "Copy"));
        var head = Ui.Split(Ui.Stack(Ui.Mute(Loc.T("WELT", "WORLD"), 11), Ui.Display(w.DisplayName, 34, Ui.R("Accent")).M(0, 2, 0, 4),
                Ui.Row(Ui.Mute("SEED  ", 11), seed, copy, Ui.Mute("     UID " + w.Uid, 11)),
                Ui.WrapRow(Ui.Chip(w.Cloud ? "Steam Cloud" : Loc.T("Lokal", "Local"), w.Cloud ? Ui.InfoC : Ui.LeafC, "@globe").M(0, 0, 8, 6),
                       Ui.Chip(w.Chunked ? Loc.T("Neues Format (1.0)", "New format (1.0)") : Loc.T("Altes Format", "Old format"), Ui.PurpleC, "@layers").M(0, 0, 8, 6),
                       w.Generator != null ? Ui.Chip(Loc.T("Weltgenerator: ", "World generator: ") + w.GeneratorName, Ui.NeonC, "@wand").M(0, 0, 8, 6) : null,
                       Ui.Chip(Loc.T("Gespeichert ", "Saved ") + w.LastWrite.ToString("g", Loc.Cur), Ui.AccentC, "@clock")).M(0, 10, 0, 0)),
            Ui.Stack(Ui.Mute(Loc.T("TAG", "DAY"), 11).HA(HorizontalAlignment.Right), Ui.Display(Loc.N(w.Day + 1), 44, Ui.B(Ui.GoldC)).HA(HorizontalAlignment.Right)));
        root.Children.Add(Ui.Card(head, new Thickness(26, 22, 26, 22), Ui.AccentC));
        if (w.OldDb)
            root.Children.Add(Ui.Card(Ui.Row(Ui.Icon("@info", 16, Ui.R("Info")).M(0, 0, 10, 0), Ui.Dim(Loc.T("Altes Weltformat: Uhrzeit und Modifikatoren sind bearbeitbar, Bosse und Überfälle erst nach einmaligem Laden in Valheim 1.0.", "Old world format: time and modifiers are editable; bosses and raids only after loading the world once in Valheim 1.0."), 12.5, true))).M(0, 10, 0, 0));

        if (w.DbError != null)
            root.Children.Add(Ui.Card(Ui.Row(Ui.Icon("@info", 16, Ui.R("Info")).M(0, 0, 10, 0), Ui.Dim(Loc.T("Die Weltdaten (.db2) konnten nicht gelesen werden und bleiben unverändert: ", "The world data (.db2) could not be read and is left unchanged: ") + w.DbError, 12.5, true))).M(0, 10, 0, 0));

        // ---------- time ----------
        root.Children.Add(Ui.Section(Loc.T("Zeit", "Time"), Loc.T("Ein Valheim-Tag dauert ", "A Valheim day lasts ") + (w.DayLength / 60) + Loc.T(" Minuten Echtzeit.", " real-time minutes.")));
        var clock = Ui.Display(Clock(w.DayFraction), 30, Ui.R("Accent"));
        var sun = Ui.Icon(w.DayFraction is > 0.25 and < 0.75 ? "@sun" : "@moon", 26, Ui.R("Accent"));
        void SetTime(int day, double frac)
        {
            w.NetTime = (day + frac) * w.DayLength + 0.5;
            s.WorldChanged();
            clock.Text = Clock(frac);
        }
        var daySlider = Ui.SliderRow(w.DayFraction * 24, 0, 23.99, v => SetTime(w.Day, v / 24), 1, " h");
        var timeCard = Ui.Stack(
            Ui.Split(Ui.Row(sun.M(0, 0, 14, 0), Ui.Stack(Ui.Mute(Loc.T("UHRZEIT", "TIME OF DAY"), 10.5), clock)),
                Ui.Row(Ui.Mute(Loc.T("Tag  ", "Day  "), 12), Ui.Num(w.Day + 1, v => SetTime((int)v - 1, w.DayFraction), 1, 1_000_000, 0, 110))),
            daySlider.M(0, 12, 0, 0),
            Ui.Row(TimeBtn(Loc.T("Morgen", "Morning"), "@sun", () => { SetTime(w.Day + (w.DayFraction > 0.27 ? 1 : 0), 0.27); s.Refresh(); }),
                   TimeBtn(Loc.T("Mittag", "Noon"), "@sun", () => { SetTime(w.Day, 0.5); s.Refresh(); }),
                   TimeBtn(Loc.T("Abend", "Evening"), "@moon", () => { SetTime(w.Day, 0.72); s.Refresh(); }),
                   TimeBtn(Loc.T("+1 Tag", "+1 day"), "@plus", () => { SetTime(w.Day + 1, w.DayFraction); s.Refresh(); })).M(0, 10, 0, 0));
        root.Children.Add(Ui.Card(timeCard, new Thickness(20)));

        // ---------- bosses ----------
        if (w.DbLoaded)
        {
            root.Children.Add(Ui.Section(Loc.T("Bosse", "Bosses"), Loc.T("Besiegte Bosse schalten Händlerware, Raids und Fortschritt frei. Klick schaltet um.", "Defeated bosses unlock trader stock, raids and progression. Click to toggle."),
                Ui.Row(Ui.Btn(Loc.T("Alle besiegt", "All defeated"), () => { foreach (var b in Bosses) w.SetKey(b.Key, true); s.WorldChanged(); s.Refresh(); }, "@crown").M(0, 0, 8, 0),
                       Ui.Btn(Loc.T("Zurücksetzen", "Reset"), () => { foreach (var b in Bosses) w.SetKey(b.Key, false); s.WorldChanged(); s.Refresh(); }, "@backup"))));
            var bossPanel = new WrapPanel();
            foreach (var b in Bosses)
            {
                bool on = w.HasKey(b.Key);
                var gi = b.Trophy != null ? GameDb.ItemByPrefab(b.Trophy) : null;
                var icon = gi != null ? Widgets.ItemIcon(gi, 66) : Widgets.SpriteIcon(b.Sprite, 66, "@crown", Ui.R("Accent"));
                var label = Ui.Text(GameDb.Text(b.Enemy), 13, on ? Ui.R("Text") : Ui.R("TextMute"), FontWeights.SemiBold, true).HA(HorizontalAlignment.Center); label.TextAlignment = TextAlignment.Center;
                var state = Ui.Text(on ? Loc.T("✓ BESIEGT", "✓ DEFEATED") : Loc.T("OFFEN", "OPEN"), 10.5, on ? Ui.B(Ui.LeafC) : Ui.R("TextMute"), FontWeights.SemiBold).HA(HorizontalAlignment.Center);
                var tile = new Border
                {
                    Width = 140, Padding = new Thickness(10, 14, 10, 12), Margin = new Thickness(0, 0, 12, 12), CornerRadius = new CornerRadius(10),
                    Child = Ui.Stack(icon.HA(HorizontalAlignment.Center), label.M(0, 8, 0, 2), state),
                    Background = on ? Ui.Radial(Color.FromArgb(80, 242, 162, 58), Color.FromArgb(12, 242, 162, 58)) : Ui.B(Ui.Hex("#0C121B")),
                    BorderBrush = on ? Ui.R("Accent") : Ui.B(Ui.Hex("#1C2A3E")), BorderThickness = new Thickness(on ? 1.5 : 1),
                };
                icon.Opacity = on ? 1 : 0.35;
                var key = b.Key;
                tile.Hand(); Ui.OnClick(tile, () => { w.SetKey(key, !w.HasKey(key)); s.WorldChanged(); s.Refresh(); });
                bossPanel.Children.Add(tile);
            }
            root.Children.Add(bossPanel);
            var ms = new WrapPanel();
            foreach (var m in Milestones)
            {
                bool on = w.HasKey(m.Key);
                var cb = Ui.Toggle(Loc.T(m.De, m.En), on, v => { w.SetKey(m.Key, v); s.WorldChanged(); Ui.Post(s.Refresh); });
                ms.Children.Add(cb.M(0, 0, 26, 10));
            }
            root.Children.Add(Ui.Card(Ui.Stack(Ui.Text(Loc.T("WEITERE MEILENSTEINE", "OTHER MILESTONES"), 11, Ui.R("TextMute"), FontWeights.SemiBold).M(0, 0, 0, 10), ms)));
        }

        // ---------- raids ----------
        if (w.DbLoaded)
        {
            root.Children.Add(Ui.Section(Loc.T("Überfälle", "Raids"), Loc.T("Aktuell laufendes Ereignis und Zeit seit dem letzten Überfall.", "The event running right now and time since the last raid.")));
            var ev = string.IsNullOrEmpty(w.EventName) ? null : GameDb.D.Events.FirstOrDefault(e => e.Id == w.EventName);
            var evName = string.IsNullOrEmpty(w.EventName) ? Loc.T("Kein Überfall aktiv", "No raid active") : (ev?.Name ?? GameDb.Pretty(w.EventName));
            var raid = Ui.Split(Ui.Row(Ui.IconTile("@raid", string.IsNullOrEmpty(w.EventName) ? Ui.LeafC : Ui.DangerC, 46, 18).M(0, 0, 14, 0),
                    Ui.Stack(Ui.Text(evName, 15, null, FontWeights.SemiBold), Ui.Mute(Loc.T("Überfall-Zähler: ", "Raid timer: ") + Loc.Duration(w.EventTimer), 11.5))),
                Ui.Row(string.IsNullOrEmpty(w.EventName) ? null : Ui.Accent(Loc.T("Überfall beenden", "Stop raid"), () => { w.EventName = ""; w.EventTime = 0; s.WorldChanged(); s.Refresh(); }, "@x").M(0, 0, 8, 0),
                       Ui.Btn(Loc.T("Zähler zurücksetzen", "Reset timer"), () => { w.EventTimer = 0; s.WorldChanged(); s.Refresh(); }, "@backup")));
            root.Children.Add(Ui.Card(raid, new Thickness(18)));
        }

        // ---------- modifiers ----------
        root.Children.Add(Ui.Section(Loc.T("Weltmodifikatoren", "World modifiers"), Loc.T("Wie im Spielmenü „Welt bearbeiten“ – wird beim nächsten Laden der Welt übernommen.", "Same as the game's “edit world” menu – applied the next time the world loads.")));
        var mods = GameDb.D.Modifiers;
        var presetRow = new WrapPanel();
        string PresetName(int p) => p switch
        {
            0 => GameDb.Text("$menu_modifier_normal"), 3 => GameDb.Text("$menu_modifier_casual"), 4 => GameDb.Text("$menu_modifier_easy"), 5 => GameDb.Text("$menu_modifier_hard"),
            6 => GameDb.Text("$menu_modifier_hardcore"), 7 => GameDb.Text("$menu_modifier_immersive"), 8 => GameDb.Text("$menu_modifier_hammer"), _ => "#" + p,
        };
        foreach (var pr in mods.Presets.OrderBy(p => p.Preset == 0 ? 0 : p.Preset))
        {
            var keys = pr.Keys;
            var b = Ui.Btn(Fix(PresetName(pr.Preset)), () =>
            {
                w.StartingKeys.Clear();
                foreach (var k in keys) w.StartingKeys.Add(k.ToLowerInvariant());
                s.WorldChanged(); s.Refresh(); s.Toast(Loc.T("Voreinstellung übernommen", "Preset applied"));
            }, "@layers");
            var ptip = pr.Preset switch { 3 => "$menu_modifier_casual_tooltip", 4 => "$menu_modifier_easy_tooltip", 5 => "$menu_modifier_hard_tooltip", 6 => "$menu_modifier_hardcore_tooltip", 7 => "$menu_modifier_immersive_tooltip", 8 => "$menu_modifier_hammer_tooltip", _ => "$menu_modifier_normal_tooltip" };
            b.Tip(Fix(GameDb.Text(ptip)) + "\n\n" + (keys.Count == 0 ? Loc.T("Alle Werte Standard", "All defaults") : string.Join("\n", keys)));
            presetRow.Children.Add(b.M(0, 0, 8, 8));
        }
        var modStack = new StackPanel();
        modStack.Children.Add(Ui.Text(Loc.T("VOREINSTELLUNGEN", "PRESETS"), 11, Ui.R("TextMute"), FontWeights.SemiBold).M(0, 0, 0, 8));
        modStack.Children.Add(presetRow);
        modStack.Children.Add(Ui.Divider(8, 12));
        string ModName(int m) => m switch
        {
            1 => GameDb.Text("$menu_combat"), 2 => GameDb.Text("$menu_deathpenalty"), 3 => GameDb.Text("$menu_resources"), 4 => GameDb.Text("$menu_events"), 5 => GameDb.Text("$menu_portals"), _ => Loc.T("Schwierigkeit", "Difficulty"),
        };
        string ModGlyph(int m) => m switch { 1 => "@sword", 2 => "@skull", 3 => "@ore", 4 => "@raid", 5 => "@teleport", _ => "@star" };
        foreach (var sl in mods.Sliders.Where(x => x.Modifier != 0).OrderBy(x => x.Modifier))
        {
            // which option matches the current keys?
            ModSetting current = sl.Settings.Where(st => st.Keys.Count > 0 && st.Keys.All(k => HasStartKey(w, k))).OrderByDescending(st => st.Keys.Count).FirstOrDefault()
                                 ?? sl.Settings.FirstOrDefault(st => st.Keys.Count == 0);
            var opts = sl.Settings.Select(st => (st, Fix(GameDb.Text(st.Name)))).ToList();
            var all = sl.Settings.SelectMany(st => st.Keys).Select(k => k.Split(' ')[0].ToLowerInvariant()).Distinct().ToList();
            var seg = Ui.Segmented(opts, current, st =>
            {
                foreach (var k in all) w.SetMod(k, null);
                foreach (var k in st.Keys) { var parts = k.Split(' ', 2); w.SetMod(parts[0], parts.Length > 1 ? parts[1] : ""); }
                s.WorldChanged(); Ui.Post(s.Refresh);
            });
            modStack.Children.Add(Ui.SettingRow(ModName(sl.Modifier), seg, Fix(GameDb.Text(sl.Name)), ModGlyph(sl.Modifier)));
        }
        modStack.Children.Add(Ui.Divider(8, 8));
        var toggles = new WrapPanel();
        foreach (var t in mods.Toggles.DistinctBy(t => t.Key))
        {
            var label = Fix(GameDb.Text("$menu_" + t.Key));
            if (t.Key == "playerevents") label = Fix(GameDb.Text("$menu_playerbasedevents"));
            if (t.Key == "fire") label = Fix(GameDb.Text("$menu_firehazards"));
            var cb = Ui.Toggle(label, w.ModValue(t.Key) != null, v => { w.SetMod(t.Key, v ? "" : null); s.WorldChanged(); Ui.Post(s.Refresh); }); // also updates the raw key list below
            cb.Tip(Fix(GameDb.Text(t.Tip)));
            toggles.Children.Add(cb.M(0, 0, 28, 12));
        }
        modStack.Children.Add(toggles);
        root.Children.Add(Ui.Card(modStack, new Thickness(20)));

        // ---------- fine tuning ----------
        root.Children.Add(Ui.Section(Loc.T("Feinabstimmung", "Fine tuning"), Loc.T("Einzelwerte in Prozent – 100 % ist Standard. „Std.“ entfernt den Wert wieder.", "Single values in percent – 100 % is default. “Def.” removes the value again.")));
        var rates = new List<UIElement>();
        foreach (var r in Rates)
        {
            var cur = w.ModValue(r.Key);
            double v = cur != null && double.TryParse(cur, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 100;
            var lbl = Ui.Text(cur == null ? Loc.T("Standard", "default") : v.ToString("0") + " %", 12, cur == null ? Ui.R("TextMute") : Ui.R("Accent"), FontWeights.SemiBold);
            var key = r.Key;
            var slider = new Slider { Minimum = r.Min, Maximum = r.Max, Value = Math.Clamp(v, r.Min, r.Max), TickFrequency = 5, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center };
            slider.ValueChanged += (_, e) => { w.SetMod(key, e.NewValue.ToString("0", CultureInfo.InvariantCulture)); lbl.Text = e.NewValue.ToString("0") + " %"; lbl.Foreground = Ui.R("Accent"); s.WorldChanged(); };
            var def = Ui.Ghost(Loc.T("Std.", "Def."), () => { w.SetMod(key, null); s.WorldChanged(); s.Refresh(); });
            rates.Add(Ui.Card(Ui.Stack(Ui.Split(Ui.Text(Loc.T(r.De, r.En), 13, null, null, true), Ui.Row(lbl, def.M(6, 0, 0, 0))), slider.M(0, 6, 0, 0)), new Thickness(14, 10, 14, 10)));
        }
        {
            var cur = w.ModValue("worldlevel");
            int wl = cur != null && int.TryParse(cur, out var x) ? x : 0;
            rates.Add(Ui.Card(Ui.Stack(Ui.Text(Loc.T("Weltstufe (New Game+)", "World level (new game+)"), 13),
                Ui.Pips(wl, 10, Ui.PurpleC, v => { w.SetMod("worldlevel", v == 0 ? null : v.ToString()); s.WorldChanged(); }).M(0, 10, 0, 0)), new Thickness(14, 10, 14, 12)));
        }
        root.Children.Add(Widgets.Grid(300, rates.ToArray()));

        // ---------- raw keys ----------
        root.Children.Add(Ui.Section(Loc.T("Alle Schlüssel", "All keys"), Loc.T("Für Profis: die gespeicherten Rohwerte.", "For experts: the raw stored values.")));
        root.Children.Add(Widgets.Grid(420, KeyList(s, Loc.T("Startschlüssel (Modifikatoren)", "Starting keys (modifiers)"), w.StartingKeys), w.DbLoaded ? KeyList(s, Loc.T("Globale Schlüssel (Fortschritt)", "Global keys (progress)"), w.GlobalKeys) : null));
        return root;
    }

    private static bool HasStartKey(WorldSave w, string key)
    {
        var parts = key.Split(' ', 2);
        var v = w.ModValue(parts[0]);
        if (v == null) return false;
        return parts.Length == 1 || string.Equals(v, parts[1], StringComparison.OrdinalIgnoreCase);
    }

    private static string Fix(string s) => string.IsNullOrEmpty(s) ? s : s.Replace("<color=orange>", "").Replace("</color>", "").Replace("\\n", " ").Trim();

    private static string Clock(double frac)
    {
        var t = TimeSpan.FromHours(frac * 24);
        return $"{(int)t.TotalHours:00}:{t.Minutes:00}";
    }

    private static Button TimeBtn(string label, string glyph, Action a) => (Button)Ui.Btn(label, a, glyph).M(0, 0, 8, 0);

    private static UIElement KeyList(Session s, string title, List<string> list)
    {
        var wrap = new WrapPanel();
        foreach (var k in list.ToList())
        {
            var x = Ui.Ghost("", () => { list.Remove(k); s.WorldChanged(); s.Refresh(); }, "@x", Loc.T("Schlüssel löschen", "Delete key"));
            x.Padding = new Thickness(3);
            var t = Ui.Text(k, 12); t.FontFamily = Ui.Mono;
            wrap.Children.Add(new Border { Child = Ui.Row(t, x.M(4, 0, 0, 0)), Padding = new Thickness(10, 2, 4, 2), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(12),
                Background = Ui.B(Ui.Hex("#111A27")), BorderBrush = Ui.B(Ui.Hex("#22324A")), BorderThickness = new Thickness(1) });
        }
        var add = new TextBox { MinWidth = 80 };
        void Add() { var v = (add.Text ?? "").Trim().ToLowerInvariant(); if (v.Length > 0 && !list.Contains(v)) { list.Add(v); s.WorldChanged(); s.Refresh(); } }
        Ui.OnEnter(add, Add);
        return Ui.Card(Ui.Stack(Ui.Text(title.ToUpper(Loc.Cur), 11, Ui.R("TextMute"), FontWeights.SemiBold).M(0, 0, 0, 10), wrap,
            Ui.Columns((add.M(0, 0, 8, 0), 1), (Ui.Btn(Loc.T("Hinzufügen", "Add"), Add, "@plus"), 0)).M(0, 6, 0, 0)));
    }
}
