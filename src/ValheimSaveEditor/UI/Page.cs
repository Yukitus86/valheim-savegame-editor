using System.Windows;
using VSE.Core;

namespace VSE.UI;

/// <summary>What the pages work on: the loaded character and (optionally) a world.</summary>
public sealed class Session
{
    public Character Char;
    public SaveEntry CharEntry;
    public WorldSave World;
    public SaveEntry WorldEntry;
    public bool CharDirty, WorldDirty;
    public event Action DirtyChanged;

    public Action<string, bool> ToastSink;
    public Action RefreshSink;
    /// <summary>A save file was restored from a backup: reload it if it is open.</summary>
    public Action<string> RestoredSink;
    public Action<Type> NavigateSink;
    public Action<SaveEntry> SelectWorldSink;

    public PlayerData P => Char?.Player;

    private WorldObjects _objects; private WorldSave _objectsFor;
    /// <summary>Objects (chunks) of the loaded world – loaded on first use.</summary>
    public WorldObjects Objects
    {
        get
        {
            if (World == null) return null;
            if (_objectsFor != World) { _objects = null; _objectsFor = World; try { _objects = WorldObjects.Load(World); } catch { _objects = null; } }
            return _objects;
        }
    }
    public void ResetObjects() { _objects = null; _objectsFor = null; }
    public List<SaveEntry> AllCharacters = new();

    public void Changed() { CharDirty = true; DirtyChanged?.Invoke(); }
    public void WorldChanged() { WorldDirty = true; DirtyChanged?.Invoke(); }
    public void Toast(string msg, bool error = false) => ToastSink?.Invoke(msg, error);
    public void Refresh() => RefreshSink?.Invoke();
    public void Go<T>() where T : PageBase => NavigateSink?.Invoke(typeof(T));

    /// <summary>Name of the world a character-world entry belongs to (if that world is on this PC).</summary>
    public string WorldNameFor(long uid)
    {
        if (World != null && World.Uid == uid) return World.DisplayName;
        return KnownWorlds.TryGetValue(uid, out var n) ? n : null;
    }
    public Dictionary<long, string> KnownWorlds = new();
    public Dictionary<long, SaveEntry> KnownWorldEntries = new();
    /// <summary>Worlds on this PC that could not be read, with the reason.</summary>
    public List<(string Name, string Error)> UnreadableWorlds = new();
}

public abstract class PageBase
{
    public abstract string Glyph { get; }
    public abstract string Title { get; }
    public abstract string Subtitle { get; }
    /// <summary>0 = needs a character, 1 = needs a world, -1 = nothing.</summary>
    public virtual int Needs => 0;
    /// <summary>The page shows its title itself and uses the whole window (set while it is built).</summary>
    public bool OwnHeader { get; protected set; }
    public abstract UIElement Build(Session s);
}
