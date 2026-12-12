# Builds GitHub screenshots (docs/screenshots/*.jpg) and Nexus images (nexusmods/images/*.png) from --shots renders.
#   mkimages.py <shots> <root>            everything (needs a full --shots run with Valheim installed for real icons)
#   mkimages.py <shots> <root> --brand    only header + thumbnail (thumbnail reuses nexusmods/images/02_overview.png)
#   mkimages.py <shots> <root> --viewer   only the custom data viewer picture (needs en_01_CharacterPage_100 + en_viewer)
import sys, os
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageEnhance
shots, root = sys.argv[1], sys.argv[2]
mode = sys.argv[3] if len(sys.argv) > 3 else "all"
S = lambda n: Image.open(os.path.join(shots, n)).convert("RGB")
LANGS = "English · Deutsch · Русский"
pick = [("overview", "en_00_OverviewPage_0.png"), ("character", "en_01_CharacterPage_0.png"), ("character-more", "en_01_CharacterPage_100.png"),
        ("inventory", "en_02_InventoryPage_0.png"), ("skills", "en_03_SkillsPage_0.png"), ("discoveries", "en_04_ProgressPage_0.png"),
        ("map", "en_05_MapPage_0.png"), ("statistics", "en_06_StatsPage_0.png"), ("world", "en_07_WorldPage_0.png"), ("world-modifiers", "en_07_WorldPage_100.png"),
        ("world-objects", "en_08_ObjectsPage_0.png"), ("backups", "en_09_BackupsPage_0.png"), ("overview-de", "de_00_OverviewPage_0.png"), ("overview-ru", "ru_00_OverviewPage_0.png")]
for name, f in (pick if mode == "all" else []):
    S(f).save(os.path.join(root, "docs/screenshots", name + ".jpg"), quality=90, optimize=True)
FB = "C:/Windows/Fonts/bahnschrift.ttf"
def font(sz, w="Bold"):
    f = ImageFont.truetype(FB, sz)
    try: f.set_variation_by_name(w)
    except Exception: pass
    return f
art = Image.open(os.path.join(root, "assets/icon_source.png")).convert("RGB")
emblem = Image.open(os.path.join(root, "src/ValheimSaveEditor/logo.png")).convert("RGBA")
GOLD, GREY, FROST = (245, 165, 36), (205, 214, 226), (79, 216, 255)
def bg(w, h):
    b = art.resize((w, int(w * art.height / art.width))).crop((0, 0, w, h)) if w / h > art.width / art.height else art.resize((int(h * art.width / art.height), h)).crop((0, 0, w, h))
    b = b.filter(ImageFilter.GaussianBlur(10)); b = ImageEnhance.Brightness(b).enhance(0.38)
    ov = Image.new("RGBA", (w, h)); d = ImageDraw.Draw(ov)
    for x in range(w): d.line([(x, 0), (x, h)], fill=(6, 10, 16, int(200 * (1 - x / w) ** 1.3)))
    b = b.convert("RGBA"); b.alpha_composite(ov); return b
def viewer():
    # character page (expert area) dimmed, viewer window on top
    page = S("en_01_CharacterPage_100.png").convert("RGBA")
    page = Image.alpha_composite(page, Image.new("RGBA", page.size, (4, 7, 12, 150)))
    v = Image.open(os.path.join(shots, "en_viewer.png")).convert("RGBA")
    page.alpha_composite(v, ((page.width - v.width) // 2 + 120, (page.height - v.height) // 2))
    page = page.convert("RGB")
    page.save(os.path.join(root, "nexusmods/images/15_custom_data_viewer.png"), optimize=True)
    page.save(os.path.join(root, "docs/screenshots/custom-data.jpg"), quality=90, optimize=True)
if mode == "--viewer":
    viewer(); print("ok"); sys.exit()
# ---- header 1300x372
h = bg(1300, 372); d = ImageDraw.Draw(h)
em = emblem.resize((300, 300)); h.alpha_composite(em, (60, 36))
d.text((420, 92), "VALHEIM", font=font(44), fill=GREY)
d.text((418, 140), "SAVE EDITOR", font=font(78), fill=GOLD)
d.text((422, 240), "Inventory · Skills · Map · World · Chests", font=font(30, "Regular"), fill=GREY)
d.text((422, 284), LANGS + " · Windows & Linux", font=font(24, "Regular"), fill=FROST)
h.convert("RGB").save(os.path.join(root, "nexusmods/images/00_header_1300x372.png"))
# ---- thumbnail 1920x1080
t = bg(1920, 1080); d = ImageDraw.Draw(t)
shot = (Image.open(os.path.join(root, "nexusmods/images/02_overview.png")).convert("RGB") if mode == "--brand" else S("en_00_OverviewPage_0.png")).resize((1120, 700))
frame = Image.new("RGBA", (1136, 716), (245, 165, 36, 255))
glow = Image.new("RGBA", (1920, 1080)); ImageDraw.Draw(glow).rectangle([740, 300, 1880, 1020], fill=(245, 165, 36, 120)); glow = glow.filter(ImageFilter.GaussianBlur(30))
t.alpha_composite(glow); t.alpha_composite(frame, (752, 312)); t.paste(shot, (760, 320))
t.alpha_composite(emblem.resize((250, 250)), (90, 90))
d.text((370, 120), "VALHEIM", font=font(64), fill=GREY)
d.text((366, 188), "SAVE EDITOR", font=font(110), fill=GOLD)
lines = ["Character · Inventory · Skills", "Map · fog of war · teleport", "Bosses · World modifiers", "Chests · Portals · Tames", "Automatic backups", LANGS]
for i, l in enumerate(lines):
    y = 430 + i * 84
    d.polygon([(104, y + 22), (116, y + 10), (128, y + 22), (116, y + 34)], fill=GOLD)
    d.text((146, y), l, font=font(42, "SemiBold"), fill=(235, 240, 246))
t.convert("RGB").save(os.path.join(root, "nexusmods/images/01_thumbnail_1920x1080.png"))
if mode == "--brand":
    print("ok"); sys.exit()
viewer()
# ---- gallery
gal = [("02_overview", "en_00_OverviewPage_0.png"), ("03_character", "en_01_CharacterPage_0.png"), ("04_inventory", "en_02_InventoryPage_0.png"), ("05_skills", "en_03_SkillsPage_0.png"),
       ("06_discoveries", "en_04_ProgressPage_0.png"), ("07_map", "en_05_MapPage_0.png"), ("08_statistics", "en_06_StatsPage_0.png"), ("09_world", "en_07_WorldPage_0.png"),
       ("10_world_modifiers", "en_07_WorldPage_100.png"), ("11_world_objects", "en_08_ObjectsPage_0.png"), ("12_backups", "en_09_BackupsPage_0.png"), ("13_german_ui", "de_00_OverviewPage_0.png"),
       ("14_russian_ui", "ru_00_OverviewPage_0.png")]
for n, f in gal: S(f).save(os.path.join(root, "nexusmods/images", n + ".png"), optimize=True)
print("ok")
