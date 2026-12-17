using System.Runtime.InteropServices;
using Avalonia.Collections;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using VSE.Core;
using AvEllipse = Avalonia.Controls.Shapes.Ellipse;

namespace VSE.UI;

/// <summary>Avalonia twin of the WPF map: biome render from the game's minimap cache, fog of war, pins and markers.</summary>
public sealed class MapView : Grid
{
    private readonly MapData _map;
    private readonly int _n;
    private readonly float _pix;
    private readonly Image _fog = new() { Stretch = Stretch.Fill };
    private readonly Canvas _overlay = new() { ClipToBounds = true };
    private readonly Grid _world = new();
    private readonly WriteableBitmap _fogBmp;
    private readonly ScaleTransform _scale = new(1, 1);
    private readonly TranslateTransform _move = new();
    private readonly AvEllipse _brush = new() { Stroke = Brushes.White, StrokeThickness = 1.5, StrokeDashArray = new AvaloniaList<double> { 3, 3 }, IsHitTestVisible = false, IsVisible = false };
    private Point? _drag; private Point _dragStart; private bool _painting;
    public MapTool Tool = MapTool.Pan;
    private bool _userView; private Point? _lastPaint;
    public int BrushRadius = 20; // map pixels
    public List<MapMarker> Markers = new();
    public List<MapLink> Links = new();
    private readonly List<PlacedMarker> _placed = new();
    private readonly MarkerLayer _layer;
    private readonly Border _tip = new() { IsHitTestVisible = false, IsVisible = false, Padding = new Thickness(10, 7, 12, 8), CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(1) };
    private List<MapMarker> _hover = new();
    /// <summary>Zoom and position, kept when the page is rebuilt.</summary>
    public (double Zoom, double X, double Y)? ViewState => _userView ? (_scale.ScaleX, (AW / 2 - _move.X) / _scale.ScaleX, (AH / 2 - _move.Y) / _scale.ScaleY) : null;
    /// <summary>Set before the map is shown: opens at this place instead of fitting the whole world.</summary>
    public (double Zoom, double X, double Y)? StartView;
    public event Action ViewChanged;
    public float[] Heights;
    public event Action Changed;
    public event Action<Vec3> PinRequested, TeleportRequested, HomeRequested;
    public event Action<Pin> PinClicked;

    private double AW => Bounds.Width;
    private double AH => Bounds.Height;

    public MapView(MapData map, MapRenderer.MapImage img)
    {
        _map = map; _n = map.TexSize; _pix = GameDb.MapPixelSize;
        ClipToBounds = true;
        Background = new SolidColorBrush(Ui.Hex("#071019"));
        Cursor = new Cursor(StandardCursorType.Hand);
        _world.Width = _n; _world.Height = _n;
        _world.HorizontalAlignment = HorizontalAlignment.Left; _world.VerticalAlignment = VerticalAlignment.Top;
        _world.RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Relative);
        _world.RenderTransform = new TransformGroup { Children = { _scale, _move } };
        RenderOptions.SetBitmapInterpolationMode(_fog, BitmapInterpolationMode.LowQuality);

