# Lists UI texts that have no Russian translation yet in src/ValheimSaveEditor/Data/lang_ru.json.
# Collects the English argument of every Loc.T(de, en) / Loc.F(de, en, ...) call, the En column of the
# small tables in WorldPage/MapLayers/StatsPage and the statistic labels (StatId names split into words).
import re, os, glob, json
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
def args_at(s, i):
    depth, args, cur, j = 0, [], "", i
    while j < len(s):
        c = s[j]
        if c == '"' or (c in "$@" and s[j + 1] == '"'):
            k = j + (1 if c in "$@" else 0); verb = c == "@"; k += 1
            while True:
                if s[k] == "\\" and not verb: k += 2; continue
                if s[k] == '"':
                    if verb and s[k + 1] == '"': k += 2; continue
                    break
                k += 1
            cur += s[j:k + 1]; j = k + 1; continue
        if c in "([{": depth += 1
        if c in ")]}":
            if depth == 0: args.append(cur.strip()); return args
            depth -= 1
        if c == "," and depth == 0: args.append(cur.strip()); cur = ""; j += 1; continue
        cur += c; j += 1
def unesc(s): return re.sub(r"\\(.)", lambda m: {"n": "\n", "t": "\t", "\\": "\\", '"': '"'}[m.group(1)], s)
keys, dynamic = set(), []
for f in glob.glob(ROOT + "/src/**/*.cs", recursive=True):
    if os.sep + "obj" + os.sep in f or os.sep + "bin" + os.sep in f: continue
    s = open(f, encoding="utf-8-sig").read()
    for m in re.finditer(r"Loc\.[TF]\(", s):
        a = args_at(s, m.end())
        lit = re.match(r'^"((?:[^"\\]|\\.)*)"$', a[1]) if len(a) > 1 else None
        if lit: keys.add(unesc(lit.group(1)))
        else: dynamic.append(f"{os.path.basename(f)}:{s.count(chr(10), 0, m.start()) + 1}  {a}")
pages = "".join(open(os.path.join(ROOT, "src/ValheimSaveEditor/UI/Pages", p), encoding="utf-8-sig").read() for p in ("WorldPage.cs", "MapLayers.cs", "StatsPage.cs"))
keys |= set(re.findall(r'\("[a-z_]+", "[^"]+", "([^"]+)"(?:, \d+, \d+)?\)', pages))
keys |= set(re.findall(r'\("[A-Za-z_0-9]+", "@\w+", "([^"]+)", "[^"]+", "#', pages))
keys |= set(re.findall(r'\("[^"]+", "([^"]+)", "@\w+", Ui\.', pages))
cs = open(os.path.join(ROOT, "src/ValheimSaveEditor/Core/Character.cs"), encoding="utf-8-sig").read()
body = re.search(r"enum StatId\s*\{([^}]*)\}", cs).group(1)
keys |= {re.sub(r"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ", n.strip()) for n in body.split(",") if n.strip()}
ru = json.load(open(os.path.join(ROOT, "src/ValheimSaveEditor/Data/lang_ru.json"), encoding="utf8"))
missing = sorted(k for k in keys if k not in ru and k.strip("–· ") != "")
print(f"{len(keys)} texts, {len(missing)} without Russian")
for k in missing: print("  MISSING:", repr(k))
print("dynamic (translated at runtime via the tables above):")
for d in dynamic: print("  ", d)
