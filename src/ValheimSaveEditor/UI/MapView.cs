using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Documents;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using VSE.Core;

namespace VSE.UI;

/// <summary>Zoomable world map: biome render from the game's minimap cache, fog of war from the character, pins and markers.</summary>
public sealed class MapView : Grid
{
    private readonly MapData _map;
    private readonly int _n;
    private readonly float _pix;
    private readonly Image _base = new() { Stretch = Stretch.Fill };
    private readonly Image _fog = new() { Stretch = Stretch.Fill };
    private readonly Canvas _overlay = new() { ClipToBounds = true };
    private readonly Grid _world = new();
    private readonly WriteableBitmap _fogBmp;
    private readonly ScaleTransform _scale = new();
    private readonly TranslateTransform _move = new();
    private readonly Ellipse _brush = new() { Stroke = Brushes.White, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 3, 3 }, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    private Point? _drag; private Point _dragStart; private bool _painting;
    public MapTool Tool = MapTool.Pan;
    private bool _userView; private Point? _lastPaint;
    public int BrushRadius = 20; // map pixels
    public List<MapMarker> Markers = new();
    public List<MapLink> Links = new();
    private readonly List<PlacedMarker> _placed = new();
    private readonly MarkerLayer _layer;
    private readonly Border _tip = new() { IsHitTestVisible = false, Visibility = Visibility.Collapsed, Padding = new Thickness(10, 7, 12, 8), CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(1) };
    private List<MapMarker> _hover = new();
    /// <summary>Zoom and position, kept when the page is rebuilt.</summary>
    public (double Zoom, double X, double Y)? ViewState => _userView ? (_scale.ScaleX, (ActualWidth / 2 - _move.X) / _scale.ScaleX, (ActualHeight / 2 - _move.Y) / _scale.ScaleY) : null;
    /// <summary>Set before the map is shown: opens at this place instead of fitting the whole world.</summary>
    public (double Zoom, double X, double Y)? StartView;
    public event Action ViewChanged;
    public float[] Heights; // optional (from cache) for teleport heights
    public event Action Changed;
    public event Action<Vec3> PinRequested, TeleportRequested, HomeRequested;
    public event Action<Pin> PinClicked;

