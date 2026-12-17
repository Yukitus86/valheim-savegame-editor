using System.Diagnostics;
using System.Text.RegularExpressions;

namespace VSE.Core;

public sealed class SaveEntry
{
    public string Path;
    public string Name;
    public bool Cloud;
    public DateTime Modified;
    public long Size;
    public string Source => Cloud ? "Steam Cloud" : Loc.T("Lokal", "Local");
}

/// <summary>Finds Valheim's character and world saves (local and Steam Cloud) and anonymises paths for display.</summary>
public static class SavePaths
{
    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>Valheim's save root. Windows: AppData\LocalLow. Linux: the native build's ~/.config/unity3d, or the Proton prefix.</summary>
    public static string LocalRoot => LocalRoots().FirstOrDefault(Directory.Exists) ?? LocalRoots().First();

    /// <summary>All places the game may use on this PC, best first (Linux: native build and Proton).</summary>
    private static IEnumerable<string> LocalRoots()
    {
        if (OperatingSystem.IsWindows()) { yield return Path.Combine(Home, "AppData", "LocalLow", "IronGate", "Valheim"); yield break; }
        yield return Path.Combine(Home, ".config", "unity3d", "IronGate", "Valheim");
        var steam = SteamRoot;
        if (steam != null) yield return Path.Combine(steam, "steamapps", "compatdata", "892970", "pfx", "drive_c", "users", "steamuser", "AppData", "LocalLow", "IronGate", "Valheim");
    }

