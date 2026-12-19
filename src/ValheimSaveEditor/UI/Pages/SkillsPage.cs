using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VSE.Core;

namespace VSE.UI.Pages;

public sealed class SkillsPage : PageBase
{
    public override string Glyph => "@star";
    public override string Title => Loc.T("Fertigkeiten", "Skills");
    public override string Subtitle => Loc.T("Jede Fertigkeit von 0 bis 100 – per Regler, Zahl oder Schnellwahl.", "Every skill from 0 to 100 – by slider, number or quick presets.");

    public override UIElement Build(Session s)
    {
        var p = s.P;
        var root = new StackPanel();
        double total = p.Skills.Sum(x => x.Level);
        int max = GameDb.D.Skills.Count * 100;

        void All(float v, string msg) { Actions.SetAllSkills(p, v); s.Changed(); s.Toast(msg); s.Refresh(); }
        var presets = Ui.Row(
            Ui.Accent(Loc.T("Alle 100", "All 100"), () => All(100, Loc.T("Alle Fertigkeiten auf 100", "All skills at 100")), "@star").M(0, 0, 8, 0),
            Ui.Btn(Loc.T("Alle 50", "All 50"), () => All(50, Loc.T("Alle Fertigkeiten auf 50", "All skills at 50"))).M(0, 0, 8, 0),
            Ui.Btn("+10", () => { foreach (var sk in GameDb.D.Skills) { var x = p.GetSkill(sk.Id, true); x.Level = Math.Min(100, x.Level + 10); } s.Changed(); s.Refresh(); }).M(0, 0, 8, 0),
            Ui.Btn(Loc.T("Alle 0", "All 0"), () => All(0, Loc.T("Alle Fertigkeiten zurückgesetzt", "All skills reset")), ""));

        var hero = Ui.Card(Ui.Split(
            Ui.Row(Ui.Ring(total / max, 96, Ui.PurpleC, Ui.Display((total / max).ToString("P0", Loc.Cur), 17).HA(HorizontalAlignment.Center)).M(0, 0, 22, 0),
                   Ui.Stack(Ui.Mute(Loc.T("GESAMTFORTSCHRITT", "TOTAL PROGRESS"), 10.5), Ui.Display(Loc.N(total) + " / " + Loc.N(max), 26, Ui.B(Ui.PurpleC)),
                            Ui.Dim(p.Skills.Count(x => x.Level >= 100) + Loc.T(" gemeistert  ·  Beim Tod verliert man im Spiel einen Teil.", " mastered  ·  Dying costs part of it in the game."), 12.5, true).M(0, 4, 0, 0))),
            presets), new Thickness(22), Ui.PurpleC);
        root.Children.Add(hero);

        var groups = new[]
        {
            (Loc.T("Kampf", "Combat"), new[] { 1, 2, 3, 4, 5, 7, 8, 14, 11, 6 }),
            (Loc.T("Magie", "Magic"), new[] { 9, 10 }),
            (Loc.T("Bewegung", "Movement"), new[] { 100, 101, 102, 103, 108, 110 }),
            (Loc.T("Handwerk & Sammeln", "Crafting & gathering"), new[] { 12, 13, 104, 105, 106, 107 }),
        };
        foreach (var (title, ids) in groups)
        {
            root.Children.Add(Ui.Section(title, null));
            var cards = new List<UIElement>();
            foreach (var id in ids)
            {
                var info = GameDb.Skill(id);
                if (info == null) continue;
                cards.Add(SkillCard(s, p, info));
            }
            root.Children.Add(Widgets.Grid(300, cards.ToArray()));
        }
        return root;
    }

    private static UIElement SkillCard(Session s, PlayerData p, GameSkill info)
    {
        var sk = p.GetSkill(info.Id);
        double lvl = sk?.Level ?? 0;
        var (sprite, vec) = IconData.SkillIcon(info.Id);
        Color col = Widgets.ScaleColor(lvl / 100);
        static Brush BarBrush(Color c) => Ui.Grad(Color.FromArgb(255, (byte)Math.Min(255, c.R + 30), (byte)Math.Min(255, c.G + 30), (byte)Math.Min(255, c.B + 30)), c, 0);
        var icon = new Border
        {
            Width = 52, Height = 52, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 14, 0),
            Background = Ui.Radial(Color.FromArgb(70, col.R, col.G, col.B), Color.FromArgb(10, col.R, col.G, col.B)),
            BorderBrush = Ui.B(col, 120), BorderThickness = new Thickness(1),
            Child = Widgets.SpriteIcon(sprite, 46, vec, Ui.B(col)),
        };
        var big = Ui.Display(((int)lvl).ToString(), 30, Ui.B(col));
        var bar = Ui.Bar(lvl, 100, BarBrush(col), 7);
        var slider = Ui.SliderRow(lvl, 0, 100, v =>
        {
            var x = p.GetSkill(info.Id, true); x.Level = (float)v; x.Accumulator = 0;
            big.Text = ((int)v).ToString(); bar.Value = v;
            var c = Widgets.ScaleColor(v / 100);
            big.Foreground = Ui.B(c); bar.Foreground = BarBrush(c); icon.BorderBrush = Ui.B(c, 120);
            icon.Background = Ui.Radial(Color.FromArgb(70, c.R, c.G, c.B), Color.FromArgb(10, c.R, c.G, c.B));
            s.Changed();
        }, 0, "", 1);
        var head = Ui.Split(Ui.Row(icon, Ui.Stack(Ui.Text(info.Name, 15, null, FontWeights.SemiBold), Ui.Mute(info.Desc ?? "", 11, true).M(0, 2, 0, 0))), big);
        var card = Ui.Card(Ui.Stack(head, bar.M(0, 12, 0, 2), slider), new Thickness(16, 14, 16, 12), lvl >= 100 ? Ui.GoldC : null);
        return card;
    }
}
