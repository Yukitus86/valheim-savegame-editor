using System.Windows;
using System.Windows.Controls;
using VSE.Core;

namespace VSE.UI.Pages;

public sealed class BackupsPage : PageBase
{
    public override string Glyph => "@backup";
    public override string Title => Loc.T("Backups & Einstellungen", "Backups & settings");
    public override string Subtitle => Loc.T("Automatische Sicherungen vor jedem Speichern, Spielordner, Sprache und Infos.", "Automatic backups before every save, game folder, language and info.");
    public override int Needs => -1;

    public override UIElement Build(Session s)
    {
        var root = new StackPanel();
        var list = Backups.List();

        // ---------- backups ----------
        root.Children.Add(Ui.Section(Loc.T("Sicherungen", "Backups"), Loc.T("Vor jedem Speichern legt der Editor eine Kopie an – nie im Steam-Cloud-Ordner.", "Before every save the editor makes a copy – never inside the Steam Cloud folder."),
            Ui.Btn(Loc.T("Ordner öffnen", "Open folder"), () => { Directory.CreateDirectory(SavePaths.BackupDir); System.Diagnostics.Process.Start("explorer.exe", SavePaths.BackupDir); }, "")));
        if (list.Count == 0) root.Children.Add(Ui.Card(Ui.Dim(Loc.T("Noch keine Sicherungen – sie entstehen beim ersten Speichern.", "No backups yet – they are created on the first save."), 13)));
        var cards = new List<UIElement>();
        foreach (var b in list.Take(60))
        {
            var e = b;
            var head = Ui.Row(Ui.IconTile(b.IsWorld ? "@globe" : "@user", b.IsWorld ? Ui.InfoC : Ui.AccentC, 40, 16).M(0, 0, 12, 0),
                Ui.Stack(Ui.Text(b.Label, 14, null, FontWeights.SemiBold), Ui.Mute(b.Time.ToString("g", Loc.Cur) + "  ·  " + (b.Size / 1024.0).ToString("N0", Loc.Cur) + " KB", 11.5)));
            var btns = Ui.Row(
                Ui.Btn(Loc.T("Wiederherstellen", "Restore"), () => Ui.Confirm(Loc.T("Sicherung wiederherstellen?", "Restore backup?"),
                    Loc.T("Der aktuelle Spielstand wird überschrieben (vorher wird er ebenfalls gesichert).", "The current save is overwritten (it is backed up first as well)."), Loc.T("Wiederherstellen", "Restore"), () =>
                    {
                        try
                        {
                            if (!e.IsWorld && e.Original != null && File.Exists(e.Original)) Backups.BackupCharacter(e.Original);
                            Backups.Restore(e);
                            s.Toast(Loc.T("Wiederhergestellt – bitte neu laden (F5)", "Restored – please reload (F5)"));
                        }
                        catch (Exception ex) { s.Toast(ex.Message, true); }
                    }), "@backup").M(0, 0, 6, 0),
                Ui.Ghost("", () => System.Diagnostics.Process.Start("explorer.exe", e.Path), "", Loc.T("Ordner öffnen", "Open folder")),
                Ui.Ghost("", () => Ui.Confirm(Loc.T("Sicherung löschen?", "Delete backup?"), Loc.T("Die Sicherung wird in den Papierkorb verschoben.", "The backup is moved to the recycle bin."), Loc.T("Löschen", "Delete"), () =>
                {
                    try { Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(e.Path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); s.Refresh(); }
                    catch (Exception ex) { s.Toast(ex.Message, true); }
                }), "", Loc.T("Löschen", "Delete")));
            cards.Add(Ui.Card(Ui.Stack(head, Ui.Mute(SavePaths.Display(b.Original ?? ""), 10.5).M(52, 4, 0, 8), btns.M(52, 0, 0, 0)), new Thickness(16, 14, 16, 14)));
        }
        if (cards.Count > 0) root.Children.Add(Widgets.Grid(380, cards.ToArray()));

        // ---------- settings ----------
        root.Children.Add(Ui.Section(Loc.T("Einstellungen", "Settings"), null));
        var game = GameAssets.GameDir;
        int icons = GameAssets.Ready && Directory.Exists(GameAssets.CacheDir) ? Directory.GetFiles(GameAssets.CacheDir, "*.png").Length : 0;
        var settings = Ui.Stack(
            Ui.SettingRow(Loc.T("Sprache", "Language"), Ui.Segmented(new[] { (true, "English"), (false, "Deutsch") }, Loc.En, en => Application.Current.Dispatcher.BeginInvoke(() => Loc.Set(en))), null, "@globe"),
            Ui.Divider(4, 4),
            Ui.SettingRow(Loc.T("Valheim-Installation", "Valheim installation"), Ui.Row(Ui.Btn(Loc.T("Wählen…", "Choose…"), () => Ui.Host?.ChooseGameFolder(), "")),
                game == null ? Loc.T("Nicht gefunden – Symbole werden ersetzt.", "Not found – generic icons are used.") : SavePaths.Display(game) + "   ·   " + icons + Loc.T(" Symbole geladen", " icons loaded"), "@hammer"),
            Ui.Divider(4, 4),
            Ui.SettingRow(Loc.T("Lokale Spielstände", "Local saves"), Ui.Btn(Loc.T("Öffnen", "Open"), () => { if (Directory.Exists(SavePaths.LocalRoot)) System.Diagnostics.Process.Start("explorer.exe", SavePaths.LocalRoot); }, ""),
                SavePaths.Display(SavePaths.LocalRoot), "@folder"),
            Ui.Divider(4, 4),
            Ui.SettingRow("Steam Cloud", Ui.Btn(Loc.T("Öffnen", "Open"), () => { var r = SavePaths.CloudRoots().FirstOrDefault(); if (r != null) System.Diagnostics.Process.Start("explorer.exe", r); }, ""),
                SavePaths.CloudRoots().Any() ? SavePaths.Display(SavePaths.CloudRoots().First()) : Loc.T("Kein Steam-Cloud-Ordner gefunden", "No Steam Cloud folder found"), "@globe"));
        root.Children.Add(Ui.Card(settings));

        // ---------- tips ----------
        root.Children.Add(Ui.Section(Loc.T("Gut zu wissen", "Good to know"), null));
        root.Children.Add(Widgets.Grid(320,
            Tip("@warning", Loc.T("Spiel vorher schließen", "Close the game first"), Loc.T("Valheim schreibt Charakter und Welt regelmäßig neu. Bearbeite nur, wenn das Spiel geschlossen ist.", "Valheim rewrites character and world regularly. Edit only while the game is closed.")),
            Tip("@globe", "Steam Cloud", Loc.T("Steam lädt geänderte Spielstände beim nächsten Spielstart hoch. Bei einer Konflikt-Abfrage die lokale Version wählen.", "Steam uploads changed saves on the next game start. If asked about a conflict, pick the local version.")),
            Tip("@backup", Loc.T("Sicherungen", "Backups"), Loc.T("Jede Speicherung erzeugt eine Kopie unter %LOCALAPPDATA%\\ValheimSaveEditor\\Backups.", "Every save creates a copy under %LOCALAPPDATA%\\ValheimSaveEditor\\Backups.")),
            Tip("@info", Loc.T("Über", "About"), Loc.T("Valheim Savegame Editor v1.0 – für Valheim 1.0.x. Inoffizielles Fan-Werkzeug, nicht mit Iron Gate verbunden. Spielgrafiken werden nur lokal aus deiner Installation gelesen.", "Valheim Savegame Editor v1.0 – for Valheim 1.0.x. Unofficial fan tool, not affiliated with Iron Gate. Game graphics are only read locally from your installation."))));
        return root;
    }

    private static UIElement Tip(string glyph, string title, string text)
        => Ui.Card(Ui.Columns((Ui.IconTile(glyph, Ui.NeonC, 38, 15).M(0, 0, 12, 0), 0), (Ui.Stack(Ui.Text(title, 13.5, null, FontWeights.SemiBold), Ui.Mute(text, 11.5, true).M(0, 3, 0, 0)), 1)));
}
