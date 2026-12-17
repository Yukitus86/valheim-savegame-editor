using System.Runtime.InteropServices;
using Avalonia.Collections;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using VSE.Core;
using AvEllipse = Avalonia.Controls.Shapes.Ellipse;

namespace VSE.UI;

public enum MapTool { Pan, Reveal, Hide, Pin, Teleport, Home }

public sealed class MapMarker
{
    public Vec3 Pos; public string Glyph; public string Label; public Color Color; public bool Big; public Pin Pin;
}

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
        Children.Add(_overlay);
        _overlay.Children.Add(_brush);

        SizeChanged += (_, _) => { if (!_userView && AW > 0) Fit(); else Layout(); };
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
        };
        PointerExited += (_, _) => _brush.IsVisible = false;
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

    private void Zoom(double f, Point at)
    {
        _userView = true;
        double ns = Math.Clamp(_scale.ScaleX * f, 0.15, 12);
        f = ns / _scale.ScaleX;
        _move.X = at.X - (at.X - _move.X) * f; _move.Y = at.Y - (at.Y - _move.Y) * f;
        _scale.ScaleX = _scale.ScaleY = ns;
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

    public void Layout()
    {
        foreach (var ch in _overlay.Children.Where(c => c != _brush).ToList()) _overlay.Children.Remove(ch);
        if (_scale.ScaleX <= 0) return;
        var labels = new List<Point>();
        foreach (var m in Markers)
        {
            var (ix, iy) = WorldToImage(m.Pos);
            double sx = ix * _scale.ScaleX + _move.X, sy = iy * _scale.ScaleY + _move.Y;
            if (sx < -40 || sy < -40 || sx > AW + 40 || sy > AH + 40) continue;
            double size = m.Big ? 30 : 24;
            var dot = new Border
            {
                Width = size, Height = size, CornerRadius = new CornerRadius(size / 2),
                Background = new SolidColorBrush(Color.FromArgb(225, 10, 14, 22)), BorderBrush = new SolidColorBrush(m.Color), BorderThickness = new Thickness(2),
                Child = Ui.Icon(m.Glyph, size * 0.45, new SolidColorBrush(m.Color)),
                BoxShadow = new BoxShadows(new BoxShadow { Blur = 8, Color = Color.FromArgb(190, m.Color.R, m.Color.G, m.Color.B) }),
                Cursor = new Cursor(StandardCursorType.Hand),
            };
            ToolTip.SetTip(dot, m.Label + $"\nX {m.Pos.X:0}  Z {m.Pos.Z:0}");
            var mk = m;
            dot.PointerReleased += (_, e) => { if (mk.Pin != null && Tool == MapTool.Pan && e.InitialPressMouseButton == MouseButton.Left) { PinClicked?.Invoke(mk.Pin); e.Handled = true; } };
            Canvas.SetLeft(dot, sx - size / 2); Canvas.SetTop(dot, sy - size / 2);
            _overlay.Children.Add(dot);
            if (!string.IsNullOrEmpty(m.Label) && _scale.ScaleX > 0.5 && !labels.Any(l => Math.Abs(l.X - sx) < 90 && Math.Abs(l.Y - sy) < 16))
            {
                labels.Add(new Point(sx, sy));
                var t = new TextBlock { Text = m.Label, Foreground = Brushes.White, FontSize = 11.5, FontWeight = FontWeight.SemiBold, IsHitTestVisible = false,
                    Effect = new DropShadowEffect { BlurRadius = 4, OffsetX = 0, OffsetY = 0, Color = Colors.Black, Opacity = 1 } };
                Canvas.SetLeft(t, sx + size / 2 + 4); Canvas.SetTop(t, sy - 8);
                _overlay.Children.Add(t);
            }
        }
    }
}
