using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using VSE.Core;

namespace VSE.UI;

/// <summary>Compact grid editor for container / tombstone inventories: drag & drop, click to edit, add via picker.</summary>
public sealed class ItemGrid : StackPanel
{
    private readonly List<Item> _items;
    private readonly int _w, _h;
    private readonly Action _changed;
    private (int x, int y) _sel = (-1, -1);
    private readonly ContentControl _grid = new(), _editor = new();

    public ItemGrid(List<Item> items, int w, int h, Action changed, double slot = 56)
    {
        _items = items; _w = w; _h = Math.Max(h, items.Count == 0 ? 1 : items.Max(i => i.Y) + 1); _changed = changed;
        Slot = slot;
        Children.Add(_grid);
        Children.Add(_editor);
        Rebuild();
    }

    public double Slot { get; }

    private void Changed() { _changed(); Rebuild(); }

    public void Rebuild()
    {
        var g = new UniformGrid { Columns = _w, HorizontalAlignment = HorizontalAlignment.Left };
        for (int y = 0; y < _h; y++)
            for (int x = 0; x < _w; x++)
            {
                int cx = x, cy = y;
                var it = _items.FirstOrDefault(i => i.X == cx && i.Y == cy);
                var b = Widgets.Slot(it, Slot, _sel == (cx, cy));
                b.Cursor = Cursors.Hand; b.AllowDrop = true;
                if (it != null) b.ToolTip = Widgets.ItemTooltip(it.Info) ?? it.Prefab;
                Point down = default;
                b.PreviewMouseLeftButtonDown += (_, e) => down = e.GetPosition(b);
                b.MouseLeftButtonUp += (_, _) => { _sel = (cx, cy); Rebuild(); };
                b.MouseMove += (_, e) =>
                {
                    if (it == null || e.LeftButton != MouseButtonState.Pressed) return;
                    var p = e.GetPosition(b);
                    if (Math.Abs(p.X - down.X) + Math.Abs(p.Y - down.Y) < 6) return;
                    DragDrop.DoDragDrop(b, new DataObject("vse-cslot", (cx, cy)), DragDropEffects.Move);
                };
                b.Drop += (_, e) =>
                {
                    if (e.Data.GetData("vse-cslot") is not ValueTuple<int, int> from) return;
                    var a = _items.FirstOrDefault(i => i.X == from.Item1 && i.Y == from.Item2);
                    var t = _items.FirstOrDefault(i => i.X == cx && i.Y == cy);
                    if (a == null || a == t) return;
                    if (t != null) { t.X = from.Item1; t.Y = from.Item2; }
                    a.X = cx; a.Y = cy; _sel = (cx, cy);
                    Changed();
                };
                g.Children.Add(b);
            }
        _grid.Content = g;
        _editor.Content = Editor();
    }

    private UIElement Editor()
    {
        if (_sel.x < 0) return Ui.Mute(Loc.T("Platz anklicken zum Bearbeiten · ziehen zum Verschieben", "Click a slot to edit · drag to move"), 11.5).M(2, 8, 0, 0);
        var it = _items.FirstOrDefault(i => i.X == _sel.x && i.Y == _sel.y);
        if (it == null)
            return Ui.Row(Ui.Accent(Loc.T("Gegenstand hinzufügen…", "Add item…"), () =>
            {
                var r = Dialog.PickItem(Application.Current.MainWindow, Loc.T("Gegenstand wählen", "Choose an item"));
                if (r == null) return;
                var gi = r.Value.Item;
                var n = new Item { Hash = gi.Hash, Stack = r.Value.Max ? gi.MaxStack : 1, X = _sel.x, Y = _sel.y, PickedUp = true };
                n.Durability = gi.DurabilityAt(1);
                _items.Add(n); Changed();
            }, "")).M(0, 10, 0, 0);
        var info = it.Info;
        var row = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        row.Children.Add(Ui.Row(Widgets.ItemIcon(info, 34).M(0, 0, 8, 0), Ui.Text(info?.Name ?? it.Prefab, 13.5, null, FontWeights.SemiBold)).M(0, 0, 16, 6));
        if ((info?.MaxStack ?? 1) > 1)
            row.Children.Add(Ui.Row(Ui.Mute(Loc.T("Anzahl ", "Stack "), 11.5), Ui.Num(it.Stack, v => { it.Stack = (int)v; Changed(); }, 1, Math.Max(info.MaxStack, it.Stack), 0, 90),
                Ui.Btn("Max", () => { it.Stack = info.MaxStack; Changed(); }).M(4, 0, 0, 0)).M(0, 0, 16, 6));
        if ((info?.MaxQuality ?? 1) > 1)
            row.Children.Add(Ui.Row(Ui.Mute(Loc.T("Stufe ", "Level "), 11.5), Ui.Pips(it.Quality, info.MaxQuality, Widgets.QualityColor(it.Quality), v => { it.Quality = Math.Max(1, v); Changed(); })).M(0, 0, 16, 6));
        if (info?.UseDurability == 1)
            row.Children.Add(Ui.Btn(Loc.T("Reparieren", "Repair"), () => { it.Durability = info.DurabilityAt(it.Quality); Changed(); }, "@wrench").M(0, 0, 8, 6));
        row.Children.Add(Ui.Btn(Loc.T("Entfernen", "Remove"), () => { _items.Remove(it); Changed(); }, "").M(0, 0, 8, 6));
        return row;
    }
}
