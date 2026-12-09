# Dev-time generator: reads the installed Valheim and writes the editor's embedded game database (gamedata.json).
import UnityPy, json, csv, io, sys, os, re, collections

GAME = r"C:/Program Files (x86)/Steam/steamapps/common/Valheim/valheim_Data/"
B = GAME + "StreamingAssets/SoftRef/Bundles/"
OUT = sys.argv[1]

def stable_hash(s):
    n1 = 5381; n2 = n1
    i = 0
    while i < len(s) and s[i] != '\0':
        n1 = ((n1 << 5) + n1) ^ ord(s[i]); n1 &= 0xFFFFFFFF
        if i == len(s) - 1 or s[i + 1] == '\0': break
        n2 = ((n2 << 5) + n2) ^ ord(s[i + 1]); n2 &= 0xFFFFFFFF
        i += 2
    r = (n1 + n2 * 1566083941) & 0xFFFFFFFF
    return r - 0x100000000 if r >= 0x80000000 else r

# ---------- localization ----------
loc_en, loc_de = {}, {}
env = UnityPy.load(GAME + "resources.assets")
for o in env.objects:
    if o.type.name == "TextAsset":
        d = o.read()
        if d.m_Name.startswith("localization") and d.m_Name in ("localization", "localization_deepnorth", "localization_witch", "localization_celebrationupdate", "localization_combatupdate", "localization_ashlands"):
            s = d.m_Script if isinstance(d.m_Script, str) else d.m_Script.decode('utf8', 'replace')
            rows = list(csv.reader(io.StringIO(s)))
            head = rows[0]
            ie, ig = head.index("English"), head.index("German")
            for r in rows[1:]:
                if len(r) > max(ie, ig) and r[0]:
                    if r[ie]: loc_en.setdefault(r[0], r[ie])
                    if r[ig]: loc_de.setdefault(r[0], r[ig])
print("loc", len(loc_en), len(loc_de))

def L(tok):
    if not tok: return ("", "")
    k = tok[1:] if tok.startswith("$") else tok
    en = loc_en.get(k, "")
    de = loc_de.get(k, "") or en
    return (en, de)

# ---------- bundles ----------
cab = json.load(open(os.path.join(os.path.dirname(__file__), "cabmap.json")))
main = UnityPy.load(B + "c4210710")
mainsf = None
for f in main.files.values():
    for n, sf in f.files.items():
        if hasattr(sf, "objects"): mainsf = sf
ext = [e.path.split("/")[-1] for e in mainsf.externals]

# icon sprites
icon_env = UnityPy.load(B + cab["CAB-f531b317d0bc7f817464ed4510ce99a3"][0])
sprite_names = {}  # (cabname, pathid) -> name
for f in icon_env.files.values():
    for n, sf in f.files.items():
        if not hasattr(sf, "objects"): continue
        for pid, o in sf.objects.items():
            if o.type.name == "Sprite":
                sprite_names[(n, pid)] = o.read().m_Name

def icon_of(pptr, sf_ext=ext):
    if not pptr or pptr.get("m_PathID", 0) == 0: return None
    fid = pptr["m_FileID"]
    if fid == 0: return None
    c = sf_ext[fid - 1]
    return sprite_names.get((c, pptr["m_PathID"]))

objs = mainsf.objects
go_name = {}
def gname(pid):
    if pid in go_name: return go_name[pid]
    o = objs.get(pid)
    n = o.read().m_Name if o is not None else None
    go_name[pid] = n
    return n

itemdrops, pieces, stations, extensions, recipes, ses = {}, {}, {}, [], [], {}
mb_go = {}
objectdb = None; sliders = []; toggles = []; buttons = []; piecetables = []
cnt = 0
for pid, o in objs.items():
    if o.type.name != "MonoBehaviour": continue
    try:
        tt = o.read_typetree()
    except Exception:
        continue
    cnt += 1
    k = tt.keys()
    gop = tt.get("m_GameObject", {}).get("m_PathID", 0)
    if "m_itemData" in k: itemdrops[gop] = tt; mb_go[pid] = gop
    elif "m_items" in k and "m_recipes" in k: objectdb = tt
    elif "m_pieces" in k and "m_canRemovePieces" in k: piecetables.append((gop, tt))
    elif "m_category" in k and "m_resources" in k and "m_craftingStation" in k and "m_icon" in k: pieces[gop] = tt
    elif "m_rangeBuild" in k and "m_name" in k: stations[pid] = (gop, tt)
    elif "m_craftingStation" in k and "m_maxStationDistance" in k: extensions.append(tt)
    elif "m_item" in k and "m_minStationLevel" in k: recipes.append((pid, tt))
    elif "m_modifier" in k and "m_settings" in k: sliders.append(tt)
    elif "m_enabledKey" in k: toggles.append(tt)
    elif "m_preset" in k and "m_keys" in k: buttons.append(tt)
    elif "m_ttl" in k and "m_name" in k and "m_icon" in k: ses[pid] = tt
