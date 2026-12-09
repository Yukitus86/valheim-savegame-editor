# Adds network prefab names (hash -> name, kind, token) and container sizes to gamedata.json.
import UnityPy, json, sys
from gen_gamedata_helpers import stable_hash, load_loc
GAME = r"C:/Program Files (x86)/Steam/steamapps/common/Valheim/valheim_Data/"
B = GAME + "StreamingAssets/SoftRef/Bundles/"
path = sys.argv[1]
d = json.load(open(path, encoding="utf8"))
en, de = load_loc(GAME)
env = UnityPy.load(B + "c4210710", B + "d59cfac")
gname = {}
comps = {}  # (file, go pathid) -> list of typetrees
znet = []
for f in env.files.values():
    for sn, sf in getattr(f, "files", {}).items():
        if not hasattr(sf, "objects"): continue
        for pid, o in sf.objects.items():
            if o.type.name == "GameObject":
                try: gname[(sn, pid)] = o.read().m_Name
                except Exception: pass
        for pid, o in sf.objects.items():
            if o.type.name != "MonoBehaviour": continue
            try: tt = o.read_typetree()
            except Exception: continue
            k = tt.keys()
            go = tt.get("m_GameObject", {}).get("m_PathID", 0)
            if "m_prefabs" in k and "m_nonNetViewPrefabs" in k: znet.append((sn, tt))
            comps.setdefault((sn, go), []).append(tt)
print("znetscene", len(znet), "gos", len(gname))
prefabs = {}
containers = {}
for sn, z in znet:
    for p in z["m_prefabs"]:
        if p["m_FileID"] != 0: continue
        key = (sn, p["m_PathID"]); name = gname.get(key)
        if not name: continue
        kind, tok = "other", ""
        cl = comps.get(key, [])
        for tt in cl:
            kk = tt.keys()
            if "m_itemData" in kk: kind, tok = "item", tt["m_itemData"]["m_shared"]["m_name"]
            elif "m_width" in kk and "m_height" in kk and "m_privacy" in kk:
                containers[name] = [tt["m_width"], tt["m_height"], tt.get("m_name", "")]
            elif "m_category" in kk and "m_resources" in kk and "m_craftingStation" in kk and kind == "other": kind, tok = "piece", tt["m_name"]
            elif "m_faction" in kk and "m_health" in kk: kind, tok = "creature", tt.get("m_name", "")
            elif "m_tamingTime" in kk: tok = tok  # tameable marker
        if any("m_tamingTime" in tt for tt in cl): kind = "tameable"
        if any("m_ownerName" in tt or "m_lootSpawn" in tt for tt in cl) and name.lower().startswith("player_tombstone"): kind = "tombstone"
        if any("m_sailObject" in tt or "m_controlGuiPos" in tt for tt in cl): kind = "ship"
        if any("m_target" in tt and "m_connected" in tt for tt in cl) or "portal" in name.lower(): kind = "portal" if kind in ("piece", "other") and "portal" in name.lower() else kind
        if any("m_spawnPoint" in tt and "m_nview" not in tt for tt in cl) and name.lower().startswith("bed"): kind = "bed"
        t = tok.lstrip("$") if tok else ""
        prefabs[name] = dict(p=name, h=stable_hash(name), k=kind, t=tok, en=en.get(t, ""), de=de.get(t, "") or en.get(t, ""))
d["prefabs"] = list(prefabs.values())
d["containers"] = containers
json.dump(d, open(path, "w", encoding="utf8"), ensure_ascii=False, separators=(",", ":"))
import collections
print(len(prefabs), collections.Counter(p["k"] for p in prefabs.values()), len(containers))
print(list(containers.items())[:15])
print([p["p"] for p in prefabs.values() if p["k"] in ("tameable","ship","tombstone","portal","bed")][:60])