    public static string SteamRoot
    {
        get
        {
            if (!OperatingSystem.IsWindows())
            {
                foreach (var c in new[] { Path.Combine(Home, ".steam", "steam"), Path.Combine(Home, ".local", "share", "Steam"), Path.Combine(Home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam") })
                    if (Directory.Exists(Path.Combine(c, "steamapps")) || Directory.Exists(Path.Combine(c, "userdata"))) return Path.GetFullPath(c);
                return null;
            }
            try
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                var p = k?.GetValue("SteamPath") as string;
                if (!string.IsNullOrEmpty(p) && Directory.Exists(p)) return Path.GetFullPath(p);
            }
            catch { }
            var def = @"C:\Program Files (x86)\Steam";
            return Directory.Exists(def) ? def : null;
        }
    }

    /// <summary>Steam Cloud folders of Valheim (one per Steam account on this PC).</summary>
    public static IEnumerable<string> CloudRoots()
    {
        var s = SteamRoot;
        if (s == null) yield break;
        var ud = Path.Combine(s, "userdata");
        if (!Directory.Exists(ud)) yield break;
        foreach (var acc in Directory.GetDirectories(ud))
        {
            var r = Path.Combine(acc, "892970", "remote");
            if (Directory.Exists(r)) yield return r;
        }
    }

    private static bool IsBackupName(string file)
    {
        var n = Path.GetFileName(file);
        return n.Contains("_backup_", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".old", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".new", StringComparison.OrdinalIgnoreCase);
    }

    public static List<SaveEntry> Characters()
    {
        var list = new List<SaveEntry>();
        void Scan(string dir, bool cloud)
        {
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.GetFiles(dir, "*.fch"))
            {
                if (IsBackupName(f)) continue;
                var fi = new FileInfo(f);
                list.Add(new SaveEntry { Path = f, Name = System.IO.Path.GetFileNameWithoutExtension(f), Cloud = cloud, Modified = fi.LastWriteTime, Size = fi.Length });
            }
        }
        Scan(Path.Combine(LocalRoot, "characters_local"), false);
        Scan(Path.Combine(LocalRoot, "characters"), false);
        foreach (var r in CloudRoots()) Scan(Path.Combine(r, "characters"), true);
        return list.OrderByDescending(e => e.Modified).ToList();
    }

    public static List<SaveEntry> Worlds()
    {
        var list = new List<SaveEntry>();
        void Scan(string dir, bool cloud)
        {
            if (!Directory.Exists(dir)) return;
            foreach (var d in Directory.GetDirectories(dir))
            {
                if (IsBackupName(d)) continue; // the game's own backups have the same world id
                var fwl = Directory.GetFiles(d, "_main.*.fwl2");
                if (fwl.Length == 0) continue;
                var newest = fwl.Select(f => new FileInfo(f)).OrderByDescending(f => f.LastWriteTime).First();
                list.Add(new SaveEntry { Path = d, Name = System.IO.Path.GetFileName(d), Cloud = cloud, Modified = newest.LastWriteTime, Size = 0 });
            }
            foreach (var f in Directory.GetFiles(dir, "*.fwl"))
            {
                if (IsBackupName(f)) continue;
                var fi = new FileInfo(f);
                list.Add(new SaveEntry { Path = f, Name = System.IO.Path.GetFileNameWithoutExtension(f), Cloud = cloud, Modified = fi.LastWriteTime, Size = fi.Length });
            }
        }
        Scan(Path.Combine(LocalRoot, "worlds_local"), false);
        Scan(Path.Combine(LocalRoot, "worlds"), false);
        foreach (var r in CloudRoots()) Scan(Path.Combine(r, "worlds"), true);
        return list.OrderByDescending(e => e.Modified).ToList();
    }

    public static WorldSave LoadWorld(SaveEntry e) => Directory.Exists(e.Path) ? WorldSave.LoadFolder(e.Path, e.Cloud) : WorldSave.LoadOld(e.Path, e.Cloud);

    /// <summary>
    /// The minimap cache the game keeps per world (biome colours + heights) — used to draw the real map. The game always writes it to
    /// worlds_local\&lt;save name&gt;, also for worlds in the Steam Cloud.
    /// </summary>
    public static string MinimapCacheDir(WorldSave w)
    {
        var id = w.Id.TrimEnd('\\', '/');
        var dirs = new List<string>();
        if (w.Chunked) dirs.Add(id);
        foreach (var name in new[] { w.Chunked ? Path.GetFileName(id) : Path.GetFileNameWithoutExtension(id), w.Name }.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct())
            dirs.AddRange(LocalRoots().Select(r => Path.Combine(r, "worlds_local", name)));
        return dirs.FirstOrDefault(d => File.Exists(Path.Combine(d, "cacheMinimapBiome")) && MapRenderer.SeedOf(d) == w.Seed);
    }

    public static bool GameRunning()
    {
        try { return Process.GetProcessesByName("valheim").Length > 0 || (!OperatingSystem.IsWindows() && Process.GetProcessesByName("valheim.x86_64").Length > 0); } catch { return false; }
    }

    public static string EditorDataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ValheimSaveEditor");
    public static string BackupDir => Path.Combine(EditorDataDir, "Backups");

    /// <summary>Error text for display: removes user folder and Steam account from paths inside it.</summary>
    public static string Scrub(string text) => Regex.Replace(Regex.Replace(text ?? "", @"[A-Za-z]:[\\/]Users[\\/][^\\/']+|/home/[^/']+", OperatingSystem.IsWindows() ? "%USERPROFILE%" : "~", RegexOptions.IgnoreCase), @"(userdata[\\/])\d+", "$1•••");

    /// <summary>Path for display only: hides the Windows user name and the Steam account number.</summary>
    public static string Display(string path)
    {
        if (string.IsNullOrEmpty(path)) return path;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var p = OperatingSystem.IsWindows() ? path.Replace('/', '\\') : path;
        var steam = SteamRoot;
        if (steam != null && p.StartsWith(steam, StringComparison.OrdinalIgnoreCase)) p = "%STEAM%" + p[steam.Length..];
        else if (!string.IsNullOrEmpty(home) && p.StartsWith(home, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) p = (OperatingSystem.IsWindows() ? "%USERPROFILE%" : "~") + p[home.Length..];
        p = Regex.Replace(p, @"(userdata[\\/])\d+", "$1•••");
        // safety net for any other spelling of a user folder
        p = Regex.Replace(p, @"^[A-Za-z]:[\\/]Users[\\/][^\\/]+", "%USERPROFILE%", RegexOptions.IgnoreCase);
        p = Regex.Replace(p, @"^/home/[^/]+", "~");
        return p;
    }
}

/// <summary>Editor backups: one zip-free copy per save in %LOCALAPPDATA%\ValheimSaveEditor\Backups (never inside the Steam Cloud folder).</summary>
public static class Backups
{
    public sealed class Entry { public string Path; public string Label; public DateTime Time; public bool IsWorld; public long Size; public string Original; }

    public static string BackupCharacter(string file)
    {
        var dir = Path.Combine(SavePaths.BackupDir, "characters", DateTime.Now.ToString("yyyyMMdd-HHmmss") + "_" + Path.GetFileNameWithoutExtension(file));
        Directory.CreateDirectory(dir);
        File.Copy(file, Path.Combine(dir, Path.GetFileName(file)), true);
        File.WriteAllText(Path.Combine(dir, "origin.txt"), file);
        return dir;
    }

    public static string BackupWorld(WorldSave w)
    {
        var dir = Path.Combine(SavePaths.BackupDir, "worlds", DateTime.Now.ToString("yyyyMMdd-HHmmss") + "_" + Safe(w.DisplayName));
        Directory.CreateDirectory(dir);
        foreach (var f in w.Files()) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), true);
        File.WriteAllText(Path.Combine(dir, "origin.txt"), w.Id);
        return dir;
    }