print("mb", cnt, "items", len(itemdrops), "pieces", len(pieces), "stations", len(stations), "recipes", len(recipes), "se", len(ses))

# ---------- items (registered in ObjectDB) ----------
items = []
seen = set()
for p in objectdb["m_items"]:
    if p["m_FileID"] != 0: continue
    gop = p["m_PathID"]
    tt = itemdrops.get(gop)
    if not tt: continue
    name = gname(gop)
    if name in seen: continue
    seen.add(name)
    sh = tt["m_itemData"]["m_shared"]
    en, de = L(sh["m_name"])
    icons = sh.get("m_icons") or []
    ic = icon_of(icons[0]) if icons else None
    if not ic: continue
    dm = sh.get("m_damages", {})
    dmg = {k[2:]: v for k, v in dm.items() if isinstance(v, (int, float)) and v}
    items.append(dict(
        p=name, h=stable_hash(name), t=sh["m_name"], en=en or name, de=de or en or name,
        ty=sh["m_itemType"], st=sh["m_maxStackSize"], q=sh["m_maxQuality"], w=round(sh["m_weight"], 3), v=sh["m_value"],
        tp=sh["m_teleportable"], d=sh["m_maxDurability"], dl=sh["m_durabilityPerLevel"], ud=sh["m_useDurability"],
        var=sh["m_variants"], fh=sh["m_food"], fs=sh["m_foodStamina"], fe=sh["m_foodEitr"], fb=sh["m_foodBurnTime"], fr=sh["m_foodRegen"],
        ar=sh["m_armor"], al=sh["m_armorPerLevel"], bp=sh["m_blockPower"], sk=sh["m_skillType"], set=sh["m_setName"], ic=ic,
        dlc=sh.get("m_dlc", ""), dmg=dmg, desc_en=L(sh.get("m_description", ""))[0], desc_de=L(sh.get("m_description", ""))[1],
    ))
print("objectdb items", len(items))
by_go = {}
for gop, tt in itemdrops.items(): by_go[gop] = gname(gop)

# ---------- stations ----------
st_out = {}
ext_count = collections.Counter()
for e in extensions:
    cs = e["m_craftingStation"]
    if cs["m_FileID"] == 0: ext_count[cs["m_PathID"]] += 1
st_by_pid = {}
for pid, (gop, tt) in stations.items():
    tok = tt["m_name"]
    en, de = L(tok)
    mx = 1 + ext_count.get(pid, 0)
    cur = st_out.get(tok)
    if cur is None or mx > cur["max"]:
        st_out[tok] = dict(t=tok, en=en or tok, de=de or en or tok, max=mx, ic=icon_of(tt.get("m_icon")))
    st_by_pid[pid] = tok

def station_tok(pptr):
    if not pptr or pptr["m_FileID"] != 0 or pptr["m_PathID"] == 0: return None
    # pptr points to CraftingStation component
    return st_by_pid.get(pptr["m_PathID"])

# ---------- recipes ----------
rec_out = []
def item_prefab(pptr):
    if not pptr or pptr["m_FileID"] != 0: return None
    g = mb_go.get(pptr["m_PathID"])
    return gname(g) if g else None

for pid, tt in recipes:
    it = item_prefab(tt.get("m_item"))
    if not it or not tt.get("m_enabled", 1): continue
    res = []
    for r in tt.get("m_resources", []):
        rp = item_prefab(r.get("m_resItem"))
        if rp: res.append([rp, r.get("m_amount", 1), r.get("m_amountPerLevel", 0)])
    rec_out.append(dict(i=it, a=tt.get("m_amount", 1), s=station_tok(tt.get("m_craftingStation")), l=tt.get("m_minStationLevel", 1),
                        r=res, n=tt.get("m_Name", "")))
