using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using VSE.Core;

namespace VSE.UI;

/// <summary>Content left, editor right. When the window is too narrow the editor moves below the content instead of squeezing it.</summary>
public sealed class SplitPanel : Panel
{
    private const double Gap = 16, MinLeft = 190;
    private bool _stacked;
    protected override Size MeasureOverride(Size available)
    {
        UIElement left = Children[0], right = Children[1];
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
        UIElement left = Children[0], right = Children[1];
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
        foreach (UIElement c in Children)
        {
            c.Measure(new Size(Math.Max(0, available.Width - used), available.Height));
            used += c.DesiredSize.Width; height = Math.Max(height, c.DesiredSize.Height);
        }
        return new Size(used, height);
    }
}

/// <summary>Code-first UI factory. Everything inherits the dark styles from App.xaml.</summary>
public static class Ui
{
    public static Brush R(string key) => (Brush)Application.Current.Resources[key];
    public static FontFamily Font(string key) => (FontFamily)Application.Current.Resources[key];
    public static SolidColorBrush B(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    public static SolidColorBrush B(Color c, byte alpha) => B(Color.FromArgb(alpha, c.R, c.G, c.B));
    public static Color Hex(string h) => (Color)ColorConverter.ConvertFromString(h);

    public static readonly Color AccentC = Hex("#F2A23A");
    public static readonly Color LeafC = Hex("#4CD685");
    public static readonly Color InfoC = Hex("#5CC8FF");
    public static readonly Color DangerC = Hex("#FF5A6E");
    public static readonly Color GoldC = Hex("#FFD84D");
    public static readonly Color PinkC = Hex("#FF7FB0");
    public static readonly Color PurpleC = Hex("#C38CFF");
    public static readonly Color NeonC = Hex("#4FD8FF");

    // ---------------- text ----------------

    public static TextBlock Text(string s, double size = 13, Brush fg = null, FontWeight? w = null, bool wrap = false)
        => new()
        {
            Text = s,
            FontSize = size,
            Foreground = fg ?? R("Text"),
            FontWeight = w ?? FontWeights.Normal,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };

    public static TextBlock Dim(string s, double size = 12, bool wrap = false) => Text(s, size, R("TextDim"), null, wrap);
    public static TextBlock Mute(string s, double size = 11, bool wrap = false) => Text(s, size, R("TextMute"), null, wrap);

    public static TextBlock Display(string s, double size, Brush fg = null)
    {
        var t = Text(s, size, fg, FontWeights.SemiBold);
        t.FontFamily = Font("DisplayFont");
        return t;
    }

    private static readonly Dictionary<string, ImageSource> GameIcons = new();

    /// <summary>Forget loaded sprites (after the game assets were (re)loaded).</summary>
    public static void ResetImages() => GameIcons.Clear();

    /// <summary>Icon sprite read from the player's game installation (see GameAssets). Null when not available.</summary>
    public static ImageSource GameImage(string name)
    {
        if (GameIcons.TryGetValue(name, out var img)) return img;
        var path = GameAssets.IconPath(name);
        if (path == null) return null; // not cached: the game may still be loading
        try
        {
            var bi = new System.Windows.Media.Imaging.BitmapImage();
            bi.BeginInit();
            bi.UriSource = new Uri(path);
            bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bi.EndInit();
            bi.Freeze();
            img = bi;
        }
        catch { img = null; }
        GameIcons[name] = img;
        return img;
    }

    /// <summary>
    /// Glyph keys: "#Name" = game silhouette icon tinted with the foreground, "$Name" = full-colour game icon,
    /// "@name" = vector icon, anything else = Segoe Fluent Icons character.
    /// </summary>
    public static FrameworkElement Icon(string glyph, double size = 16, Brush fg = null)
    {
        if (glyph != null && glyph.Length > 1 && (glyph[0] == '#' || glyph[0] == '$') && GameImage(glyph[1..]) is ImageSource src)
        {
            double s = size * 1.3;
            if (glyph[0] == '$')
                return new Image { Source = src, Width = s, Height = s, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var rect = new Rectangle { Width = s, Height = s, OpacityMask = new ImageBrush(src) { Stretch = Stretch.Uniform }, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            if (fg != null) rect.Fill = fg;
            else rect.SetBinding(Shape.FillProperty,
                new System.Windows.Data.Binding { Path = new PropertyPath(System.Windows.Documents.TextElement.ForegroundProperty), RelativeSource = System.Windows.Data.RelativeSource.Self });
            return rect;
        }
        if (glyph != null && glyph.Length > 1 && (glyph[0] == '#' || glyph[0] == '$')) glyph = IconData.FallbackFor(glyph[1..]); // game not available → own vector
        if (glyph != null && IconData.Vectors.TryGetValue(glyph, out var data))
        {
            var path = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(data),
                StrokeThickness = 1.9,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
            };
            if (fg != null) path.Stroke = fg;
            else path.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,
                new System.Windows.Data.Binding { Path = new PropertyPath(System.Windows.Documents.TextElement.ForegroundProperty), RelativeSource = System.Windows.Data.RelativeSource.Self });
            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(path);
            return new Viewbox
            {
                Width = size * 1.15,
                Height = size * 1.15,
                Child = canvas,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
        }
        return new TextBlock
        {
            Text = glyph,
            FontFamily = Font("Icons"),
            FontSize = size,
            Foreground = fg ?? R("Text"),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
    }

    /// <summary>Hexagonal HUD tile with a soft accent gradient and an icon.</summary>
    public static Border IconTile(string glyph, Color accent, double size = 40, double iconSize = 18)
    {
        double s = size;
        var hex = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(FormattableString.Invariant($"M{s / 2},0.5 L{s - 1.5},{s * 0.26} L{s - 1.5},{s * 0.74} L{s / 2},{s - 0.5} L1.5,{s * 0.74} L1.5,{s * 0.26} Z")),
            Fill = new LinearGradientBrush(Color.FromArgb(75, accent.R, accent.G, accent.B), Color.FromArgb(14, accent.R, accent.G, accent.B), 60),
            Stroke = B(accent, 120),
            StrokeThickness = 1,
        };
        var g = new Grid { Width = s, Height = s };
        g.Children.Add(hex);
        var ic = Icon(glyph, iconSize, B(accent));
        g.Children.Add(ic);
        return new Border { Width = s, Height = s, Child = g, VerticalAlignment = VerticalAlignment.Center };
    }

    // ---------------- containers ----------------

    /// <summary>HUD panel: translucent dark glass, hairline border and glowing corner brackets.</summary>
    public static Border Card(UIElement child, Thickness? pad = null, Color? accent = null)
    {
        var b = new HudBorder
        {
            Accent = accent ?? Hex("#4FD8FF"),
            Strong = accent != null,
            Background = new LinearGradientBrush(Color.FromArgb(235, 15, 21, 31), Color.FromArgb(235, 10, 14, 21), 90),
            BorderBrush = accent is Color a ? B(a, 55) : R("LineSoft"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = pad ?? new Thickness(18),
            Child = child,
        };
        return b;
    }

    public static StackPanel Stack(params UIElement[] kids) => Stack(Orientation.Vertical, kids);

    public static StackPanel Stack(Orientation o, params UIElement[] kids)
    {
        var s = new StackPanel { Orientation = o };
        foreach (var k in kids) if (k != null) s.Children.Add(k);
        return s;
    }

    /// <summary>Like Row, but continues in the next line when there is not enough width.</summary>
    public static WrapPanel WrapRow(params UIElement[] kids)
    {
        var w = new WrapPanel();
        foreach (var k in kids) if (k != null) w.Children.Add(k);
        return w;
    }

    public static StackPanel Row(params UIElement[] kids)
    {
        var s = new RowPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var k in kids) if (k != null) s.Children.Add(k);
        return s;
    }

    public static T M<T>(this T e, double l, double t, double r, double b) where T : FrameworkElement { e.Margin = new Thickness(l, t, r, b); return e; }
    public static T M<T>(this T e, double all) where T : FrameworkElement { e.Margin = new Thickness(all); return e; }
    public static T Tip<T>(this T e, string tip) where T : FrameworkElement { if (!string.IsNullOrEmpty(tip)) e.ToolTip = tip; return e; }
    public static T HA<T>(this T e, HorizontalAlignment h) where T : FrameworkElement { e.HorizontalAlignment = h; return e; }
    public static T W<T>(this T e, double w) where T : FrameworkElement { e.Width = w; return e; }

    /// <summary>Two columns: content stretches, trailing item sits right.</summary>
    public static Grid Split(UIElement left, UIElement right, double gap = 12)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (left != null) g.Children.Add(left);
        if (right != null) { Grid.SetColumn(right, 1); if (right is FrameworkElement fe) fe.Margin = new Thickness(gap, 0, 0, 0); g.Children.Add(right); }
        return g;
    }

    public static Grid Columns(params (UIElement el, double star)[] cols)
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

    public static Border Divider(double top = 12, double bottom = 12) => new()
    {
        Height = 1,
        Background = R("LineSoft"),
        Margin = new Thickness(0, top, 0, bottom),
    };

    public static UIElement Section(string title, string sub = null, UIElement trailing = null)
    {
        var bar = new Border { Width = 3, Height = 18, Background = R("AccentGrad"), Margin = new Thickness(0, 2, 10, 0), VerticalAlignment = VerticalAlignment.Top };
        var t = Display(title.ToUpper(Loc.Cur), 17);
        var line = new Border { Height = 1, Margin = new Thickness(14, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            Background = new LinearGradientBrush(Color.FromArgb(110, 63, 224, 255), Color.FromArgb(0, 63, 224, 255), 0) };
        var head = Columns((Row(bar, t), 0), (line, 1));
        var s = Stack(head, sub != null ? Dim(sub, 12.5, true).M(13, 3, 0, 0) : null);
        return Split(s, trailing).M(2, 28, 2, 12);
    }

    public static Border Chip(string text, Color c, string glyph = null)
    {
        var row = Row();
        if (glyph != null) row.Children.Add(Icon(glyph, 11, B(c)).M(0, 0, 6, 0));
        row.Children.Add(Text(text, 11.5, B(c), FontWeights.SemiBold));
        return new Border
        {
            Background = B(c, 28),
            BorderBrush = B(c, 70),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(9, 3, 10, 3),
            Child = row,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
    }

    // ---------------- buttons ----------------

    public static Button Btn(string text, Action click, string glyph = null, string style = null, string tip = null)
    {
        var content = Row();
        if (glyph != null) content.Children.Add(Icon(glyph, 13).M(0, 0, text.Length > 0 ? 8 : 0, 0));
        if (text.Length > 0) content.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        // icons inherit the button foreground
        foreach (var t in content.Children.OfType<TextBlock>()) t.ClearValue(TextBlock.ForegroundProperty);
        var b = new Button { Content = content };
        if (style != null && Application.Current.TryFindResource(style) is Style st) b.Style = st;
        b.Click += (_, _) => click();
        if (tip != null) b.ToolTip = tip;
        return b;
    }

    public static Button Accent(string text, Action click, string glyph = null) => Btn(text, click, glyph, "AccentButton");
    public static Button Ghost(string text, Action click, string glyph = null, string tip = null) => Btn(text, click, glyph, "GhostButton", tip);

    // ---------------- inputs ----------------

    public static CheckBox Toggle(string label, bool value, Action<bool> set)
    {
        var c = new CheckBox { IsChecked = value, Content = label == null ? null : Text(label, 13) };
        c.Checked += (_, _) => set(true);
        c.Unchecked += (_, _) => set(false);
        return c;
    }

    /// <summary>Numeric text box: commits on Enter / focus loss, mouse wheel steps, red border while invalid.</summary>
    public static TextBox Num(double value, Action<double> set, double min = double.MinValue, double max = double.MaxValue, int decimals = 0, double width = 130, double step = 1)
    {
        var ci = Loc.Cur;
        string Fmt(double v) => v.ToString(decimals == 0 ? "#,0" : "#,0." + new string('#', decimals), ci);
        var tb = new TextBox { Text = Fmt(value), Width = width, TextAlignment = TextAlignment.Right, FontFamily = new FontFamily("Cascadia Mono, Consolas") };
        double current = value;
        bool Parse(out double v)
        {
            var s = tb.Text.Trim().Replace(" ", "").Replace(" ", "");
            if (double.TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, ci, out v)) return true;
            return double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }
        void Commit()
        {
            if (!Parse(out var v)) { tb.BorderBrush = R("Danger"); return; }
            tb.ClearValue(Control.BorderBrushProperty);
            v = Math.Clamp(Math.Round(v, decimals), min, max);
            tb.Text = Fmt(v);
            if (v != current) { current = v; set(v); }
        }
        tb.LostKeyboardFocus += (_, _) => Commit();
        tb.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Commit(); tb.SelectAll(); } };
        tb.TextChanged += (_, _) => { if (Parse(out _)) tb.ClearValue(Control.BorderBrushProperty); else tb.BorderBrush = R("Danger"); };
        tb.PreviewMouseWheel += (_, e) =>
        {
            if (!tb.IsKeyboardFocusWithin) return;
            if (!Parse(out var v)) return;
            double s = step * (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1);
            tb.Text = Fmt(Math.Clamp(v + (e.Delta > 0 ? s : -s), min, max));
            Commit();
            e.Handled = true;
        };
        tb.GotKeyboardFocus += (_, _) => tb.Dispatcher.BeginInvoke(tb.SelectAll);
        return tb;
    }

