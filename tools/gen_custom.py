import UnityPy, json
B = r"C:/Program Files (x86)/Steam/steamapps/common/Valheim/valheim_Data/StreamingAssets/SoftRef/Bundles/"
env = UnityPy.load(B + "c4210710")
names = {"beard": [], "hair": []}
from gen_gamedata_helpers import load_loc
en, de = load_loc(r"C:/Program Files (x86)/Steam/steamapps/common/Valheim/valheim_Data/")
for o in env.objects:
    if o.type.name != "MonoBehaviour": continue
    try: tt = o.read_typetree()
    except Exception: continue
    if "m_itemData" in tt and tt["m_itemData"]["m_shared"]["m_itemType"] == 10:
        go = o.read().m_GameObject.read().m_Name
        tok = tt["m_itemData"]["m_shared"]["m_name"].lstrip("$")
        k = "beard" if go.lower().startswith("beard") else "hair"
        names[k].append([go, en.get(tok, go), de.get(tok, "") or en.get(tok, go)])
for k in names: names[k].sort(key=lambda x: (len(x[0]), x[0]))
json.dump(names, open("custom.json", "w", encoding="utf8"), ensure_ascii=False)
print({k: len(v) for k, v in names.items()}, names["beard"][:5], names["hair"][:5])
