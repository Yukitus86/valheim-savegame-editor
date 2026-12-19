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

    private static int _tab;
    private static string _search = "";
    private static MapTool _tool = MapTool.Pan;
    private static int _radius = 24;
    private static long? _remote;                 // a world without a file on this PC, picked in the side panel
    private static (string Char, long World) _for;
    private static long _viewUid;                 // zoom and position survive a rebuild of the page
    private static (double, double, double)? _viewState;
    private static int _pinRows = 50;

    private static MapLayer _focus; private static bool _goto; // a place of another page ("show on the map")
    /// <summary>Opens the map at this place and marks it.</summary>
    public static void Show(Session s, Vec3 pos, string name)
    {
        _focus = new MapLayer { Id = "focus", Group = "position", Glyph = "@target", Name = Loc.T("Gesuchter Ort", "Selected place"), Color = Ui.PinkC, DefaultOn = true };
        _focus.On = true;
        _focus.Markers.Add(new MapMarker { Pos = pos, Glyph = "@target", Label = name, Color = Ui.PinkC, Big = true, Over = true });
        _goto = true; _remote = null; _search = "";
        s.Go<MapPage>();
    }

    private static bool _shotZoom;
    public static void PrepareShot()
    {
        _tool = MapTool.Pan; _search = ""; _tab = 0; _viewState = null; _shotZoom = true;
        MapLayers.Shot = new() { "portals", MapLayers.LinksId, "ships", "beds", "tamed", "graves", "home", "logout", "death", "bosses", "traders", "crypt", "troll", "pin0", "pin1", "pin2", "pin3", "pin6", "pin9", MapLayers.CheckedId };
    }

    public override UIElement Build(Session s)
    {
        var c = s.Char;
        var root = new StackPanel();
        OwnHeader = false;
        if (c.Worlds.Count == 0) { root.Children.Add(Ui.Card(Ui.Dim(Loc.T("Dieser Charakter hat noch keine Welt betreten.", "This character has not entered any world yet."), 13))); return root; }

        // The map shows the world chosen at the top. Server worlds have no file on this PC, so they are offered in the side panel.
        var key = (s.CharEntry?.Path, s.World?.Uid ?? 0);
        if (key != _for) { _for = key; _remote = null; _pinRows = 50; if (!_goto) _focus = null; }
        var remote = c.Worlds.Where(w => w.Uid != s.World?.Uid && !s.KnownWorldEntries.ContainsKey(w.Uid)).ToList();
        var local = s.World != null ? c.WorldByUid(s.World.Uid) : null;
        var wd = (_remote is long r ? remote.FirstOrDefault(w => w.Uid == r) : null) ?? local ?? (s.World == null ? remote.FirstOrDefault() : null);
        if (wd == null) { root.Children.Add(NotEntered(s, c, remote)); return root; }
        FrameworkElement chooser = null;
        if (remote.Count > 0)
            chooser = Ui.Field(Loc.T("Welten ohne Datei auf diesem PC (Server)", "Worlds without a file on this PC (server)"),
                Ui.Combo((local != null ? new[] { (local.Uid, "↑ " + s.World.DisplayName) } : Array.Empty<(long, string)>()).Concat(remote.Select(w => (w.Uid, UnknownName(w)))), wd.Uid,
                    v => { _remote = v == local?.Uid ? null : v; s.Refresh(); }, 300));

        if (wd.MapRaw == null && wd.Map == null)
        {
            root.Children.Add(Ui.Card(Ui.Stack(chooser, Ui.Dim(Loc.T("Für diese Welt ist noch keine Karte gespeichert.", "No map has been saved for this world yet."), 13))));
            return root;
        }
        var map = wd.Map;
        if (map == null) { root.Children.Add(Ui.Card(Ui.Stack(chooser, Ui.Text(Loc.T("Kartendaten konnten nicht gelesen werden.", "Map data could not be read."), 13, Ui.R("Danger"))))); return root; }

        var ws = s.World?.Uid == wd.Uid ? s.World : null;
        var img = ws != null ? MapRenderer.Load(SavePaths.MinimapCacheDir(ws)) : null;

        var view = new MapView(map, img) { Height = 660, Tool = _tool, BrushRadius = _radius };
        Ui.FillHeight(view, 33, 340); // down to the page margin: card padding and borders
        if (_viewUid != wd.Uid) { _viewUid = wd.Uid; _viewState = null; }
        if (_shotZoom) { _shotZoom = false; var home = wd.Home; view.Loaded += (_, _) => Ui.Post(() => view.CenterOn(new Vec3(home.X + 250, 0, home.Z - 150), 1.05)); }
        else
        {
            if (_goto && _focus != null) { var (ix, iy) = view.WorldToImage(_focus.Markers[0].Pos); _viewState = (2, ix, iy); }
            view.StartView = _viewState;
        }
        _goto = false;
        List<MapLayer> Positions() { var l = MapLayers.ForPositions(wd); if (_focus != null && ws != null) l.Add(_focus); return l; }
        bool ready = false;
        view.Loaded += (_, _) => Ui.Post(() => ready = true);
        view.ViewChanged += () => { if (ready) _viewState = view.ViewState; };
        var pct = Ui.Display("", 22, Ui.R("Accent"));
        void UpdPct() => pct.Text = map.ExploredFraction().ToString("P1", Loc.Cur);
        UpdPct();

        // ---------- markers ----------
        var links = new List<MapLink>();
        var worldLayers = MapLayers.ForWorld(ws, ws != null ? s.Objects : null, links);
        var pinLayers = MapLayers.ForPins(map);
        var me = wd.HaveLogout ? wd.Logout : wd.Home;
        List<(MapLayer L, MapMarker M)> Found() => worldLayers.Concat(pinLayers).SelectMany(l => l.Markers.Select(m => (l, m)))
            .Where(x => Matches(x.m.Label) || x.l.Group != "pin" && Matches(x.l.Name)).OrderBy(x => MapLayers.Dist(x.m.Pos, me)).ToList();

        void BuildMarkers()
        {
            view.Markers.Clear(); view.Links = new();
            if (_search.Length > 0) view.Markers.AddRange(Found().Select(x => x.M).Reverse()); // the search shows hits from every layer
            else
            {
                foreach (var g in new[] { "resource", "dungeon", "place" }) foreach (var l in worldLayers.Where(l => l.Group == g && l.On)) view.Markers.AddRange(l.Markers);
                bool done = pinLayers.FirstOrDefault(l => l.Id == MapLayers.CheckedId)?.On ?? true;
                foreach (var l in pinLayers.Where(l => l.On)) view.Markers.AddRange(l.Markers.Where(m => done || !m.Pin.Checked));
                foreach (var l in worldLayers.Where(l => l.Group == "world" && l.On)) view.Markers.AddRange(l.Markers);
                if (worldLayers.FirstOrDefault(l => l.Id == MapLayers.LinksId)?.On == true) view.Links = links;
            }
            foreach (var l in Positions().Where(l => l.On)) view.Markers.AddRange(l.Markers);
            view.Layout();
        }
        void PinsChanged() { pinLayers = MapLayers.ForPins(map); BuildMarkers(); BuildSide(); }
        BuildMarkers();

        var body = new StackPanel();
        view.Changed += () => { s.Changed(); UpdPct(); };
        view.PinRequested += pos =>
        {
            map.Pins.Add(new Pin { Name = Loc.T("Markierung", "Marker"), Pos = pos, Type = 3, OwnerId = 0 });
            s.Changed(); PinsChanged(); s.Toast(Loc.T("Markierung gesetzt", "Pin added"));
        };
        view.TeleportRequested += pos =>
        {
            float h = Math.Max(view.HeightAt(pos.X, pos.Z), 30f) + 1.5f;
            wd.HaveLogout = true; wd.Logout = new Vec3(pos.X, h, pos.Z);
            s.Changed(); BuildMarkers(); BuildSide(); s.Toast(Loc.T("Du erscheinst beim nächsten Login hier", "You will appear here on next login"));
        };
        view.HomeRequested += pos =>
        {
            float h = Math.Max(view.HeightAt(pos.X, pos.Z), 30f) + 1.5f;
            wd.Home = new Vec3(pos.X, h, pos.Z);
            s.Changed(); BuildMarkers(); BuildSide(); s.Toast(Loc.T("Zuhause gesetzt", "Home set"));
        };
        view.PinClicked += pin => { view.CenterOn(pin.Pos, 2.5); s.Toast(PinLabel(pin)); };

        // ---------- side panel ----------
        void BuildSide()
        {
            Detach(pct);
            body.Children.Clear();
            if (_search.Length > 0) { Results(); return; }
            body.Children.Add(Ui.Segmented(new[] { (0, Loc.T("Ebenen", "Layers")), (1, Loc.T("Bearbeiten", "Edit")), (2, Loc.T("Markierungen", "Pins")) }, _tab, v => { _tab = v; BuildSide(); }).M(0, 0, 0, 14));
            if (_tab == 1) EditTab(); else if (_tab == 2) PinsTab(); else LayersTab();
        }

        void LayersTab()
        {
            Group(Loc.T("DEINE MARKIERUNGEN", "YOUR PINS"), pinLayers, null);
            Group(Loc.T("DEINE POSITIONEN", "YOUR POSITIONS"), Positions(), null);
            if (ws == null) { body.Children.Add(Ui.Mute(Loc.T("Welt nicht auf diesem PC – Portale, Bosse und Dungeons sind unbekannt.", "World not on this PC – portals, bosses and dungeons are unknown."), 11, true)); return; }
            Group(Loc.T("GEBAUT & BESITZ", "BUILT & OWNED"), worldLayers.Where(l => l.Group == "world"), null);
            Group(Loc.T("BOSSE & HÄNDLER", "BOSSES & TRADERS"), worldLayers.Where(l => l.Group == "place"), null);
            Group(Loc.T("DUNGEONS", "DUNGEONS"), worldLayers.Where(l => l.Group == "dungeon"), Loc.T("Ganze Karte, auch unerkundete Gebiete.", "Whole map, including unexplored areas."));
            Group(Loc.T("ROHSTOFFE", "RESOURCES"), worldLayers.Where(l => l.Group == "resource"), Loc.T("Erz steht erst in der Weltdatei, wenn jemand in der Gegend war.", "Ore is only in the world file where somebody has already been."));
        }

        void Group(string title, IEnumerable<MapLayer> layers, string hint)
        {
            var shown = layers.Where(l => (l.Count ?? l.Markers.Count) > 0).ToList();
            if (shown.Count == 0) return;
            var all = new StackPanel(); var wrap = new WrapPanel();
            void Head() // "All off" as long as something is shown, also after switching a single layer
            {
                bool any = shown.Any(l => l.On);
                all.Children.Clear();
                all.Children.Add(Ui.Ghost(any ? Loc.T("Alle aus", "All off") : Loc.T("Alle an", "All on"), () => { foreach (var l in shown) l.On = !any; BuildMarkers(); Head(); Chips(); }));
            }
            void Chips()
            {
                wrap.Children.Clear();
                foreach (var l in shown) wrap.Children.Add(Widgets.LayerChip(l.Glyph, l.Name, l.Count ?? l.Markers.Count, l.Color, () => l.On, v => { l.On = v; BuildMarkers(); Head(); }));
            }
            Head(); Chips();
            body.Children.Add(Ui.Split(Ui.Text(title, 11, Ui.R("TextMute"), FontWeights.SemiBold), all).M(0, 0, 0, 4));
            body.Children.Add(wrap);
            if (hint != null) body.Children.Add(Ui.Mute(hint, 10.5, true).M(0, 0, 0, 2));
            body.Children.Add(new Border { Height = 10 });
        }

        void EditTab()
        {
            foreach (var e in new UIElement[]
            {
                Ui.Row(Ui.Mute(Loc.T("ERKUNDET  ", "EXPLORED  "), 10.5), pct),
                Ui.Bar(map.ExploredFraction(), 1, Ui.R("AccentGrad")).M(0, 4, 0, 14),
                Ui.Field(Loc.T("Pinselgröße", "Brush size"), Ui.SliderRow(_radius, 4, 160, v => { _radius = (int)v; view.BrushRadius = _radius; }, 0, " px")),
                Ui.Row(Ui.Accent(Loc.T("Alles aufdecken", "Reveal all"), () => { Array.Fill(map.Explored, (byte)1); view.RefreshFogAll(); s.Changed(); UpdPct(); }, "@sun").M(0, 0, 8, 0),
                       Ui.Btn(Loc.T("Alles verdecken", "Hide all"), () => { Array.Clear(map.Explored); Array.Clear(map.ExploredOthers); view.RefreshFogAll(); s.Changed(); UpdPct(); }, "@moon")),
                ImportRow(s, c, wd, map, () => { view.RefreshFogAll(); UpdPct(); PinsChanged(); }),
                Ui.Divider(14, 10),
                Ui.Text(Loc.T("POSITIONEN", "POSITIONS"), 11, Ui.R("TextMute"), FontWeights.SemiBold),
                PosRow("@user", Loc.T("Logout", "Logout"), wd.HaveLogout ? wd.Logout : (Vec3?)null, () => view.CenterOn(wd.Logout, 2.5), () => { wd.HaveLogout = false; s.Changed(); BuildMarkers(); BuildSide(); }),
                PosRow("@bed", Loc.T("Zuhause", "Home"), wd.Home, () => view.CenterOn(wd.Home, 2.5), null),
                PosRow("@skull", Loc.T("Grab", "Tombstone"), wd.HaveDeath ? wd.Death : (Vec3?)null, () => view.CenterOn(wd.Death, 2.5), () => { wd.HaveDeath = false; s.Changed(); BuildMarkers(); BuildSide(); }),
                Ui.Mute(Loc.T("Tipp: Werkzeug „Teleport“ wählen und auf die Karte klicken – du erscheinst beim nächsten Einloggen dort.", "Tip: pick the “Teleport” tool and click the map – you will spawn there on your next login."), 11, true).M(0, 6, 0, 0),
            }) if (e != null) body.Children.Add(e);
        }

        void PinsTab()
        {
            if (ws != null)
                body.Children.Add(Ui.Btn(Loc.T("Bosse & Händler eintragen", "Add bosses & traders"), () =>
                {
                    int n = 0;
                    foreach (var sp in MapLayers.Special.Where(x => x.Pin != null))
                    {
                        int h = Hashing.Stable(sp.P);
                        foreach (var l in ws.Locations.Where(l => l.Hash == h))
                        {
                            if (map.Pins.Any(p => Math.Abs(p.Pos.X - l.Pos.X) < 5 && Math.Abs(p.Pos.Z - l.Pos.Z) < 5)) continue;
                            map.Pins.Add(new Pin { Name = sp.Pin, Pos = l.Pos, Type = sp.G == "@crown" ? 9 : 3 }); n++;
                        }
                    }
                    if (n > 0) s.Changed();
                    PinsChanged(); s.Toast("+" + n + Loc.T(" Markierungen", " pins"));
                }, "@pin").M(0, 0, 0, 12).HA(HorizontalAlignment.Left));
            var list = new StackPanel();
            foreach (var pin in map.Pins.Take(_pinRows)) list.Children.Add(PinRow(pin));
            if (map.Pins.Count == 0) list.Children.Add(Ui.Mute(Loc.T("Keine Markierungen.", "No pins."), 12));
            if (map.Pins.Count > _pinRows) list.Children.Add(Ui.Btn(Loc.F("Weitere anzeigen ({0})", "Show more ({0})", map.Pins.Count - _pinRows), () => { _pinRows += 100; BuildSide(); }).M(0, 8, 0, 0).HA(HorizontalAlignment.Left));
            body.Children.Add(Ui.Text(Loc.T("MARKIERUNGEN", "PINS") + $"  ({map.Pins.Count})", 11, Ui.R("TextMute"), FontWeights.SemiBold));
            body.Children.Add(list.M(0, 6, 0, 0));
        }

        UIElement PinRow(Pin pin)
        {
            var name = Ui.TextField(pin.Name, v => { pin.Name = v; s.Changed(); pinLayers = MapLayers.ForPins(map); BuildMarkers(); }, 165);
            name.Tip(PinLabel(pin));
            return Ui.Split(Ui.Row(Ui.Icon(PinGlyph(pin.Type), 14, Ui.R("Accent")).M(0, 0, 8, 0), name),
                Ui.Row(Ui.Ghost("", () => view.CenterOn(pin.Pos, 2.5), "@target", Loc.T("Zentrieren", "Centre")),
                       Ui.Ghost("", () => { map.Pins.Remove(pin); s.Changed(); PinsChanged(); }, "\uE74D", Loc.T("Löschen", "Delete"))), 4).M(0, 2, 0, 2);
        }

        void Results()
        {
            var hits = Found();
            body.Children.Add(Ui.Mute(hits.Count == 0 ? Loc.T("Nichts gefunden.", "Nothing found.") : Loc.F("{0} Treffer, nächste zuerst", "{0} hits, nearest first", Loc.N(hits.Count)), 11).M(0, 0, 0, 6));
            foreach (var (l, m) in hits.Take(40))
            {
                var mm = m;
                var row = new Border
                {
                    Padding = new Thickness(8, 5, 8, 5), CornerRadius = new CornerRadius(6), Background = Ui.B(Ui.Hex("#0B111A")), Margin = new Thickness(0, 0, 0, 4),
                    Child = Ui.Columns((Ui.Icon(m.Glyph, 13, Ui.B(m.Color)).M(0, 0, 9, 0), 0), (Ui.Stack(Ui.Text(string.IsNullOrEmpty(m.Label) ? l.Name : m.Label, 12.5, null, null, true), l.Group == "pin" || l.Group == "world" && !m.Label.StartsWith(l.Name) ? Ui.Mute(l.Group == "pin" ? Loc.T("Markierung", "Marker") : l.Name, 10) : null), 1), (Ui.Mute(Loc.Distance(MapLayers.Dist(m.Pos, me)), 11).M(8, 0, 0, 0), 0)),
                };
                Ui.OnClick(row, () => view.CenterOn(mm.Pos, 2));
                body.Children.Add(row.Hand());
            }
            if (hits.Count > 40) body.Children.Add(Ui.Mute(Loc.F("und {0} weitere", "and {0} more", Loc.N(hits.Count - 40)), 11));
        }

        var search = Ui.TextField(_search, _ => { }, 232);
        search.Tip(Loc.T("z. B. Kupfer, Portalname, Grabkammern", "e.g. copper, a portal name, burial chambers"));
        search.TextChanged += (_, _) => { var t = (search.Text ?? "").Trim(); if (t == _search) return; _search = t; BuildMarkers(); BuildSide(); };
        BuildSide();

        var tools = Ui.Segmented(new[]
        {
            (MapTool.Pan, Loc.T("✋ Bewegen", "✋ Pan")), (MapTool.Reveal, Loc.T("☀ Aufdecken", "☀ Reveal")), (MapTool.Hide, Loc.T("☁ Verdecken", "☁ Hide")),
            (MapTool.Pin, Loc.T("📍 Markierung", "📍 Pin")), (MapTool.Teleport, Loc.T("✦ Teleport", "✦ Teleport")), (MapTool.Home, Loc.T("⌂ Zuhause", "⌂ Home")),
        }, _tool, t =>
        {
            _tool = t; view.Tool = t;
            int tab = t is MapTool.Reveal or MapTool.Hide ? 1 : _tab; // the brush size is there
            if (tab != _tab) { _tab = tab; BuildSide(); }
        });

        // the side panel scrolls on its own, so the map stays in view
        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 600 };
        view.SizeChanged += (_, e) => scroll.MaxHeight = Math.Max(230, e.NewSize.Height - (chooser == null ? 30 : 100));
        var side = Ui.Stack(chooser,
            Ui.Field(Loc.T("Auf der Karte suchen", "Search the map"), Ui.Row(Ui.Icon("@search", 14, Ui.R("Neon")).M(2, 0, 9, 0), search, Ui.Ghost("", () => search.Text = "", "@x", Loc.T("Suche leeren", "Clear search")))),
            scroll);

        var fit = Ui.Btn(Loc.T("Einpassen", "Fit"), () => view.Fit(), "@target"); fit.VerticalAlignment = VerticalAlignment.Top;
        // title and help sit in the toolbar, so the map gets the whole window; they give way when it is narrow
        var title = Ui.Row(Ui.IconTile(Glyph, Ui.AccentC, 34, 15).M(0, 0, 11, 0), Ui.Display(Title.ToUpper(Loc.Cur), 21)).M(2, 0, 18, 0);
        var help = Ui.Mute(Loc.T("Mausrad = Zoom  ·  rechte Maustaste = verschieben", "Mouse wheel = zoom  ·  right mouse button = pan"), 11.5).M(12, 0, 14, 0);
        help.VerticalAlignment = VerticalAlignment.Center;
        title.Tip(help.Text); Ui.Show(title, false); Ui.Show(help, false);
        var mapCard = Ui.Card(Ui.Stack(Ui.Columns((title, 0), (tools, 1), (help, 0), (fit, 0)), img == null ? Ui.Mute(NoMapReason(s, ws), 11, true).M(2, 8, 0, 0) : null, new Border
        {
            Child = view, CornerRadius = new CornerRadius(6), ClipToBounds = true, Margin = new Thickness(0, 12, 0, 0), BorderBrush = Ui.B(Ui.Hex("#22324A")), BorderThickness = new Thickness(1),
        }), new Thickness(14));
        mapCard.SizeChanged += (_, e) => { Ui.Show(title, e.NewSize.Width > 800); Ui.Show(help, e.NewSize.Width > 1120); };
        root.Children.Add(Ui.Columns((mapCard, 1), (new Border { Width = 14 }, 0), (Ui.Card(side, new Thickness(18)).W(350), 0)));
        OwnHeader = true;
        return root;
    }

    /// <summary>Every word of the search must occur; a plural "s" does not matter ("mines" finds "Infested Mine").</summary>
    private static bool Matches(string text) => !string.IsNullOrEmpty(text) && _search.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(w =>
        text.Contains(w, StringComparison.CurrentCultureIgnoreCase) || w.Length > 3 && w.EndsWith('s') && text.Contains(w[..^1], StringComparison.CurrentCultureIgnoreCase));
    private static string UnknownName(WorldData w) => Loc.T("Unbekannte Welt ", "Unknown world ") + w.Uid;
    private static void Detach(FrameworkElement e) { if (e.Parent is Panel p) p.Children.Remove(e); }

    /// <summary>The world chosen at the top is one this character has never been to: offer those it knows.</summary>
    private static UIElement NotEntered(Session s, Character c, List<WorldData> remote)
    {
        var wrap = new WrapPanel();
        foreach (var w in c.Worlds)
            if (s.KnownWorldEntries.TryGetValue(w.Uid, out var e)) wrap.Children.Add(Ui.Accent(s.WorldNameFor(w.Uid) ?? e.Name, () => s.SelectWorldSink?.Invoke(e), "@globe").M(0, 0, 8, 8));
        foreach (var w in remote) wrap.Children.Add(Ui.Btn(UnknownName(w), () => { _remote = w.Uid; s.Refresh(); }, "@globe").M(0, 0, 8, 8));
        return Ui.Card(Ui.Stack(Ui.Text(Loc.F("{0} war noch nie in „{1}“.", "{0} has never been to “{1}”.", c.Name, s.World?.DisplayName), 15, null, FontWeights.SemiBold),
            Ui.Dim(Loc.T("Die erkundete Karte steckt im Charakter. Er kennt diese Welten:", "The explored map is stored in the character. It knows these worlds:"), 13, true).M(0, 4, 0, 14), wrap));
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
        0 => "@flame", 1 => "@home", 2 => "@hammer", 3 => "@dot", 4 => "@skull", 5 => "@bed", 6 => "@teleport", 9 => "@crown", 10 => "@user",
        14 or 15 or 16 => "@star", 17 => "@feather", _ => "@pin",
    };

    public static string PinLabel(Pin p) => p.Name.StartsWith("$hud_pin_hildir") ? MapLayers.HildirName(p.Name[^1] == '1' ? "Hildir_crypt" : p.Name[^1] == '2' ? "Hildir_cave" : "") : p.Name == "$hud_pin_dnboss" ? Loc.T("Aesir-Übergang", "Aesir Passage") : p.Name.StartsWith('$') ? GameDb.Text(p.Name) : p.Name;
}