        if (img != null && img.Size == _n)
        {
            var bmp = new WriteableBitmap(new PixelSize(_n, _n), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Unpremul);
            using (var fb = bmp.Lock())
                for (int y = 0; y < _n; y++) Marshal.Copy(img.Bgra, y * _n * 4, fb.Address + y * fb.RowBytes, _n * 4);
            var baseImg = new Image { Stretch = Stretch.Fill, Source = bmp };
            RenderOptions.SetBitmapInterpolationMode(baseImg, BitmapInterpolationMode.HighQuality);
            _world.Children.Add(baseImg);
            Heights = img.Height;
        }
        else
        {
            // no cache for this world on this PC: a stylised ocean grid
            var c = new Canvas { Width = _n, Height = _n, Background = Ui.Radial(Ui.Hex("#123049"), Ui.Hex("#06111C")) };
            var line = new SolidColorBrush(Color.FromArgb(40, 79, 216, 255));
            for (int i = 0; i <= _n; i += 128)
            {
                c.Children.Add(new Avalonia.Controls.Shapes.Line { StartPoint = new Point(i, 0), EndPoint = new Point(i, _n), Stroke = line, StrokeThickness = 2 });
                c.Children.Add(new Avalonia.Controls.Shapes.Line { StartPoint = new Point(0, i), EndPoint = new Point(_n, i), Stroke = line, StrokeThickness = 2 });
            }
            double r = 10500 / _pix;
            var ring = new AvEllipse { Width = r * 2, Height = r * 2, Stroke = new SolidColorBrush(Color.FromArgb(120, 242, 162, 58)), StrokeThickness = 4 };
            Canvas.SetLeft(ring, _n / 2.0 - r); Canvas.SetTop(ring, _n / 2.0 - r);
            c.Children.Add(ring);
            _world.Children.Add(c);
        }
        _fogBmp = new WriteableBitmap(new PixelSize(_n, _n), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        RedrawFog(0, 0, _n, _n);
        _fog.Source = _fogBmp;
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
            if (StartView is { } v && AW > 0) { StartView = null; SetView(v); return; }
            if (!_userView && AW > 0) { Fit(); return; }
            _move.X += (e.NewSize.Width - e.PreviousSize.Width) / 2; _move.Y += (e.NewSize.Height - e.PreviousSize.Height) / 2; // keep the middle in the middle
            Layout();
        };
        AddHandler(PointerWheelChangedEvent, (_, e) => { Zoom(e.Delta.Y > 0 ? 1.25 : 0.8, e.GetPosition(this)); e.Handled = true; }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        PointerPressed += (_, e) =>
        {
            var pt = e.GetPosition(this);
            var props = e.GetCurrentPoint(this).Properties;
            if (props.IsRightButtonPressed) { _drag = pt; _dragStart = pt; e.Pointer.Capture(this); return; }
            if (!props.IsLeftButtonPressed) return;
            if (Tool == MapTool.Pan) { _drag = pt; _dragStart = pt; e.Pointer.Capture(this); return; }
            if (Tool is MapTool.Reveal or MapTool.Hide) { _painting = true; _lastPaint = null; e.Pointer.Capture(this); Paint(pt); return; }
            _dragStart = pt; _drag = null;
        };
        PointerReleased += (_, e) =>
        {
            var pt = e.GetPosition(this);
            if (e.InitialPressMouseButton == MouseButton.Right) { _drag = null; e.Pointer.Capture(null); return; }
            if (e.InitialPressMouseButton != MouseButton.Left) return;
            var dv = pt - _dragStart; bool click = Math.Abs(dv.X) + Math.Abs(dv.Y) < 5;
            if (_painting) { _painting = false; e.Pointer.Capture(null); Changed?.Invoke(); return; }
            _drag = null; e.Pointer.Capture(null);
            if (click && Tool == MapTool.Pan && MapLayout.Hit(_placed, pt.X, pt.Y).FirstOrDefault(m => m.Pin != null) is { } hit) { PinClicked?.Invoke(hit.Pin); return; }
            if (!click || !InsideMap(pt)) return;
            var w = ScreenToWorld(pt);
            if (Tool == MapTool.Pin) PinRequested?.Invoke(w);
            else if (Tool == MapTool.Teleport) TeleportRequested?.Invoke(w);
            else if (Tool == MapTool.Home) HomeRequested?.Invoke(w);
        };
        PointerMoved += (_, e) =>
        {
            var pt = e.GetPosition(this);
            var props = e.GetCurrentPoint(this).Properties;
            if (_drag is Point d && (props.IsLeftButtonPressed || props.IsRightButtonPressed))
            {
                if (pt != d) _userView = true;
                _move.X += pt.X - d.X; _move.Y += pt.Y - d.Y; _drag = pt; Layout();
            }
            if (Tool is MapTool.Reveal or MapTool.Hide)
            {
                double r = BrushRadius * _scale.ScaleX;
                _brush.Width = _brush.Height = r * 2; Canvas.SetLeft(_brush, pt.X - r); Canvas.SetTop(_brush, pt.Y - r);
                _brush.Stroke = new SolidColorBrush(Tool == MapTool.Reveal ? Ui.AccentC : Ui.NeonC);
                _brush.IsVisible = true;
                if (_painting) Paint(pt);
            }
            else _brush.IsVisible = false;
            Hover(pt);
        };
        PointerExited += (_, _) => { _brush.IsVisible = false; _tip.IsVisible = false; _hover.Clear(); };
    }

