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

    /// <summary>Large viewer for one custom data value: readable (decoded) and raw view, copy, optional save.</summary>
    public static void TextViewer(Window owner, string title, string raw, Action<string> save) => BuildTextViewer(owner, title, raw, save).ShowDialog();

    public static Window BuildTextViewer(Window owner, string title, string raw, Action<string> save)
    {
        var view = CustomDataView.Decode(raw);
        var w = new Window
        {
            Owner = owner, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize, Width = 860, Height = 660, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false, FontFamily = Ui.Font("UiFont"), Foreground = Ui.R("Text"),
        };
        TextBox Box(string text, bool ro) => new()
        {
            Text = text, IsReadOnly = ro, AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            FontFamily = Ui.Mono, FontSize = 12.5, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(10, 8, 10, 8),
        };
        var readable = Box(view.Text, true);
        var rawBox = Box(raw ?? "", save == null);
        var info = Ui.Mute("", 11.5);
        bool showRaw = !view.Decoded;
        Button tRead = null, tRaw = null;
        void Show()
        {
            readable.Visibility = showRaw ? Visibility.Collapsed : Visibility.Visible;
            rawBox.Visibility = showRaw ? Visibility.Visible : Visibility.Collapsed;
            if (tRead != null) { tRead.Opacity = showRaw ? 0.55 : 1; tRaw.Opacity = showRaw ? 1 : 0.55; }
            info.Text = (showRaw ? Loc.T("Rohwert", "Raw value") : view.Kind) + " · " + CustomDataView.Size(System.Text.Encoding.UTF8.GetByteCount(raw ?? "")) + " · " + Loc.F("{0} Zeichen", "{0} chars", (raw ?? "").Length);
        }
        tRead = Ui.Btn(Loc.T("Lesbar", "Readable"), () => { showRaw = false; Show(); }, "@eye");
        tRaw = Ui.Btn(Loc.T("Rohwert", "Raw value"), () => { showRaw = true; Show(); }, "@scroll");
        var tabs = Ui.Row(tRead.M(0, 0, 6, 0), tRaw);
        if (!view.Decoded) tabs.Visibility = Visibility.Collapsed;

        var close = Ui.Ghost("", () => w.Close(), "@x", Loc.T("Schließen (Esc)", "Close (Esc)"));
        var copy = Ui.Btn(Loc.T("Kopieren", "Copy"), () => Ui.CopyText(showRaw ? rawBox.Text : readable.Text), "@layers");
        var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        foot.Children.Add(Ui.Btn(Loc.T("Schließen", "Close"), () => w.Close(), "@x").M(0, 0, 8, 0));
        foot.Children.Add(copy);
        if (save != null) foot.Children.Add(Ui.Accent(Loc.T("Rohwert speichern", "Save raw value"), () => { save(rawBox.Text); w.Close(); }, "@download").M(8, 0, 0, 0));

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var head = Ui.Split(Ui.Row(Ui.IconTile("@scroll", Ui.AccentC, 36, 16).M(0, 0, 14, 0), Ui.Stack(Ui.Display(title, 17), info.M(0, 2, 0, 0))), close);
        var mid = Ui.Split(tabs, save != null ? Ui.Mute(Loc.T("Rohwert ist bearbeitbar", "Raw value is editable"), 11) : new TextBlock(), 8).M(0, 12, 0, 8);
        var boxes = new Grid(); boxes.Children.Add(readable); boxes.Children.Add(rawBox);
        Grid.SetRow(head, 0); Grid.SetRow(mid, 1); Grid.SetRow(boxes, 2); Grid.SetRow(foot, 3);
        foot.Margin = new Thickness(0, 12, 0, 0);
        grid.Children.Add(head); grid.Children.Add(mid); grid.Children.Add(boxes); grid.Children.Add(foot);
        Show();

        var card = new Border
        {
            Background = Ui.B(Ui.Hex("#101722")), BorderBrush = Ui.B(Ui.Hex("#25344A")), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16), Padding = new Thickness(22, 18, 22, 18), Margin = new Thickness(20), Child = grid,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 30, ShadowDepth = 6, Opacity = 0.6, Color = Colors.Black },
        };
        card.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource == card) try { w.DragMove(); } catch { } };
        w.Content = card;
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); };
        return w;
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
