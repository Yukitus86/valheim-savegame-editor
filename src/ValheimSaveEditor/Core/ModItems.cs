namespace VSE.Core;

/// <summary>
/// Names and origin of items/prefabs that are not in the game database (i.e. added by mods).
/// The save only stores a hash of the prefab name, so the installed mods (BepInEx plugin folders of
/// the game, Vortex, r2modman, Thunderstore Mod Manager, Gale, or a folder the user picks) are searched
/// for strings whose Valheim hash matches: DLL strings and the object names inside asset bundles
/// (also bundles embedded in DLLs). Runs in the background; <see cref="Changed"/> fires when done.
/// </summary>
public static class ModItems
{
    /// <summary>Name = prefab name; Display = in-game name from the mod's English translation file (if any).</summary>
    public sealed record Hit(string Name, string Mod, string File, bool Defined, string Display = null)
    {
        public string Title => string.IsNullOrWhiteSpace(Display) ? Name : Display;
    }

    private static readonly object L = new();
    private static readonly Dictionary<int, Hit> _hits = new();
    private static readonly HashSet<int> _searched = new(), _pending = new();
    private static bool _queued;

    /// <summary>Additional folders to search (user choice, demo).</summary>
    public static List<string> ExtraDirs { get; } = new();
    /// <summary>Valheim folder from the settings (null = auto-detect).</summary>
    public static string PreferredGameDir { get; set; }
    /// <summary>Search only <see cref="ExtraDirs"/> (demo / screenshots).</summary>
    public static bool OnlyExtraDirs { get; set; }
    public static bool Scanning { get; private set; }
    /// <summary>Plugin folders found by the last search.</summary>
    public static IReadOnlyList<string> LastRoots { get; private set; } = Array.Empty<string>();
    /// <summary>Fires on a background thread after a search.</summary>
    public static event Action Changed;

    /// <summary>Known name/origin for a hash; unknown hashes are queued for a background search.</summary>
    public static Hit Find(int hash)
    {
        lock (L)
        {
            if (_hits.TryGetValue(hash, out var h)) return h;
            if (!_searched.Contains(hash) && _pending.Add(hash)) Queue();
            return null;
        }
    }

    /// <summary>True once the installed mods were searched for this hash.</summary>
    public static bool Searched(int hash) { lock (L) return _searched.Contains(hash) && !_pending.Contains(hash); }

    /// <summary>Searches again for everything not found yet (e.g. after adding a folder).</summary>
    public static void Rescan()
    {
        lock (L)
        {
            var miss = _searched.Where(h => !_hits.ContainsKey(h)).ToList();
            _searched.ExceptWith(miss); _pending.UnionWith(miss);
            if (_pending.Count > 0) Queue();
        }
    }

    private static void Queue()
    {
        if (_queued) return;
        _queued = true; Scanning = true;
        Task.Run(async () => { await Task.Delay(300); Run(); });
    }

    private static void Run()
    {
        HashSet<int> want;
        lock (L) { want = new(_pending); _pending.Clear(); _queued = false; }
        var found = new Dictionary<int, Hit>();
        List<string> roots = new();
        try { roots = PluginRoots(); found = Search(roots, want); } catch { }
        lock (L)
        {
            foreach (var kv in found) _hits[kv.Key] = kv.Value;
            _searched.UnionWith(want);
            LastRoots = roots;
            Scanning = _queued;
        }
        try { Changed?.Invoke(); } catch { }
    }

    // ------------------------------------------------------------------ folders

