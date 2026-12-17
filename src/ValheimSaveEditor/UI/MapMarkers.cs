using System.Windows;
using System.Windows.Media;
using VSE.Core;

namespace VSE.UI;

public enum MapTool { Pan, Reveal, Hide, Pin, Teleport, Home }

public sealed class MapMarker
{
    public Vec3 Pos; public string Glyph, Label, Detail; public Color Color;
    public bool Big;
    /// <summary>Drawn smaller when zoomed out (layers with hundreds of places).</summary>
    public bool Small;
    /// <summary>Drawn above the portal lines (objects of the world); everything else lies below them.</summary>
    public bool Over;
    public Pin Pin;
}

/// <summary>A line between two places (connected portals).</summary>
public sealed class MapLink { public Vec3 A, B; }

/// <summary>A marker on the screen, in the order it is drawn.</summary>
public readonly record struct PlacedMarker(MapMarker M, double X, double Y, double Size, bool Label);

/// <summary>Screen layout of the markers, shared by the WPF and the Avalonia map.</summary>
public static class MapLayout
{
    private static double SizeFor(MapMarker m, double zoom) =>
        m.Big ? 30 : m.Small ? (zoom < 0.55 ? 8 : zoom < 1.1 ? 18 : 24) : zoom < 0.55 ? 18 : 24;

    /// <summary>Collects the visible markers and decides which names fit without covering each other (top markers first).</summary>
    public static void Place(List<MapMarker> markers, Func<Vec3, (double X, double Y)> toImage, double zoom, double moveX, double moveY, double w, double h, List<PlacedMarker> result)
    {
        result.Clear();
        if (zoom <= 0 || w <= 0) return;
        foreach (var m in markers)
        {
            var (ix, iy) = toImage(m.Pos);
            double x = ix * zoom + moveX, y = iy * zoom + moveY;
            if (x < -40 || y < -40 || x > w + 40 || y > h + 40) continue;
            result.Add(new PlacedMarker(m, x, y, SizeFor(m, zoom), false));
        }
        if (zoom <= 0.5) return;
        const double cw = 90, ch = 16;
        var cells = new Dictionary<(int, int), (double X, double Y)>();
        for (int i = result.Count - 1; i >= 0; i--)
        {
            var p = result[i];
            if (string.IsNullOrEmpty(p.M.Label) || p.M.Small && zoom < 1.1) continue;
            int cx = (int)Math.Floor(p.X / cw), cy = (int)Math.Floor(p.Y / ch);
            bool free = true;
            for (int dx = -1; dx <= 1 && free; dx++)
                for (int dy = -1; dy <= 1 && free; dy++)
                    if (cells.TryGetValue((cx + dx, cy + dy), out var o) && Math.Abs(o.X - p.X) < cw && Math.Abs(o.Y - p.Y) < ch) free = false;
            if (!free) continue;
            cells[(cx, cy)] = (p.X, p.Y);
            result[i] = p with { Label = true };
        }
    }

    /// <summary>All markers under the mouse, topmost first – also those covered by another one.</summary>
    public static List<MapMarker> Hit(List<PlacedMarker> placed, double x, double y)
    {
        var hits = new List<MapMarker>();
        for (int i = placed.Count - 1; i >= 0; i--)
        {
            var p = placed[i];
            double r = Math.Max(p.Size / 2 + 1, 7), dx = p.X - x, dy = p.Y - y;
            if (dx * dx + dy * dy <= r * r) hits.Add(p.M);
        }
        return hits;
    }

    /// <summary>Content of the info box next to the mouse: every marker at this spot.</summary>
    public static FrameworkElement Tip(List<MapMarker> hits)
    {
        const int max = 8;
        var box = Ui.Stack();
        foreach (var m in hits.Take(max))
        {
            var text = Ui.Stack(Ui.Text(string.IsNullOrEmpty(m.Label) ? Loc.T("(ohne Namen)", "(no name)") : m.Label, 12.5, null, FontWeights.SemiBold),
                Ui.Mute($"X {m.Pos.X:0}  ·  Z {m.Pos.Z:0}" + (m.Detail == null ? "" : "  ·  " + m.Detail), 10.5));
            box.Children.Add(Ui.Row(Ui.Icon(m.Glyph, 13, Ui.B(m.Color)).M(0, 0, 9, 0), text).M(0, box.Children.Count == 0 ? 0 : 5, 0, 0));
        }
        if (hits.Count > max) box.Children.Add(Ui.Mute(Loc.F("und {0} weitere", "and {0} more", hits.Count - max), 10.5).M(0, 5, 0, 0));
        return box;
    }
}
