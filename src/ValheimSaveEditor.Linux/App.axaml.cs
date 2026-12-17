using System.Text.Json;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace VSE;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        Core.Loc.Set(Core.Loc.FromCode(Prefs.Current.Language));
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}

/// <summary>Editor preferences (~/.local/share/ValheimSaveEditor/prefs.json on Linux).</summary>
public sealed class Prefs
{
    public string Language { get; set; } = "en";
    public string LastCharacter { get; set; }
    public string LastWorld { get; set; }
    public string GameDir { get; set; }
    /// <summary>Extra folders searched for mod items (BepInEx\plugins or a mod manager profile).</summary>
    public List<string> ModDirs { get; set; } = new();
    public bool Maximized { get; set; }
    /// <summary>Map layers the user switched (only those that differ from the default).</summary>
    public Dictionary<string, bool> MapLayers { get; set; } = new();

    private static string FilePath => Path.Combine(Core.SavePaths.EditorDataDir, "prefs.json");
    private static Prefs _cur;
    public static Prefs Current => _cur ??= LoadPrefs();

    private static Prefs LoadPrefs()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<Prefs>(File.ReadAllText(FilePath)) ?? new(); }
        catch { }
        return new Prefs();
    }

    public void Save()
    {
        if (Environment.GetCommandLineArgs().Contains("--demo")) return; // screenshots and self-tests must not change the settings
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