    public static List<string> PluginRoots()
    {
        var list = new List<string>();
        void Add(string d) { try { if (!string.IsNullOrEmpty(d) && Directory.Exists(d)) list.Add(Path.GetFullPath(d)); } catch { } }
        void Profiles(string dir)
        {
            try { if (Directory.Exists(dir)) foreach (var p in Directory.GetDirectories(dir)) Add(Path.Combine(p, "BepInEx", "plugins")); } catch { }
        }
        string game = null;
        if (!OnlyExtraDirs)
        try { game = GameAssets.GameDir ?? GameAssets.FindGameDir(PreferredGameDir); } catch { }
        if (game != null) Add(Path.Combine(game, "BepInEx", "plugins"));
        if (!OnlyExtraDirs)
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) }.Distinct())
        {
            if (string.IsNullOrEmpty(root)) continue;
            Profiles(Path.Combine(root, "r2modmanPlus-local", "Valheim", "profiles"));
            Profiles(Path.Combine(root, "Thunderstore Mod Manager", "DataFolder", "Valheim", "profiles"));
            Profiles(Path.Combine(root, "com.kesomannen.gale", "valheim", "profiles"));
        }
        foreach (var e in ExtraDirs)
        {
            if (string.IsNullOrEmpty(e) || !Directory.Exists(e)) continue;
            var bp = Path.Combine(e, "BepInEx", "plugins");
            if (Directory.Exists(bp)) Add(bp);
            else if (Path.GetFileName(e.TrimEnd('/', '\\')).Equals("profiles", StringComparison.OrdinalIgnoreCase)) Profiles(e);
            else if (!Directory.Exists(Path.Combine(e, "valheim_Data"))) Add(e); // never crawl the whole game folder
        }
        return list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static readonly HashSet<string> SkipExt = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".json", ".md", ".txt", ".cfg", ".yml", ".yaml", ".xml", ".pdb", ".mdb",
        ".ogg", ".wav", ".mp3", ".zip", ".7z", ".ini", ".log", ".csv", ".html", ".css", ".js", ".ttf", ".otf",
    };

    private static Dictionary<int, Hit> Search(List<string> roots, HashSet<int> want)
    {
        var found = new Dictionary<int, Hit>();
        var texts = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase); // mod → English texts
        foreach (var root in roots)
        {
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).ToList(); } catch { continue; }
            foreach (var f in files)
            {
                if (f.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) { ReadTexts(root, f, texts); continue; }
                if (SkipExt.Contains(Path.GetExtension(f))) continue;
                try
                {
                    var fi = new FileInfo(f);
                    if (fi.Length < 16 || fi.Length > 1_500_000_000L) continue;
                    bool dll = f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);
                    if (!dll && !StartsWithUnityFs(f)) continue;
                    var rel = Path.GetRelativePath(root, f);
                    var parts = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    string mod = parts.Length > 1 ? parts[0] : Path.GetFileNameWithoutExtension(f);
                    string file = Path.GetFileName(f);
                    void Hit(int h, string name, bool defined)
                    {
                        if (found.TryGetValue(h, out var old) && (old.Defined || !defined)) return;
                        found[h] = new Hit(name, mod, file, defined);
                    }
                    ScanFile(File.ReadAllBytes(f), dll, want, Hit);
                }
                catch { }
            }
        }
        foreach (var h in found.Keys.ToList())
        {
            var hit = found[h];
            var d = DisplayName(hit.Name, texts.TryGetValue(hit.Mod, out var own) ? own : null) ?? texts.Values.Select(t => DisplayName(hit.Name, t)).FirstOrDefault(x => x != null);
            if (d != null) found[h] = hit with { Display = d };
        }
        return found;
    }

    /// <summary>Collects flat "key": "text" JSON files (e.g. Jotunn Translations/English/*.json) per mod folder; other languages are skipped.</summary>
    private static void ReadTexts(string root, string f, Dictionary<string, Dictionary<string, string>> texts)
    {
        try
        {
            if (new FileInfo(f).Length > 2_000_000) return;
            var parts = Path.GetRelativePath(root, f).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            int t = Array.FindIndex(parts, x => x.Equals("Translations", StringComparison.OrdinalIgnoreCase) || x.Equals("Localization", StringComparison.OrdinalIgnoreCase));
            if (t >= 0 && t + 2 < parts.Length && !parts[t + 1].Equals("English", StringComparison.OrdinalIgnoreCase)) return;
            var name = Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
            if (System.Text.RegularExpressions.Regex.IsMatch(name, @"(^|[_.\-])(de|ru|fr|es|pt|pl|zh|ja|ko|tr|it|cn|german|russian|french|spanish)$")) return;
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(f), new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object) return;
            string mod = parts.Length > 1 ? parts[0] : Path.GetFileNameWithoutExtension(f);
            if (!texts.TryGetValue(mod, out var dict)) texts[mod] = dict = new(StringComparer.OrdinalIgnoreCase);
            foreach (var p in doc.RootElement.EnumerateObject())
                if (p.Value.ValueKind == System.Text.Json.JsonValueKind.String) dict.TryAdd(p.Name.TrimStart('$'), p.Value.GetString());
        }
        catch { }
    }

    private static string Norm(string s) => new(s.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    /// <summary>In-game name for a prefab: a "…name" text key that contains the prefab name (e.g. LeatherQuiver → mod_x_leather_quiver_name).</summary>
    private static string DisplayName(string prefab, Dictionary<string, string> texts)
    {
        if (texts == null || prefab.Length < 4) return null;
        var n = Norm(prefab);
        return texts.Where(kv => { var k = Norm(kv.Key); return k.EndsWith("name") && k.Contains(n) && !k.Contains("desc"); })
                    .OrderBy(kv => kv.Key.Length).Select(kv => kv.Value?.Trim())
                    .FirstOrDefault(v => !string.IsNullOrEmpty(v) && v.Length <= 60);
    }

    private static bool StartsWithUnityFs(string f)
    {
        using var s = File.OpenRead(f);
        var b = new byte[8];
        return s.Read(b, 0, 8) == 8 && IsUnityFs(b, 0);
    }

    private static bool IsUnityFs(byte[] b, int p) =>
        p + 8 <= b.Length && b[p] == 'U' && b[p + 1] == 'n' && b[p + 2] == 'i' && b[p + 3] == 't' && b[p + 4] == 'y' && b[p + 5] == 'F' && b[p + 6] == 'S' && b[p + 7] == 0;

    /// <summary>Finds wanted hashes in one file (DLL or asset bundle). Public for tests.</summary>
    public static void ScanFile(byte[] d, bool dll, HashSet<int> want, Action<int, string, bool> hit)
    {
        if (dll)
        {
            Ascii(d, want, (h, s) => hit(h, s, false));
            Utf16(d, want, (h, s) => hit(h, s, false));
            // asset bundles embedded as resources
            for (int p = 0; p + 8 <= d.Length; p++)
            {
                if (d[p] != 'U' || !IsUnityFs(d, p)) continue;
                Bundle(d, p, want, hit);
            }
        }
        else Bundle(d, 0, want, hit);
    }

    private static void Bundle(byte[] d, int start, HashSet<int> want, Action<int, string, bool> hit)
    {
        List<(string Path, byte[] Data)> nodes;
        try { nodes = AssetBundle.Open(d, start); } catch { return; }
        foreach (var n in nodes)
        {
            Prefixed(n.Data, want, (h, s) => hit(h, s, true));
            Ascii(n.Data, want, (h, s) => hit(h, s, true));
        }
    }

    private static bool Id(byte c) => c is >= (byte)'a' and <= (byte)'z' or >= (byte)'A' and <= (byte)'Z' or >= (byte)'0' and <= (byte)'9' or (byte)'_' or (byte)'-';

    /// <summary>Runs of identifier characters (null-terminated metadata names, plain text).</summary>
    private static void Ascii(byte[] d, HashSet<int> want, Action<int, string> hit)
    {
        int i = 0;
        while (i < d.Length)
        {
            if (!Id(d[i])) { i++; continue; }
            int s = i;
            while (i < d.Length && Id(d[i])) i++;
            Try(d, s, i - s, 1, want, hit);
        }
    }

    /// <summary>UTF-16LE runs (string literals in .NET assemblies).</summary>
    private static void Utf16(byte[] d, HashSet<int> want, Action<int, string> hit)
    {
        for (int par = 0; par < 2; par++)
        {
            int i = par;
            while (i + 1 < d.Length)
            {
                if (!Id(d[i]) || d[i + 1] != 0) { i += 2; continue; }
                int s = i, n = 0;
                while (i + 1 < d.Length && Id(d[i]) && d[i + 1] == 0) { i += 2; n++; }
                Try(d, s, n, 2, want, hit);
            }
        }
    }

    /// <summary>Unity serialized strings: int32 length + bytes (object names keep spaces etc.).</summary>
    private static void Prefixed(byte[] d, HashSet<int> want, Action<int, string> hit)
    {
        for (int p = 0; p + 7 < d.Length; p += 4) // Unity aligns serialized fields to 4 bytes
        {
            int len = d[p] | d[p + 1] << 8 | d[p + 2] << 16 | d[p + 3] << 24;
            if (len < 2 || len > 96 || p + 4 + len > d.Length) continue;
            bool ok = true;
            for (int k = 0; k < len && ok; k++) { byte c = d[p + 4 + k]; ok = c >= 0x20 && c < 0x7F; }
            if (ok) Try(d, p + 4, len, 1, want, hit);
        }
    }

    private static void Try(byte[] d, int s, int n, int stride, HashSet<int> want, Action<int, string> hit)
    {
        if (n < 2 || n > 96) return;
        int h = Stable(d, s, n, stride);
        if (!want.Contains(h)) return;
        var c = new char[n];
        for (int k = 0; k < n; k++) c[k] = (char)d[s + k * stride];
        hit(h, new string(c));
    }

    /// <summary>Valheim's GetStableHashCode over ASCII bytes (stride 2 = UTF-16LE), without allocating strings.</summary>
    private static int Stable(byte[] d, int s, int n, int stride)
    {
        unchecked
        {
            int n1 = 5381, n2 = n1;
            for (int i = 0; i < n; i += 2)
            {
                n1 = ((n1 << 5) + n1) ^ d[s + i * stride];
                if (i == n - 1) break;
                n2 = ((n2 << 5) + n2) ^ d[s + (i + 1) * stride];
            }
            return n1 + n2 * 1566083941;
        }
    }
}
