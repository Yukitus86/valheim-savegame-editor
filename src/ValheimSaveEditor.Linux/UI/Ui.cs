using System.Globalization;
using Avalonia.Animation;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Data;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Material.Icons;
using Material.Icons.Avalonia;
using VSE.Core;

namespace VSE.UI;

/// <summary>Content left, editor right. When the window is too narrow the editor moves below the content instead of squeezing it.</summary>
public sealed class SplitPanel : Panel
{
    private const double Gap = 16, MinLeft = 190;
    private bool _stacked;
    protected override Size MeasureOverride(Size available)
    {
        Control left = Children[0], right = Children[1];
        right.Measure(available);
        double rest = available.Width - right.DesiredSize.Width - Gap;
        left.Measure(available);
        _stacked = rest < MinLeft && left.DesiredSize.Width > rest;
        if (!_stacked) left.Measure(new Size(Math.Max(0, rest), available.Height));
        Size l = left.DesiredSize, r = right.DesiredSize;
        return _stacked ? new Size(Math.Max(l.Width, r.Width), l.Height + 8 + r.Height) : new Size(l.Width + Gap + r.Width, Math.Max(l.Height, r.Height));
    }
    protected override Size ArrangeOverride(Size final)
    {
        Control left = Children[0], right = Children[1];
        double rw = Math.Min(right.DesiredSize.Width, final.Width), lh = left.DesiredSize.Height;
        if (_stacked) { left.Arrange(new Rect(0, 0, final.Width, lh)); right.Arrange(new Rect(0, lh + 8, rw, right.DesiredSize.Height)); }
        else { left.Arrange(new Rect(0, 0, Math.Max(0, final.Width - rw - Gap), final.Height)); double rh = Math.Min(right.DesiredSize.Height, final.Height); right.Arrange(new Rect(final.Width - rw, (final.Height - rh) / 2, rw, rh)); }
        return final;
    }
}

/// <summary>Horizontal row that hands the remaining width to its children, so long texts wrap or get an ellipsis instead of being cut off.</summary>
public sealed class RowPanel : StackPanel
{
    public RowPanel() { Orientation = Orientation.Horizontal; }
    protected override Size MeasureOverride(Size available)
    {
        double used = 0, height = 0;
        foreach (Control c in Children)
        {
            c.Measure(new Size(Math.Max(0, available.Width - used), available.Height));
            used += c.DesiredSize.Width; height = Math.Max(height, c.DesiredSize.Height);
        }
        return new Size(used, height);
    }
}

/// <summary>
/// Avalonia twin of the WPF UI factory: same API, so the page code is shared 1:1 between the Windows and the Linux build.
/// </summary>
public static class Ui
{
    // ---------------- palette ----------------