    public static TextBox TextField(string value, Action<string> set, double width = 200)
    {
        var tb = new TextBox { Text = value ?? "", Width = width };
        tb.LostKeyboardFocus += (_, _) => { if (tb.Text != value) { value = tb.Text; set(tb.Text); } };
        tb.KeyDown += (_, e) => { if (e.Key == Key.Enter) Keyboard.ClearFocus(); };
        return tb;
    }

    /// <summary>Slider + live value label.</summary>
    public static Grid SliderRow(double value, double min, double max, Action<double> set, int decimals = 0, string suffix = "", double tick = 0)
    {
        var s = new Slider { Minimum = min, Maximum = max, Value = value, VerticalAlignment = VerticalAlignment.Center };
        if (tick > 0) { s.TickFrequency = tick; s.IsSnapToTickEnabled = true; }
        var lbl = Text("", 13, R("Accent"), FontWeights.SemiBold);
        lbl.FontFamily = new FontFamily("Cascadia Mono, Consolas");
        lbl.TextAlignment = TextAlignment.Right;
        lbl.Width = 70;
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
            var rb = new RadioButton { Content = label, GroupName = group, Style = (Style)Application.Current.Resources["Segment"], IsChecked = Equals(v, current) };
            var val = v;
            rb.Checked += (_, _) => set(val);
            panel.Children.Add(rb);
        }
        return new Border
        {
            Background = B(Hex("#080C13")),
            BorderBrush = R("Line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(1),
            Child = panel,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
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

    /// <summary>Label on top, editor below — used in forms.</summary>
    public static StackPanel Field(string label, UIElement editor, string hint = null)
    {
        if (editor is FrameworkElement fe && double.IsNaN(fe.Width) == false) fe.HorizontalAlignment = HorizontalAlignment.Left;
        if (editor is Border or StackPanel) ((FrameworkElement)editor).HorizontalAlignment = HorizontalAlignment.Left;
        var s = Stack(Mute(label.ToUpperInvariant(), 10.5).M(0, 0, 0, 5), editor);
        if (hint != null) s.Children.Add(Mute(hint, 11, true).M(0, 4, 0, 0));
        s.Margin = new Thickness(0, 0, 0, 14);
        return s;
    }

    /// <summary>Label left, editor right — used in setting lists.</summary>
    public static FrameworkElement SettingRow(string label, UIElement editor, string hint = null, string glyph = null)
    {
        var left = Row();
        if (glyph != null) left.Children.Add(Icon(glyph, 15, R("TextDim")).M(0, 0, 12, 0));
        left.Children.Add(Stack(Text(label, 13.5), hint != null ? Mute(hint, 11.5, true) : null));
        var g = new SplitPanel { Margin = new Thickness(0, 7, 0, 7) };
        g.Children.Add(left); g.Children.Add(editor);
        return g;
    }

    // ---------------- visuals ----------------

    /// <summary>Clickable level pills: click a pill to set that level, click the first lit pill again to go to 0.</summary>
    public static FrameworkElement Pips(int level, int max, Color accent, Action<int> set)
    {
        double w = max <= 1 ? 26 : max <= 5 ? 20 : max <= 8 ? 15 : 11;
        var panel = new WrapPanel { MaxWidth = 10 * (w + 3) + 1, VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent, Cursor = Cursors.Hand }; // ten per row
        var pills = new List<Border>();
        int cur = level;
        void Paint(int upto, bool hover)
        {
            for (int i = 0; i < pills.Count; i++)
            {
                bool on = i < upto;
                pills[i].Background = on
                    ? (hover ? B(accent, 150) : new LinearGradientBrush(Color.FromArgb(255, (byte)Math.Min(255, accent.R + 30), (byte)Math.Min(255, accent.G + 30), (byte)Math.Min(255, accent.B + 30)), accent, 90))
                    : B(Hex("#1C2738"));
            }
        }
        for (int i = 0; i < max; i++)
        {
            int target = i + 1;
            var p = new Border { Width = w, Height = 8, CornerRadius = new CornerRadius(4) };
            var area = new Border { Child = p, Background = Brushes.Transparent, Padding = new Thickness(0, 8, 3, 8) }; // the thin pill alone is hard to hit
            area.MouseEnter += (_, _) => Paint(target, true);
            area.MouseLeftButtonUp += (_, e) =>
            {
                int nv = (target == cur && target == 1) ? 0 : target;
                cur = nv;
                set(nv);
                Paint(cur, false);
                e.Handled = true;
            };
            pills.Add(p);
            panel.Children.Add(area);
        }
        panel.MouseLeave += (_, _) => Paint(cur, false);
        Paint(cur, false);
        return panel;
    }

    /// <summary>Animated number for hero sections.</summary>
    public static TextBlock CountUp(double target, Func<double, string> fmt, double size, Brush fg = null)
    {
        var t = Display(fmt(0), size, fg);
        var start = DateTime.Now;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += (_, _) =>
        {
            double k = Math.Min(1, (DateTime.Now - start).TotalMilliseconds / 700);
            double e = 1 - Math.Pow(1 - k, 3);
            t.Text = fmt(target * e);
            if (k >= 1) timer.Stop();
        };
        t.Loaded += (_, _) => timer.Start();
        t.Unloaded += (_, _) => timer.Stop();
        return t;
    }

    public static ProgressBar Bar(double value, double max, Brush fg = null, double h = 6)
    {
        var p = new ProgressBar { Minimum = 0, Maximum = Math.Max(max, 0.0001), Value = Math.Clamp(value, 0, Math.Max(max, 0.0001)), Height = h };
        if (fg != null) p.Foreground = fg;
        return p;
    }

    public static Brush Grad(Color a, Color b, double angle = 0) => new LinearGradientBrush(a, b, angle);
    public static Brush Radial(Color inner, Color outer) => new RadialGradientBrush(inner, outer);

    // ---------------- platform-neutral helpers (the Avalonia build has the same API) ----------------

    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas");

    /// <summary>Things pages may ask of the main window.</summary>
    public interface IHost { void ChooseGameFolder(); void ChooseModFolder(); }
    public static IHost Host { get; set; }

    public static void OnClick(UIElement e, Action a) => e.MouseLeftButtonUp += (_, ev) => { a(); ev.Handled = true; };
    public static void OnRightClick(UIElement e, Action a) => e.MouseRightButtonUp += (_, ev) => { a(); ev.Handled = true; };
    public static void OnWheel(UIElement e, Action<int> a) => e.MouseWheel += (_, ev) => { a(ev.Delta > 0 ? 1 : -1); ev.Handled = true; };
    public static T Hand<T>(this T e) where T : FrameworkElement { e.Cursor = Cursors.Hand; return e; }
    public static void Show(UIElement e, bool visible) => e.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    public static bool IsShown(UIElement e) => e.Visibility == Visibility.Visible;
    public static void Rotate(FrameworkElement e, double deg) { e.RenderTransformOrigin = new Point(0.5, 0.5); e.RenderTransform = new RotateTransform(deg); }
    public static object EventSource(RoutedEventArgs e) => e.OriginalSource;
    public static void Post(Action a) => Application.Current.Dispatcher.BeginInvoke(a);

    /// <summary>Makes <paramref name="e"/> fill the visible page height below its top (at least <paramref name="min"/>), also after the window is resized.</summary>
    private static readonly Dictionary<(double, double), double> LastHeight = new();
    public static void FillHeight(FrameworkElement e, double bottom, double min)
    {
        if (LastHeight.TryGetValue((bottom, min), out var last)) e.Height = last; // right from the start when the page is rebuilt
        ScrollViewer sv = null;
        void Fit()
        {
            if (sv == null || !e.IsLoaded) return;
            try
            {
                // add up the layout positions: a transform would include the fade-in, which still holds the page a little lower
                double top = sv.VerticalOffset;
                for (DependencyObject d = e; d is Visual v && d != sv; d = VisualTreeHelper.GetParent(d)) top += VisualTreeHelper.GetOffset(v).Y;
                double h = Math.Max(min, Math.Floor(sv.ViewportHeight - top - bottom));
                if (Math.Abs(h - e.Height) > 1 || double.IsNaN(e.Height)) e.Height = h;
                LastHeight[(bottom, min)] = h;
            }
            catch { }
        }
        SizeChangedEventHandler onSize = (_, _) => e.Dispatcher.BeginInvoke(Fit, System.Windows.Threading.DispatcherPriority.Loaded); // after the layout pass, the viewport height is still the old one here
        e.Loaded += (_, _) =>
        {
            DependencyObject p = VisualTreeHelper.GetParent(e);
            while (p != null && p is not ScrollViewer) p = VisualTreeHelper.GetParent(p);
            sv = p as ScrollViewer;
            if (sv != null) { sv.SizeChanged -= onSize; sv.SizeChanged += onSize; e.Dispatcher.BeginInvoke(Fit, System.Windows.Threading.DispatcherPriority.Loaded); }
        };
        e.Unloaded += (_, _) => { if (sv != null) sv.SizeChanged -= onSize; sv = null; };
    }

    /// <summary>Commit a text box on focus loss or Enter.</summary>
    public static void OnCommit(Control c, Action commit)
    {
        c.LostKeyboardFocus += (_, _) => commit();
        c.KeyDown += (_, e) => { if (e.Key == Key.Enter) { commit(); Keyboard.ClearFocus(); } };
    }

    public static void OnToggled(System.Windows.Controls.Primitives.ToggleButton t, Action<bool> a)
    {
        t.Checked += (_, _) => a(true);
        t.Unchecked += (_, _) => a(false);
    }

    /// <summary>Red border while a text box holds an invalid value.</summary>
    public static void MarkError(Control c, bool error) { if (error) c.BorderBrush = R("Danger"); else c.ClearValue(Control.BorderBrushProperty); }

    /// <summary>Editable drop-down with suggestions; commit gets the typed or picked text.</summary>
    public static Control EditableCombo(IEnumerable<string> suggestions, string value, Action<string> commit, double width)
    {
        var cb = new ComboBox { IsEditable = true, Width = width, Text = value };
        foreach (var o in suggestions) cb.Items.Add(o);
        cb.Text = value;
        string last = value;
        void Commit() { if (cb.Text != last) { last = cb.Text; commit(cb.Text.Trim()); } }
        cb.LostKeyboardFocus += (_, _) => Commit();
        cb.SelectionChanged += (_, _) => cb.Dispatcher.BeginInvoke(Commit);
        return cb;
    }

    public static void OnHover(UIElement e, Action enter, Action leave) { e.MouseEnter += (_, _) => enter(); e.MouseLeave += (_, _) => leave(); }
    /// <summary>Left click that reports whether Shift was held.</summary>
    public static void OnClickShift(UIElement e, Action<bool> a) => e.MouseLeftButtonUp += (_, ev) => { a(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)); ev.Handled = true; };
    public static void OnEnter(Control c, Action a) => c.KeyDown += (_, e) => { if (e.Key == Key.Enter) a(); };
    /// <summary>Soft outer glow (drop shadow without offset).</summary>
    public static T Glow<T>(this T e, Color c, double blur, double opacity = 1) where T : UIElement
    { e.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = blur, ShadowDepth = 0, Color = c, Opacity = opacity }; return e; }

