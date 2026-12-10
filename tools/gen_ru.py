# Builds src/ValheimSaveEditor/Data/gamedata_ru.json.gz: English game text -> Russian game text,
# for every English string used in the embedded gamedata.json.gz (items, pieces, skills, biomes, ...).
# Source: the game's own localization tables (Russian column). Run after pack.ps1 when the game updates.
import UnityPy, csv, io, json, gzip, os
GAME = r"C:/Program Files (x86)/Steam/steamapps/common/Valheim/valheim_Data/"
HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, "..", "src", "ValheimSaveEditor", "Data")

en, ru = {}, {}
env = UnityPy.load(GAME + "resources.assets")
for o in env.objects:
    if o.type.name != "TextAsset": continue
    d = o.read()
    if d.m_Name not in ("localization", "localization_deepnorth", "localization_witch", "localization_celebrationupdate", "localization_combatupdate", "localization_ashlands"): continue
    s = d.m_Script if isinstance(d.m_Script, str) else d.m_Script.decode("utf8", "replace")
    rows = list(csv.reader(io.StringIO(s))); h = rows[0]
    ie, ir = h.index("English"), h.index("Russian")
    for r in rows[1:]:
        if len(r) > max(ie, ir) and r[0]:
            if r[ie]: en.setdefault(r[0], r[ie])
            if r[ir]: ru.setdefault(r[0], r[ir])

gd = json.load(gzip.open(os.path.join(DATA, "gamedata.json.gz"), "rt", encoding="utf8"))
want, keyed = set(), {}
def add(text, token=None):
    if not text: return
    want.add(text)
    if token:
        k = token[1:] if token.startswith("$") else token
        if k in ru: keyed.setdefault(text, ru[k])
for i in gd["items"]: add(i.get("en"), i.get("t")); add(i.get("desc_en"))
for p in gd["pieces"]: add(p.get("en"), p.get("t"))
for s in gd["stations"]: add(s.get("en"), s.get("t"))
for e in gd["statusEffects"]: add(e.get("en"))
for s in gd["skills"]: add(s.get("en"), "skill_" + s["n"].lower()); add(s.get("den"), "skill_" + s["n"].lower() + "_description")
for e in gd.get("events") or []: add(e.get("en"))
for p in gd.get("prefabs") or []: add(p.get("en"), p.get("t"))
for k, v in (gd.get("loc") or {}).items():
    if v: add(v[0], k)
for lst in (gd.get("custom") or {}).values():
    for x in lst: add(x[1])

by_text = {}
for k, t in en.items():
    if k in ru: by_text.setdefault(t, ru[k])
out = {}
for t in want:
    r = keyed.get(t) or by_text.get(t)
    if r and r != t: out[t] = r
missing = [t for t in want if t not in out]
with gzip.open(os.path.join(DATA, "gamedata_ru.json.gz"), "wt", encoding="utf8") as f:
    json.dump(out, f, ensure_ascii=False, sort_keys=True)
print(f"{len(out)} of {len(want)} strings translated, {len(missing)} without Russian text")
print(sorted(missing)[:40])