    private static readonly Dictionary<string, IBrush> Palette = new()
    {
        ["Bg"] = Br("#06080D"), ["Surface"] = Br("#0A0E15"), ["Card"] = Br("#0E131C"), ["CardHi"] = Br("#141B27"), ["CardHover"] = Br("#1B2536"),
        ["Line"] = Br("#1E2B3D"), ["LineSoft"] = Br("#162131"), ["Text"] = Br("#EEF0F6"), ["TextDim"] = Br("#9AA8BE"), ["TextMute"] = Br("#5D6A80"),
        ["Accent"] = Br("#F2A23A"), ["AccentSoft"] = Br("#33F2A23A"), ["Leaf"] = Br("#4CD685"), ["Danger"] = Br("#FF5A6E"), ["Info"] = Br("#5CC8FF"),
        ["Neon"] = Br("#4FD8FF"), ["NeonSoft"] = Br("#264FD8FF"),
        ["AccentGrad"] = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse("#FFD27A"), 0), new GradientStop(Color.Parse("#E07A26"), 1) },
        },
    };

    private static IBrush Br(string hex) => new SolidColorBrush(Color.Parse(hex));

    public static IBrush R(string key) => Palette.TryGetValue(key, out var b) ? b : Brushes.Magenta;

    private static readonly FontFamily DisplayFamily = new("Bahnschrift, Rajdhani, Inter, sans-serif");
    public static FontFamily Font(string key) => key == "DisplayFont" ? DisplayFamily : FontFamily.Default;
    public static readonly FontFamily Mono = new("Cascadia Mono, DejaVu Sans Mono, Liberation Mono, Noto Sans Mono, monospace");

    public static SolidColorBrush B(Color c) => new(c);
    public static SolidColorBrush B(Color c, byte alpha) => B(Color.FromArgb(alpha, c.R, c.G, c.B));
    public static Color Hex(string h) => Color.Parse(h);

    public static readonly Color AccentC = Hex("#F2A23A");
    public static readonly Color LeafC = Hex("#4CD685");
    public static readonly Color InfoC = Hex("#5CC8FF");
    public static readonly Color DangerC = Hex("#FF5A6E");
    public static readonly Color GoldC = Hex("#FFD84D");
    public static readonly Color PinkC = Hex("#FF7FB0");
    public static readonly Color PurpleC = Hex("#C38CFF");
    public static readonly Color NeonC = Hex("#4FD8FF");

    // ---------------- text ----------------

    public static TextBlock Text(string s, double size = 13, IBrush fg = null, FontWeight? w = null, bool wrap = false)
        => new()
        {
            Text = s,
            FontSize = size,
            Foreground = fg ?? R("Text"),
            FontWeight = w ?? FontWeight.Normal,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };

    public static TextBlock Dim(string s, double size = 12, bool wrap = false) => Text(s, size, R("TextDim"), null, wrap);
    public static TextBlock Mute(string s, double size = 11, bool wrap = false) => Text(s, size, R("TextMute"), null, wrap);

    public static TextBlock Display(string s, double size, IBrush fg = null)
    {
        var t = Text(s, size, fg, FontWeight.SemiBold);
        t.FontFamily = DisplayFamily;
        return t;
    }

    // ---------------- icons ----------------

    private static readonly Dictionary<string, IImage> GameIcons = new();
    public static void ResetImages() => GameIcons.Clear();

    public static IImage GameImage(string name)
    {
        if (GameIcons.TryGetValue(name, out var img)) return img;
        var path = GameAssets.IconPath(name);
        if (path == null) return null;
        try { img = new Bitmap(path); } catch { img = null; }
        GameIcons[name] = img;
        return img;
    }

    /// <summary>Segoe Fluent glyphs used by the shared pages → Material Design icons (Linux has no Segoe font).</summary>
    private static readonly Dictionary<char, MaterialIconKind> Fluent = new()
    {
        [''] = MaterialIconKind.Brightness6, [''] = MaterialIconKind.MapMarker, [''] = MaterialIconKind.WeatherNight,
        [''] = MaterialIconKind.ChevronDown, [''] = MaterialIconKind.ChevronUp, [''] = MaterialIconKind.Cog,
        [''] = MaterialIconKind.MagnifyMinusOutline, [''] = MaterialIconKind.Magnify, [''] = MaterialIconKind.Refresh,
        [''] = MaterialIconKind.Lock, [''] = MaterialIconKind.StarOutline, [''] = MaterialIconKind.Check,
        [''] = MaterialIconKind.Fullscreen, [''] = MaterialIconKind.ArrowUp, [''] = MaterialIconKind.ContentSave,
        [''] = MaterialIconKind.VolumeHigh, [''] = MaterialIconKind.Play, [''] = MaterialIconKind.Restore,
        [''] = MaterialIconKind.Account, [''] = MaterialIconKind.AlertCircleOutline, [''] = MaterialIconKind.LockOpenVariant,
        [''] = MaterialIconKind.Palette, [''] = MaterialIconKind.WeatherSunny, [''] = MaterialIconKind.EyeOutline,
        [''] = MaterialIconKind.AlertOutline, [''] = MaterialIconKind.Cart, [''] = MaterialIconKind.Flag,
        [''] = MaterialIconKind.RadioboxMarked, [''] = MaterialIconKind.Leaf, [''] = MaterialIconKind.Monitor,
        [''] = MaterialIconKind.Headphones, [''] = MaterialIconKind.GamepadVariant, [''] = MaterialIconKind.Walk,
        [''] = MaterialIconKind.Home, [''] = MaterialIconKind.History, [''] = MaterialIconKind.Layers,
        [''] = MaterialIconKind.BookOpenVariant, [''] = MaterialIconKind.FolderOpen, [''] = MaterialIconKind.Download,
        [''] = MaterialIconKind.MagnifyPlusOutline, [''] = MaterialIconKind.FileDocumentOutline, [''] = MaterialIconKind.SwapHorizontal,
        [''] = MaterialIconKind.Folder, [''] = MaterialIconKind.CashMultiple, [''] = MaterialIconKind.SwapVertical,
        [''] = MaterialIconKind.MusicNote, [''] = MaterialIconKind.FolderOpen, [''] = MaterialIconKind.TagOutline,
        [''] = MaterialIconKind.Download, [''] = MaterialIconKind.Earth, [''] = MaterialIconKind.Wrench,
        [''] = MaterialIconKind.TimerOutline, [''] = MaterialIconKind.ImageOutline, [''] = MaterialIconKind.WindowMaximize,
        [''] = MaterialIconKind.WindowRestore, [''] = MaterialIconKind.CodeBraces, [''] = MaterialIconKind.LightningBolt,
        [''] = MaterialIconKind.Mouse, [''] = MaterialIconKind.Robot, [''] = MaterialIconKind.ArrowExpandAll,
        [''] = MaterialIconKind.ChartAreaspline, [''] = MaterialIconKind.Heart, [''] = MaterialIconKind.Speedometer,
        [''] = MaterialIconKind.EyeOffOutline, [''] = MaterialIconKind.Translate,
        [''] = MaterialIconKind.Plus, [''] = MaterialIconKind.DeleteOutline, [''] = MaterialIconKind.ChevronRight,
        [''] = MaterialIconKind.Close, [''] = MaterialIconKind.ContentCopy, [''] = MaterialIconKind.FileImportOutline,
        [''] = MaterialIconKind.WindowMinimize,
    };

    /// <summary>Foreground of the surrounding button (so icons follow hover colours), else the normal text colour.</summary>
    private static IBinding InheritedForeground() => new Binding("Foreground")
    {
        RelativeSource = new RelativeSource { Mode = RelativeSourceMode.FindAncestor, AncestorType = typeof(ContentPresenter) },
        FallbackValue = Palette["Text"],
    };

    public static Control Icon(string glyph, double size = 16, IBrush fg = null)
    {
        if (glyph != null && glyph.Length > 1 && (glyph[0] == '#' || glyph[0] == '$') && GameImage(glyph[1..]) is IImage src)
        {
            double s = size * 1.3;
            if (glyph[0] == '$')
                return new Image { Source = src, Width = s, Height = s, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var rect = new Rectangle { Width = s, Height = s, OpacityMask = new ImageBrush((IImageBrushSource)src) { Stretch = Stretch.Uniform }, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            if (fg != null) rect.Fill = fg; else rect[!Shape.FillProperty] = InheritedForeground();
            return rect;
        }
        if (glyph != null && glyph.Length > 1 && (glyph[0] == '#' || glyph[0] == '$')) glyph = IconData.FallbackFor(glyph[1..]);
        if (glyph != null && IconData.Vectors.TryGetValue(glyph, out var data))
        {
            var path = new Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse(data),
                StrokeThickness = 1.9,
                StrokeLineCap = PenLineCap.Round,
                StrokeJoin = PenLineJoin.Round,
            };
            if (fg != null) path.Stroke = fg; else path[!Shape.StrokeProperty] = InheritedForeground();
            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(path);
            return new Viewbox { Width = size * 1.15, Height = size * 1.15, Child = canvas, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        }
        if (glyph != null && glyph.Length == 1 && Fluent.TryGetValue(glyph[0], out var kind))
        {
            var mi = new MaterialIcon { Kind = kind, Width = size * 1.1, Height = size * 1.1, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            if (fg != null) mi.Foreground = fg; else mi[!TemplatedControl.ForegroundProperty] = InheritedForeground();
            return mi;
        }
        var tb = new TextBlock { Text = glyph, FontSize = size, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        if (fg != null) tb.Foreground = fg;
        return tb;
    }

    public static Border IconTile(string glyph, Color accent, double size = 40, double iconSize = 18)
    {
        double s = size;
        var hex = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(FormattableString.Invariant($"M{s / 2},0.5 L{s - 1.5},{s * 0.26} L{s - 1.5},{s * 0.74} L{s / 2},{s - 0.5} L1.5,{s * 0.74} L1.5,{s * 0.26} Z")),
            Fill = Grad(Color.FromArgb(75, accent.R, accent.G, accent.B), Color.FromArgb(14, accent.R, accent.G, accent.B), 60),
            Stroke = B(accent, 120),
            StrokeThickness = 1,
        };
        var g = new Grid { Width = s, Height = s };
        g.Children.Add(hex);
        g.Children.Add(Icon(glyph, iconSize, B(accent)));
        return new Border { Width = s, Height = s, Child = g, VerticalAlignment = VerticalAlignment.Center };
    }

    // ---------------- containers ----------------

    public static Border Card(Control child, Thickness? pad = null, Color? accent = null)
        => new HudBorder
        {
            Accent = accent ?? Hex("#4FD8FF"),
            Strong = accent != null,
            Background = Grad(Color.FromArgb(235, 15, 21, 31), Color.FromArgb(235, 10, 14, 21), 90),
            BorderBrush = accent is Color a ? B(a, 55) : R("LineSoft"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = pad ?? new Thickness(18),
        }.With(child);

    public static StackPanel Stack(params Control[] kids) => Stack(Orientation.Vertical, kids);

    public static StackPanel Stack(Orientation o, params Control[] kids)
    {
        var s = new StackPanel { Orientation = o };
        foreach (var k in kids) if (k != null) s.Children.Add(k);
        return s;
    }

    /// <summary>Like Row, but continues in the next line when there is not enough width.</summary>
    public static WrapPanel WrapRow(params Control[] kids)
    {
        var w = new WrapPanel();
        foreach (var k in kids) if (k != null) w.Children.Add(k);
        return w;
    }

    public static StackPanel Row(params Control[] kids)
    {
        var s = new RowPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var k in kids) if (k != null) s.Children.Add(k);
        return s;
    }

    public static T M<T>(this T e, double l, double t, double r, double b) where T : Control { e.Margin = new Thickness(l, t, r, b); return e; }
    public static T M<T>(this T e, double all) where T : Control { e.Margin = new Thickness(all); return e; }
    public static T Tip<T>(this T e, string tip) where T : Control { if (!string.IsNullOrEmpty(tip)) ToolTip.SetTip(e, tip); return e; }
    public static T HA<T>(this T e, HorizontalAlignment h) where T : Control { e.HorizontalAlignment = h; return e; }
    public static T W<T>(this T e, double w) where T : Control { e.Width = w; return e; }

    public static Grid Split(Control left, Control right, double gap = 12)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (left != null) g.Children.Add(left);
        if (right != null) { Grid.SetColumn(right, 1); right.Margin = new Thickness(gap, right.Margin.Top, right.Margin.Right, right.Margin.Bottom); g.Children.Add(right); }
        return g;
    }

    public static Grid Columns(params (Control el, double star)[] cols)
    {
        var g = new Grid();
        for (int i = 0; i < cols.Length; i++)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = cols[i].star <= 0 ? GridLength.Auto : new GridLength(cols[i].star, GridUnitType.Star) });
            if (cols[i].el == null) continue;
            Grid.SetColumn(cols[i].el, i);
            g.Children.Add(cols[i].el);
        }
        return g;
    }

    public static Border Divider(double top = 12, double bottom = 12) => new() { Height = 1, Background = R("LineSoft"), Margin = new Thickness(0, top, 0, bottom) };

    public static Control Section(string title, string sub = null, Control trailing = null)
    {
        var bar = new Border { Width = 3, Height = 18, Background = R("AccentGrad"), Margin = new Thickness(0, 2, 10, 0), VerticalAlignment = VerticalAlignment.Top };
        var t = Display(title.ToUpper(Loc.Cur), 17);
        var line = new Border { Height = 1, Margin = new Thickness(14, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center, Background = Grad(Color.FromArgb(110, 63, 224, 255), Color.FromArgb(0, 63, 224, 255), 0) };
        var head = Columns((Row(bar, t), 0), (line, 1));
        var s = Stack(head, sub != null ? Dim(sub, 12.5, true).M(13, 3, 0, 0) : null);
        return Split(s, trailing).M(2, 28, 2, 12);
    }

    public static Border Chip(string text, Color c, string glyph = null)
    {
        var row = Row();
        if (glyph != null) row.Children.Add(Icon(glyph, 11, B(c)).M(0, 0, 6, 0));
        row.Children.Add(Text(text, 11.5, B(c), FontWeight.SemiBold));
        return new Border
        {
            Background = B(c, 28), BorderBrush = B(c, 70), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(20),
            Padding = new Thickness(9, 3, 10, 3), Child = row, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
        };
    }

    // ---------------- buttons ----------------

    public static Button Btn(string text, Action click, string glyph = null, string style = null, string tip = null)
    {
        var content = Row();
        if (glyph != null) content.Children.Add(Icon(glyph, 13).M(0, 0, text.Length > 0 ? 8 : 0, 0));
        if (text.Length > 0) content.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        var b = new Button { Content = content };
        if (style == "AccentButton") b.Classes.Add("accent");
        else if (style == "GhostButton") b.Classes.Add("ghost");
        b.Click += (_, _) => click();
        if (tip != null) ToolTip.SetTip(b, tip);
        return b;
    }

    public static Button Accent(string text, Action click, string glyph = null) => Btn(text, click, glyph, "AccentButton");
    public static Button Ghost(string text, Action click, string glyph = null, string tip = null) => Btn(text, click, glyph, "GhostButton", tip);

    // ---------------- inputs ----------------

    public static ToggleSwitch Toggle(string label, bool value, Action<bool> set)
    {
        var c = new ToggleSwitch { IsChecked = value, OnContent = null, OffContent = null, Content = label == null ? null : Text(label, 13) };
        c.IsCheckedChanged += (_, _) => set(c.IsChecked == true);
        return c;
    }

    public static TextBox Num(double value, Action<double> set, double min = double.MinValue, double max = double.MaxValue, int decimals = 0, double width = 130, double step = 1)
    {
        var ci = Loc.Cur;
        string Fmt(double v) => v.ToString(decimals == 0 ? "#,0" : "#,0." + new string('#', decimals), ci);
        var tb = new TextBox { Text = Fmt(value), Width = width, TextAlignment = TextAlignment.Right, FontFamily = Mono };
        double current = value;
        bool Parse(out double v)
        {
            var s = (tb.Text ?? "").Trim().Replace(" ", "").Replace(" ", "");
            if (double.TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, ci, out v)) return true;
            return double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }
        void Commit()
        {
            if (!Parse(out var v)) { MarkError(tb, true); return; }
            MarkError(tb, false);
            v = Math.Clamp(Math.Round(v, decimals), min, max);
            tb.Text = Fmt(v);
            if (v != current) { current = v; set(v); }
        }
        tb.LostFocus += (_, _) => Commit();
        tb.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Commit(); tb.SelectAll(); } };
        tb.TextChanged += (_, _) => MarkError(tb, !Parse(out _));
        tb.AddHandler(InputElement.PointerWheelChangedEvent, (_, e) =>
        {
            if (!tb.IsKeyboardFocusWithin || !Parse(out var v)) return;
            double s = step * (e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 10 : 1);
            tb.Text = Fmt(Math.Clamp(v + (e.Delta.Y > 0 ? s : -s), min, max));
            Commit();
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        tb.GotFocus += (_, _) => Dispatcher.UIThread.Post(tb.SelectAll);
        return tb;
    }

    public static TextBox TextField(string value, Action<string> set, double width = 200)
    {
        var tb = new TextBox { Text = value ?? "", Width = width };
        tb.LostFocus += (_, _) => { if (tb.Text != value) { value = tb.Text; set(tb.Text); } };
        tb.KeyDown += (_, e) => { if (e.Key == Key.Enter && TopLevel.GetTopLevel(tb) is TopLevel tl) tl.FocusManager?.ClearFocus(); };
        return tb;
    }

    public static Grid SliderRow(double value, double min, double max, Action<double> set, int decimals = 0, string suffix = "", double tick = 0)
    {
        var s = new Slider { Minimum = min, Maximum = max, Value = value, VerticalAlignment = VerticalAlignment.Center };
        if (tick > 0) { s.TickFrequency = tick; s.IsSnapToTickEnabled = true; }
        var lbl = Text("", 13, R("Accent"), FontWeight.SemiBold);
        lbl.FontFamily = Mono; lbl.TextAlignment = TextAlignment.Right; lbl.Width = 70;
        void Upd() => lbl.Text = Math.Round(s.Value, decimals).ToString("0." + new string('#', Math.Max(decimals, 0)), Loc.Cur) + suffix;
        Upd();
        s.ValueChanged += (_, e) => { Upd(); set(Math.Round(e.NewValue, decimals)); };
        return Columns((s, 1), (lbl.M(10, 0, 0, 0), 0));
    }

    public static Border Segmented<T>(IEnumerable<(T Value, string Label)> options, T current, Action<T> set)
    {
        var panel = new WrapPanel();
        string group = Guid.NewGuid().ToString();
        foreach (var (v, label) in options)
        {
            var rb = new RadioButton { Content = label, GroupName = group, IsChecked = Equals(v, current) };
            rb.Classes.Add("seg");
            var val = v;
            rb.IsCheckedChanged += (_, _) => { if (rb.IsChecked == true) set(val); };
            panel.Children.Add(rb);
        }
        return new Border { Background = B(Hex("#080C13")), BorderBrush = R("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(1), Child = panel, HorizontalAlignment = HorizontalAlignment.Left };
    }

    /// <summary>Language drop-down (English / Deutsch / Русский …); switching rebuilds the UI.</summary>
    public static ComboBox LangMenu(double width = 118)
    {
        var cb = Combo(Loc.All.Select(l => (l.Value, l.Name)), Loc.Current, l => Post(() => Loc.Set(l)), width);
        Tip(cb, Loc.T("Sprache", "Language"));
        return cb;
    }

    public static ComboBox Combo<T>(IEnumerable<(T Value, string Label)> options, T current, Action<T> set, double width = 200)
    {
        var cb = new ComboBox { Width = width };
        var list = options.ToList();
        foreach (var (_, label) in list) cb.Items.Add(new ComboBoxItem { Content = label });
        cb.SelectedIndex = list.FindIndex(o => Equals(o.Value, current));
        cb.SelectionChanged += (_, _) => { if (cb.SelectedIndex >= 0) set(list[cb.SelectedIndex].Value); };
        return cb;
    }

    public static StackPanel Field(string label, Control editor, string hint = null)
    {
        if (editor != null && (!double.IsNaN(editor.Width) || editor is Border or StackPanel)) editor.HorizontalAlignment = HorizontalAlignment.Left;
        var s = Stack(Mute(label.ToUpperInvariant(), 10.5).M(0, 0, 0, 5), editor);
        if (hint != null) s.Children.Add(Mute(hint, 11, true).M(0, 4, 0, 0));
        s.Margin = new Thickness(0, 0, 0, 14);
        return s;
    }

    public static Control SettingRow(string label, Control editor, string hint = null, string glyph = null)
    {
        var left = Row();
        if (glyph != null) left.Children.Add(Icon(glyph, 15, R("TextDim")).M(0, 0, 12, 0));
        left.Children.Add(Stack(Text(label, 13.5), hint != null ? Mute(hint, 11.5, true) : null));
        var g = new SplitPanel { Margin = new Thickness(0, 7, 0, 7) };
        g.Children.Add(left); g.Children.Add(editor);
        return g;
    }

    // ---------------- visuals ----------------

    public static Control Pips(int level, int max, Color accent, Action<int> set)
    {
        double w = max <= 1 ? 26 : max <= 5 ? 20 : max <= 8 ? 15 : 11;
        var panel = new WrapPanel { MaxWidth = 10 * (w + 3) + 1, VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand) }; // ten per row
        var pills = new List<Border>();
        int cur = level;
        void Paint(int upto, bool hover)
        {
            for (int i = 0; i < pills.Count; i++)
                pills[i].Background = i < upto
                    ? (hover ? B(accent, 150) : Grad(Color.FromRgb((byte)Math.Min(255, accent.R + 30), (byte)Math.Min(255, accent.G + 30), (byte)Math.Min(255, accent.B + 30)), accent, 90))
                    : B(Hex("#1C2738"));
        }
        for (int i = 0; i < max; i++)
        {
            int target = i + 1;
            var p = new Border { Width = w, Height = 8, CornerRadius = new CornerRadius(4) };
            var area = new Border { Child = p, Background = Brushes.Transparent, Padding = new Thickness(0, 8, 3, 8) }; // the thin pill alone is hard to hit
            area.PointerEntered += (_, _) => Paint(target, true);
            area.PointerReleased += (_, e) =>
            {
                int nv = (target == cur && target == 1) ? 0 : target;
                cur = nv; set(nv); Paint(cur, false); e.Handled = true;
            };
            pills.Add(p);
            panel.Children.Add(area);
        }
        panel.PointerExited += (_, _) => Paint(cur, false);
        Paint(cur, false);
        return panel;
    }

    public static TextBlock CountUp(double target, Func<double, string> fmt, double size, IBrush fg = null)
    {
        var t = Display(fmt(0), size, fg);
        var start = DateTime.Now;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += (_, _) =>
        {
            double k = Math.Min(1, (DateTime.Now - start).TotalMilliseconds / 700);
            t.Text = fmt(target * (1 - Math.Pow(1 - k, 3)));
            if (k >= 1) timer.Stop();
        };
        t.Loaded += (_, _) => { start = DateTime.Now; timer.Start(); };
        t.Unloaded += (_, _) => timer.Stop();
        return t;
    }

    public static ProgressBar Bar(double value, double max, IBrush fg = null, double h = 6)
    {
        var p = new ProgressBar { Minimum = 0, Maximum = Math.Max(max, 0.0001), Value = Math.Clamp(value, 0, Math.Max(max, 0.0001)), Height = h, MinHeight = h, MinWidth = 0 };
        if (fg != null) p.Foreground = fg;
        return p;
    }

    public static IBrush Grad(Color a, Color b, double angle = 0)
    {
        double r = angle * Math.PI / 180, dx = Math.Cos(r), dy = Math.Sin(r);
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.5 - dx / 2, 0.5 - dy / 2, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.5 + dx / 2, 0.5 + dy / 2, RelativeUnit.Relative),
            GradientStops = { new GradientStop(a, 0), new GradientStop(b, 1) },
        };
    }

    public static IBrush Radial(Color inner, Color outer) => new RadialGradientBrush { GradientStops = { new GradientStop(inner, 0), new GradientStop(outer, 1) } };

    public static Control Ring(double fraction, double size, Color c, Control center)
    {
        var g = new Grid { Width = size, Height = size };
        g.Children.Add(new Ellipse { Stroke = B(Hex("#1A2333")), StrokeThickness = 8 });
        fraction = Math.Clamp(fraction, 0, 0.9999);
        double r = (size - 8) / 2, cx = size / 2, cy = size / 2, a = fraction * 2 * Math.PI;
        if (fraction > 0)
        {
            var fig = new PathFigure { StartPoint = new Point(cx, cy - r), IsClosed = false, IsFilled = false };
            fig.Segments!.Add(new ArcSegment { Point = new Point(cx + r * Math.Sin(a), cy - r * Math.Cos(a)), Size = new Size(r, r), IsLargeArc = fraction > 0.5, SweepDirection = SweepDirection.Clockwise });
            var geo = new PathGeometry(); geo.Figures!.Add(fig);
            g.Children.Add(new Avalonia.Controls.Shapes.Path
            {
                Data = geo,
                Stroke = Grad(Color.FromRgb((byte)Math.Min(255, c.R + 40), (byte)Math.Min(255, c.G + 40), (byte)Math.Min(255, c.B + 40)), c, 45),
                StrokeThickness = 8, StrokeLineCap = PenLineCap.Round,
            });
        }
        if (center != null) g.Children.Add(center);
        return g;
    }

    /// <summary>Donut chart: one arc per part, small gaps between them, the tip on hover.</summary>
    public static Control Donut(IReadOnlyList<(double Value, Color Color, string Tip)> parts, double size, double thick, Control center)
    {
        var g = new Grid { Width = size, Height = size };
        double sum = parts.Sum(p => p.Value), r = (size - thick) / 2, c = size / 2, gap = parts.Count > 1 ? 2 / r : 0, at = 0;
        Point On(double a) => new(c + r * Math.Sin(a), c - r * Math.Cos(a));
        foreach (var (value, color, tip) in parts)
        {
            double sweep = value / sum * 2 * Math.PI, a = at + gap / 2, b = Math.Max(a + 0.01, at + sweep - gap / 2);
            at += sweep;
            b = Math.Min(b, a + 2 * Math.PI - 0.0005); // a full circle needs two different end points
            var fig = new PathFigure { StartPoint = On(a), IsClosed = false, IsFilled = false };
            fig.Segments!.Add(new ArcSegment { Point = On(b), Size = new Size(r, r), IsLargeArc = b - a > Math.PI, SweepDirection = SweepDirection.Clockwise });
            var geo = new PathGeometry(); geo.Figures!.Add(fig);
            var arc = new Avalonia.Controls.Shapes.Path { Data = geo, Stroke = B(color), StrokeThickness = thick };
            OnHover(arc, () => arc.Opacity = 0.75, () => arc.Opacity = 1);
            g.Children.Add(arc.Tip(tip));
        }
        if (center != null) g.Children.Add(center);
        return g;
    }

    public static void FadeIn(Control e, double dy = 10, int delayMs = 0)
    {
        e.Opacity = 0;
        e.Transitions = new Transitions { new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(320), Easing = new Avalonia.Animation.Easings.CubicEaseOut() } };
        DispatcherTimer.RunOnce(() => e.Opacity = 1, TimeSpan.FromMilliseconds(Math.Max(1, delayMs)));
    }

    // ---------------- platform-neutral helpers (same API as the WPF build) ----------------

    public interface IHost { void ChooseGameFolder(); void ChooseModFolder(); }
    public static IHost Host { get; set; }

    public static void OnClick(Control e, Action a) => e.PointerReleased += (_, ev) => { if (ev.InitialPressMouseButton == MouseButton.Left) { a(); ev.Handled = true; } };
    public static void OnRightClick(Control e, Action a) => e.PointerReleased += (_, ev) => { if (ev.InitialPressMouseButton == MouseButton.Right) { a(); ev.Handled = true; } };
    public static void OnWheel(Control e, Action<int> a) => e.PointerWheelChanged += (_, ev) => { a(ev.Delta.Y > 0 ? 1 : -1); ev.Handled = true; };
    public static T Hand<T>(this T e) where T : Control { e.Cursor = new Cursor(StandardCursorType.Hand); return e; }
    public static void Show(Control e, bool visible) => e.IsVisible = visible;
    public static bool IsShown(Control e) => e.IsVisible;
    public static void Rotate(Control e, double deg) { e.RenderTransformOrigin = RelativePoint.Center; e.RenderTransform = new RotateTransform(deg); }
    public static object EventSource(Avalonia.Interactivity.RoutedEventArgs e) => e.Source;
    public static void Post(Action a) => Dispatcher.UIThread.Post(a);

    /// <summary>Makes <paramref name="e"/> fill the visible page height below its top (at least <paramref name="min"/>), also after the window is resized.</summary>
    private static readonly Dictionary<(double, double), double> LastHeight = new();
    public static void FillHeight(Control e, double bottom, double min)
    {
        if (LastHeight.TryGetValue((bottom, min), out var last)) e.Height = last; // right from the start when the page is rebuilt
        ScrollViewer sv = null;
        void Fit()
        {
            if (sv == null) return;
            var pt = e.TranslatePoint(new Point(0, 0), sv);
            if (pt == null) return;
            double top = pt.Value.Y + sv.Offset.Y;
            double h = Math.Max(min, Math.Floor(sv.Viewport.Height - top - bottom));
            if (double.IsNaN(e.Height) || Math.Abs(h - e.Height) > 1) e.Height = h;
            LastHeight[(bottom, min)] = h;
        }
        EventHandler<SizeChangedEventArgs> onSize = (_, _) => Dispatcher.UIThread.Post(Fit, DispatcherPriority.Loaded); // after the layout pass, the viewport height is still the old one here
        e.AttachedToVisualTree += (_, _) =>
        {
            sv = Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<ScrollViewer>(e);
            if (sv != null) { sv.SizeChanged -= onSize; sv.SizeChanged += onSize; Dispatcher.UIThread.Post(Fit, DispatcherPriority.Loaded); }
        };
        e.DetachedFromVisualTree += (_, _) => { if (sv != null) sv.SizeChanged -= onSize; sv = null; };
    }

    public static void OnCommit(Control c, Action commit)
    {
        c.LostFocus += (_, _) => commit();
        c.KeyDown += (_, e) => { if (e.Key == Key.Enter) { commit(); if (TopLevel.GetTopLevel(c) is TopLevel tl) tl.FocusManager?.ClearFocus(); } };
    }

    public static void OnToggled(ToggleButton t, Action<bool> a) => t.IsCheckedChanged += (_, _) => a(t.IsChecked == true);

    public static void MarkError(TemplatedControl c, bool error) { if (error) c.BorderBrush = R("Danger"); else c.ClearValue(TemplatedControl.BorderBrushProperty); }

    public static Control EditableCombo(IEnumerable<string> suggestions, string value, Action<string> commit, double width)
    {
        var box = new AutoCompleteBox { Width = width, Text = value, ItemsSource = suggestions.ToList(), FilterMode = AutoCompleteFilterMode.None, MinimumPrefixLength = 0 };
        string last = value;
        void Commit() { var t = (box.Text ?? "").Trim(); if (t != last) { last = t; commit(t); } }
        box.LostFocus += (_, _) => Commit();
        box.DropDownClosed += (_, _) => Dispatcher.UIThread.Post(Commit);
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) Commit(); };
        return box;
    }

    public static void Confirm(string title, string text, string yes, Action onYes) => Dispatcher.UIThread.Post(async () => { if (await Dialog.Ask(title, text, yes)) onYes(); });
    public static void Choose(string title, string text, string[] buttons, Action<int> done) => Dispatcher.UIThread.Post(async () => done(await Dialog.Choice(title, text, buttons)));

    public static void OnHover(Control e, Action enter, Action leave) { e.PointerEntered += (_, _) => enter(); e.PointerExited += (_, _) => leave(); }
    public static void OnClickShift(Control e, Action<bool> a) => e.PointerReleased += (_, ev) => { if (ev.InitialPressMouseButton == MouseButton.Left) { a(ev.KeyModifiers.HasFlag(KeyModifiers.Shift)); ev.Handled = true; } };
    public static void OnEnter(Control c, Action a) => c.KeyDown += (_, e) => { if (e.Key == Key.Enter) a(); };
    /// <summary>Soft outer glow (shadow without offset).</summary>
    public static T Glow<T>(this T e, Color c, double blur, double opacity = 1) where T : Control
    {
        var col = Color.FromArgb((byte)Math.Clamp(opacity * c.A, 0, 255), c.R, c.G, c.B);
        if (e is Border b) b.BoxShadow = new BoxShadows(new BoxShadow { Blur = blur, Color = col });
        else e.Effect = new DropShadowEffect { BlurRadius = blur, OffsetX = 0, OffsetY = 0, Color = col, Opacity = 1 };
        return e;
    }

    private const string DragFormat = "vse-drag";
    private static object _dragPayload;
    /// <summary>In-app drag after a small move; payload() returns null when nothing can be dragged.</summary>
    public static void DragSource(Control e, Func<object> payload)
    {
        Point down = default; bool armed = false;
        e.AddHandler(InputElement.PointerPressedEvent, (_, ev) => { if (ev.GetCurrentPoint(e).Properties.IsLeftButtonPressed) { down = ev.GetPosition(e); armed = true; } }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        e.PointerReleased += (_, _) => armed = false;
        e.PointerMoved += async (_, ev) =>
        {
            if (!armed || !ev.GetCurrentPoint(e).Properties.IsLeftButtonPressed) return;
            var p = ev.GetPosition(e);
            if (Math.Abs(p.X - down.X) + Math.Abs(p.Y - down.Y) < 6) return;
            armed = false;
            var data = payload(); if (data == null) return;
            _dragPayload = data;
            var dobj = new DataObject(); dobj.Set(DragFormat, "1");
            try { await DragDrop.DoDragDrop(ev, dobj, DragDropEffects.Move); } finally { _dragPayload = null; }
        };
    }
    public static void DropTarget(Control e, Action<object> drop)
    {
        DragDrop.SetAllowDrop(e, true);
        e.AddHandler(DragDrop.DragOverEvent, (_, ev) => { ev.DragEffects = ev.Data.Contains(DragFormat) ? DragDropEffects.Move : DragDropEffects.None; ev.Handled = true; });
        e.AddHandler(DragDrop.DropEvent, (_, ev) => { if (ev.Data.Contains(DragFormat) && _dragPayload is { } d) { _dragPayload = null; drop(d); } });
    }

    private static TopLevel Top => Dialog.Owner;
    /// <summary>Native save dialog; pattern like "*.fch".</summary>
    public static void SaveFile(string suggested, string label, string pattern, Action<string> done) => Dispatcher.UIThread.Post(async () =>
    {
        if (Top == null) return;
        var f = await Top.StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
        {
            SuggestedFileName = suggested, DefaultExtension = System.IO.Path.GetExtension(pattern).TrimStart('.'),
            FileTypeChoices = new[] { new Avalonia.Platform.Storage.FilePickerFileType(label) { Patterns = new[] { pattern } } },
        });
        var p = f?.TryGetLocalPath(); if (p != null) done(p);
    });
    public static void OpenFile(string label, string pattern, Action<string> done) => Dispatcher.UIThread.Post(async () =>
    {
        if (Top == null) return;
        var fs = await Top.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = new[] { new Avalonia.Platform.Storage.FilePickerFileType(label) { Patterns = new[] { pattern } }, Avalonia.Platform.Storage.FilePickerFileTypes.All },
        });
        var p = fs.Count > 0 ? fs[0].TryGetLocalPath() : null; if (p != null) done(p);
    });
    public static void CopyText(string t) { try { _ = Top?.Clipboard?.SetTextAsync(t); } catch { } }
    /// <summary>Custom data viewer; save == null makes it read-only.</summary>
    public static void ViewText(string title, string raw, Action<string> save) => Dialog.TextViewer(title, raw, save);
    /// <summary>Open a folder in the file manager.</summary>
    public static void OpenPath(string path)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(OperatingSystem.IsWindows() ? "explorer.exe" : "xdg-open", path) { UseShellExecute = false }); } catch { }
    }
    /// <summary>Delete a backup folder (no portable recycle bin on Linux; backups are the editor's own copies).</summary>
    public static void Trash(string dir) => Directory.Delete(dir, true);
}

