using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using VSE.Core;

namespace VSE.UI.Pages;

public sealed class MapPage : PageBase
{
    public override string Glyph => "@map";
    public override string Title => Loc.T("Karte", "Map");
    public override string Subtitle => Loc.T("Erkundete Karte, Markierungen und Positionen pro Welt. Mausrad = Zoom, rechte Maustaste = verschieben.", "Explored map, pins and positions per world. Mouse wheel = zoom, right mouse button = pan.");

    private static long _uid;
    private static MapTool _tool = MapTool.Pan;
    private static int _radius = 24;
    private static bool _showLocations;
    private static bool _showObjects = true;
    private static readonly Dictionary<long, WorldSave> WorldCache = new();
    public static void ForgetWorlds() => WorldCache.Clear();

    // locations worth showing (prefab, glyph, EN, DE, colour, boss pin token)
    private static readonly (string P, string G, string En, string De, string Hex, string Pin)[] Special =
    {
        ("StartTemple", "@rune", "Sacrificial stones", "Opfersteine", "#4FD8FF", null),
        ("Eikthyrnir", "@crown", "Eikthyr", "Eikthyr", "#F2A23A", "$enemy_eikthyr"),
        ("GDKing", "@crown", "The Elder", "Der Uralte", "#F2A23A", "$enemy_gdking"),
        ("Bonemass", "@crown", "Bonemass", "Knochenwanst", "#F2A23A", "$enemy_bonemass"),
        ("Dragonqueen", "@crown", "Moder", "Moder", "#F2A23A", "$enemy_dragon"),
        ("GoblinKing", "@crown", "Yagluth", "Yagluth", "#F2A23A", "$enemy_goblinking"),
        ("Mistlands_DvergrBossEntrance1", "@crown", "The Queen", "Die Königin", "#F2A23A", "$enemy_seekerqueen"),
        ("FaderLocation", "@crown", "Fader", "Fader", "#F2A23A", "$enemy_fader"),
        ("Vendor_BlackForest", "@star", "Haldor (trader)", "Haldor (Händler)", "#57D68D", "Haldor"),
        ("Hildir_camp", "@star", "Hildir (trader)", "Hildir (Händlerin)", "#57D68D", "Hildir"),
        ("BogWitch_Camp", "@star", "Bog Witch (trader)", "Moorhexe (Händlerin)", "#57D68D", "Bog Witch"),
    };

    private static bool _shotZoom;
    public static void PrepareShot() { _showLocations = false; _showObjects = true; _tool = MapTool.Pan; _shotZoom = true; }

