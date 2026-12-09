using VSE.Core;

namespace VSE.UI.Pages;

/// <summary>One-click edits shared by several pages.</summary>
public static class Actions
{
    public static void RestoreVitals(PlayerData p)
    {
        p.Health = p.MaxHealth;
        p.Stamina = p.MaxStamina;
        p.Eitr = p.MaxEitr;
    }

    public static int RepairAll(PlayerData p)
    {
        int n = 0;
        foreach (var it in p.Inventory)
        {
            var gi = it.Info;
            if (gi == null || gi.UseDurability != 1) continue;
            float max = gi.DurabilityAt(it.Quality);
            if (it.Durability < max) { it.Durability = max; n++; }
        }
        return n;
    }

    public static void SetAllSkills(PlayerData p, float level)
    {
        foreach (var sk in GameDb.D.Skills)
        {
            var s = p.GetSkill(sk.Id, true);
            s.Level = Math.Clamp(level, 0, 100);
            s.Accumulator = 0;
        }
    }

    public static int UnlockRecipes(PlayerData p)
    {
        int before = p.KnownRecipes.Count;
        var set = new HashSet<string>(p.KnownRecipes);
        foreach (var r in GameDb.D.Recipes)
        {
            var gi = GameDb.ItemByPrefab(r.Item);
            if (gi != null && set.Add(gi.Token)) p.KnownRecipes.Add(gi.Token);
        }
        return p.KnownRecipes.Count - before;
    }

    public static int UnlockPieces(PlayerData p)
    {
        int before = p.KnownRecipes.Count;
        var set = new HashSet<string>(p.KnownRecipes);
        foreach (var pc in GameDb.D.Pieces)
            if (set.Add(pc.Token)) p.KnownRecipes.Add(pc.Token);
        return p.KnownRecipes.Count - before;
    }

    public static void MaxStations(PlayerData p)
    {
        foreach (var st in GameDb.D.Stations)
        {
            int i = p.KnownStations.FindIndex(k => k.Key == st.Token);
            if (i >= 0) p.KnownStations[i] = new(st.Token, Math.Max(p.KnownStations[i].Value, st.MaxLevel));
            else p.KnownStations.Add(new(st.Token, st.MaxLevel));
        }
    }

    public static int DiscoverMaterials(PlayerData p)
    {
        int before = p.KnownMaterials.Count;
        var set = new HashSet<string>(p.KnownMaterials);
        foreach (var gi in GameDb.Items)
            if (set.Add(gi.Token)) p.KnownMaterials.Add(gi.Token);
        return p.KnownMaterials.Count - before;
    }

    public static int AllTrophies(PlayerData p)
    {
        int before = p.Trophies.Count;
        var set = new HashSet<string>(p.Trophies);
        foreach (var gi in GameDb.Items.Where(i => i.Type == 13))
            if (set.Add(gi.Prefab)) p.Trophies.Add(gi.Prefab);
        return p.Trophies.Count - before;
    }

    public static void UnlockEverything(PlayerData p)
    {
        UnlockRecipes(p); UnlockPieces(p); MaxStations(p); DiscoverMaterials(p); AllTrophies(p);
    }

    public static int RevealAllMaps(Character c)
    {
        int n = 0;
        foreach (var w in c.Worlds)
        {
            var m = w.Map;
            if (m == null) continue;
            Array.Fill(m.Explored, (byte)1);
            n++;
        }
        return n;
    }

    public static IEnumerable<GameItem> Trophies => GameDb.Items.Where(i => i.Type == 13).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase);

    /// <summary>Puts an item into the first free slot of the inventory. Returns false when the grid is full.</summary>
    public static bool AddItem(PlayerData p, GameItem gi, int stack, int rows, (int x, int y)? at = null)
    {
        var free = at ?? FreeSlot(p, rows);
        if (free == null) return false;
        var it = new Item
        {
            Hash = gi.Hash, Stack = Math.Clamp(stack, 1, Math.Max(1, gi.MaxStack)), Quality = 1,
            X = free.Value.x, Y = free.Value.y, PickedUp = true,
        };
        it.Durability = gi.DurabilityAt(1);
        p.Inventory.Add(it);
        return true;
    }

    public static (int x, int y)? FreeSlot(PlayerData p, int rows)
    {
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < 8; x++)
                if (!p.Inventory.Any(i => i.X == x && i.Y == y)) return (x, y);
        return null;
    }
}