/// <summary>HUD panel border with glowing corner brackets (drawn by an overlay, because Border.Render is sealed in Avalonia).</summary>
public class HudBorder : Border
{
    public Color Accent { get; set; } = Color.FromRgb(63, 224, 255);
    public bool Strong { get; set; }
    /// <summary>Sets the content (call after Padding/BorderThickness are set): content plus the corner overlay.</summary>
    public HudBorder With(Control child) { Child = new HudWrap(child, this); return this; }

    private sealed class HudWrap : Panel
    {
        public readonly Control Inner;
        public HudWrap(Control inner, HudBorder owner)
        {
            Inner = inner;
            if (inner != null) Children.Add(inner);
            var p = owner.Padding; var t = owner.BorderThickness;
            Children.Add(new HudCorners(owner) { IsHitTestVisible = false, Margin = new Thickness(-(p.Left + t.Left), -(p.Top + t.Top), -(p.Right + t.Right), -(p.Bottom + t.Bottom)) });
        }
    }

    private sealed class HudCorners : Control
    {
        private readonly HudBorder _o;
        public HudCorners(HudBorder o) { _o = o; }

        public override void Render(DrawingContext dc)
        {
            double w = Bounds.Width, h = Bounds.Height, k = Math.Min(14, Math.Min(w, h) / 4);
            if (w < 20 || h < 20) return;
            var a = _o.Accent;
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(_o.Strong ? (byte)230 : (byte)150, a.R, a.G, a.B)), 1.6);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                void L(Point p1, Point m, Point p2) { c.BeginFigure(p1, false); c.LineTo(m); c.LineTo(p2); c.EndFigure(false); }
                double o = 0.8;
                L(new Point(o, k), new Point(o, o), new Point(k, o));
                L(new Point(w - k, o), new Point(w - o, o), new Point(w - o, k));
                L(new Point(w - o, h - k), new Point(w - o, h - o), new Point(w - k, h - o));
                L(new Point(k, h - o), new Point(o, h - o), new Point(o, h - k));
            }
            dc.DrawGeometry(null, pen, g);
            dc.DrawRectangle(Ui.Grad(Color.FromArgb(_o.Strong ? (byte)90 : (byte)45, a.R, a.G, a.B), Color.FromArgb(0, a.R, a.G, a.B), 0), null, new Rect(k + 4, 0.5, Math.Max(0, w * 0.45), 1));
        }
    }
}

