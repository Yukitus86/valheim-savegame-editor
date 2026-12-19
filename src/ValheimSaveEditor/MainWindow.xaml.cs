using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using VSE.Core;
using VSE.UI;
using VSE.UI.Pages;

namespace VSE;

public partial class MainWindow : Window, Ui.IHost
{
    private readonly List<PageBase> _pages = new()
    {
        new OverviewPage(), new CharacterPage(), new InventoryPage(), new SkillsPage(), new ProgressPage(), new MapPage(), new StatsPage(),
        new WorldPage(), new ObjectsPage(), new BackupsPage(),
    };
    private PageBase _current;
    private readonly Session _s = new();
    private readonly DispatcherTimer _gameTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private bool _gameRunning;
    private List<SaveEntry> _chars = new(), _worlds = new();
    private Task _assetsTask = Task.CompletedTask;
    private DateTime _loadedAt;

    public MainWindow()
    {
        InitializeComponent();
        Ui.Host = this;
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
        _s.NavigateSink = t => { var p = _pages.FirstOrDefault(x => x.GetType() == t); if (p != null) { ShowPage(p, true); BuildNav(); } };
        _s.SelectWorldSink = e => { if (ConfirmDiscard(false)) LoadWorld(e, false); };
        _s.DirtyChanged += () => Dispatcher.BeginInvoke(() => { UpdateStatus(); BuildFooter(); });

        BtnMin.Click += (_, _) => WindowState = WindowState.Minimized;
        BtnMax.Click += (_, _) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        BtnClose.Click += (_, _) => Close();
        StateChanged += (_, _) => UpdateMaxState();
        SourceInitialized += (_, _) =>
        {
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WndProc);
            DarkTitle();
        };
        PathText.MouseLeftButtonUp += (_, _) =>
        {
            var p = _s.CharEntry?.Path;
            if (p != null && File.Exists(p)) System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + p + "\"");
        };

        Loc.Changed += () => { Prefs.Current.Language = Loc.Code; Prefs.Current.Save(); BuildChrome(); ShowPage(_current, false); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control) { SaveAll(); e.Handled = true; }
            if (e.Key == Key.F5) { Reload(); e.Handled = true; }
        };
        Closing += OnClosing;
        _gameTimer.Tick += (_, _) => UpdateGameStatus();
        _gameTimer.Start();

        if (Prefs.Current.Maximized) WindowState = WindowState.Maximized;
        ModItems.PreferredGameDir = Prefs.Current.GameDir;
        ModItems.ExtraDirs.AddRange(Prefs.Current.ModDirs ?? new());
        if (DemoDir != null) { ModItems.OnlyExtraDirs = true; ModItems.ExtraDirs.Clear(); ModItems.ExtraDirs.Add(Path.Combine(DemoDir, "mods")); }
        ModItems.Changed += () => Dispatcher.BeginInvoke(() => { if (_s.Char != null) ShowPage(_current, false); });
        GameAssets.Changed += () => Dispatcher.BeginInvoke(() =>
        {
            Ui.ResetImages();
            BuildChrome(); ShowPage(_current, false);
            if (!GameAssets.Ready)
                Toast(Loc.T("Valheim-Installation nicht gefunden – Symbole werden ersetzt. Unter „Backups & Einstellungen“ kannst du den Ordner wählen.",
                            "Valheim installation not found – generic icons are used. You can pick the folder under “Backups & settings”."), true);
        });

        Loaded += (_, _) =>
        {
            GameDb.Init();
            _assetsTask = Task.Run(() => GameAssets.Load(Prefs.Current.GameDir));
            ScanSaves();
            var ch = DemoDir != null ? _chars.FirstOrDefault() : _chars.FirstOrDefault(c => c.Path == Prefs.Current.LastCharacter) ?? _chars.FirstOrDefault();
            if (ch != null) LoadCharacter(ch, true);
            var wd = DemoDir != null ? _worlds.FirstOrDefault() : _worlds.FirstOrDefault(c => c.Path == Prefs.Current.LastWorld) ?? BestWorldFor(_s.Char) ?? _worlds.FirstOrDefault();
            if (wd != null) LoadWorld(wd, true);
            BuildChrome();
            ShowPage(_current, false);
            UpdateGameStatus();
            var args = Environment.GetCommandLineArgs();
            int si = Array.IndexOf(args, "--shots");
            if (si >= 0 && si + 1 < args.Length) _ = Shots(args[si + 1], si + 2 < args.Length ? args[si + 2] : null);
        };
    }

    public void ChooseGameFolder()
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("Valheim-Installationsordner wählen", "Choose the Valheim install folder") };
        if (dlg.ShowDialog(this) != true) return;
        if (GameAssets.FindGameDir(dlg.FolderName) == null) { Toast(Loc.T("Dort wurde Valheim nicht gefunden.", "Valheim was not found there."), true); return; }
        Prefs.Current.GameDir = dlg.FolderName; Prefs.Current.Save();
        ModItems.PreferredGameDir = dlg.FolderName; ModItems.Rescan();
        _assetsTask = Task.Run(() => GameAssets.Load(Prefs.Current.GameDir));
        Toast(Loc.T("Spielsymbole werden geladen…", "Loading game icons…"));
    }

    public void ChooseModFolder()
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = Loc.T("Mod-Ordner wählen (BepInEx\\plugins oder Mod-Manager-Profil)", "Choose mod folder (BepInEx\\plugins or mod manager profile)") };
        if (dlg.ShowDialog(this) != true) return;
        AddModFolder(dlg.FolderName);
    }

    private void AddModFolder(string path)
    {
        Prefs.Current.ModDirs ??= new();
        if (!Prefs.Current.ModDirs.Contains(path, StringComparer.OrdinalIgnoreCase)) { Prefs.Current.ModDirs.Add(path); Prefs.Current.Save(); }
        if (!ModItems.ExtraDirs.Contains(path, StringComparer.OrdinalIgnoreCase)) ModItems.ExtraDirs.Add(path);
        ModItems.Rescan();
        Toast(Loc.T("Mod-Ordner wird durchsucht…", "Searching mod folder…"));
        ShowPage(_current, false);
    }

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

    /// <summary>Developer self-test: lists every element whose content is cut off or shortened into &lt;dir&gt;\audit.txt.</summary>
    private static void Audit(string dir, string page, Visual root)
    {
        var found = new SortedSet<string>();
        string TextOf(DependencyObject d)
        {
            if (d is TextBlock t) return t.Text;
            var sb = "";
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) { var s = TextOf(VisualTreeHelper.GetChild(d, i)); if (s.Length > 0) sb += (sb.Length > 0 ? " | " : "") + s; }
            return sb;
        }
        void Walk(DependencyObject d)
        {
            if (d is FrameworkElement fe)
            {
                if (!fe.IsVisible) return;
                var clip = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(fe);
                if (clip != null && fe.ActualWidth > 0 && (clip.Bounds.Width < fe.ActualWidth - 1 || clip.Bounds.Height < fe.ActualHeight - 1) && TextOf(fe) is { Length: > 0 } txt)
                    found.Add($"{page}: CUT {fe.GetType().Name} {clip.Bounds.Width:0}x{clip.Bounds.Height:0} of {fe.ActualWidth:0}x{fe.ActualHeight:0}: {txt[..Math.Min(90, txt.Length)]}");
                if (fe is TextBlock { TextTrimming: not TextTrimming.None, TextWrapping: TextWrapping.NoWrap } tb && tb.Text.Length > 0)
                {
                    var ft = new FormattedText(tb.Text, Loc.Cur, FlowDirection.LeftToRight, new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch), tb.FontSize, Brushes.White, 1);
                    if (ft.Width > tb.ActualWidth * 1.03 + 2) found.Add($"{page}: ELLIPSIS {tb.ActualWidth:0} of {ft.Width:0}: {tb.Text}");
                }
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Walk(VisualTreeHelper.GetChild(d, i));
        }
        // does a click on the middle of every clickable element really reach it?
        void Hits(DependencyObject d)
        {
            if (d is FrameworkElement { IsVisible: true, IsEnabled: true, ActualWidth: > 4, ActualHeight: > 4 } fe && root is UIElement ui && (fe is System.Windows.Controls.Primitives.ButtonBase || fe.Cursor == Cursors.Hand))
            {
                var pt = fe.TransformToAncestor(root).Transform(new Point(fe.ActualWidth / 2, fe.ActualHeight / 2));
                var hit = ui.InputHitTest(pt) as DependencyObject; var at = hit;
                while (hit != null && hit != fe) hit = VisualTreeHelper.GetParent(hit);
                bool inView = pt.X > 0 && pt.Y > 0 && pt.X < ((FrameworkElement)root).ActualWidth && pt.Y < ((FrameworkElement)root).ActualHeight;
                // scrolled out of view in any of the (nested) scroll areas is not blocked
                for (DependencyObject sv = fe; sv != null; sv = VisualTreeHelper.GetParent(sv))
                    if (sv is ScrollViewer s && s != fe) { var q = fe.TransformToAncestor(s).Transform(new Point(fe.ActualWidth / 2, fe.ActualHeight / 2)); inView &= q.Y > 0 && q.Y < s.ActualHeight; }
                if (hit == null && inView) { var t = TextOf(fe); found.Add($"{page}: BLOCKED {fe.GetType().Name} at {pt.X:0},{pt.Y:0} by {at?.GetType().Name} {(at as FrameworkElement)?.Name}: {t[..Math.Min(60, t.Length)]}"); }
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Hits(VisualTreeHelper.GetChild(d, i));
        }
        Walk(root); Hits(root);
        File.AppendAllLines(Path.Combine(dir, "audit.txt"), found);
    }

    /// <summary>Developer self-test: renders pages to PNG and exits (--shots &lt;dir&gt; [page,page]).</summary>
    private async Task Shots(string dir, string only)
    {
        await _assetsTask;
        WindowState = WindowState.Normal; (Width, Height) = ShotSize(); Left = 20; Top = 20;
        if (Environment.GetCommandLineArgs().Contains("--maximized")) WindowState = WindowState.Maximized;
        await Task.Delay(500);
        Directory.CreateDirectory(dir);
        var want = only?.Split(',').Select(int.Parse).ToHashSet();
        var startLang = Loc.Current;
        if (DemoDir != null && _s.Char?.Player is { } demoP) { CustomDataView.AddDemoSamples(demoP.CustomData); await AddDemoModItems(demoP); }
        Toasts.Visibility = Visibility.Collapsed; // clean screenshots
        void Snap(string file)
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(ActualWidth * dpi.DpiScaleX), (int)(ActualHeight * dpi.DpiScaleY), 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
            rtb.Render(this);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using var fs = File.Create(Path.Combine(dir, file));
            enc.Save(fs);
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
                BuildNav();
                await Task.Delay(1200);
                Audit(dir, $"{Loc.Code}_{_pages[i].GetType().Name}", this);
                foreach (var scroll in new[] { 0.0, 0.5, 1.0 })
                {
                    PageScroll.ScrollToVerticalOffset(PageScroll.ScrollableHeight * scroll);
                    await Task.Delay(300);
                    UpdateLayout();
                    Snap($"{Loc.Code}_{i:00}_{_pages[i].GetType().Name}_{(int)(scroll * 100)}.png");
                    if (PageScroll.ScrollableHeight < 10) break;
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
                        Audit(dir, $"{Loc.Code}_{_pages[i].GetType().Name}#{t}", this);
                        Snap($"{Loc.Code}_{i:00}_{_pages[i].GetType().Name}_tab{t}.png");
                    }
                    tabField.SetValue(null, first);
                }
                // self-test: refreshing the page (as "Add" does) must keep the scroll position
                if (_pages[i] is CharacterPage && PageScroll.ScrollableHeight > 10)
                {
                    double before = PageScroll.VerticalOffset; _s.Refresh(); await Task.Delay(600); UpdateLayout();
                    File.WriteAllText(Path.Combine(dir, $"{Loc.Code}_refresh.txt"), $"before={before:0} after={PageScroll.VerticalOffset:0}");
                }
            }
            // custom data viewer (after the character page)
            if ((want == null || want.Contains(1)) && _s.Char?.Player is { } vp && vp.CustomData.Count > 0)
            {
                var kv = vp.CustomData.FirstOrDefault(x => x.Key == "example.skills"); if (kv.Key == null) kv = vp.CustomData[0];
                var vw = Dialog.BuildTextViewer(this, kv.Key, kv.Value, _ => { });
                vw.WindowStartupLocation = WindowStartupLocation.Manual; vw.Left = Left + 370; vw.Top = Top + 170;
                vw.Show(); await Task.Delay(700); vw.UpdateLayout();
                Audit(dir, $"{Loc.Code}_viewer", vw);
                var vd = VisualTreeHelper.GetDpi(vw);
                var vr = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(vw.ActualWidth * vd.DpiScaleX), (int)(vw.ActualHeight * vd.DpiScaleY), 96 * vd.DpiScaleX, 96 * vd.DpiScaleY, PixelFormats.Pbgra32);
                vr.Render(vw);
                var ve = new System.Windows.Media.Imaging.PngBitmapEncoder(); ve.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(vr));
                using (var fs = File.Create(Path.Combine(dir, $"{Loc.Code}_viewer.png"))) ve.Save(fs);
                vw.Close();
            }
        }
        Loc.Set(startLang);
        _s.CharDirty = _s.WorldDirty = false;
        Application.Current.Shutdown();
    }

    // ------------------------------------------------------------------ chrome

    private void BuildChrome()
    {
        BuildNav();
        BuildPickers();
        TitleActions.Children.Clear();
        TitleActions.Children.Add(Ui.Ghost("", Reload, "", Loc.T("Neu laden (F5)", "Reload (F5)")).M(0, 0, 8, 0));
        TitleActions.Children.Add(Ui.LangMenu().M(0, 0, 12, 0));
        var save = Ui.Accent(Loc.T("Speichern", "Save"), SaveAll, "");
        save.ToolTip = Loc.T("Speichern (Strg+S) – legt vorher automatisch ein Backup an", "Save (Ctrl+S) – creates a backup first");
        TitleActions.Children.Add(save);
        SubTitle.Text = Loc.T("SAVEGAME-EDITOR", "SAVEGAME EDITOR") + "  ·  v" + AppInfo.Version;
        BuildFooter();
        UpdateStatus();
        UpdateGameStatus();
    }

    private void BuildNav()
    {
        Nav.Children.Clear();
        Nav.Children.Add(Ui.Mute(Loc.T("CHARAKTER", "CHARACTER"), 10).M(26, 4, 0, 8));
        foreach (var p in _pages)
        {
            if (p is WorldPage) Nav.Children.Add(Ui.Mute(Loc.T("WELT", "WORLD"), 10).M(26, 18, 0, 8));
            if (p is BackupsPage) Nav.Children.Add(Ui.Mute(Loc.T("SYSTEM", "SYSTEM"), 10).M(26, 18, 0, 8));
            var content = Ui.Row(Ui.Icon(p.Glyph, 15).M(0, 0, 14, 0), new TextBlock { Text = p.Title, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center });
            var rb = new RadioButton { Style = (Style)FindResource("NavItem"), Content = content, GroupName = "nav", IsChecked = p == _current, Tag = p };
            rb.Checked += (_, _) => ShowPage((PageBase)rb.Tag, true);
            Nav.Children.Add(rb);
        }
    }

    private void BuildPickers()
    {
        Pickers.Children.Clear();
        Pickers.Children.Add(Picker("@user", Loc.T("Charakter", "Character"), _chars, _s.CharEntry, e => { if (ConfirmDiscard(true)) LoadCharacter(e, false); else BuildPickers(); }));
        Pickers.Children.Add(Picker("@globe", Loc.T("Welt", "World"), _worlds, _s.WorldEntry, e => { if (ConfirmDiscard(false)) LoadWorld(e, false); else BuildPickers(); }).M(10, 0, 0, 0));
        Grid.SetColumn(Pickers.Children[1], 1);
    }

    private FrameworkElement Picker(string glyph, string label, List<SaveEntry> list, SaveEntry cur, Action<SaveEntry> pick)
    {
        var cb = new ComboBox { MinHeight = 34, HorizontalAlignment = HorizontalAlignment.Stretch };
        var parts = new List<(TextBlock Name, FrameworkElement Chip)>();
        foreach (var e in list)
        {
            var name = Ui.Text(e.Name, 13, null, FontWeights.SemiBold).M(0, 0, 8, 0); var chip = Ui.Chip(e.Cloud ? "CLOUD" : Loc.T("LOKAL", "LOCAL"), e.Cloud ? Ui.InfoC : Ui.LeafC);
            parts.Add((name, chip));
            var row = Ui.Row(name, chip);
            cb.Items.Add(new ComboBoxItem { Content = row, Tag = e, ToolTip = SavePaths.Display(e.Path) });
        }
        cb.SelectedIndex = cur == null ? -1 : list.FindIndex(e => e.Path == cur.Path);
        cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is ComboBoxItem it && it.Tag is SaveEntry e && e.Path != cur?.Path) pick(e); };
        cb.ToolTip = label;
        // narrow window: the name matters more than the CLOUD/LOCAL chip (the tooltip still shows the path)
        cb.SizeChanged += (_, _) =>
        {
            bool wide = cb.ActualWidth >= 200;
            foreach (var (name, chip) in parts) { name.MaxWidth = Math.Max(40, cb.ActualWidth - (wide ? 122 : 56)); chip.Visibility = wide ? Visibility.Visible : Visibility.Collapsed; }
        };
        return Ui.Columns((Ui.Icon(glyph, 15, Ui.R("Neon")).M(0, 0, 8, 0), 0), (cb, 1));
    }

    private void BuildFooter()
    {
        SideFooterContent.Children.Clear();
        var c = _s.Char;
        if (c?.Player == null)
        {
            SideFooterContent.Children.Add(Ui.Dim(Loc.T("Kein Charakter geladen", "No character loaded"), 12));
            return;
        }
        var p = c.Player;
        SideFooterContent.Children.Add(Ui.Mute(Loc.T("WIKINGER", "VIKING"), 10));
        SideFooterContent.Children.Add(Ui.Display(c.Name, 19, Ui.R("Accent")).M(0, 1, 0, 6));
        double skills = p.Skills.Sum(s => s.Level);
        SideFooterContent.Children.Add(Ui.Row(Ui.Icon("@heart", 12, Ui.B(Ui.DangerC)).M(0, 0, 5, 0), Ui.Dim(Loc.N(p.Health) + " / " + Loc.N(p.MaxHealth), 11.5).M(0, 0, 12, 0),
                                              Ui.Icon("@star", 12, Ui.B(Ui.GoldC)).M(0, 0, 5, 0), Ui.Dim(Loc.N(skills), 11.5)));
        SideFooterContent.Children.Add(Ui.Mute((_s.CharDirty || _s.WorldDirty) ? Loc.T("● Ungespeicherte Änderungen", "● Unsaved changes") : Loc.T("✓ Alles gespeichert", "✓ All saved"), 11).M(0, 6, 0, 0));
    }

    private void UpdateStatus()
    {
        PathText.Text = _s.CharEntry == null ? "" : "📁 " + SavePaths.Display(_s.CharEntry.Path);
        PathText.ToolTip = Loc.T("Im Explorer zeigen", "Show in Explorer");
        bool dirty = _s.CharDirty || _s.WorldDirty;
        StatusRight.Text = (dirty ? Loc.T("● Ungespeicherte Änderungen   ·   ", "● Unsaved changes   ·   ") : "") +
                           (_loadedAt == default ? "" : Loc.T("Geladen ", "Loaded ") + _loadedAt.ToString("HH:mm:ss") + "   ·   ") + "v" + AppInfo.Version;
        BuildFooter();
    }

    private void UpdateGameStatus()
    {
        _gameRunning = SavePaths.GameRunning();
        GameDot.Fill = _gameRunning ? (Brush)FindResource("Accent") : (Brush)FindResource("Leaf");
        GameStatus.Text = _gameRunning
            ? Loc.T("Valheim läuft – erst nach dem Beenden speichern", "Valheim is running – save only after closing it")
            : Loc.T("Valheim ist geschlossen – sicher zum Bearbeiten", "Valheim is closed – safe to edit");
        Banner.Visibility = _gameRunning ? Visibility.Visible : Visibility.Collapsed;
        BannerText.Text = Loc.T("Valheim läuft gerade. Das Spiel überschreibt Charakter und Welt beim Speichern/Beenden – schließe es vor dem Speichern.",
                                "Valheim is running. The game overwrites character and world when it saves or quits – close it before saving.");
    }

    // ------------------------------------------------------------------ pages

    /// <summary>Scroll areas inside a page (side panels, lists).</summary>
    private static List<ScrollViewer> Scrollers(DependencyObject root)
    {
        var list = new List<ScrollViewer>();
        void Walk(DependencyObject d)
        {
            if (d is ScrollViewer s && s.TemplatedParent is null) list.Add(s);
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Walk(VisualTreeHelper.GetChild(d, i));
        }
        Walk(root);
        return list;
    }

    private void ShowPage(PageBase p, bool animate)
    {
        // refreshing the same page (e.g. after "Add") keeps the scroll position
        bool same = !animate && ReferenceEquals(_current, p);
        double keep = same ? PageScroll.VerticalOffset : 0;
        var inner = same ? Scrollers(PageHost).Select(x => x.VerticalOffset).ToList() : null;
        _current = p;
        var tag = Ui.Text("VALHEIM://" + p.GetType().Name.Replace("Page", "").ToUpperInvariant(), 10.5, Ui.R("Neon"), FontWeights.SemiBold);
        tag.FontFamily = Ui.Mono;
        var header = Ui.Stack(
            Ui.Row(Ui.IconTile(p.Glyph, Ui.AccentC, 56, 22).M(0, 0, 18, 0),
                   Ui.Stack(tag.M(0, 0, 0, 3), Ui.Display(p.Title.ToUpper(Loc.Cur), 30), Ui.Dim(p.Subtitle, 13, true).M(0, 2, 0, 0))));
        header.Margin = new Thickness(0, 0, 0, 6);

        UIElement body;
        bool missing = (p.Needs == 0 && _s.Char?.Player == null) || (p.Needs == 1 && _s.World == null);
        bool own = false;
        if (missing) body = EmptyState(p.Needs == 1);
        else
        {
            try { body = p.Build(_s); own = p.OwnHeader; }
            catch (Exception ex) { body = Ui.Card(Ui.Stack(Ui.Text(Loc.T("Diese Seite konnte nicht aufgebaut werden.", "This page could not be built."), 14, Ui.R("Danger")), Ui.Mute(ex.ToString(), 11, true))); }
        }
        var root = Ui.Stack(own ? null : header, body);
        PageHost.Margin = own ? new Thickness(16, 14, 16, 14) : new Thickness(32, 24, 32, 40);
        PageHost.Content = root;
        // Lay out and scroll before the next picture is drawn: otherwise the top of the page flashes up after every click.
        PageScroll.UpdateLayout();
        if (inner != null)
        {
            var now = Scrollers(PageHost);
            if (now.Count == inner.Count) for (int i = 0; i < now.Count; i++) now[i].ScrollToVerticalOffset(inner[i]);
        }
        PageScroll.ScrollToVerticalOffset(keep);
        PageScroll.UpdateLayout();
        if (same) Mouse.Synchronize(); // the new button under the mouse is highlighted at once
        if (animate) Ui.FadeIn(root, 12);
        BuildFooter();
    }

    private UIElement EmptyState(bool world)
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

    /// <summary>Screenshot/demo mode: only saves from this folder (characters\*.fch, worlds\<name>\) are listed.</summary>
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

    private void OpenFile(bool world)
    {
        if (world)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = Loc.T("Valheim-Welt", "Valheim world") + " (*.fwl2;*.fwl)|*.fwl2;*.fwl", InitialDirectory = SavePaths.LocalRoot };
            if (dlg.ShowDialog(this) != true) return;
            var path = dlg.FileName.EndsWith(".fwl2", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(dlg.FileName) : dlg.FileName;
            var e = new SaveEntry { Path = path, Name = Path.GetFileNameWithoutExtension(path), Modified = DateTime.Now };
            if (!_worlds.Any(x => x.Path == path)) _worlds.Insert(0, e);
            LoadWorld(e, false);
        }
        else
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = Loc.T("Valheim-Charakter", "Valheim character") + " (*.fch)|*.fch", InitialDirectory = SavePaths.LocalRoot };
            if (dlg.ShowDialog(this) != true) return;
            var e = new SaveEntry { Path = dlg.FileName, Name = Path.GetFileNameWithoutExtension(dlg.FileName), Modified = DateTime.Now };
            if (!_chars.Any(x => x.Path == e.Path)) _chars.Insert(0, e);
            LoadCharacter(e, false);
        }
    }

    private void Reload()
    {
        if (!ConfirmDiscard(true) || !ConfirmDiscard(false)) return;
        ScanSaves();
        if (_s.CharEntry != null) LoadCharacter(_chars.FirstOrDefault(c => c.Path == _s.CharEntry.Path) ?? _s.CharEntry, true);
        if (_s.WorldEntry != null) LoadWorld(_worlds.FirstOrDefault(c => c.Path == _s.WorldEntry.Path) ?? _s.WorldEntry, true);
        BuildChrome(); ShowPage(_current, false);
        Toast(Loc.T("Neu geladen", "Reloaded"));
    }

    private void SaveAll()
    {
        Keyboard.ClearFocus();
        if (!_s.CharDirty && !_s.WorldDirty) { Toast(Loc.T("Keine Änderungen zu speichern", "Nothing to save")); return; }
        if (_gameRunning && !Dialog.Ask(this, Loc.T("Valheim läuft noch", "Valheim is still running"),
                Loc.T("Das Spiel ist geöffnet und überschreibt deine Änderungen beim nächsten Speichern. Trotzdem speichern?",
                      "The game is open and will overwrite your changes the next time it saves. Save anyway?"),
                Loc.T("Trotzdem speichern", "Save anyway"))) return;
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
            UpdateStatus();
            if (_current is BackupsPage) ShowPage(_current, false);
        }
        catch (Exception ex) { Toast(Loc.T("Speichern fehlgeschlagen: ", "Save failed: ") + ex.Message, true); }
    }

    private bool ConfirmDiscard(bool character)
    {
        bool dirty = character ? _s.CharDirty : _s.WorldDirty;
        return !dirty || Dialog.Ask(this, Loc.T("Ungespeicherte Änderungen", "Unsaved changes"),
            Loc.T("Deine Änderungen gehen verloren. Fortfahren?", "Your changes will be lost. Continue?"), Loc.T("Verwerfen", "Discard"));
    }

    private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        Keyboard.ClearFocus();
        if (_s.CharDirty || _s.WorldDirty)
        {
            var r = Dialog.Choice(this, Loc.T("Ungespeicherte Änderungen", "Unsaved changes"),
                Loc.T("Möchtest du deine Änderungen vor dem Beenden speichern?", "Save your changes before closing?"),
                Loc.T("Speichern", "Save"), Loc.T("Nicht speichern", "Don't save"), Loc.T("Abbrechen", "Cancel"));
            if (r == 2 || r == -1) { e.Cancel = true; return; }
            if (r == 0) { SaveAll(); if (_s.CharDirty || _s.WorldDirty) { e.Cancel = true; return; } }
        }
        Prefs.Current.Maximized = WindowState == WindowState.Maximized;
        Prefs.Current.Save();
    }

    // ------------------------------------------------------------------ toasts

    public void Toast(string msg, bool error = false)
    {
        var c = error ? Ui.DangerC : Ui.LeafC;
        var b = new Border
        {
            Background = Ui.B(Ui.Hex("#131B28")),
            BorderBrush = Ui.B(c, 120),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 16, 10),
            Margin = new Thickness(0, 8, 0, 0),
            MaxWidth = 540,
            Child = Ui.Row(Ui.Icon(error ? "" : "", 14, Ui.B(c)).M(0, 0, 10, 0), Ui.Text(msg, 13, null, null, true)),
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Opacity = 0.5, Color = Colors.Black },
        };
        Toasts.Children.Add(b);
        Ui.FadeIn(b, 14);
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(error ? 6 : 3.2) };
        t.Tick += (_, _) =>
        {
            t.Stop();
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(260));
            fade.Completed += (_, _) => Toasts.Children.Remove(b);
            b.BeginAnimation(OpacityProperty, fade);
        };
        t.Start();
    }

    // ------------------------------------------------------------------ window plumbing

    private void UpdateMaxState()
    {
        bool max = WindowState == WindowState.Maximized;
        BtnMax.Content = max ? "" : "";
        Frame.BorderThickness = new Thickness(max ? 0 : 1);
    }

    private void DarkTitle()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int on = 1;
        DwmSetWindowAttribute(hwnd, 20, ref on, 4);
        int color = 0x00352A26;
        DwmSetWindowAttribute(hwnd, 34, ref color, 4);
    }

    /// <summary>Keeps the maximised window inside the monitor work area (taskbar stays visible and clickable).</summary>
    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x0024) // WM_GETMINMAXINFO
        {
            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            var mon = MonitorFromWindow(hwnd, 2);
            if (mon != IntPtr.Zero)
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                GetMonitorInfo(mon, ref mi);
                var wa = mi.rcWork; var ma = mi.rcMonitor;
                mmi.ptMaxPosition.X = wa.Left - ma.Left;
                mmi.ptMaxPosition.Y = wa.Top - ma.Top;
                mmi.ptMaxSize.X = wa.Right - wa.Left;
                mmi.ptMaxSize.Y = wa.Bottom - wa.Top;
                var src = PresentationSource.FromVisual(this);
                double dpi = src?.CompositionTarget?.TransformToDevice.M11 ?? 1;
                mmi.ptMinTrackSize.X = (int)(MinWidth * dpi);
                mmi.ptMinTrackSize.Y = (int)(MinHeight * dpi);
                Marshal.StructureToPtr(mmi, lParam, true);
            }
            handled = true;
        }
        return IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct MINMAXINFO { public POINT ptReserved, ptMaxSize, ptMaxPosition, ptMinTrackSize, ptMaxTrackSize; }
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; }
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
}
