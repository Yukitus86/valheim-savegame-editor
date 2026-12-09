import UnityPy, csv, io
def stable_hash(s):
    n1 = 5381; n2 = n1; i = 0
    while i < len(s) and s[i] != '\0':
        n1 = (((n1 << 5) + n1) ^ ord(s[i])) & 0xFFFFFFFF
        if i == len(s) - 1 or s[i + 1] == '\0': break
        n2 = (((n2 << 5) + n2) ^ ord(s[i + 1])) & 0xFFFFFFFF
        i += 2
    r = (n1 + n2 * 1566083941) & 0xFFFFFFFF
    return r - 0x100000000 if r >= 0x80000000 else r
def load_loc(GAME):
    en, de = {}, {}
    env = UnityPy.load(GAME + "resources.assets")
    for o in env.objects:
        if o.type.name == "TextAsset":
            d = o.read()
            if d.m_Name.startswith("localization") and d.m_Name in ("localization", "localization_deepnorth", "localization_witch", "localization_celebrationupdate", "localization_combatupdate", "localization_ashlands"):
                s = d.m_Script if isinstance(d.m_Script, str) else d.m_Script.decode('utf8', 'replace')
                rows = list(csv.reader(io.StringIO(s))); h = rows[0]; ie, ig = h.index("English"), h.index("German")
                for r in rows[1:]:
                    if len(r) > max(ie, ig) and r[0]:
                        if r[ie]: en.setdefault(r[0], r[ie])
                        if r[ig]: de.setdefault(r[0], r[ig])
    return en, de