    public void Fit()
    {
        if (AW <= 0) return;
        _userView = false; // keeps filling the view until the user zooms or pans
        double s = Math.Min(AW, AH) / _n;
        _scale.ScaleX = _scale.ScaleY = s;
        _move.X = (AW - _n * s) / 2; _move.Y = (AH - _n * s) / 2;
        Layout();
    }

    public void CenterOn(Vec3 w, double zoom = 0)
    {
        _userView = true;
        if (zoom > 0) _scale.ScaleX = _scale.ScaleY = zoom;
        var (ix, iy) = WorldToImage(w);
        _move.X = AW / 2 - ix * _scale.ScaleX; _move.Y = AH / 2 - iy * _scale.ScaleY;
        Layout();
    }

    /// <summary>Restores a <see cref="ViewState"/> (image position in the middle of the view).</summary>
    public void SetView((double Zoom, double X, double Y) v)
    {
        _userView = true;
        _scale.ScaleX = _scale.ScaleY = v.Zoom;
        _move.X = AW / 2 - v.X * v.Zoom; _move.Y = AH / 2 - v.Y * v.Zoom;
        Layout();
    }

    /// <summary>Info box with everything under the mouse.</summary>
    private void Hover(Point pt)
    {
        var hits = _drag != null || _painting || Tool is MapTool.Reveal or MapTool.Hide ? new List<MapMarker>() : MapLayout.Hit(_placed, pt.X, pt.Y);
        if (!hits.SequenceEqual(_hover))
        {
            _hover = hits;
            _tip.IsVisible = hits.Count > 0;
            if (hits.Count > 0) { _tip.Child = MapLayout.Tip(hits); _tip.Measure(Size.Infinity); }
        }
        if (hits.Count == 0) return;
        var sz = _tip.DesiredSize;
        Canvas.SetLeft(_tip, pt.X + 18 + sz.Width > AW ? Math.Max(0, pt.X - 14 - sz.Width) : pt.X + 18);
        Canvas.SetTop(_tip, Math.Clamp(pt.Y + 14, 0, Math.Max(0, AH - sz.Height)));
    }

    private void Zoom(double f, Point at)
    {
        _userView = true;
        double ns = Math.Clamp(_scale.ScaleX * f, 0.15, 12);
        f = ns / _scale.ScaleX;
        _move.X = at.X - (at.X - _move.X) * f; _move.Y = at.Y - (at.Y - _move.Y) * f;
        _scale.ScaleX = _scale.ScaleY = ns;
        _hover.Clear(); _tip.IsVisible = false; // the markers move away under the mouse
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
        var row = new byte[w * 4];
        using (var fb = _fogBmp.Lock())
        {
            for (int y = 0; y < h; y++)
            {
                Array.Clear(row);
                int iy = y0 + y, gy = _n - 1 - iy;
                for (int x = 0; x < w; x++)
                {
                    int ix = x0 + x, i = gy * _n + ix, d = x * 4;
                    if (_map.Explored[i] != 0) continue;
                    // deterministic noise so the fog looks like clouds, not a flat sheet
                    int hsh = (ix * 73856093) ^ (iy * 19349663); int nse = (hsh >> 8) & 15;
                    int a = _map.ExploredOthers[i] != 0 ? 95 : 178 + nse * 2;
                    int c = 18 + nse;
                    row[d] = (byte)((c + 14) * a / 255); row[d + 1] = (byte)((c + 8) * a / 255); row[d + 2] = (byte)(c * a / 255); row[d + 3] = (byte)a;
                }
                Marshal.Copy(row, 0, fb.Address + iy * fb.RowBytes + x0 * 4, w * 4);
            }
        }
        _fog.InvalidateVisual();
    }