/// <summary>Responsive grid: as many equal columns as fit MinItemWidth, rows sized to the tallest item.</summary>
public sealed class AdaptiveGrid : Panel
{
    public double MinItemWidth { get; set; } = 320;
    public double Gap { get; set; } = 14;
    public int MaxColumns { get; set; } = 6;

    private int Cols(double width) => Math.Max(1, Math.Min(MaxColumns, (int)((width + Gap) / (MinItemWidth + Gap))));

    protected override Size MeasureOverride(Size avail)
    {
        double width = double.IsInfinity(avail.Width) ? MinItemWidth * 2 : avail.Width;
        int cols = Cols(width);
        double cw = (width - Gap * (cols - 1)) / cols, total = 0, rowH = 0;
        int i = 0;
        foreach (var c in Children)
        {
            c.Measure(new Size(cw, double.PositiveInfinity));
            rowH = Math.Max(rowH, c.DesiredSize.Height);
            if (++i % cols == 0) { total += rowH + Gap; rowH = 0; }
        }
        if (i % cols != 0) total += rowH; else if (i > 0) total -= Gap;
        return new Size(width, Math.Max(0, total));
    }

    protected override Size ArrangeOverride(Size final)
    {
        int cols = Cols(final.Width);
        double cw = (final.Width - Gap * (cols - 1)) / cols, y = 0;
        var kids = Children.ToList();
        for (int r = 0; r < kids.Count; r += cols)
        {
            var row = kids.Skip(r).Take(cols).ToList();
            double h = row.Max(k => k.DesiredSize.Height);
            for (int c = 0; c < row.Count; c++) row[c].Arrange(new Rect(c * (cw + Gap), y, cw, h));
            y += h + Gap;
        }
        return final;
    }
}