print("recipes", len(rec_out))

# ---------- pieces ----------
pc_out = []
seenp = set()
for gop, pt in piecetables:
    tname = gname(gop)
    for p in pt["m_pieces"]:
        if p["m_FileID"] != 0: continue
        tt = pieces.get(p["m_PathID"])
        if not tt: continue
        tok = tt["m_name"]
        if (tok, tname) in seenp: continue
        seenp.add((tok, tname))
        en, de = L(tok)
        res = []
        for r in tt.get("m_resources", []):
            rp = item_prefab(r.get("m_resItem"))
            if rp: res.append([rp, r.get("m_amount", 1)])
        pc_out.append(dict(t=tok, en=en or tok, de=de or en or tok, cat=tt["m_category"], ic=icon_of(tt.get("m_icon")),
                           tool=tname, s=station_tok(tt.get("m_craftingStation")), p=gname(p["m_PathID"]), r=res, en_ok=tt.get("m_enabled", 1)))
print("pieces", len(pc_out), "tables", [gname(g) for g, _ in piecetables])

# ---------- status effects (guardian powers etc.) ----------
se_out = []
for p in objectdb["m_StatusEffects"]:
    if p["m_FileID"] != 0: continue
    tt = ses.get(p["m_PathID"])
    if not tt: continue
    nm = tt.get("m_Name", "")
    en, de = L(tt["m_name"].split(" ")[0])
    se_out.append(dict(n=nm, t=tt["m_name"], en=en or nm, de=de or en or nm, ic=icon_of(tt.get("m_icon")), cd=tt.get("m_cooldown", 0), ttl=tt.get("m_ttl", 0)))
print("se", len(se_out))

# ---------- world modifiers ----------
mods = dict(
    sliders=[dict(mod=s["m_modifier"], name=s.get("m_toolTip", ""), settings=[dict(opt=x["m_modifierValue"], name=x["m_name"], keys=x["m_keys"]) for x in s["m_settings"]]) for s in sliders],
    toggles=[dict(key=t["m_enabledKey"], on=t["m_defaultOn"], tip=t.get("m_toolTip", "")) for t in toggles],
    presets=[dict(preset=b["m_preset"], keys=b["m_keys"]) for b in buttons],
)
print("mods", len(sliders), len(toggles), len(buttons))

# ---------- skills & misc tokens ----------
skills = {1: "Swords", 2: "Knives", 3: "Clubs", 4: "Polearms", 5: "Spears", 6: "Blocking", 7: "Axes", 8: "Bows", 9: "ElementalMagic", 10: "BloodMagic",
          11: "Unarmed", 12: "Pickaxes", 13: "WoodCutting", 14: "Crossbows", 100: "Jump", 101: "Sneak", 102: "Run", 103: "Swim", 104: "Fishing",
          105: "Cooking", 106: "Farming", 107: "Crafting", 108: "Dodge", 110: "Ride"}
sk_out = []
for i, n in skills.items():
    en, de = L("skill_" + n.lower())
    sk_out.append(dict(id=i, n=n, en=en or n, de=de or en or n, den=L("skill_" + n.lower() + "_description")[0], dde=L("skill_" + n.lower() + "_description")[1]))

extra_tokens = {}
for k in list(loc_en.keys()):
    if k.startswith(("biome_", "enemy_", "piece_", "se_", "msg_", "item_", "skill_", "menu_", "settings_", "location_", "raid_", "event_")) or re.match(r"^(modifier|preset)_", k):
        pass
# tokens of interest for the UI (biomes, enemies for pins/kills, guardian powers, world modifier names)
want = [k for k in loc_en if k.startswith(("biome_", "enemy_", "modifier_", "preset_", "location_"))]
for k in want:
    extra_tokens[k] = [loc_en.get(k, ""), loc_de.get(k, "") or loc_en.get(k, "")]

out = dict(version="1.0.32", items=items, recipes=rec_out, pieces=pc_out, stations=list(st_out.values()), statusEffects=se_out,
           skills=sk_out, modifiers=mods, loc=extra_tokens)
json.dump(out, open(OUT, "w", encoding="utf8"), ensure_ascii=False, separators=(",", ":"))
print("written", OUT, os.path.getsize(OUT))