    private static string Safe(string s) => string.Concat(s.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

    public static List<Entry> List()
    {
        var res = new List<Entry>();
        foreach (var kind in new[] { "characters", "worlds" })
        {
            var root = Path.Combine(SavePaths.BackupDir, kind);
            if (!Directory.Exists(root)) continue;
            foreach (var d in Directory.GetDirectories(root))
            {
                var name = Path.GetFileName(d);
                var t = DateTime.TryParseExact(name.Length >= 15 ? name[..15] : "", "yyyyMMdd-HHmmss", null, System.Globalization.DateTimeStyles.None, out var dt) ? dt : Directory.GetCreationTime(d);
                var origin = File.Exists(Path.Combine(d, "origin.txt")) ? File.ReadAllText(Path.Combine(d, "origin.txt")).Trim() : null;
                long size = Directory.GetFiles(d).Where(f => !f.EndsWith("origin.txt")).Sum(f => new FileInfo(f).Length);
                res.Add(new Entry { Path = d, Label = name.Length > 16 ? name[16..] : name, Time = t, IsWorld = kind == "worlds", Size = size, Original = origin });
            }
        }
        return res.OrderByDescending(e => e.Time).ToList();
    }

    /// <summary>Files that make up a world save; everything else in its folder (e.g. the minimap cache) is not touched by a restore.</summary>
    private static bool IsWorldFile(string f) => Path.GetExtension(f).ToLowerInvariant() is ".fwl2" or ".db2" or ".chunks" or ".ok" or ".chunk";

    /// <summary>Safety copy of what a restore is about to overwrite.</summary>
    private static void BackupCurrent(Entry e)
    {
        if (!e.IsWorld) { if (File.Exists(e.Original)) BackupCharacter(e.Original); return; }
        var files = Directory.Exists(e.Original) ? Directory.GetFiles(e.Original)
            : File.Exists(e.Original) ? new[] { e.Original, Path.ChangeExtension(e.Original, ".db") }.Where(File.Exists).ToArray() : Array.Empty<string>();
        if (files.Length == 0) return;
        var dir = Path.Combine(SavePaths.BackupDir, "worlds", DateTime.Now.ToString("yyyyMMdd-HHmmss") + "_" + Safe(Path.GetFileNameWithoutExtension(e.Original.TrimEnd('\\', '/'))));
        Directory.CreateDirectory(dir);
        foreach (var f in files) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), true);
        File.WriteAllText(Path.Combine(dir, "origin.txt"), e.Original);
    }

    /// <summary>Copies the backup's files back to where they came from (after a safety copy of the current state).</summary>
    public static void Restore(Entry e)
    {
        if (string.IsNullOrEmpty(e.Original)) throw new InvalidOperationException("Unknown original location");
        BackupCurrent(e);
        var files = Directory.GetFiles(e.Path).Where(f => !f.EndsWith("origin.txt")).ToList();
        if (e.IsWorld)
        {
            var target = Directory.Exists(e.Original) || !e.Original.EndsWith(".fwl", StringComparison.OrdinalIgnoreCase) ? e.Original : Path.GetDirectoryName(e.Original);
            Directory.CreateDirectory(target);
            foreach (var f in files) File.Copy(f, Path.Combine(target, Path.GetFileName(f)), true);
            // the game loads the highest save number: files written after the backup must go, or the restored world would be ignored
            if (Directory.Exists(e.Original))
            {
                var keep = files.Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var f in Directory.GetFiles(target)) if (IsWorldFile(f) && !keep.Contains(Path.GetFileName(f))) File.Delete(f);
            }
        }
        else
        {
            Directory.CreateDirectory(Path.GetDirectoryName(e.Original)!);
            File.Copy(files[0], e.Original, true);
        }
    }
}
