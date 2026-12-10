using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VSE.Core;

namespace VSE.UI;

/// <summary>Dark, borderless modal dialog (replaces the white Windows MessageBox).</summary>
public static class Dialog
{
    public static bool Ask(Window owner, string title, string message, string confirm)
        => Choice(owner, title, message, confirm, Loc.T("Abbrechen", "Cancel")) == 0;

    /// <summary>Item browser; runs done with the picked item (Max = Shift held).</summary>
    public static void PickItem(string title, Func<GameItem, bool> filter, Action<(GameItem Item, bool Max)> done)
    {
        var r = PickItem(Application.Current.MainWindow, title, filter);
        if (r != null) done(r.Value);
    }

    /// <summary>Modal item browser. Returns the picked item (and whether Shift was held) or null.</summary>
    public static (GameItem Item, bool Max)? PickItem(Window owner, string title, Func<GameItem, bool> filter = null)
    {
        (GameItem, bool)? result = null;
        var w = new Window
        {
            Owner = owner, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize, Width = 760, Height = 640, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false, FontFamily = Ui.Font("UiFont"), Foreground = Ui.R("Text"),
        };
        var browser = Widgets.ItemBrowser((gi, max) => { result = (gi, max); w.Close(); }, filter, 54, 430);
        var close = Ui.Ghost("", () => w.Close(), "", Loc.T("Schließen", "Close"));
        var body = Ui.Stack(Ui.Split(Ui.Row(Ui.IconTile("@backpack", Ui.AccentC, 36, 16).M(0, 0, 14, 0), Ui.Display(title, 18)), close), browser.M(0, 14, 0, 0));
        var card = new Border
        {
            Background = Ui.B(Ui.Hex("#101722")), BorderBrush = Ui.B(Ui.Hex("#25344A")), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16), Padding = new Thickness(22, 18, 22, 18), Margin = new Thickness(20), Child = body,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 30, ShadowDepth = 6, Opacity = 0.6, Color = Colors.Black },
        };
        card.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource == card) try { w.DragMove(); } catch { } };
        w.Content = card;
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); };
        w.ShowDialog();
        return result;
    }

    /// <summary>Returns the index of the clicked button (0 = primary) or -1 when dismissed.</summary>
    public static int Choice(Window owner, string title, string message, params string[] buttons)
    {
        int result = -1;
        var w = new Window
        {
            Owner = owner,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            FontFamily = Ui.Font("UiFont"),
            Foreground = Ui.R("Text"),
        };
        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        for (int i = buttons.Length - 1; i >= 0; i--)
        {
            int idx = i;
            var b = i == 0 ? Ui.Accent(buttons[i], () => { result = idx; w.Close(); }) : Ui.Btn(buttons[i], () => { result = idx; w.Close(); });
            b.Margin = new Thickness(8, 0, 0, 0);
            b.MinWidth = 96;
            btnRow.Children.Add(b);
        }
        var body = Ui.Stack(
            Ui.Row(Ui.IconTile("", Ui.AccentC, 36, 16).M(0, 0, 14, 0), Ui.Display(title, 18)),
            Ui.Text(message, 13.5, Ui.R("TextDim"), null, true).M(50, 10, 0, 0),
            btnRow);
        var card = new Border
        {
            Background = Ui.B(Ui.Hex("#101722")),
            BorderBrush = Ui.B(Ui.Hex("#25344A")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(24, 22, 24, 20),
            Margin = new Thickness(24),
            MaxWidth = 520,
            MinWidth = 400,
            Child = body,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 30, ShadowDepth = 6, Opacity = 0.6, Color = Colors.Black },
        };
        card.MouseLeftButtonDown += (_, _) => { try { w.DragMove(); } catch { } };
        w.Content = card;
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); if (e.Key == Key.Enter) { result = 0; w.Close(); } };
        w.ShowDialog();
        return result;
    }
}
