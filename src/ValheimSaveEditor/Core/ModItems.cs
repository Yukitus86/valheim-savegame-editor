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
    public sealed record Hit(string Name, string Mod, string File, bool Defined);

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
        foreach (var root in roots)
        {
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).ToList(); } catch { continue; }
            foreach (var f in files)
            {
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
        return found;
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