    private const string DragFormat = "vse-drag";
    /// <summary>Start an in-app drag after a small mouse move; payload() returns null when nothing can be dragged.</summary>
    public static void DragSource(FrameworkElement e, Func<object> payload)
    {
        Point down = default; bool armed = false;
        e.PreviewMouseLeftButtonDown += (_, ev) => { down = ev.GetPosition(e); armed = true; };
        e.MouseLeftButtonUp += (_, _) => armed = false;
        e.MouseMove += (_, ev) =>
        {
            if (!armed || ev.LeftButton != MouseButtonState.Pressed) return;
            var p = ev.GetPosition(e);
            if (Math.Abs(p.X - down.X) + Math.Abs(p.Y - down.Y) < 6) return;
            armed = false;
            var data = payload(); if (data == null) return;
            DragDrop.DoDragDrop(e, new DataObject(DragFormat, data), DragDropEffects.Move);
        };
    }
    public static void DropTarget(FrameworkElement e, Action<object> drop)
    {
        e.AllowDrop = true;
        e.DragOver += (_, ev) => { ev.Effects = ev.Data.GetDataPresent(DragFormat) ? DragDropEffects.Move : DragDropEffects.None; ev.Handled = true; };
        e.Drop += (_, ev) => { if (ev.Data.GetData(DragFormat) is { } d) drop(d); };
    }