    public void RefreshFogAll() => RedrawFog(0, 0, _n, _n);

    public void Layout() { _layer.InvalidateVisual(); ViewChanged?.Invoke(); }

    // ------------------------------------------------------------------ drawing

    /// <summary>Draws all markers in one go; a marker is a cached picture, so hundreds of them stay smooth while panning.</summary>
    private sealed class MarkerLayer : Control
    {
        private readonly MapView _v;
        public MarkerLayer(MapView v) { _v = v; IsHitTestVisible = false; ClipToBounds = true; }
        public override void Render(DrawingContext dc) => _v.Draw(dc);
    }

    private static readonly Dictionary<(string, Color, double, double), IImage> Sprites = new();
    private static readonly Dictionary<string, Geometry> Glyphs = new();
    private static readonly IBrush Dark = Ui.B(Color.FromArgb(225, 10, 14, 22)), Pill = Ui.B(Color.FromArgb(185, 8, 12, 20));
    private readonly Dictionary<string, FormattedText> _texts = new();

    private void Draw(DrawingContext dc)
    {
        double z = _scale.ScaleX, dpi = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        MapLayout.Place(Markers, WorldToImage, z, _move.X, _move.Y, AW, AH, _placed);
        bool linked = Links.Count == 0;
        void DrawLinks()
        {
            linked = true;
            var glow = new Pen(Ui.B(Ui.PurpleC, 60), 6, null, PenLineCap.Round);
            var line = new Pen(Ui.B(Ui.PurpleC, 230), 1.8);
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
        if (_texts.Count > 4000) _texts.Clear();
        foreach (var p in _placed)
        {
            if (!p.Label) continue;
            if (!_texts.TryGetValue(p.M.Label, out var t))
                _texts[p.M.Label] = t = new FormattedText(p.M.Label, Loc.Cur, FlowDirection.LeftToRight, new Typeface(Avalonia.Controls.Documents.TextElement.GetFontFamily(this), FontStyle.Normal, FontWeight.SemiBold), 11.5, Brushes.White) { MaxLineCount = 1, MaxTextWidth = 260, Trimming = TextTrimming.CharacterEllipsis };
            double tx = Snap(p.X + p.Size / 2 + 8), ty = Snap(p.Y - t.Height / 2);
            dc.DrawRectangle(Pill, null, new Rect(tx - 5, ty - 1, t.Width + 10, t.Height + 2), 5, 5);
            dc.DrawText(t, new Point(tx, ty));
        }
    }

    private static IImage Sprite(string glyph, Color c, double size, double dpi)
    {
        if (Sprites.TryGetValue((glyph, c, size, dpi), out var img)) return img;
        double full = size + 16, mid = full / 2;
        int px = (int)Math.Ceiling(full * dpi);
        var bmp = new RenderTargetBitmap(new PixelSize(px, px), new Vector(96 * dpi, 96 * dpi));
        using (var dc = bmp.CreateDrawingContext())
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
                    if (!Glyphs.TryGetValue(glyph, out var g)) Glyphs[glyph] = g = Geometry.Parse(data);
                    double k = size * 0.52 / 24;
                    using (dc.PushTransform(new Matrix(k, 0, 0, k, mid - 12 * k, mid - 12 * k)))
                        dc.DrawGeometry(null, new Pen(Ui.B(c), 2.1, null, PenLineCap.Round, PenLineJoin.Round), g);
                }
            }
        }
        return Sprites[(glyph, c, size, dpi)] = bmp;
    }
}
