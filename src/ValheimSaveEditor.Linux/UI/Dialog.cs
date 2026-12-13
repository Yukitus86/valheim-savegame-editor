using Avalonia.Threading;
using VSE.Core;

namespace VSE.UI;

/// <summary>Dark, borderless modal dialog.</summary>
public static class Dialog
{
    public static Window Owner { get; set; }

    public static async Task<bool> Ask(string title, string message, string confirm)
        => await Choice(title, message, confirm, Loc.T("Abbrechen", "Cancel")) == 0;

    /// <summary>Item browser; runs done with the picked item (Max = Shift held).</summary>
    public static void PickItem(string title, Func<GameItem, bool> filter, Action<(GameItem Item, bool Max)> done) => Dispatcher.UIThread.Post(async () =>
    {
        (GameItem, bool)? result = null;
        var w = new Window
        {
            SystemDecorations = SystemDecorations.None, Background = Brushes.Transparent,
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
            CanResize = false, Width = 760, Height = 640, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
        };
        var browser = Widgets.ItemBrowser((gi, max) => { result = (gi, max); w.Close(); }, filter, 54, 430);
        var close = Ui.Ghost("", () => w.Close(), "", Loc.T("Schließen", "Close"));
        var body = Ui.Stack(Ui.Split(Ui.Row(Ui.IconTile("@backpack", Ui.AccentC, 36, 16).M(0, 0, 14, 0), Ui.Display(title, 18)), close), browser.M(0, 14, 0, 0));
        var card = new Border
        {
            Background = Ui.B(Ui.Hex("#101722")), BorderBrush = Ui.B(Ui.Hex("#25344A")), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16), Padding = new Thickness(22, 18, 22, 18), Margin = new Thickness(20), Child = body,
            BoxShadow = BoxShadows.Parse("0 6 30 0 #99000000"),
        };
        card.PointerPressed += (_, e) => { if (e.Source == card && e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) w.BeginMoveDrag(e); };
        w.Content = card;
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); };
        if (Owner == null) return;
        await w.ShowDialog(Owner);
        if (result != null) done(result.Value);
    });

    /// <summary>Large viewer for one custom data value: readable (decoded) and raw view, copy, optional save.</summary>
    public static void TextViewer(string title, string raw, Action<string> save) => Dispatcher.UIThread.Post(async () =>
    {
        if (Owner == null) return;
        var w = BuildTextViewer(title, raw, save, out _);
        await w.ShowDialog(Owner);
    });

    public static Window BuildTextViewer(string title, string raw, Action<string> save, out Control content)
    {
        var view = CustomDataView.Decode(raw);
        var w = new Window
        {
            SystemDecorations = SystemDecorations.None, Background = Brushes.Transparent,
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
            CanResize = false, Width = 860, Height = 660, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
        };
        TextBox Box(string text, bool ro) => new()
        {
            Text = text, IsReadOnly = ro, AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap,
            FontFamily = Ui.Mono, FontSize = 12.5, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(10, 8, 10, 8),
        };
        var readable = Box(view.Text, true);
        var rawBox = Box(raw ?? "", save == null);
        var info = Ui.Mute("", 11.5);
        bool showRaw = !view.Decoded;
        Button tRead = null, tRaw = null;
        void Show()
        {
            readable.IsVisible = !showRaw;
            rawBox.IsVisible = showRaw;
            if (tRead != null) { tRead.Opacity = showRaw ? 0.55 : 1; tRaw.Opacity = showRaw ? 1 : 0.55; }
            info.Text = (showRaw ? Loc.T("Rohwert", "Raw value") : view.Kind) + " · " + CustomDataView.Size(System.Text.Encoding.UTF8.GetByteCount(raw ?? "")) + " · " + Loc.F("{0} Zeichen", "{0} chars", (raw ?? "").Length);
        }
        tRead = Ui.Btn(Loc.T("Lesbar", "Readable"), () => { showRaw = false; Show(); }, "@eye");
        tRaw = Ui.Btn(Loc.T("Rohwert", "Raw value"), () => { showRaw = true; Show(); }, "@scroll");
        var tabs = Ui.Row(tRead.M(0, 0, 6, 0), tRaw);
        tabs.IsVisible = view.Decoded;

        var close = Ui.Ghost("", () => w.Close(), "@x", Loc.T("Schließen (Esc)", "Close (Esc)"));
        var copy = Ui.Btn(Loc.T("Kopieren", "Copy"), () => Ui.CopyText(showRaw ? rawBox.Text : readable.Text), "@layers");
        var foot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        foot.Children.Add(Ui.Btn(Loc.T("Schließen", "Close"), () => w.Close(), "@x").M(0, 0, 8, 0));
        foot.Children.Add(copy);
        if (save != null) foot.Children.Add(Ui.Accent(Loc.T("Rohwert speichern", "Save raw value"), () => { save(rawBox.Text); w.Close(); }, "@download").M(8, 0, 0, 0));

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
        var head = Ui.Split(Ui.Row(Ui.IconTile("@scroll", Ui.AccentC, 36, 16).M(0, 0, 14, 0), Ui.Stack(Ui.Display(title, 17), info.M(0, 2, 0, 0))), close);
        var mid = Ui.Split(tabs, save != null ? Ui.Mute(Loc.T("Rohwert ist bearbeitbar", "Raw value is editable"), 11) : new TextBlock(), 8).M(0, 12, 0, 8);
        var boxes = new Grid(); boxes.Children.Add(readable); boxes.Children.Add(rawBox);
        Grid.SetRow(head, 0); Grid.SetRow(mid, 1); Grid.SetRow(boxes, 2); Grid.SetRow(foot, 3);
        grid.Children.Add(head); grid.Children.Add(mid); grid.Children.Add(boxes); grid.Children.Add(foot);
        Show();

        var card = new Border
        {
            Background = Ui.B(Ui.Hex("#101722")), BorderBrush = Ui.B(Ui.Hex("#25344A")), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16), Padding = new Thickness(22, 18, 22, 18), Margin = new Thickness(20), Child = grid,
            BoxShadow = BoxShadows.Parse("0 6 30 0 #99000000"),
        };
        card.PointerPressed += (_, e) => { if (e.Source == card && e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) w.BeginMoveDrag(e); };
        w.Content = card;
        content = card;
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); };
        return w;
    }

    /// <summary>Index of the clicked button (0 = primary) or -1 when dismissed.</summary>
    public static async Task<int> Choice(string title, string message, params string[] buttons)
    {
        int result = -1;
        var w = new Window
        {
            SystemDecorations = SystemDecorations.None,
            Background = Brushes.Transparent,
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
            CanResize = false,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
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
            BoxShadow = BoxShadows.Parse("0 6 30 0 #99000000"),
        };
        card.PointerPressed += (_, e) => { if (e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) w.BeginMoveDrag(e); };
        w.Content = card;
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); if (e.Key == Key.Enter) { result = 0; w.Close(); } };
        if (Owner != null) await w.ShowDialog(Owner); else { var tcs = new TaskCompletionSource(); w.Closed += (_, _) => tcs.SetResult(); w.Show(); await tcs.Task; }
        return result;
    }
}
