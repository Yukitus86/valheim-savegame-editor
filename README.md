<div align="center">

<img src="src/ValheimSaveEditor/logo.png" width="128" alt="Valheim Savegame Editor"/>

# ⚔️ Valheim – Savegame Editor

**Release 1.6 · Windows & Linux / Steam Deck · English · Deutsch · Русский · for Valheim 1.0.x**

[![release](https://img.shields.io/github/v/release/Yukitus86/valheim-savegame-editor?label=release&color=0078D6)](https://github.com/Yukitus86/valheim-savegame-editor/releases/latest)
[![downloads](https://img.shields.io/github/downloads/Yukitus86/valheim-savegame-editor/total?label=downloads&color=4c1)](https://github.com/Yukitus86/valheim-savegame-editor/releases)
![Windows x64](https://img.shields.io/badge/Windows-x64-0078D6)
![Linux x64](https://img.shields.io/badge/Linux-x64-FCC624)
[![license](https://img.shields.io/github/license/Yukitus86/valheim-savegame-editor?label=license&color=4c1)](LICENSE)

Edit your viking and your world – character, inventory, skills, trophies, recipes, the **real world map**,
bosses, world modifiers, **chest contents, portals and tamed animals** – with the game's **own icons**,
in a dark futuristic HUD design.

[**⬇ Download (Releases)**](https://github.com/Yukitus86/valheim-savegame-editor/releases/latest) ·
[Deutsch ↓](#-kurzanleitung-deutsch) ·
[Русский ↓](#-краткое-руководство-русский)

![Overview](docs/screenshots/overview.jpg)

</div>

---

## Contents

1. [Features](#features)
2. [Download & installation](#download--installation)
3. [First start](#first-start)
4. [Guide – every page explained](#guide--every-page-explained)
5. [Saving & backups](#saving--backups)
6. [Troubleshooting](#troubleshooting)
7. [FAQ](#faq)
8. [Building from source](#building-from-source)
9. [Changelog](#changelog)
10. [Kurzanleitung (Deutsch)](#-kurzanleitung-deutsch)
11. [Краткое руководство (Русский)](#-краткое-руководство-русский)

---

## Features

| | |
|---|---|
| 🧔 **Character** | Name, body type, beard & hair, skin and hair colour, health / stamina / eitr, active meals with remaining time, guardian power & cooldown, inventory rows (up to 9). |
| 🎒 **Inventory** | 8 × N grid with the game's icons, drag & drop (stacks merge), stack / level (also beyond the normal maximum) / durability / style / equipped / world level / crafter, searchable item browser with all 994 items, repair · fill · max quality · sort, save & load loadouts. |
| ⭐ **Skills** | All 24 skills with icons, sliders and presets (all 100 / 50 / +10 / 0). |
| 📜 **Discoveries** | Trophy wall, known recipes, build pieces per tool, crafting-station levels, discovered items and biomes – click to toggle. |
| 🗺️ **Real world map** | Rendered from the game's own minimap data: fog-of-war brush, pins, portals with their **connections**, beds, graves, tamed animals, ships (also from mods), bosses, traders, **dungeons** and **ore** – every kind can be switched on and off, with **search**. **Teleport** (set your logout point) and set **home** by clicking. Merge the map of another character. |
| 📊 **Statistics** | All 205 player statistics by topic plus kills per creature, with charts for powers used, causes of death and slain creatures. |
| 🌍 **World** | Day & time of day, defeated bosses (incl. Deep North), milestones, active raid, **world modifiers** (presets, combat, death penalty, resources, raids, portals, toggles, fine tuning, world level), raw keys. |
| 📦 **World objects** | Contents of every chest, barrel, treasure chest and ship cargo – search an item across all containers, take everything into your inventory. Rename / pair portals, name and level tamed animals, recover or remove tombstones, edit signs, see who owns which bed, clean up dropped items. Show any of them on the map or **set a pin** there. |
| 💾 **Safe** | Unchanged data is written back **byte-identical**, automatic backup before every save, one-click restore. Character files are written with the game's own SHA-512 checksum. |
| ☁️ **Local & Steam Cloud** | Finds characters and worlds in `LocalLow\IronGate\Valheim` and in every Steam Cloud folder. |
| 🌐 **Languages** | English (default), German and Russian – pick one from the language menu at the top right at any time. Item, skill and world names come from the game's own translations. |

> [!NOTE]
> **No game files are shipped.** The item and piece icons are read **at runtime from your own Valheim installation**
> and cached locally. The world map is drawn from the minimap cache Valheim writes for every world you have played.

---

## Download & installation

Go to **[Releases](https://github.com/Yukitus86/valheim-savegame-editor/releases/latest)**:

| System | File | Size |
|---|---|---|
| **Windows 10 / 11 (x64)** | `ValheimSaveEditor-v1.6-Windows.zip` (contains one `.exe`) | ~54 MB |
| **Linux / Steam Deck (x64)** | `ValheimSaveEditor-v1.6-Linux-x64.tar.gz` | ~41 MB |

Nothing else needs to be installed – .NET is included in the single file.

### Windows

1. Download the `.zip` and extract it anywhere (e.g. your Desktop).
2. Double-click **`ValheimSaveEditor.exe`**.
3. If Windows SmartScreen shows *“Windows protected your PC”*: click **More info → Run anyway**
   (the file is not code-signed – that is normal for free fan tools).

### Vortex (optional)

You can also manage the editor with **Vortex**: add the zip as a mod and set its **mod type to “Engine Injector”** –
Vortex then puts it into the game folder, where it does not get in the way of BepInEx. Add `ValheimSaveEditor.exe`
as a **tool** on the Vortex dashboard to start it with one click and let Vortex check for updates. (Tip from megapatato – thanks!)

### Linux / Steam Deck

> [!WARNING]
> The Linux build is the same editor rebuilt with Avalonia. It was tested by running that build on Windows –
> **it has not been run on a real Linux PC or Steam Deck yet.** The automatic backups protect your saves; please
> report whether it works.

1. Steam Deck: switch to **Desktop Mode** (Power button → *Switch to Desktop*).
2. Download `ValheimSaveEditor-v1.6-Linux-x64.tar.gz` and extract it (right-click → *Extract here*), or in a terminal:
   ```bash
   tar -xzf ValheimSaveEditor-v1.6-Linux-x64.tar.gz
   ./ValheimSaveEditor
   ```
3. If it doesn't start by double-click: right-click the file → *Properties → Permissions →* tick *Is executable*
   (or `chmod +x ValheimSaveEditor`).

The editor finds the saves of the **native Linux game** (`~/.config/unity3d/IronGate/Valheim`) and, if you play it through
Proton, inside the Proton prefix (`steamapps/compatdata/892970/…`) – plus Steam Cloud folders for normal and Flatpak Steam.

---

## First start

1. **Close Valheim.** The game writes character and world regularly and when it quits – it would overwrite your edits.
2. Start the editor – it finds your newest character and the matching world automatically.
3. The first start reads the item icons from your Valheim installation (about two seconds, once per game version).

**Top bar:** character and world selector (local / Steam Cloud) · **⟳ Reload** (F5) · **EN | DE** · **Save** (Ctrl+S).
**Bottom bar:** shows whether Valheim is running, the save file (click to open it in Explorer) and unsaved changes.

---

## Guide – every page explained

### Overview
Rings for health, stamina and eitr, deaths, kills, distance, buildings, trophies and skill points – and one-click
**quick actions**: *restore vitals, repair everything, master all skills, unlock everything, reveal maps, power ready now*.

### Character
![Character](docs/screenshots/character.jpg)

Name, body type, beard and hair style (with the game's names), skin and hair colour with presets and a small preview,
vitals, up to three **active meals** with remaining time, **guardian power** and cooldown.

![Character – more](docs/screenshots/character-more.jpg)

Further down: inventory rows, valkyrie intro, cheat flag, rune texts, Hugin tips, **duplicate / export / import** the
character file and an expert area for raw player keys and **custom data**.

**Custom data viewer (1.2):** mods often store their own data in the character (key = the mod's id, value = any string).
Each entry shows its type and size; the **eye** button opens a large viewer that pretty-prints JSON and decodes
Base64 (also gzip / zlib packed) – switch to *Raw value* to edit, *Copy* to grab it, **Export** saves all entries
(raw + decoded) as one `.json`. Item custom data in the inventory has the same viewer.

![Custom data viewer](docs/screenshots/custom-data.jpg)

### Inventory
![Inventory](docs/screenshots/inventory.jpg)

- **Drag** items to move or merge stacks, **click** a slot to edit stack, quality, durability, style, equipped, world level and crafter.
- The browser on the right lists all items with search and categories – **click** adds one, **Shift+click** a full stack.
- **Level:** pills plus a number field. The *Forge of Potential* raises items beyond their normal maximum – such levels are shown, editable and never lowered by *Max quality*.
- **Repair all, Fill stacks, Max quality, Sort, Clear**, and **Save / Load loadout** (JSON) to move a whole set to another character.
- **Mod items (1.3):** the save only stores a hash of an item's name, so items added by mods used to show up as *Unknown item*.
  The editor now searches your installed mods – the BepInEx plugin folder of the game (also used by Vortex) and the
  profiles of r2modman, Thunderstore Mod Manager and Gale – and shows the item's **name and the mod it comes from**.
  Mods somewhere else? Click *Choose mod folder…* on the item and pick their `BepInEx\plugins` (or profile) folder.
  Same for items in chests.

### Skills
![Skills](docs/screenshots/skills.jpg)

### Discoveries
![Discoveries](docs/screenshots/discoveries.jpg)

The tiles at the top switch between **trophies**, **recipes**, **build pieces** (hammer, hoe, cultivator, feast table), **items**, **stations** and **biomes**.
Owned items glow, missing ones are dimmed – one click toggles. *Collect all / Learn all / Unlock all* per tab.

### Map
![Map](docs/screenshots/map.jpg)

- **Mouse wheel** zooms, **right mouse button** pans.
- Tools: **Pan · Reveal · Hide** (brush with adjustable size) · **Pin** · **Teleport** (you spawn there on your next login) · **Home**.
- The map shows the world chosen at the top of the window. Worlds without a file on this PC (servers) can be picked in the side panel.
- **Layers** – switch every kind of marker on and off; the editor remembers your choice:
  - your pins by symbol (fire, house, hammer, dot, portal) and crossed-off pins
  - your positions: home, logout position, last death
  - portals, **portal links** (lines between connected portals), ships (also ships added by mods), beds, animals, tombstones
  - bosses (incl. Deep North) and traders
  - **dungeons of the whole map**: burial chambers, troll caves, sunken crypts, frost caves, infested mines, putrid holes, Hildir's quests …
  - **resources**: Jotunn remains, tar pits, drake nests, flametal on the whole map; copper, tin, silver, scrap, obsidian and leviathans
    only where somebody has already been – the game writes ore into the world file when an area is visited for the first time
- **Search** for a pin, a portal name, a dungeon or an ore: the map shows only the hits, the list is sorted by distance.
- Move the mouse over a spot to see *everything* there, also markers covered by others.
- *Pins → Add bosses & traders* writes them into your in-game map.
- **Merge map from another character** works like the cartography table.

### Statistics
![Statistics](docs/screenshots/statistics.jpg)

Charts show which **guardian powers** you use, what you **died** of and which creatures you slay most. Valheim stores only the kind of death,
not the creature that killed you.

### World
![World](docs/screenshots/world.jpg)

Day and time of day (*morning, noon, evening, +1 day*), **bosses** (click to toggle), milestones, the active raid
(*stop raid*, reset timer) and the **world modifiers** – exactly like the game's *edit world* menu, plus fine tuning in percent:

![World modifiers](docs/screenshots/world-modifiers.jpg)

### World objects
![World objects](docs/screenshots/world-objects.jpg)

Everything that is stored in the world's chunk files:
**containers** (edit contents, search an item in all chests, take all into inventory), **portals** (rename, green = linked pair),
**creatures** (tamed: name, stars, tame/untame – or tame all wild ones), **tombstones** (edit, recover into inventory, remove),
**beds**, **signs** and **stats & clean-up** (most-built pieces, remove dropped items).

Next to the coordinates are two small buttons: **show on the map** and **add a pin**. After a search (e.g. *amber*) the pin gets the name of the item found.

---

## Saving & backups

![Backups](docs/screenshots/backups.jpg)

- **Save** (or **Ctrl+S**) first makes a backup, then writes your changes.
- Backups live in `%LOCALAPPDATA%\ValheimSaveEditor\Backups` (Linux: `~/.local/share/ValheimSaveEditor/Backups`) – **never** inside the Steam Cloud folder.
- **Backups & settings → Restore** brings any backup back (the current state is backed up first).
- Character: written exactly like the game (length, data, SHA-512). World: only the meta file, `db2` and the chunk files you changed are rewritten.

---

## Troubleshooting

<details open>
<summary><b>Icons are missing (grey symbols instead of game icons)</b></summary>

The editor looks in every Steam library. If Valheim is somewhere unusual: **Backups & settings → Valheim installation → Choose…**
and select the `Valheim` folder (the one containing `valheim_Data`). Everything else works without icons too.
</details>

<details>
<summary><b>No character / world found</b></summary>

Saves are searched in:

- **Local (Windows):** `%USERPROFILE%\AppData\LocalLow\IronGate\Valheim\characters_local` and `worlds_local`
- **Local (Linux):** `~/.config/unity3d/IronGate/Valheim/characters_local` and `worlds_local` (Proton: `steamapps/compatdata/892970/pfx/drive_c/users/steamuser/AppData/LocalLow/IronGate/Valheim`)
- **Steam Cloud:** `%STEAM%\userdata\<id>\892970\remote\characters` and `worlds`

Use *Open file…* on the empty page to pick a `.fch` or `_main.N.fwl2` by hand.
</details>

<details>
<summary><b>My changes are gone after playing</b></summary>

Valheim was still running while you saved. Close the game, edit, save, then start the game.
If Steam asks about a **cloud conflict**, choose the **local** files.
</details>

<details>
<summary><b>The map only shows fog</b></summary>

The map picture comes from the minimap cache Valheim writes when you load a world on this PC (`worlds_local\<world>\cacheMinimap*`).
Load the world once in the game – pins, positions and the fog brush work without it. Worlds made with Riverheim / Worldhalla need version 1.4 or newer.
</details>

<details>
<summary><b>Something went wrong – how do I undo?</b></summary>

**Backups & settings → Restore** on the backup from before your edit, or copy the files from
`%LOCALAPPDATA%\ValheimSaveEditor\Backups\…` back by hand.
</details>

---

## FAQ

**Is it safe?** The editor only touches the character file and the world files you edit, and always makes a backup first. Unchanged parts are written back byte-identical.
**Old worlds (`.fwl` / `.db`)?** Time and modifiers are editable; bosses, raids and world objects need the new 1.0 format – load the world once in Valheim.
**Dedicated servers?** Copy the world folder from the server, edit it, copy it back while the server is stopped.
**Achievements?** Steam achievements are reported by the game, not by the save.
**Why 59 MB?** The .NET runtime is included so you don't need to install anything.

---

## Building from source

Requires the .NET 10 SDK.

```powershell
.\publish.ps1 -Version 1.6                  # both editions
.\publish.ps1 -Version 1.6 -Edition Linux   # only one
```

Creates `release\v1.6\Windows\` (WPF single-file `.exe` + zip) and `release\v1.6\Linux\` (Avalonia single-file binary + `.tar.gz` + `.zip`).
`src/ValheimSaveEditor.Linux` shares the save code, game data and all pages with the Windows project.
The embedded game database (item names in English/German, stacks, recipes, pieces, stations, world-modifier presets…) is generated from an
installed Valheim with `tools\gen_gamedata.py`, `gen_extra.py`, `gen_custom.py`, `gen_zdo.py` (Python + UnityPy) and packed with `tools\pack.ps1`.
Russian game names come from the game's localisation via `tools\gen_ru.py` (→ `Data\gamedata_ru.json.gz`); the Russian UI texts live in
`Data\lang_ru.json` (keyed by the English text) – `tools\check_lang_ru.py` lists any text that still lacks a translation.

---

## Changelog

**1.6**
- **Fix: item levels above the normal maximum** (*Forge of Potential*) are shown completely and can be edited with pills or a number.
  Before, only 4 pills were shown, and a click on them or *Max quality* lowered such an item to level 4.
- **Fix:** the feast table's groups in *Discoveries → Build pieces* had the wrong names (feasts, food, meads); *Repair* and *Remove* are no longer listed as pieces.
- **Fix:** creatures without a picture in *Kills per creature* (troll, drake, cultist, growth, vile, stone golem, greyling, oozer, dvergr mage …) have one now.
- **Map uses the whole window:** title and help moved into the toolbar, no empty band above and below – good for wide screens.
- **World objects → map:** show a chest, portal, animal, tombstone, bed or sign on the map, or set a pin there with one click. All containers can be listed (*Show more*).
- **Charts** in *Statistics*: powers used, causes of death, creatures slain.
- **Discoveries:** the tiles at the top are the tabs now; new page with all discovered items.
- Skills: the colour changes smoothly with the level instead of jumping at 50.
- Guardian powers are listed in the order of the bosses.
- Reported and suggested by megapatato on Nexus Mods – thanks!

**1.5**
- **Map stays smooth with hundreds of pins:** about 13 ms instead of 155–180 ms per picture while panning (test world with 422 pins, 2560 px wide window).
- **Layers:** every pin symbol and every kind of object can be switched on and off separately; the choice is remembered.
- **Portal links:** lines between connected portals; the info box shows the distance or *not connected*.
- **Dungeons and resources** (off by default): burial chambers, crypts, caves, infested mines, Jotunn remains, tar pits … on the
  whole map, also in worlds made with Riverheim. Ore deposits are shown where somebody has already been.
- **Search** across pins, portals, ships, dungeons and ore, nearest hit first.
- **Ships added by mods** are shown with their name (tested in game with The Greatest Ships 0.9.13).
- Only one world picker: the map follows the world chosen at the top. Server worlds stay available in the side panel.
- The info box lists every marker under the mouse, so a portal below a pin can be read again.
- Missing Deep North boss *Kall Fimbulbringer* added; pin symbols match the game; zoom and position are kept when the page reloads.
- Fix: pages no longer flash after a click when scrolled down; lists in side panels keep their position.
- Fix: the map did not use the full height after leaving the maximized window.
- Map ideas by megapatato on Nexus Mods – thanks!

**1.4**
- **Worlds made with a world generator mod** (Riverheim / Worldhalla) are read correctly: world name, real map with terrain,
  boss positions, time, bosses and modifiers. Before, they showed up as *Unknown world* and the map stayed blue.
  The mod's own data in the world file is kept unchanged when saving. Tested in game with Riverheim 1.3.1 + Worldhalla 1.0.2.
- The world page shows which world generator was used; the map says why there is no terrain.
- The game's automatic world backups are no longer listed as extra worlds.
- Layout pass over every page in all three languages, from the smallest window to maximized: no more cut-off skill descriptions,
  statistic names, tiles, modifiers and buttons; the world picker and the backpack fit into small windows.
- Map: fills the view when maximized, round world without the endless red ocean outside, brush strokes without gaps,
  pin list and positions update right away, no pins outside the world.
- **Fix: restoring a world backup** now also works after you played on (newer save files were left in place and the game kept loading
  them). The current state is backed up first, and the editor reloads the restored save by itself.
- New characters: beard / hair style show *None* instead of an empty list.
- Treasure chests have readable names (*Treasure chest · Meadows, buried*); all statistics and damage types are translated.
- Reported by megapatato on Nexus Mods – thanks!

**1.3.1**
- Mod items show their **in-game name** from the mod's English translation file (e.g. *Leather Quiver* instead of
  `LeatherQuiver`); the prefab name stays visible next to it. Tested with Better Archery 2.0.5.

**1.3**
- **Mod items:** items from mods now show their prefab name and the mod they come from (searches the DLLs and asset bundles
  in BepInEx plugin folders of the game / Vortex, r2modman, Thunderstore Mod Manager, Gale, or a folder you pick).
- Custom data viewer: visible **close** button (✕ top right and *Close* at the bottom); before, only Esc closed it.
- Hover text on the ✕ buttons (*Delete entry* / *Delete key*).
- Fix: the *Max* button of an unknown item could crash.
- Map grows with the window (maximized / large screens) instead of a fixed height.
- Custom data / player keys: the *Add* button is no longer cut off in German and Russian.
- README: how to manage the editor with Vortex.
- Feedback by megapatato on Nexus Mods – thanks!

**1.2.1**
- Custom data: *Add* no longer jumps to the top of the page (the page now keeps its scroll position after any change).
- Labelled input fields (key / value), a hint when the key is missing, Enter adds the entry, clearer text when a character has no mod data.
- Russian title bar and About text fixed.

**1.2**
- **Custom data viewer** for mod authors: readable view of the character's and items' custom data – pretty JSON,
  Base64 / gzip decoding, type + size per entry, copy, edit raw value, export all as JSON.
- Suggested by megapatato on Nexus Mods – thanks!

**1.1**
- New language: **Russian (Русский)** – the whole interface plus item, skill, biome and world-modifier names from the game's own translation.
- Language switch is now a **drop-down menu** (title bar and *Backups & settings*) instead of the EN | DE toggle.
- Your saved language choice carries over from 1.0.

**1.0**
- First release (Windows), Linux / Steam Deck edition added later.

---

## 🇩🇪 Kurzanleitung (Deutsch)

1. **Herunterladen:** Unter [Releases](https://github.com/Yukitus86/valheim-savegame-editor/releases/latest) die `.zip` (Windows) bzw. `.tar.gz` (Linux / Steam Deck, Desktop-Modus) laden und entpacken.
2. **Valheim schließen**, dann `ValheimSaveEditor.exe` starten (SmartScreen: *Weitere Informationen → Trotzdem ausführen*).
3. Oben rechts im **Sprachmenü** *Deutsch* wählen – der Editor merkt sich die Sprache.
4. Oben Charakter und Welt wählen (lokal oder Steam Cloud), bearbeiten, mit **Speichern** (Strg+S) sichern – vorher wird automatisch ein Backup angelegt.
5. **Steam Cloud:** Fragt Steam nach einem Konflikt, die **lokalen** Dateien wählen.
6. **Rückgängig:** *Backups & Einstellungen → Wiederherstellen*.
7. **Linux / Steam Deck:** gleiche Bedienung; die Linux-Version wurde bisher nur unter Windows getestet – Rückmeldungen willkommen.

![Deutsche Oberfläche](docs/screenshots/overview-de.jpg)

---

## 🇷🇺 Краткое руководство (Русский)

1. **Скачать:** на странице [Releases](https://github.com/Yukitus86/valheim-savegame-editor/releases/latest) загрузите `.zip` (Windows) или `.tar.gz` (Linux / Steam Deck, режим рабочего стола) и распакуйте.
2. **Закройте Valheim**, затем запустите `ValheimSaveEditor.exe` (SmartScreen: *Подробнее → Выполнить в любом случае*).
3. В **меню языка** справа вверху выберите *Русский* – редактор запомнит выбор.
4. Выберите персонажа и мир вверху (локально или Steam Cloud), внесите изменения и нажмите **Сохранить** (Ctrl+S) – перед этим автоматически создаётся резервная копия.
5. **Steam Cloud:** если Steam спросит о конфликте, выберите **локальные** файлы.
6. **Отмена изменений:** *Копии и настройки → Восстановить*.
7. **Linux / Steam Deck:** управление то же; версия для Linux пока проверялась только под Windows – будем рады отзывам.

![Русский интерфейс](docs/screenshots/overview-ru.jpg)

---

<div align="center">

**Release 1.6** · Fan-made tool, not affiliated with Iron Gate or Coffee Stain.
No game files are included – icons are read from your own installation at runtime.

</div>