    /// <summary>Native save dialog; pattern like "*.fch".</summary>
    public static void SaveFile(string suggested, string label, string pattern, Action<string> done)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { FileName = suggested, Filter = $"{label} ({pattern})|{pattern}" };
        if (dlg.ShowDialog() == true) done(dlg.FileName);
    }
    public static void OpenFile(string label, string pattern, Action<string> done)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = $"{label} ({pattern})|{pattern}" };
        if (dlg.ShowDialog() == true) done(dlg.FileName);
    }
    /// <summary>Button dialog; index of the clicked button (0 = primary) or -1.</summary>
    public static void Choose(string title, string text, string[] buttons, Action<int> done) => done(Dialog.Choice(Application.Current.MainWindow, title, text, buttons));
    public static void CopyText(string t) { try { Clipboard.SetText(t); } catch { } }
    /// <summary>Custom data viewer; save == null makes it read-only.</summary>
    public static void ViewText(string title, string raw, Action<string> save) => Dialog.TextViewer(Application.Current.MainWindow, title, raw, save);
    /// <summary>Open a folder in the file manager.</summary>
    public static void OpenPath(string path) { try { System.Diagnostics.Process.Start("explorer.exe", path); } catch { } }
    /// <summary>Move a folder to the recycle bin.</summary>
    public static void Trash(string dir) => Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(dir, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);

    /// <summary>Yes/no question; runs onYes when confirmed.</summary>
    public static void Confirm(string title, string text, string yes, Action onYes)
    {
        if (Dialog.Ask(Application.Current.MainWindow, title, text, yes)) onYes();
    }

    /// <summary>Circular progress ring.</summary>
    public static FrameworkElement Ring(double fraction, double size, Color c, UIElement center)
    {
        var g = new Grid { Width = size, Height = size };
        g.Children.Add(new Ellipse { Stroke = B(Hex("#1A2333")), StrokeThickness = 8 });
        fraction = Math.Clamp(fraction, 0, 0.9999);
        double r = (size - 8) / 2, cx = size / 2, cy = size / 2;
        double a = fraction * 2 * Math.PI;
        var fig = new PathFigure { StartPoint = new Point(cx, cy - r), IsClosed = false };
        fig.Segments.Add(new ArcSegment(new Point(cx + r * Math.Sin(a), cy - r * Math.Cos(a)), new Size(r, r), 0, fraction > 0.5, SweepDirection.Clockwise, true));
        if (fraction > 0)
            g.Children.Add(new System.Windows.Shapes.Path
            {
                Data = new PathGeometry(new[] { fig }),
                Stroke = new LinearGradientBrush(Color.FromRgb((byte)Math.Min(255, c.R + 40), (byte)Math.Min(255, c.G + 40), (byte)Math.Min(255, c.B + 40)), c, 45),
                StrokeThickness = 8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
            });
        if (center != null) g.Children.Add(center);
        return g;
    }

    /// <summary>Donut chart: one arc per part, small gaps between them, the tip on hover.</summary>
    public static FrameworkElement Donut(IReadOnlyList<(double Value, Color Color, string Tip)> parts, double size, double thick, UIElement center)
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
            fig.Segments.Add(new ArcSegment(On(b), new Size(r, r), 0, b - a > Math.PI, SweepDirection.Clockwise, true));
            var arc = new System.Windows.Shapes.Path { Data = new PathGeometry(new[] { fig }), Stroke = B(color), StrokeThickness = thick };
            OnHover(arc, () => arc.Opacity = 0.75, () => arc.Opacity = 1);
            g.Children.Add(arc.Tip(tip));
        }
        if (center != null) g.Children.Add(center);
        return g;
    }

    public static void FadeIn(UIElement e, double dy = 10, int delayMs = 0)
    {
        e.Opacity = 0;
        var tt = new TranslateTransform(0, dy);
        e.RenderTransform = tt;
        var d = new Duration(TimeSpan.FromMilliseconds(320));
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var fade = new DoubleAnimation(0, 1, d) { BeginTime = TimeSpan.FromMilliseconds(delayMs), EasingFunction = ease };
        var move = new DoubleAnimation(dy, 0, d) { BeginTime = TimeSpan.FromMilliseconds(delayMs), EasingFunction = ease };
        e.BeginAnimation(UIElement.OpacityProperty, fade);
        tt.BeginAnimation(TranslateTransform.YProperty, move);
    }
}