    public MapView(MapData map, MapRenderer.MapImage img)
    {
        _map = map; _n = map.TexSize; _pix = GameDb.MapPixelSize;
        ClipToBounds = true;
        Background = new SolidColorBrush(Ui.Hex("#071019"));
        Cursor = Cursors.Hand;
        _world.Width = _n; _world.Height = _n;
        _world.HorizontalAlignment = HorizontalAlignment.Left; _world.VerticalAlignment = VerticalAlignment.Top;
        _world.RenderTransform = new TransformGroup { Children = { _scale, _move } };
        RenderOptions.SetBitmapScalingMode(_base, BitmapScalingMode.HighQuality);
        RenderOptions.SetBitmapScalingMode(_fog, BitmapScalingMode.Linear);

        if (img != null && img.Size == _n)
        {
            var bmp = BitmapSource.Create(_n, _n, 96, 96, PixelFormats.Bgra32, null, img.Bgra, _n * 4);
            bmp.Freeze();
            _base.Source = bmp;
            Heights = img.Height;
        }
        else
        {
            // no cache for this world on this PC: draw a stylised ocean grid
            var dg = new DrawingGroup();
            dg.Children.Add(new GeometryDrawing(new RadialGradientBrush(Ui.Hex("#123049"), Ui.Hex("#06111C")), null, new RectangleGeometry(new Rect(0, 0, _n, _n))));
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(40, 79, 216, 255)), 2);
            for (int i = 0; i <= _n; i += 128) { dg.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(i, 0), new Point(i, _n)))); dg.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(0, i), new Point(_n, i)))); }
            dg.Children.Add(new GeometryDrawing(null, new Pen(new SolidColorBrush(Color.FromArgb(120, 242, 162, 58)), 4), new EllipseGeometry(new Point(_n / 2.0, _n / 2.0), 10500 / _pix, 10500 / _pix)));
            _base.Source = new DrawingImage(dg);
        }
        _fogBmp = new WriteableBitmap(_n, _n, 96, 96, PixelFormats.Bgra32, null);
        RedrawFog(0, 0, _n, _n);
        _fog.Source = _fogBmp;
        _world.Children.Add(_base);
        _world.Children.Add(_fog);
        var host = new Canvas();
        host.Children.Add(_world);
        Children.Add(host);
        _layer = new MarkerLayer(this);
        Children.Add(_layer);
        Children.Add(_overlay);
        _overlay.Children.Add(_brush);
        _tip.Background = Ui.B(Ui.Hex("#101826"), 244); _tip.BorderBrush = Ui.B(Ui.NeonC, 110);
        _overlay.Children.Add(_tip);

        SizeChanged += (_, e) =>
        {
            if (StartView is { } v && ActualWidth > 0) { StartView = null; SetView(v); return; }
            if (!_userView && ActualWidth > 0) { Fit(); return; }
            _move.X += (e.NewSize.Width - e.PreviousSize.Width) / 2; _move.Y += (e.NewSize.Height - e.PreviousSize.Height) / 2; // keep the middle in the middle
            Layout();
        };
        PreviewMouseWheel += (_, e) => { Zoom(e.Delta > 0 ? 1.25 : 0.8, e.GetPosition(this)); e.Handled = true; };
        MouseRightButtonDown += (_, e) => { _drag = e.GetPosition(this); _dragStart = _drag.Value; CaptureMouse(); };
        MouseRightButtonUp += (_, _) => { _drag = null; ReleaseMouseCapture(); };
        MouseLeftButtonDown += (_, e) =>
        {
            var pt = e.GetPosition(this);
            if (Tool == MapTool.Pan) { _drag = pt; _dragStart = pt; CaptureMouse(); return; }
            if (Tool is MapTool.Reveal or MapTool.Hide) { _painting = true; _lastPaint = null; CaptureMouse(); Paint(pt); return; }
        };
        MouseLeftButtonUp += (_, e) =>
        {
            var pt = e.GetPosition(this);
            bool click = _drag == null || (pt - _dragStart).Length < 4;
            if (_painting) { _painting = false; ReleaseMouseCapture(); Changed?.Invoke(); return; }
            _drag = null; ReleaseMouseCapture();
            if (click && Tool == MapTool.Pan && MapLayout.Hit(_placed, pt.X, pt.Y).FirstOrDefault(m => m.Pin != null) is { } hit) { PinClicked?.Invoke(hit.Pin); return; }
            if (!click || !InsideMap(pt)) return;
            var w = ScreenToWorld(pt);
            if (Tool == MapTool.Pin) PinRequested?.Invoke(w);
            else if (Tool == MapTool.Teleport) TeleportRequested?.Invoke(w);
            else if (Tool == MapTool.Home) HomeRequested?.Invoke(w);
        };
        MouseMove += (_, e) =>
        {
            var pt = e.GetPosition(this);
            if (_drag is Point d && (e.LeftButton == MouseButtonState.Pressed || e.RightButton == MouseButtonState.Pressed))
            {
                if (pt != d) _userView = true;
                _move.X += pt.X - d.X; _move.Y += pt.Y - d.Y; _drag = pt; Layout();
            }
            if (Tool is MapTool.Reveal or MapTool.Hide)
            {
                double r = BrushRadius * _scale.ScaleX;
                _brush.Width = _brush.Height = r * 2; Canvas.SetLeft(_brush, pt.X - r); Canvas.SetTop(_brush, pt.Y - r);
                _brush.Stroke = Tool == MapTool.Reveal ? new SolidColorBrush(Ui.AccentC) : new SolidColorBrush(Ui.NeonC);
                _brush.Visibility = Visibility.Visible;
                if (_painting) Paint(pt);
            }
            else _brush.Visibility = Visibility.Collapsed;
            Hover(pt);
        };
        MouseLeave += (_, _) => { _brush.Visibility = Visibility.Collapsed; _tip.Visibility = Visibility.Collapsed; _hover.Clear(); };
    }

    public void Fit()
    {
        if (ActualWidth <= 0) return;
        _userView = false; // keeps filling the view until the user zooms or pans
        double s = Math.Min(ActualWidth, ActualHeight) / _n;
        _scale.ScaleX = _scale.ScaleY = s;
        _move.X = (ActualWidth - _n * s) / 2; _move.Y = (ActualHeight - _n * s) / 2;
        Layout();
    }

    public void CenterOn(Vec3 w, double zoom = 0)
    {
        _userView = true;
        if (zoom > 0) _scale.ScaleX = _scale.ScaleY = zoom;
        var (ix, iy) = WorldToImage(w);
        _move.X = ActualWidth / 2 - ix * _scale.ScaleX; _move.Y = ActualHeight / 2 - iy * _scale.ScaleY;
        Layout();
    }

    /// <summary>Restores a <see cref="ViewState"/> (image position in the middle of the view).</summary>
    public void SetView((double Zoom, double X, double Y) v)
    {
        _userView = true;
        _scale.ScaleX = _scale.ScaleY = v.Zoom;
        _move.X = ActualWidth / 2 - v.X * v.Zoom; _move.Y = ActualHeight / 2 - v.Y * v.Zoom;
        Layout();
    }

    /// <summary>Info box with everything under the mouse.</summary>
    private void Hover(Point pt)
    {
        var hits = _drag != null || _painting || Tool is MapTool.Reveal or MapTool.Hide ? new List<MapMarker>() : MapLayout.Hit(_placed, pt.X, pt.Y);
        if (!hits.SequenceEqual(_hover))
        {
            _hover = hits;
            _tip.Visibility = hits.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (hits.Count > 0) { _tip.Child = MapLayout.Tip(hits); _tip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); }
        }
        if (hits.Count == 0) return;
        var sz = _tip.DesiredSize;
        Canvas.SetLeft(_tip, pt.X + 18 + sz.Width > ActualWidth ? Math.Max(0, pt.X - 14 - sz.Width) : pt.X + 18);
        Canvas.SetTop(_tip, Math.Clamp(pt.Y + 14, 0, Math.Max(0, ActualHeight - sz.Height)));
    }

    private void Zoom(double f, Point at)
    {
        _userView = true;
        double ns = Math.Clamp(_scale.ScaleX * f, 0.15, 12);
        f = ns / _scale.ScaleX;
        _move.X = at.X - (at.X - _move.X) * f; _move.Y = at.Y - (at.Y - _move.Y) * f;
        _scale.ScaleX = _scale.ScaleY = ns;
        _hover.Clear(); _tip.Visibility = Visibility.Collapsed; // the markers move away under the mouse
        Layout();
    }

    public (double x, double y) WorldToImage(Vec3 w) => (w.X / _pix + _n / 2.0, _n - (w.Z / _pix + _n / 2.0));
    public Vec3 ScreenToWorld(Point p)
    {
        double ix = (p.X - _move.X) / _scale.ScaleX, iy = (p.Y - _move.Y) / _scale.ScaleY;
        float x = (float)((ix - _n / 2.0) * _pix), z = (float)((_n - iy - _n / 2.0) * _pix);
        return new Vec3(x, HeightAt(x, z), z);
    }

    public float HeightAt(float x, float z)
    {
        if (Heights == null) return 50;
        int px = Math.Clamp((int)Math.Round(x / _pix + _n / 2.0), 0, _n - 1), py = Math.Clamp((int)Math.Round(z / _pix + _n / 2.0), 0, _n - 1);
        return Heights[py * _n + px];
    }

    /// <summary>Paints from the last mouse position to this one, so fast strokes leave no gaps.</summary>
    private void Paint(Point screen)
    {
        var from = _lastPaint ?? screen; _lastPaint = screen;
        double dx = screen.X - from.X, dy = screen.Y - from.Y, step = Math.Max(1, BrushRadius * _scale.ScaleX / 2);
        int n = (int)(Math.Sqrt(dx * dx + dy * dy) / step);
        for (int i = 1; i <= n; i++) PaintDot(new Point(from.X + dx * i / (n + 1), from.Y + dy * i / (n + 1)));
        PaintDot(screen);
    }

    private bool InsideMap(Point p)
    {
        double ix = (p.X - _move.X) / _scale.ScaleX, iy = (p.Y - _move.Y) / _scale.ScaleY;
        return ix >= 0 && iy >= 0 && ix < _n && iy < _n;
    }

    private void PaintDot(Point screen)
    {
        double ix = (screen.X - _move.X) / _scale.ScaleX, iy = (screen.Y - _move.Y) / _scale.ScaleY;
        int cx = (int)ix, cyImg = (int)iy, r = BrushRadius;
        byte v = Tool == MapTool.Reveal ? (byte)1 : (byte)0;
        int x0 = Math.Max(0, cx - r), x1 = Math.Min(_n - 1, cx + r), y0 = Math.Max(0, cyImg - r), y1 = Math.Min(_n - 1, cyImg + r);
        if (x0 > x1 || y0 > y1) return;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                if ((x - cx) * (x - cx) + (y - cyImg) * (y - cyImg) > r * r) continue;
                int gy = _n - 1 - y;
                _map.Explored[gy * _n + x] = v;
                if (v == 0) _map.ExploredOthers[gy * _n + x] = 0;
            }
        RedrawFog(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
    }

    public void RedrawFog(int x0, int y0, int w, int h)
    {
        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int iy = y0 + y, gy = _n - 1 - iy;
            for (int x = 0; x < w; x++)
            {
                int ix = x0 + x, i = gy * _n + ix, d = (y * w + x) * 4;
                if (_map.Explored[i] != 0) continue;
                // deterministic noise so the fog looks like clouds, not a flat sheet
                int hsh = (ix * 73856093) ^ (iy * 19349663); int nse = (hsh >> 8) & 15;
                byte a = _map.ExploredOthers[i] != 0 ? (byte)95 : (byte)(178 + nse * 2);
                byte c = (byte)(18 + nse);
                px[d] = (byte)(c + 14); px[d + 1] = (byte)(c + 8); px[d + 2] = c; px[d + 3] = a;
            }
        }
        // premultiply
        for (int i = 0; i < px.Length; i += 4) { int a = px[i + 3]; px[i] = (byte)(px[i] * a / 255); px[i + 1] = (byte)(px[i + 1] * a / 255); px[i + 2] = (byte)(px[i + 2] * a / 255); }
        _fogBmp.WritePixels(new Int32Rect(x0, y0, w, h), px, w * 4, 0);
    }

    public void RefreshFogAll() => RedrawFog(0, 0, _n, _n);

    public void Layout() { _layer.InvalidateVisual(); ViewChanged?.Invoke(); }

    // ------------------------------------------------------------------ drawing

    /// <summary>Draws all markers in one go; a marker is a cached picture, so hundreds of them stay smooth while panning.</summary>
    private sealed class MarkerLayer : FrameworkElement
    {
        private readonly MapView _v;
        public MarkerLayer(MapView v) { _v = v; IsHitTestVisible = false; ClipToBounds = true; }
        protected override void OnRender(DrawingContext dc) => _v.Draw(dc);
    }

    private static readonly Dictionary<(string, Color, double, double), ImageSource> Sprites = new();
    private static readonly Dictionary<string, Geometry> Glyphs = new();
    private static readonly Brush Dark = Ui.B(Color.FromArgb(225, 10, 14, 22)), Pill = Ui.B(Color.FromArgb(185, 8, 12, 20));
    private readonly Dictionary<string, FormattedText> _texts = new();
    private double _textDpi;

    private void Draw(DrawingContext dc)
    {
        double z = _scale.ScaleX, dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        MapLayout.Place(Markers, WorldToImage, z, _move.X, _move.Y, ActualWidth, ActualHeight, _placed);
        bool linked = Links.Count == 0;
        void DrawLinks()
        {
            linked = true;
            var glow = new Pen(Ui.B(Ui.PurpleC, 60), 6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; glow.Freeze();
            var line = new Pen(Ui.B(Ui.PurpleC, 230), 1.8); line.Freeze();
            foreach (var l in Links)
            {
                var (ax, ay) = WorldToImage(l.A); var (bx, by) = WorldToImage(l.B);
                var a = new Point(ax * z + _move.X, ay * z + _move.Y); var b = new Point(bx * z + _move.X, by * z + _move.Y);
                dc.DrawLine(glow, a, b); dc.DrawLine(line, a, b);
            }
        }
        double Snap(double v) => Math.Round(v * dpi) / dpi;
        foreach (var p in _placed)
        {
            if (p.M.Over && !linked) DrawLinks();
            double full = p.Size + 16;
            dc.DrawImage(Sprite(p.M.Glyph, p.M.Color, p.Size, dpi), new Rect(Snap(p.X - full / 2), Snap(p.Y - full / 2), full, full));
        }
        if (!linked) DrawLinks();
        if (_textDpi != dpi || _texts.Count > 4000) { _texts.Clear(); _textDpi = dpi; }
        foreach (var p in _placed)
        {
            if (!p.Label) continue;
            if (!_texts.TryGetValue(p.M.Label, out var t))
                _texts[p.M.Label] = t = new FormattedText(p.M.Label, Loc.Cur, FlowDirection.LeftToRight, new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 11.5, Brushes.White, dpi) { MaxLineCount = 1, MaxTextWidth = 260, Trimming = TextTrimming.CharacterEllipsis };
            double tx = Snap(p.X + p.Size / 2 + 8), ty = Snap(p.Y - t.Height / 2);
            dc.DrawRoundedRectangle(Pill, null, new Rect(tx - 5, ty - 1, t.Width + 10, t.Height + 2), 5, 5);
            dc.DrawText(t, new Point(tx, ty));
        }
    }

    private static ImageSource Sprite(string glyph, Color c, double size, double dpi)
    {
        if (Sprites.TryGetValue((glyph, c, size, dpi), out var img)) return img;
        double full = size + 16, mid = full / 2;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            byte soften = (byte)(c.R > 200 && c.G > 200 && c.B > 200 ? 60 : 130); // white pins by the hundred must not turn into a cloud
            var soft = new RadialGradientBrush { GradientStops = { new GradientStop(Color.FromArgb(soften, c.R, c.G, c.B), size / full * 0.8), new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1) } };
            dc.DrawEllipse(soft, null, new Point(mid, mid), mid, mid);
            if (size < 12) dc.DrawEllipse(Ui.B(c), new Pen(Dark, 1), new Point(mid, mid), size / 2, size / 2);
            else
            {
                dc.DrawEllipse(Dark, new Pen(Ui.B(c), 2), new Point(mid, mid), size / 2 - 1, size / 2 - 1);
                if (glyph != null && IconData.Vectors.TryGetValue(glyph, out var data))
                {
                    if (!Glyphs.TryGetValue(glyph, out var g)) { g = Geometry.Parse(data); g.Freeze(); Glyphs[glyph] = g; }
                    double k = size * 0.52 / 24;
                    dc.PushTransform(new MatrixTransform(k, 0, 0, k, mid - 12 * k, mid - 12 * k));
                    dc.DrawGeometry(null, new Pen(Ui.B(c), 2.1) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, g);
                    dc.Pop();
                }
            }
        }
        int px = (int)Math.Ceiling(full * dpi);
        var bmp = new RenderTargetBitmap(px, px, 96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
        bmp.Render(dv); bmp.Freeze();
        return Sprites[(glyph, c, size, dpi)] = bmp;
    }
}
