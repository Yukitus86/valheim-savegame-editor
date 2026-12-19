using System.Diagnostics;
using Avalonia.Controls.Primitives;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VSE.Core;
using VSE.UI.Pages;

namespace VSE;

/// <summary>Main window of the Linux build. Same pages and behaviour as the Windows editor; the window frame comes from the desktop.</summary>
public sealed class MainWindow : Window, Ui.IHost
{
    private readonly List<PageBase> _pages = new()
    {
        new OverviewPage(), new CharacterPage(), new InventoryPage(), new SkillsPage(), new ProgressPage(), new MapPage(), new StatsPage(),
        new WorldPage(), new ObjectsPage(), new BackupsPage(),
    };
    private PageBase _current;
    private readonly Session _s = new();
    private readonly DispatcherTimer _gameTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private bool _gameRunning, _closingConfirmed, _assetsHintShown;
    private List<SaveEntry> _chars = new(), _worlds = new();
    private Task _assetsTask = Task.CompletedTask;
    private DateTime _loadedAt;

    // chrome parts
    private readonly StackPanel _nav = new() { Margin = new Thickness(0, 12, 0, 12) };
    private readonly Grid _pickers = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 12, 0), ColumnDefinitions = { new ColumnDefinition(1, GridUnitType.Star) { MaxWidth = 245 }, new ColumnDefinition(1, GridUnitType.Star) { MaxWidth = 245 } } };
    private readonly StackPanel _titleActions = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
    private readonly TextBlock _subTitle = new() { FontSize = 9.5, Foreground = Ui.R("Neon"), FontFamily = Ui.Mono };
    private readonly TextBlock _pathText = new() { FontSize = 11.5, Foreground = Ui.R("TextMute"), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 620, Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Cursor = new Cursor(StandardCursorType.Hand) };
    private readonly Avalonia.Controls.Shapes.Ellipse _gameDot = new() { Width = 7, Height = 7, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _gameStatus = new() { FontSize = 11.5, Foreground = Ui.R("TextMute"), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _statusRight = new() { FontSize = 11.5, Foreground = Ui.R("TextMute"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _footer = new();
    private readonly Border _banner = new() { IsVisible = false, Background = Ui.B(Ui.AccentC, 0x33), BorderBrush = Ui.B(Ui.AccentC, 0x66), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(20, 9) };
    private readonly TextBlock _bannerText = new() { FontSize = 12.5, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    private readonly ScrollViewer _scroll = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly ContentControl _pageHost = new() { Margin = new Thickness(32, 24, 32, 40) };
    private readonly StackPanel _toasts = new() { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 24, 20), IsHitTestVisible = false };

    public MainWindow()
    {
        Title = "Valheim – Savegame Editor v" + AppInfo.Version;
        Width = 1440; Height = 920; MinWidth = 1060; MinHeight = 660;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Ui.R("Bg");
        try { Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://ValheimSaveEditor/Assets/app.ico"))); } catch { }
        Ui.Host = this;
        Dialog.Owner = this;
        _current = _pages[0];
        _s.ToastSink = Toast;
        _s.RefreshSink = () => ShowPage(_current, false);
        _s.RestoredSink = path =>
        {
            ScanSaves();
            if (_s.CharEntry?.Path == path) LoadCharacter(_chars.FirstOrDefault(c => c.Path == path) ?? _s.CharEntry, true);
            if (_s.WorldEntry?.Path == path) LoadWorld(_worlds.FirstOrDefault(c => c.Path == path) ?? _s.WorldEntry, true);
            BuildChrome(); ShowPage(_current, false);
        };
        _s.NavigateSink = t => { var p = _pages.FirstOrDefault(x => x.GetType() == t); if (p != null) ShowPage(p, true); };
        _s.SelectWorldSink = async e => { if (await ConfirmDiscard(false)) LoadWorld(e, false); };
        _s.DirtyChanged += () => Dispatcher.UIThread.Post(() => { UpdateStatus(); BuildFooter(); });
        Content = BuildLayout();

        Ui.OnClick(_pathText, () =>
        {
            var p = _s.CharEntry?.Path;
            if (p != null && File.Exists(p)) Ui.OpenPath(Path.GetDirectoryName(p));
        });
        Loc.Changed += () => { Prefs.Current.Language = Loc.Code; Prefs.Current.Save(); BuildChrome(); ShowPage(_current, false); };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.S && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { SaveAll(); e.Handled = true; }
            if (e.Key == Key.F5) { Reload(); e.Handled = true; }
        };
        Closing += OnClosing;
        _gameTimer.Tick += (_, _) => UpdateGameStatus();
        _gameTimer.Start();
        if (Prefs.Current.Maximized) WindowState = WindowState.Maximized;

        ModItems.PreferredGameDir = Prefs.Current.GameDir;
        ModItems.ExtraDirs.AddRange(Prefs.Current.ModDirs ?? new());
        if (DemoDir != null) { ModItems.OnlyExtraDirs = true; ModItems.ExtraDirs.Clear(); ModItems.ExtraDirs.Add(Path.Combine(DemoDir, "mods")); }
        ModItems.Changed += () => Dispatcher.UIThread.Post(() => { if (_s.Char != null) ShowPage(_current, false); });
        GameAssets.Changed += () => Dispatcher.UIThread.Post(() =>
        {
            Ui.ResetImages();
            BuildChrome(); ShowPage(_current, false);
            if (!GameAssets.Ready && !_assetsHintShown)
            {
                _assetsHintShown = true;
                Toast(Loc.T("Valheim-Installation nicht gefunden – Symbole werden ersetzt. Unter „Backups & Einstellungen“ kannst du den Ordner wählen.",
                            "Valheim installation not found – generic icons are used. You can pick the folder under “Backups & settings”."), true);
            }
        });

        Opened += (_, _) =>
        {
            var args = Environment.GetCommandLineArgs();
            GameDb.Init();
            if (!args.Contains("--noassets")) _assetsTask = Task.Run(() => GameAssets.Load(Prefs.Current.GameDir));
            ScanSaves();
            var ch = DemoDir != null ? _chars.FirstOrDefault() : _chars.FirstOrDefault(c => c.Path == Prefs.Current.LastCharacter) ?? _chars.FirstOrDefault();
            if (ch != null) LoadCharacter(ch, true);
            var wd = DemoDir != null ? _worlds.FirstOrDefault() : _worlds.FirstOrDefault(c => c.Path == Prefs.Current.LastWorld) ?? BestWorldFor(_s.Char) ?? _worlds.FirstOrDefault();
            if (wd != null) LoadWorld(wd, true);
            BuildChrome();
            ShowPage(_current, false);
            UpdateGameStatus();
            int si = Array.IndexOf(args, "--shots");
            if (si >= 0 && si + 1 < args.Length) _ = Shots(args[si + 1], si + 2 < args.Length ? args[si + 2] : null);
        };
    }

    // ------------------------------------------------------------------ layout

    private Control BuildLayout()
    {
        var root = new Grid { RowDefinitions = new RowDefinitions("52,*,30"), ColumnDefinitions = new ColumnDefinitions("244,*") };

        // title bar
        var titleBg = new Border { Background = Ui.R("Surface"), BorderBrush = Ui.R("LineSoft"), BorderThickness = new Thickness(0, 0, 0, 1) };
        Grid.SetColumnSpan(titleBg, 2);
        root.Children.Add(titleBg);
        var titleLine = new Border
        {
            Height = 1, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false,
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#00F2A23A"), 0), new GradientStop(Color.Parse("#AAF2A23A"), 0.18), new GradientStop(Color.Parse("#664FD8FF"), 0.55), new GradientStop(Color.Parse("#004FD8FF"), 1) },
            },
        };
        Grid.SetColumnSpan(titleLine, 2);
        root.Children.Add(titleLine);
        var logo = new Image { Width = 30, Height = 30 };
        RenderOptions.SetBitmapInterpolationMode(logo, BitmapInterpolationMode.HighQuality);
        try { logo.Source = new Bitmap(AssetLoader.Open(new Uri("avares://ValheimSaveEditor/Assets/logo.png"))); } catch { }
        var brandTitle = new TextBlock { Text = "VALHEIM", FontSize = 15.5, FontWeight = FontWeight.SemiBold, FontFamily = Ui.Font("DisplayFont") };
        root.Children.Add(Ui.Row(logo, Ui.Stack(brandTitle, _subTitle).M(11, 0, 0, 0)).M(16, 0, 0, 0));

        var titleRight = Ui.Columns((_pickers, 1), (_titleActions, 0));
        Grid.SetColumn(titleRight, 1);
        root.Children.Add(titleRight);

        // sidebar
        var footerCard = new Border
        {
            Margin = new Thickness(12), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 12), BorderThickness = new Thickness(1), BorderBrush = Ui.B(Ui.Hex("#33F2A23A")),
            Background = Ui.Grad(Color.Parse("#2AF2A23A"), Color.Parse("#0A4FD8FF"), 45), Child = _footer,
        };
        var side = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        side.Children.Add(new ScrollViewer { Content = _nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Grid.SetRow(footerCard, 1);
        side.Children.Add(footerCard);
        var sideBorder = new Border { Background = Ui.R("Surface"), BorderBrush = Ui.R("LineSoft"), BorderThickness = new Thickness(0, 0, 1, 0), Child = side };
        Grid.SetRow(sideBorder, 1);
        root.Children.Add(sideBorder);

        // page area: rune grid + aurora + ember glow
        var page = new Grid { ClipToBounds = true, RowDefinitions = new RowDefinitions("Auto,*") };
        var grid = new Border { IsHitTestVisible = false, Background = GridBrush() };
        var glow1 = new Border { IsHitTestVisible = false, Background = new RadialGradientBrush { Center = new RelativePoint(0.78, -0.05, RelativeUnit.Relative), GradientOrigin = new RelativePoint(0.78, -0.05, RelativeUnit.Relative), RadiusX = new RelativeScalar(0.7, RelativeUnit.Relative), RadiusY = new RelativeScalar(0.55, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse("#2635E0B0"), 0), new GradientStop(Color.Parse("#104FD8FF"), 0.45), new GradientStop(Color.Parse("#004FD8FF"), 1) } } };
        var glow2 = new Border { IsHitTestVisible = false, Background = new RadialGradientBrush { Center = new RelativePoint(0.02, 1.02, RelativeUnit.Relative), GradientOrigin = new RelativePoint(0.02, 1.02, RelativeUnit.Relative), RadiusX = new RelativeScalar(0.6, RelativeUnit.Relative), RadiusY = new RelativeScalar(0.7, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse("#22F2A23A"), 0), new GradientStop(Color.Parse("#00F2A23A"), 1) } } };
        foreach (var b in new[] { grid, glow1, glow2 }) { Grid.SetRowSpan(b, 2); page.Children.Add(b); }
        _banner.Child = Ui.Row(Ui.Icon("", 14, Ui.R("Accent")), _bannerText);
        page.Children.Add(_banner);
        _scroll.Content = _pageHost;
        Grid.SetRow(_scroll, 1); page.Children.Add(_scroll);
        Grid.SetRow(_toasts, 1); page.Children.Add(_toasts);
        Grid.SetRow(page, 1); Grid.SetColumn(page, 1);
        root.Children.Add(page);

        // status bar
        var status = new Border { Background = Ui.R("Surface"), BorderBrush = Ui.R("LineSoft"), BorderThickness = new Thickness(0, 1, 0, 0), Child = new Grid { Margin = new Thickness(16, 0), Children = { Ui.Row(_gameDot, _gameStatus, _pathText), _statusRight } } };
        Grid.SetRow(status, 2); Grid.SetColumnSpan(status, 2);
        root.Children.Add(status);
        return root;
    }

    private static IBrush GridBrush()
    {
        var wb = new WriteableBitmap(new PixelSize(48, 48), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var fb = wb.Lock())
        {
            var px = new byte[48 * 48 * 4];
            for (int i = 0; i < 48; i++)
                foreach (var q in new[] { i * 4, (i * 48) * 4 }) { px[q] = 0x22; px[q + 1] = 0x16; px[q + 2] = 0x0C; px[q + 3] = 0xFF; }
            for (int y = 0; y < 48; y++) System.Runtime.InteropServices.Marshal.Copy(px, y * 48 * 4, fb.Address + y * fb.RowBytes, 48 * 4);
        }
        return new ImageBrush(wb) { TileMode = TileMode.Tile, DestinationRect = new RelativeRect(0, 0, 48, 48, RelativeUnit.Absolute), Stretch = Stretch.None };
    }

    // ------------------------------------------------------------------ chrome

    private void BuildChrome()
    {
        BuildNav();
        BuildPickers();
        _titleActions.Children.Clear();
        _titleActions.Children.Add(Ui.Ghost("", Reload, "", Loc.T("Neu laden (F5)", "Reload (F5)")).M(0, 0, 8, 0));
        _titleActions.Children.Add(Ui.LangMenu().M(0, 0, 12, 0));
        _titleActions.Children.Add(Ui.Accent(Loc.T("Speichern", "Save"), SaveAll, "").Tip(Loc.T("Speichern (Strg+S) – legt vorher automatisch ein Backup an", "Save (Ctrl+S) – creates a backup first")));
        _subTitle.Text = Loc.T("SAVEGAME-EDITOR", "SAVEGAME EDITOR") + "  ·  v" + AppInfo.Version;
        BuildFooter();
        UpdateStatus();
        UpdateGameStatus();
    }

    private void BuildNav()
    {
        _nav.Children.Clear();
        _nav.Children.Add(Ui.Mute(Loc.T("CHARAKTER", "CHARACTER"), 10).M(26, 4, 0, 8));
        foreach (var p in _pages)
        {
            if (p is WorldPage) _nav.Children.Add(Ui.Mute(Loc.T("WELT", "WORLD"), 10).M(26, 18, 0, 8));
            if (p is BackupsPage) _nav.Children.Add(Ui.Mute(Loc.T("SYSTEM", "SYSTEM"), 10).M(26, 18, 0, 8));
            var content = Ui.Row(Ui.Icon(p.Glyph, 15).M(0, 0, 14, 0), new TextBlock { Text = p.Title, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center });
            var rb = new RadioButton { Content = content, GroupName = "nav", IsChecked = p == _current, Tag = p };
            rb.Classes.Add("nav");
            rb.IsCheckedChanged += (_, _) => { if (rb.IsChecked == true && rb.Tag != _current) ShowPage((PageBase)rb.Tag, true); };
            _nav.Children.Add(rb);
        }
    }

    private void BuildPickers()
    {
        _pickers.Children.Clear();
        _pickers.Children.Add(Picker("@user", Loc.T("Charakter", "Character"), _chars, _s.CharEntry, async e => { if (await ConfirmDiscard(true)) LoadCharacter(e, false); else BuildPickers(); }));
        _pickers.Children.Add(Picker("@globe", Loc.T("Welt", "World"), _worlds, _s.WorldEntry, async e => { if (await ConfirmDiscard(false)) LoadWorld(e, false); else BuildPickers(); }).M(10, 0, 0, 0));
        Grid.SetColumn(_pickers.Children[1], 1);
    }

    private Control Picker(string glyph, string label, List<SaveEntry> list, SaveEntry cur, Action<SaveEntry> pick)
    {
        var cb = new ComboBox { MinHeight = 34, HorizontalAlignment = HorizontalAlignment.Stretch };
        var parts = new List<(TextBlock Name, Control Chip)>();
        foreach (var e in list)
        {
            var name = Ui.Text(e.Name, 13, null, FontWeight.SemiBold).M(0, 0, 8, 0); var chip = Ui.Chip(e.Cloud ? "CLOUD" : Loc.T("LOKAL", "LOCAL"), e.Cloud ? Ui.InfoC : Ui.LeafC);
            parts.Add((name, chip));
            var row = Ui.Row(name, chip);
            var item = new ComboBoxItem { Content = row, Tag = e };
            ToolTip.SetTip(item, SavePaths.Display(e.Path));
            cb.Items.Add(item);
        }
        cb.SelectedIndex = cur == null ? -1 : list.FindIndex(e => e.Path == cur.Path);
        cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is ComboBoxItem it && it.Tag is SaveEntry e && e.Path != cur?.Path) pick(e); };
        ToolTip.SetTip(cb, label);
        // narrow window: the name matters more than the CLOUD/LOCAL chip (the tooltip still shows the path)
        cb.SizeChanged += (_, _) =>
        {
            bool wide = cb.Bounds.Width >= 200;
            foreach (var (name, chip) in parts) { name.MaxWidth = Math.Max(40, cb.Bounds.Width - (wide ? 122 : 56)); chip.IsVisible = wide; }
        };
        return Ui.Columns((Ui.Icon(glyph, 15, Ui.R("Neon")).M(0, 0, 8, 0), 0), (cb, 1));
    }

    private void BuildFooter()
    {
        _footer.Children.Clear();
        var c = _s.Char;
        if (c?.Player == null) { _footer.Children.Add(Ui.Dim(Loc.T("Kein Charakter geladen", "No character loaded"), 12)); return; }
        var p = c.Player;
        _footer.Children.Add(Ui.Mute(Loc.T("WIKINGER", "VIKING"), 10));
        _footer.Children.Add(Ui.Display(c.Name, 19, Ui.R("Accent")).M(0, 1, 0, 6));
        double skills = p.Skills.Sum(s => s.Level);
        _footer.Children.Add(Ui.Row(Ui.Icon("@heart", 12, Ui.B(Ui.DangerC)).M(0, 0, 5, 0), Ui.Dim(Loc.N(p.Health) + " / " + Loc.N(p.MaxHealth), 11.5).M(0, 0, 12, 0),
                                    Ui.Icon("@star", 12, Ui.B(Ui.GoldC)).M(0, 0, 5, 0), Ui.Dim(Loc.N(skills), 11.5)));
        _footer.Children.Add(Ui.Mute((_s.CharDirty || _s.WorldDirty) ? Loc.T("● Ungespeicherte Änderungen", "● Unsaved changes") : Loc.T("✓ Alles gespeichert", "✓ All saved"), 11).M(0, 6, 0, 0));
    }

    private void UpdateStatus()
    {
        _pathText.Text = _s.CharEntry == null ? "" : SavePaths.Display(_s.CharEntry.Path);
        ToolTip.SetTip(_pathText, Loc.T("Ordner öffnen", "Open folder"));
        bool dirty = _s.CharDirty || _s.WorldDirty;
        _statusRight.Text = (dirty ? Loc.T("● Ungespeicherte Änderungen   ·   ", "● Unsaved changes   ·   ") : "") +
                            (_loadedAt == default ? "" : Loc.T("Geladen ", "Loaded ") + _loadedAt.ToString("HH:mm:ss") + "   ·   ") + "v" + AppInfo.Version;
    }

    private void UpdateGameStatus()
    {
        _gameRunning = SavePaths.GameRunning();
        _gameDot.Fill = _gameRunning ? Ui.R("Accent") : Ui.R("Leaf");
        _gameStatus.Text = _gameRunning
            ? Loc.T("Valheim läuft – erst nach dem Beenden speichern", "Valheim is running – save only after closing it")
            : Loc.T("Valheim ist geschlossen – sicher zum Bearbeiten", "Valheim is closed – safe to edit");
        _banner.IsVisible = _gameRunning;
        _bannerText.Text = Loc.T("Valheim läuft gerade. Das Spiel überschreibt Charakter und Welt beim Speichern/Beenden – schließe es vor dem Speichern.",
                                 "Valheim is running. The game overwrites character and world when it saves or quits – close it before saving.");
    }

    // ------------------------------------------------------------------ pages

    /// <summary>Scroll areas inside a page (side panels, lists).</summary>
    private static List<ScrollViewer> Scrollers(Control root) =>
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(root).OfType<ScrollViewer>().Where(s => s.TemplatedParent is null).ToList();

    private void ShowPage(PageBase p, bool animate)
    {
        // refreshing the same page (e.g. after "Add") keeps the scroll position
        bool same = !animate && ReferenceEquals(_current, p);
        double keep = same ? _scroll.Offset.Y : 0;
        var inner = same ? Scrollers(_pageHost).Select(x => x.Offset).ToList() : null;
        _current = p;
        foreach (var rb in _nav.Children.OfType<RadioButton>()) rb.IsChecked = rb.Tag == p;
        var tag = Ui.Text("VALHEIM://" + p.GetType().Name.Replace("Page", "").ToUpperInvariant(), 10.5, Ui.R("Neon"), FontWeight.SemiBold);
        tag.FontFamily = Ui.Mono;
        var header = Ui.Stack(Ui.Row(Ui.IconTile(p.Glyph, Ui.AccentC, 56, 22).M(0, 0, 18, 0),
                                     Ui.Stack(tag.M(0, 0, 0, 3), Ui.Display(p.Title.ToUpper(Loc.Cur), 30), Ui.Dim(p.Subtitle, 13, true).M(0, 2, 0, 0))));
        header.Margin = new Thickness(0, 0, 0, 6);

        Control body;
        bool missing = (p.Needs == 0 && _s.Char?.Player == null) || (p.Needs == 1 && _s.World == null);
        bool own = false;
        if (missing) body = EmptyState(p.Needs == 1);
        else
        {
            try { body = p.Build(_s); own = p.OwnHeader; }
            catch (Exception ex) { body = Ui.Card(Ui.Stack(Ui.Text(Loc.T("Diese Seite konnte nicht aufgebaut werden.", "This page could not be built."), 14, Ui.R("Danger")), Ui.Mute(ex.ToString(), 11, true))); }
        }
        var root = Ui.Stack(own ? null : header, body);
        _pageHost.Margin = own ? new Thickness(16, 14, 16, 14) : new Thickness(32, 24, 32, 40);
        _pageHost.Content = root;
        // Lay out and scroll before the next picture is drawn: otherwise the top of the page flashes up after every click.
        _scroll.UpdateLayout();
        if (inner != null)
        {
            var now = Scrollers(_pageHost);
            if (now.Count == inner.Count) for (int i = 0; i < now.Count; i++) now[i].Offset = inner[i];
        }
        _scroll.Offset = new Vector(0, keep);
        _scroll.UpdateLayout();
        if (animate) Ui.FadeIn(root, 12);
        BuildFooter();
    }

    private Control EmptyState(bool world)
    {
        var s = Ui.Stack(
            Ui.Icon(world ? "@globe" : "@user", 46, Ui.R("Accent")).M(0, 10, 0, 14),
            Ui.Display(world ? Loc.T("Keine Welt geladen", "No world loaded") : Loc.T("Kein Charakter gefunden", "No character found"), 22).HA(HorizontalAlignment.Center),
            Ui.Dim(Loc.T("Gesucht in: ", "Searched in: ") + SavePaths.Display(SavePaths.LocalRoot) + "  +  Steam Cloud", 12.5, true).HA(HorizontalAlignment.Center).M(0, 6, 0, 18),
            Ui.Row(Ui.Accent(Loc.T("Datei öffnen…", "Open file…"), () => OpenFile(world), "").M(0, 0, 8, 0),
                   Ui.Btn(Loc.T("Neu suchen", "Rescan"), () => { ScanSaves(); BuildChrome(); ShowPage(_current, false); }, "")).HA(HorizontalAlignment.Center));
        return Ui.Card(s, new Thickness(40)).M(0, 24, 0, 0);
    }

    // ------------------------------------------------------------------ file ops

    /// <summary>Screenshot/demo mode: only saves from this folder (characters/*.fch, worlds/&lt;name&gt;/) are listed.</summary>
    private static string DemoDir
    {
        get { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "--demo"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
    }

    private void ScanSaves()
    {
        _chars = SavePaths.Characters();
        _worlds = SavePaths.Worlds();
        if (DemoDir is string demo)
        {
            _chars = Directory.GetFiles(Path.Combine(demo, "characters"), "*.fch").Select(f => new SaveEntry { Path = f, Name = Path.GetFileNameWithoutExtension(f), Modified = File.GetLastWriteTime(f) }).ToList();
            _worlds = Directory.GetDirectories(Path.Combine(demo, "worlds")).Select(d => new SaveEntry { Path = d, Name = Path.GetFileName(d), Modified = Directory.GetLastWriteTime(d) }).ToList();
        }
        _s.AllCharacters = _chars;
        _s.KnownWorlds.Clear(); _s.KnownWorldEntries.Clear(); _s.UnreadableWorlds.Clear();
        foreach (var w in _worlds)
        {
            try
            {
                var ws = SavePaths.LoadWorld(w);
                if (!_s.KnownWorldEntries.TryAdd(ws.Uid, w)) continue; // copies of the same world: the newest one counts
                _s.KnownWorlds[ws.Uid] = ws.DisplayName;
            }
            catch (Exception ex) { _s.UnreadableWorlds.Add((w.Name, SavePaths.Scrub(ex.Message))); }
        }
    }

    private SaveEntry BestWorldFor(Character c)
    {
        if (c == null) return null;
        foreach (var w in c.Worlds.OrderByDescending(w => w.HaveLogout))
            if (_s.KnownWorldEntries.TryGetValue(w.Uid, out var e)) return e;
        return null;
    }

    private void LoadCharacter(SaveEntry e, bool quiet)
    {
        try
        {
            var c = Character.Load(e.Path);
            if (c.Player == null) throw new InvalidDataException(Loc.T("Der Charakter hat noch keine Spielerdaten (nie gespielt).", "The character has no player data yet (never played)."));
            _s.Char = c; _s.CharEntry = e; _s.CharDirty = false;
            _loadedAt = DateTime.Now;
            Prefs.Current.LastCharacter = e.Path; Prefs.Current.Save();
            if (!quiet) { Toast(Loc.T("Charakter geladen: ", "Character loaded: ") + c.Name); BuildChrome(); ShowPage(_current, true); }
        }
        catch (Exception ex) { Toast(Loc.T("Laden fehlgeschlagen: ", "Load failed: ") + ex.Message, true); }
    }

    private void LoadWorld(SaveEntry e, bool quiet)
    {
        try
        {
            var w = SavePaths.LoadWorld(e);
            _s.World = w; _s.WorldEntry = e; _s.WorldDirty = false; _s.ResetObjects();
            Prefs.Current.LastWorld = e.Path; Prefs.Current.Save();
            if (!quiet) { Toast(Loc.T("Welt geladen: ", "World loaded: ") + w.DisplayName); BuildChrome(); ShowPage(_current, true); }
        }
        catch (Exception ex) { Toast(Loc.T("Welt konnte nicht geladen werden: ", "Could not load world: ") + ex.Message, true); }
    }

    private async void OpenFile(bool world)
    {
        var type = world
            ? new FilePickerFileType(Loc.T("Valheim-Welt", "Valheim world")) { Patterns = new[] { "*.fwl2", "*.fwl" } }
            : new FilePickerFileType(Loc.T("Valheim-Charakter", "Valheim character")) { Patterns = new[] { "*.fch" } };
        IStorageFolder start = null;
        try { if (Directory.Exists(SavePaths.LocalRoot)) start = await StorageProvider.TryGetFolderFromPathAsync(SavePaths.LocalRoot); } catch { }
        var res = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = false, FileTypeFilter = new[] { type, FilePickerFileTypes.All }, SuggestedStartLocation = start });
        var file = res.Count > 0 ? res[0].TryGetLocalPath() : null;
        if (file == null) return;
        if (world)
        {
            var path = file.EndsWith(".fwl2", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(file) : file;
            var e = new SaveEntry { Path = path, Name = Path.GetFileNameWithoutExtension(path), Modified = DateTime.Now };
            if (!_worlds.Any(x => x.Path == path)) _worlds.Insert(0, e);
            LoadWorld(e, false);
        }
        else
        {
            var e = new SaveEntry { Path = file, Name = Path.GetFileNameWithoutExtension(file), Modified = DateTime.Now };
            if (!_chars.Any(x => x.Path == e.Path)) _chars.Insert(0, e);
            LoadCharacter(e, false);
        }
    }

    public async void ChooseGameFolder()
    {
        var res = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Loc.T("Valheim-Installationsordner wählen", "Choose the Valheim install folder"), AllowMultiple = false });
        var path = res.Count > 0 ? res[0].TryGetLocalPath() : null;
        if (path == null) return;
        if (GameAssets.FindGameDir(path) == null) { Toast(Loc.T("Dort wurde Valheim nicht gefunden.", "Valheim was not found there."), true); return; }
        Prefs.Current.GameDir = path; Prefs.Current.Save();
        ModItems.PreferredGameDir = path; ModItems.Rescan();
        _assetsHintShown = true;
        _assetsTask = Task.Run(() => GameAssets.Load(Prefs.Current.GameDir));
        Toast(Loc.T("Spielsymbole werden geladen…", "Loading game icons…"));
    }

    public async void ChooseModFolder()
    {
        var res = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Loc.T("Mod-Ordner wählen (BepInEx/plugins oder Mod-Manager-Profil)", "Choose mod folder (BepInEx/plugins or mod manager profile)"), AllowMultiple = false });
        var path = res.Count > 0 ? res[0].TryGetLocalPath() : null;
        if (path == null) return;
        Prefs.Current.ModDirs ??= new();
        if (!Prefs.Current.ModDirs.Contains(path)) { Prefs.Current.ModDirs.Add(path); Prefs.Current.Save(); }
        if (!ModItems.ExtraDirs.Contains(path)) ModItems.ExtraDirs.Add(path);
        ModItems.Rescan();
        Toast(Loc.T("Mod-Ordner wird durchsucht…", "Searching mod folder…"));
        ShowPage(_current, false);
    }

    private async void Reload()
    {
        if (!await ConfirmDiscard(true) || !await ConfirmDiscard(false)) return;
        ScanSaves();
        if (_s.CharEntry != null) LoadCharacter(_chars.FirstOrDefault(c => c.Path == _s.CharEntry.Path) ?? _s.CharEntry, true);
        if (_s.WorldEntry != null) LoadWorld(_worlds.FirstOrDefault(c => c.Path == _s.WorldEntry.Path) ?? _s.WorldEntry, true);
        BuildChrome(); ShowPage(_current, false);
        Toast(Loc.T("Neu geladen", "Reloaded"));
    }

    private async void SaveAll() => await SaveAllAsync();

    private async Task<bool> SaveAllAsync()
    {
        FocusManager?.ClearFocus(); // commit pending text boxes
        await Task.Yield();
        if (!_s.CharDirty && !_s.WorldDirty) { Toast(Loc.T("Keine Änderungen zu speichern", "Nothing to save")); return true; }
        if (_gameRunning && !await Dialog.Ask(Loc.T("Valheim läuft noch", "Valheim is still running"),
                Loc.T("Das Spiel ist geöffnet und überschreibt deine Änderungen beim nächsten Speichern. Trotzdem speichern?",
                      "The game is open and will overwrite your changes the next time it saves. Save anyway?"),
                Loc.T("Trotzdem speichern", "Save anyway"))) return false;
        var done = new List<string>();
        try
        {
            if (_s.CharDirty && _s.Char != null)
            {
                Backups.BackupCharacter(_s.Char.FilePath);
                var bytes = _s.Char.ToFile();
                var tmp = _s.Char.FilePath + ".vse_tmp";
                File.WriteAllBytes(tmp, bytes);
                File.Move(tmp, _s.Char.FilePath, true);
                _s.CharDirty = false;
                done.Add(_s.Char.Name);
            }
            if (_s.WorldDirty && _s.World != null)
            {
                Backups.BackupWorld(_s.World);
                _s.World.Save();
                if (_s.World.Chunked) _s.Objects?.Save();
                _s.WorldDirty = false;
                done.Add(_s.World.DisplayName);
            }
            Toast(Loc.T("Gespeichert ✓  ", "Saved ✓  ") + string.Join(" + ", done) + Loc.T("  (Backup angelegt)", "  (backup created)"));
            UpdateStatus(); BuildFooter();
            if (_current is BackupsPage) ShowPage(_current, false);
            return true;
        }
        catch (Exception ex) { Toast(Loc.T("Speichern fehlgeschlagen: ", "Save failed: ") + ex.Message, true); return false; }
    }

    private async Task<bool> ConfirmDiscard(bool character)
    {
        bool dirty = character ? _s.CharDirty : _s.WorldDirty;
        return !dirty || await Dialog.Ask(Loc.T("Ungespeicherte Änderungen", "Unsaved changes"),
            Loc.T("Deine Änderungen gehen verloren. Fortfahren?", "Your changes will be lost. Continue?"), Loc.T("Verwerfen", "Discard"));
    }

    private async void OnClosing(object sender, WindowClosingEventArgs e)
    {
        Prefs.Current.Maximized = WindowState == WindowState.Maximized;
        Prefs.Current.Save();
        if (_closingConfirmed || !(_s.CharDirty || _s.WorldDirty)) return;
        e.Cancel = true;
        var r = await Dialog.Choice(Loc.T("Ungespeicherte Änderungen", "Unsaved changes"),
            Loc.T("Möchtest du deine Änderungen vor dem Beenden speichern?", "Save your changes before closing?"),
            Loc.T("Speichern", "Save"), Loc.T("Nicht speichern", "Don't save"), Loc.T("Abbrechen", "Cancel"));
        if (r == 2 || r == -1) return;
        if (r == 0 && (!await SaveAllAsync() || _s.CharDirty || _s.WorldDirty)) return;
        _closingConfirmed = true;
        Close();
    }

    // ------------------------------------------------------------------ toasts

    public void Toast(string msg, bool error = false)
    {
        var c = error ? Ui.DangerC : Ui.LeafC;
        var b = new Border
        {
            Background = Ui.B(Ui.Hex("#131B28")), BorderBrush = Ui.B(c, 120), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 16, 10), Margin = new Thickness(0, 8, 0, 0), MaxWidth = 540,
            Child = Ui.Row(Ui.Icon(error ? "" : "", 14, Ui.B(c)).M(0, 0, 10, 0), Ui.Text(msg, 13, null, null, true)),
            BoxShadow = BoxShadows.Parse("0 4 24 0 #80000000"),
        };
        _toasts.Children.Add(b);
        Ui.FadeIn(b, 14);
        DispatcherTimer.RunOnce(() => { b.Opacity = 0; DispatcherTimer.RunOnce(() => _toasts.Children.Remove(b), TimeSpan.FromMilliseconds(350)); }, TimeSpan.FromSeconds(error ? 6 : 3.2));
    }

    // ------------------------------------------------------------------ self test

    /// <summary>Developer self-test: renders pages to PNG and exits (--shots &lt;dir&gt; [page,page]).</summary>
    /// <summary>Screenshots: puts items of the demo mod folder (demo\mods) into the inventory and selects the first.</summary>
    private async Task AddDemoModItems(PlayerData p)
    {
        if (DemoDir == null || !Directory.Exists(Path.Combine(DemoDir, "mods"))) return;
        int rows = Math.Max(p.InventoryRows, 4), slot = 0;
        (int, int)? first = null;
        var list = Path.Combine(DemoDir, "mods", "items.txt"); // optional: prefab names to put into the inventory
        var names = File.Exists(list) ? File.ReadAllLines(list).Select(l => l.Trim()).Where(l => l.Length > 0).ToArray() : new[] { "DemoQuiver_Mod", "DemoLantern_Mod", "Unknown_NoSuchMod" };
        foreach (var name in names)
        {
            while (slot < rows * 8 && p.Inventory.Any(i => i.X == slot % 8 && i.Y == slot / 8)) slot++;
            if (slot >= rows * 8) break;
            p.Inventory.Add(new Item { Hash = Hashing.Stable(name), Stack = 3, X = slot % 8, Y = slot / 8, PickedUp = true });
            first ??= (slot % 8, slot / 8);
            ModItems.Find(Hashing.Stable(name));
        }
        if (first is { } f) foreach (var ip in _pages.OfType<InventoryPage>()) ip.Select(f.Item1, f.Item2);
        for (int i = 0; i < 100 && ModItems.Scanning; i++) await Task.Delay(100);
    }

    /// <summary>Screenshot window size: 1600x1000, or --size WxH.</summary>
    private static (double, double) ShotSize()
    {
        var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "--size");
        if (i >= 0 && i + 1 < a.Length && a[i + 1].Split('x') is [var w, var h] && double.TryParse(w, out var W) && double.TryParse(h, out var H)) return (W, H);
        return (1600, 1000);
    }

    /// <summary>Developer self-test: lists every text that is cut off or sticks out of its parent into &lt;dir&gt;/audit.txt.</summary>
    private static void Audit(string dir, string page, Visual root)
    {
        var found = new SortedSet<string>();
        foreach (var tb in root.GetVisualDescendants().OfType<TextBlock>())
        {
            if (!tb.IsEffectivelyVisible || string.IsNullOrEmpty(tb.Text)) continue;
            var txt = tb.Text[..Math.Min(90, tb.Text.Length)].Replace('\n', ' ');
            if (tb.TextWrapping == Avalonia.Media.TextWrapping.NoWrap)
            {
                using var tl = new Avalonia.Media.TextFormatting.TextLayout(tb.Text, new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch), tb.FontSize, Brushes.White);
                if (tl.Width > tb.Bounds.Width * 1.02 + 1.5) found.Add($"{page}: TEXT {tb.Bounds.Width:0} of {tl.Width:0}: {txt}");
            }
            for (var p = tb.GetVisualParent(); p != null && p is not (ScrollViewer or Avalonia.Controls.Presenters.ScrollContentPresenter) && p != root; p = p.GetVisualParent())
            {
                if (tb.TranslatePoint(new Point(tb.Bounds.Width, tb.Bounds.Height), p) is not { } c || p is Canvas || p.Bounds.Width <= 0) continue;
                if (c.X > p.Bounds.Width + 1.5 || c.Y > p.Bounds.Height + 1.5) { found.Add($"{page}: OUT {p.GetType().Name} by {c.X - p.Bounds.Width:0}/{c.Y - p.Bounds.Height:0}: {txt}"); break; }
            }
        }
        File.AppendAllLines(Path.Combine(dir, "audit.txt"), found);
    }

    private async Task Shots(string dir, string only)
    {
        await _assetsTask;
        WindowState = WindowState.Normal; (Width, Height) = ShotSize();
        if (Environment.GetCommandLineArgs().Contains("--maximized")) WindowState = WindowState.Maximized;
        await Task.Delay(600);
        Directory.CreateDirectory(dir);
        var want = only?.Split(',').Select(int.Parse).ToHashSet();
        var startLang = Loc.Current;
        if (_s.Char?.Player is { } demoP && Environment.GetCommandLineArgs().Contains("--demo")) { CustomDataView.AddDemoSamples(demoP.CustomData); await AddDemoModItems(demoP); }
        void Snap(string file)
        {
            using var rtb = new RenderTargetBitmap(new PixelSize((int)Bounds.Width, (int)Bounds.Height), new Vector(96, 96));
            rtb.Render(this);
            rtb.Save(Path.Combine(dir, file));
        }
        foreach (var lang in new[] { Lang.En, Lang.De, Lang.Ru })
        {
            Loc.Set(lang);
            for (int i = 0; i < _pages.Count; i++)
            {
                if (want != null && !want.Contains(i)) continue;
                if (lang != Lang.En && i > 1 && want == null) break;
                if (_pages[i] is ObjectsPage) ObjectsPage.PrepareShot(_s);
                if (_pages[i] is MapPage) MapPage.PrepareShot();
                ShowPage(_pages[i], false);
                await Task.Delay(1200);
                Audit(dir, $"linux_{Loc.Code}_{_pages[i].GetType().Name}", this);
                foreach (var scroll in new[] { 0.0, 0.5, 1.0 })
                {
                    double max = Math.Max(0, _scroll.Extent.Height - _scroll.Viewport.Height);
                    _scroll.Offset = new Vector(0, max * scroll);
                    await Task.Delay(400);
                    Snap($"linux_{Loc.Code}_{i:00}_{_pages[i].GetType().Name}_{(int)(scroll * 100)}.png");
                    if (max < 10) break;
                }
                // the other tabs of this page
                var tabField = _pages[i].GetType().GetField("_tab", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                if (want != null && tabField?.FieldType == typeof(int))
                {
                    var first = tabField.GetValue(null);
                    for (int t = 0; t < 8; t++)
                    {
                        tabField.SetValue(null, t);
                        try { ShowPage(_pages[i], false); } catch { break; }
                        await Task.Delay(500);
                        Audit(dir, $"linux_{Loc.Code}_{_pages[i].GetType().Name}#{t}", this);
                        Snap($"linux_{Loc.Code}_{i:00}_{_pages[i].GetType().Name}_tab{t}.png");
                    }
                    tabField.SetValue(null, first);
                }
                if (_pages[i] is CharacterPage && _scroll.Offset.Y > 10)
                {
                    double before = _scroll.Offset.Y; _s.Refresh(); await Task.Delay(700);
                    File.WriteAllText(Path.Combine(dir, $"linux_{Loc.Code}_refresh.txt"), $"before={before:0} after={_scroll.Offset.Y:0}");
                }
            }
            if ((want == null || want.Contains(1)) && _s.Char?.Player is { } vp && vp.CustomData.Count > 0)
            {
                var kv = vp.CustomData.FirstOrDefault(x => x.Key == "example.skills"); if (kv.Key == null) kv = vp.CustomData[0];
                var vw = Dialog.BuildTextViewer(kv.Key, kv.Value, _ => { }, out _);
                vw.Show(this); await Task.Delay(800);
                Audit(dir, $"linux_{Loc.Code}_viewer", vw);
                using var vr = new RenderTargetBitmap(new PixelSize((int)vw.Bounds.Width, (int)vw.Bounds.Height), new Vector(96, 96));
                vr.Render(vw);
                vr.Save(Path.Combine(dir, $"linux_{Loc.Code}_viewer.png"));
                vw.Close();
            }
        }
        Loc.Set(startLang);
        _s.CharDirty = _s.WorldDirty = false;
        _closingConfirmed = true;
        Close();
    }
}