/// <summary>Responsive grid: as many equal columns as fit MinItemWidth, rows sized to the tallest item.</summary>
public sealed class HudBorder : Border
{
    public Color Accent { get; set; } = Color.FromRgb(63, 224, 255);
    public bool Strong { get; set; }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth, h = ActualHeight, k = Math.Min(14, Math.Min(w, h) / 4);
        if (w < 20 || h < 20) return;
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(Strong ? (byte)230 : (byte)150, Accent.R, Accent.G, Accent.B)), 1.6);
        pen.Freeze();
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            void L(Point a, Point m, Point b) { c.BeginFigure(a, false, false); c.LineTo(m, true, false); c.LineTo(b, true, false); }
            double o = 0.8;
            L(new Point(o, k), new Point(o, o), new Point(k, o));
            L(new Point(w - k, o), new Point(w - o, o), new Point(w - o, k));
            L(new Point(w - o, h - k), new Point(w - o, h - o), new Point(w - k, h - o));
            L(new Point(k, h - o), new Point(o, h - o), new Point(o, h - k));
        }
        g.Freeze();
        dc.DrawGeometry(null, pen, g);
        // faint top highlight
        var top = new LinearGradientBrush(Color.FromArgb(Strong ? (byte)90 : (byte)45, Accent.R, Accent.G, Accent.B), Color.FromArgb(0, Accent.R, Accent.G, Accent.B), 0);
        top.Freeze();
        dc.DrawRectangle(top, null, new Rect(k + 4, 0.5, Math.Max(0, w * 0.45), 1));
    }
}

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
        double cw = (width - Gap * (cols - 1)) / cols;
        double total = 0, rowH = 0;
        int i = 0;
        foreach (UIElement c in InternalChildren)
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
        double cw = (final.Width - Gap * (cols - 1)) / cols;
        double y = 0;
        var kids = InternalChildren.Cast<UIElement>().ToList();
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