    public override UIElement Build(Session s)
    {
        var c = s.Char;
        var root = new StackPanel();
        if (c.Worlds.Count == 0) { root.Children.Add(Ui.Card(Ui.Dim(Loc.T("Dieser Charakter hat noch keine Welt betreten.", "This character has not entered any world yet."), 13))); return root; }
        if (!c.Worlds.Any(w => w.Uid == _uid))
        {
            var pref = s.World != null ? c.WorldByUid(s.World.Uid) : null;
            _uid = (pref ?? c.Worlds.FirstOrDefault(w => w.HaveLogout) ?? c.Worlds[0]).Uid;
        }
        var wd = c.WorldByUid(_uid);
        string NameOf(WorldData w) => s.WorldNameFor(w.Uid) ?? Loc.T("Unbekannte Welt ", "Unknown world ") + w.Uid;

        // world chooser
        var chooser = Ui.Combo(c.Worlds.Select(w => (w.Uid, NameOf(w))), _uid, v => { _uid = v; s.Refresh(); }, 260);

        if (wd.MapRaw == null && wd.Map == null)
        {
            root.Children.Add(Ui.Card(Ui.Stack(Ui.Row(Ui.Mute(Loc.T("WELT", "WORLD"), 10.5).M(0, 0, 10, 0), chooser),
                Ui.Dim(Loc.T("Für diese Welt ist noch keine Karte gespeichert.", "No map has been saved for this world yet."), 13).M(0, 12, 0, 0))));
            return root;
        }
        var map = wd.Map;
        if (map == null) { root.Children.Add(Ui.Card(Ui.Text(Loc.T("Kartendaten konnten nicht gelesen werden.", "Map data could not be read."), 13, Ui.R("Danger")))); return root; }

        // world save (for boss/trader positions and the matching minimap cache)
        WorldSave ws = null;
        if (s.World?.Uid == _uid) ws = s.World;
        else if (!WorldCache.TryGetValue(_uid, out ws) && s.KnownWorldEntries.TryGetValue(_uid, out var we))
        {
            try { ws = SavePaths.LoadWorld(we); } catch { }
            WorldCache[_uid] = ws;
        }
        var img = ws != null ? MapRenderer.Load(SavePaths.MinimapCacheDir(ws)) : null;

        var view = new MapView(map, img) { Height = 660, Tool = _tool, BrushRadius = _radius };
        Ui.FillHeight(view, 60, 520); // grows with the window (maximized / large screens)
        if (_shotZoom) { _shotZoom = false; var home = wd.Home; view.Loaded += (_, _) => Ui.Post(() => view.CenterOn(new Vec3(home.X + 250, 0, home.Z - 150), 1.05)); }
        var pct = Ui.Display("", 22, Ui.R("Accent"));
        void UpdPct() => pct.Text = map.ExploredFraction().ToString("P1", Loc.Cur);
        UpdPct();

        void BuildMarkers()
        {
            view.Markers.Clear();
            if (_showLocations && ws != null)
                foreach (var sp in Special)
                {
                    int h = Hashing.Stable(sp.P);
                    foreach (var l in ws.Locations.Where(l => l.Hash == h))
                        view.Markers.Add(new MapMarker { Pos = l.Pos, Glyph = sp.G, Label = Loc.T(sp.De, sp.En), Color = Ui.Hex(sp.Hex) });
                }
            if (_showObjects && ws != null && ws == s.World && s.Objects != null)
                foreach (var z in s.Objects.All)
                {
                    if (ObjectsPage.IsPortal(z)) view.Markers.Add(new MapMarker { Pos = z.Position, Glyph = "@teleport", Label = z.GetString(ZKeys.Tag) is { Length: > 0 } tg ? tg : Loc.T("Portal", "Portal"), Color = Ui.PurpleC });
                    else if (ObjectsPage.IsTombstone(z)) view.Markers.Add(new MapMarker { Pos = z.Position, Glyph = "@skull", Label = Loc.T("Grab: ", "Grave: ") + z.GetString(ZKeys.OwnerName), Color = Ui.DangerC });
                    else if (ObjectsPage.IsBed(z)) view.Markers.Add(new MapMarker { Pos = z.Position, Glyph = "@bed", Label = Loc.T("Bett ", "Bed ") + z.GetString(ZKeys.OwnerName), Color = Ui.LeafC });
                    else if (ObjectsPage.IsTamed(z)) view.Markers.Add(new MapMarker { Pos = z.Position, Glyph = "@horse", Label = z.GetString(ZKeys.TamedName) is { Length: > 0 } tn ? tn : z.Info?.Name, Color = Ui.LeafC });
                    else if (z.Info?.Kind == "ship") view.Markers.Add(new MapMarker { Pos = z.Position, Glyph = "@ship", Label = z.Info?.Name, Color = Ui.InfoC });
                }
            foreach (var pin in map.Pins)
                view.Markers.Add(new MapMarker { Pos = pin.Pos, Glyph = PinGlyph(pin.Type), Label = PinLabel(pin), Color = pin.Checked ? Ui.Hex("#7D8BA3") : Ui.Hex("#FFFFFF"), Pin = pin });
            view.Markers.Add(new MapMarker { Pos = wd.Home, Glyph = "@bed", Label = Loc.T("Zuhause / Bett", "Home / bed"), Color = Ui.LeafC, Big = true });
            if (wd.HaveCustomSpawn) view.Markers.Add(new MapMarker { Pos = wd.Spawn, Glyph = "@bed", Label = Loc.T("Spawnpunkt", "Spawn point"), Color = Ui.LeafC });
            if (wd.HaveLogout) view.Markers.Add(new MapMarker { Pos = wd.Logout, Glyph = "@user", Label = Loc.T("Logout-Position", "Logout position"), Color = Ui.NeonC, Big = true });
            if (wd.HaveDeath) view.Markers.Add(new MapMarker { Pos = wd.Death, Glyph = "@skull", Label = Loc.T("Grab", "Tombstone"), Color = Ui.DangerC });
            view.Layout();
        }
        BuildMarkers();

        var pinList = new StackPanel();
        var pinTitle = Ui.Text("", 11, Ui.R("TextMute"), FontWeights.SemiBold);
        var positions = new StackPanel();
        view.Changed += () => { s.Changed(); UpdPct(); };
        view.PinRequested += pos =>
        {
            map.Pins.Add(new Pin { Name = Loc.T("Markierung", "Marker"), Pos = pos, Type = 3, OwnerId = 0 });
            s.Changed(); BuildMarkers(); BuildPins(); s.Toast(Loc.T("Markierung gesetzt", "Pin added"));
        };
        view.TeleportRequested += pos =>
        {
            float h = Math.Max(view.HeightAt(pos.X, pos.Z), 30f) + 1.5f;
            wd.HaveLogout = true; wd.Logout = new Vec3(pos.X, h, pos.Z);
            s.Changed(); BuildMarkers(); BuildPositions(); s.Toast(Loc.T("Du erscheinst beim nächsten Login hier", "You will appear here on next login"));
        };
        view.HomeRequested += pos =>
        {
            float h = Math.Max(view.HeightAt(pos.X, pos.Z), 30f) + 1.5f;
            wd.Home = new Vec3(pos.X, h, pos.Z);
            s.Changed(); BuildMarkers(); BuildPositions(); s.Toast(Loc.T("Zuhause gesetzt", "Home set"));
        };

        // ---------- side panel ----------
        void BuildPositions()
        {
            positions.Children.Clear();
            positions.Children.Add(PosRow("@user", Loc.T("Logout", "Logout"), wd.HaveLogout ? wd.Logout : (Vec3?)null, () => view.CenterOn(wd.Logout, 2.5), () => { wd.HaveLogout = false; s.Changed(); BuildMarkers(); s.Refresh(); }));
            positions.Children.Add(PosRow("@bed", Loc.T("Zuhause", "Home"), wd.Home, () => view.CenterOn(wd.Home, 2.5), null));
            positions.Children.Add(PosRow("@skull", Loc.T("Grab", "Tombstone"), wd.HaveDeath ? wd.Death : (Vec3?)null, () => view.CenterOn(wd.Death, 2.5), () => { wd.HaveDeath = false; s.Changed(); BuildMarkers(); s.Refresh(); }));
        }
        BuildPositions();
        void BuildPins()
        {
            pinList.Children.Clear();
            pinTitle.Text = Loc.T("MARKIERUNGEN", "PINS") + $"  ({map.Pins.Count})";
            foreach (var pin in map.Pins.ToList())
            {
                var name = Ui.TextField(pin.Name, v => { pin.Name = v; s.Changed(); BuildMarkers(); }, 150);
                name.Tip(PinLabel(pin));
                var row = Ui.Split(Ui.Row(Ui.Icon(PinGlyph(pin.Type), 14, Ui.R("Accent")).M(0, 0, 8, 0), name),
                    Ui.Row(Ui.Ghost("", () => view.CenterOn(pin.Pos, 2.5), "@target", Loc.T("Zentrieren", "Centre")),
                           Ui.Ghost("", () => { map.Pins.Remove(pin); s.Changed(); BuildPins(); BuildMarkers(); }, "", Loc.T("Löschen", "Delete"))), 4);
                pinList.Children.Add(row.M(0, 2, 0, 2));
            }
            if (map.Pins.Count == 0) pinList.Children.Add(Ui.Mute(Loc.T("Keine Markierungen.", "No pins."), 12));
        }
        BuildPins();
        view.PinClicked += pin => { view.CenterOn(pin.Pos, 2.5); s.Toast(PinLabel(pin)); };

        var tools = Ui.Segmented(new[]
        {
            (MapTool.Pan, Loc.T("✋ Bewegen", "✋ Pan")), (MapTool.Reveal, Loc.T("☀ Aufdecken", "☀ Reveal")), (MapTool.Hide, Loc.T("☁ Verdecken", "☁ Hide")),
            (MapTool.Pin, Loc.T("📍 Markierung", "📍 Pin")), (MapTool.Teleport, Loc.T("✦ Teleport", "✦ Teleport")), (MapTool.Home, Loc.T("⌂ Zuhause", "⌂ Home")),
        }, _tool, t => { _tool = t; view.Tool = t; });

        var side = Ui.Stack(
            Ui.Field(Loc.T("Welt", "World"), chooser),
            s.KnownWorldEntries.Keys.Any(u => c.WorldByUid(u) == null) ? Ui.Mute(Loc.T("Nur Welten, die dieser Charakter betreten hat.", "Only worlds this character has entered."), 11, true).M(0, -6, 0, 12) : null,
            Ui.Row(Ui.Mute(Loc.T("ERKUNDET  ", "EXPLORED  "), 10.5), pct),
            Ui.Bar(map.ExploredFraction(), 1, Ui.R("AccentGrad")).M(0, 4, 0, 14),
            Ui.Field(Loc.T("Pinselgröße", "Brush size"), Ui.SliderRow(_radius, 4, 160, v => { _radius = (int)v; view.BrushRadius = _radius; }, 0, " px")),
            Ui.Row(Ui.Accent(Loc.T("Alles aufdecken", "Reveal all"), () => { Array.Fill(map.Explored, (byte)1); view.RefreshFogAll(); s.Changed(); UpdPct(); }, "@sun").M(0, 0, 8, 0),
                   Ui.Btn(Loc.T("Alles verdecken", "Hide all"), () => { Array.Clear(map.Explored); Array.Clear(map.ExploredOthers); view.RefreshFogAll(); s.Changed(); UpdPct(); }, "@moon")),
            Ui.Toggle(Loc.T("Bosse & Händler zeigen", "Show bosses & traders"), _showLocations, v => { _showLocations = v; BuildMarkers(); }).M(0, 14, 0, 0),
            ws == s.World ? Ui.Toggle(Loc.T("Portale, Betten, Tiere, Schiffe", "Portals, beds, animals, ships"), _showObjects, v => { _showObjects = v; BuildMarkers(); }).M(0, 8, 0, 0) : null,
            ImportRow(s, c, wd, map, () => { view.RefreshFogAll(); UpdPct(); BuildPins(); BuildMarkers(); }),
            ws != null ? Ui.Btn(Loc.T("Als Markierungen eintragen", "Add them as pins"), () =>
            {
                int n = 0;
                foreach (var sp in Special.Where(x => x.Pin != null))
                {
                    int h = Hashing.Stable(sp.P);
                    foreach (var l in ws.Locations.Where(l => l.Hash == h))
                    {
                        if (map.Pins.Any(p => Math.Abs(p.Pos.X - l.Pos.X) < 5 && Math.Abs(p.Pos.Z - l.Pos.Z) < 5)) continue;
                        map.Pins.Add(new Pin { Name = sp.Pin, Pos = l.Pos, Type = sp.G == "@crown" ? 9 : 3 }); n++;
                    }
                }
                s.Changed(); BuildPins(); BuildMarkers(); s.Toast("+" + n + Loc.T(" Markierungen", " pins"));
            }, "@pin").M(0, 8, 0, 0).HA(HorizontalAlignment.Left) : Ui.Mute(Loc.T("Welt nicht auf diesem PC – Boss-Positionen unbekannt.", "World not on this PC – boss positions unknown."), 11, true).M(0, 6, 0, 0),
            Ui.Divider(14, 10),
            Ui.Text(Loc.T("POSITIONEN", "POSITIONS"), 11, Ui.R("TextMute"), FontWeights.SemiBold),
            positions,
            Ui.Mute(Loc.T("Tipp: Werkzeug „Teleport“ wählen und auf die Karte klicken – du erscheinst beim nächsten Einloggen dort.", "Tip: pick the “Teleport” tool and click the map – you will spawn there on your next login."), 11, true).M(0, 6, 0, 0),
            Ui.Divider(12, 10),
            pinTitle,
            new ScrollViewer { Content = pinList, MaxHeight = 220, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }.M(0, 6, 0, 0));

        var mapCard = Ui.Card(Ui.Stack(Ui.Split(tools, Ui.Btn(Loc.T("Einpassen", "Fit"), () => view.Fit(), "@target")), new Border
        {
            Child = view, CornerRadius = new CornerRadius(6), ClipToBounds = true, Margin = new Thickness(0, 12, 0, 0), BorderBrush = Ui.B(Ui.Hex("#22324A")), BorderThickness = new Thickness(1),
        }, img == null ? Ui.Mute(NoMapReason(s, ws), 11, true).M(2, 8, 0, 0) : null), new Thickness(14));
        root.Children.Add(Ui.Columns((mapCard, 1), (new Border { Width = 14 }, 0), (Ui.Card(side, new Thickness(18)).W(350), 0)));
        return root;
    }

