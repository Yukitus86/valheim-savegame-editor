# Adds locations, random events and a few constants to gamedata.json.
import UnityPy, json, sys, csv, io
GAME = r"C:/Program Files (x86)/Steam/steamapps/common/Valheim/valheim_Data/"
B = GAME + "StreamingAssets/SoftRef/Bundles/"
path = sys.argv[1]
d = json.load(open(path, encoding="utf8"))
from gen_gamedata_helpers import stable_hash, load_loc
loc_en, loc_de = load_loc(GAME)
def L(tok):
    k = tok[1:] if tok.startswith("$") else tok
    en = loc_en.get(k, ""); return en, loc_de.get(k, "") or en
env = UnityPy.load(B + "d59cfac", B + "c4210710")
locs, events, consts = {}, {}, {}
for o in env.objects:
    if o.type.name != "MonoBehaviour": continue
    try: tt = o.read_typetree()
    except Exception: continue
    k = tt.keys()
    if "m_locations" in k:
        for l in tt["m_locations"]:
            n = l.get("m_prefabName") or ""
            if not n or not l.get("m_enable", 1): continue
            locs[n] = dict(p=n, h=stable_hash(n), b=l.get("m_biome", 0), u=l.get("m_unique", 0), q=l.get("m_quantity", 0), g=l.get("m_group", ""), icon=l.get("m_iconPlaced", 0) or l.get("m_iconAlways", 0))
        for e in tt.get("m_events", []):
            n = e.get("m_name", "")
            if n and n not in events:
                en, de = L(e.get("m_startMessage", ""))
                events[n] = dict(n=n, en=en or n, de=de or en or n)
    if "m_pixelSize" in k and "m_textureSize" in k: consts["pixelSize"] = tt["m_pixelSize"]; consts["textureSize"] = tt["m_textureSize"]
    if "m_dayLengthSec" in k: consts["dayLength"] = tt["m_dayLengthSec"]
d["locations"] = list(locs.values()); d["events"] = list(events.values()); d["consts"] = consts
json.dump(d, open(path, "w", encoding="utf8"), ensure_ascii=False, separators=(",", ":"))
print(len(locs), len(events), consts)
print([l["p"] for l in locs.values() if l["u"] or l["q"] <= 5][:80])