    private static string NoMapReason(Session s, WorldSave ws)
    {
        if (ws != null) return Loc.T("Kein Minimap-Cache dieser Welt auf diesem PC gefunden – es wird nur der Nebel angezeigt. Einmal in Valheim betreten erzeugt ihn.", "No minimap cache for this world on this PC – only the fog is shown. Entering the world once in Valheim creates it.");
        var txt = Loc.T("Die Weltdatei wurde auf diesem PC nicht gefunden (z. B. Server-Welt) – es wird nur der Nebel angezeigt.", "The world file was not found on this PC (e.g. a server world) – only the fog is shown.");
        if (s.UnreadableWorlds.Count > 0) txt += " " + Loc.T("Nicht lesbar: ", "Could not be read: ") + string.Join(", ", s.UnreadableWorlds.Select(u => $"{u.Name} ({u.Error})"));
        return txt;
    }

    /// <summary>Merge the explored area and pins of another character that visited the same world (like the cartography table).</summary>
    private static FrameworkElement ImportRow(Session s, Character c, WorldData wd, MapData map, Action done)
    {
        var others = s.AllCharacters.Where(e => e.Path != s.CharEntry?.Path).ToList();
        if (others.Count == 0) return null;
        return Ui.Btn(Loc.T("Karte eines anderen Charakters…", "Merge map from another character…"), () =>
        {
            var found = new List<(SaveEntry e, MapData m)>();
            foreach (var e in others)
            {
                try { var oc = Character.Load(e.Path); var ow = oc.WorldByUid(wd.Uid); if (ow?.Map != null) found.Add((e, ow.Map)); } catch { }
            }
            if (found.Count == 0) { s.Toast(Loc.T("Kein anderer Charakter war in dieser Welt.", "No other character visited this world."), true); return; }
            var names = found.Select(f => f.e.Name + (f.e.Cloud ? " (Cloud)" : "")).ToArray();
            Ui.Choose(Loc.T("Karte übernehmen", "Merge map"), Loc.T("Erkundete Bereiche und Markierungen dieses Charakters werden zu deiner Karte hinzugefügt:", "The explored area and pins of this character are added to your map:"), names.Concat(new[] { Loc.T("Abbrechen", "Cancel") }).ToArray(), pick =>
            {
            if (pick < 0 || pick >= found.Count) return;
            var src = found[pick].m;
            if (src.TexSize != map.TexSize) { s.Toast(Loc.T("Kartengröße passt nicht.", "Map size does not match."), true); return; }
            for (int i = 0; i < map.Explored.Length; i++) if (src.Explored[i] != 0) map.Explored[i] = 1;
            int pins = 0;
            foreach (var p in src.Pins)
                if (!map.Pins.Any(q => Math.Abs(q.Pos.X - p.Pos.X) < 3 && Math.Abs(q.Pos.Z - p.Pos.Z) < 3)) { map.Pins.Add(new Pin { Name = p.Name, Pos = p.Pos, Type = p.Type, Checked = p.Checked }); pins++; }
            s.Changed(); done(); s.Toast(Loc.T("Karte übernommen, +", "Map merged, +") + pins + Loc.T(" Markierungen", " pins"));
            });
        }, "@layers").M(0, 8, 0, 0).HA(HorizontalAlignment.Left);
    }

    private static FrameworkElement PosRow(string glyph, string label, Vec3? pos, Action center, Action clear)
    {
        var right = Ui.Row();
        if (pos != null) right.Children.Add(Ui.Ghost("", center, "@target", Loc.T("Zentrieren", "Centre")));
        if (pos != null && clear != null) right.Children.Add(Ui.Ghost("", clear, "", Loc.T("Entfernen", "Clear")));
        var txt = pos is Vec3 v ? $"X {v.X:0}  ·  Z {v.Z:0}" : Loc.T("–", "–");
        return Ui.Split(Ui.Row(Ui.Icon(glyph, 14, Ui.R("TextDim")).M(0, 0, 8, 0), Ui.Stack(Ui.Text(label, 12.5), Ui.Mute(txt, 11))), right).M(0, 4, 0, 2);
    }

    public static string PinGlyph(int t) => t switch
    {
        0 => "@flame", 1 => "@home", 2 => "@hammer", 3 => "@pin", 4 => "@skull", 5 => "@bed", 6 => "@mountain", 9 => "@crown", 10 => "@user",
        14 or 15 or 16 => "@star", 17 => "@feather", _ => "@pin",
    };

    private static string PinLabel(Pin p) => p.Name.StartsWith('$') ? GameDb.Text(p.Name) : p.Name;
}
