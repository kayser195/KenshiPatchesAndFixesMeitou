# Kenshi Patches and Fixes Meitou

A code mod for [MeitouClient](https://github.com/VlcekM/MeitouClient) (the Kenshi client port, 0.61.0 or later) that merges several Kenshi fix and tweak mods
into one, with no conflicts between them, and lets you turn each part on or off in game. Published on the Steam Workshop as item
[3858034539](https://steamcommunity.com/sharedfiles/filedetails/?id=3858034539).

**This repository holds the code only. The mod does nothing until its data is generated.** The record changes it applies come from the
original mods and are not included here (see [Licence](#licence)): a build from this repository loads, finds no data and changes nothing.
To make a working mod, generate the data from the original mods as described in [Generating the data](#generating-the-data).

## What it merges

Fixes and tweaks from three large compilations, plus small mods taken in whole, and a few fixes of its own:

| Mod | Author | Workshop |
|---|---|---|
| Unofficial Patches for Kenshi | GE0DZ (and the many authors it credits) | [2714086775](https://steamcommunity.com/sharedfiles/filedetails/?id=2714086775) |
| Shidan's Tweaks & Fixes | Shidan | [913241774](https://steamcommunity.com/sharedfiles/filedetails/?id=913241774) |
| Crunk Tweak Compilation (with missile's Fix Portrate (Animals): the animal portraits) | crunk aint dead | [3303090579](https://steamcommunity.com/sharedfiles/filedetails/?id=3303090579) |
| Fixed Farm Storage | Swifvente | [3089486645](https://steamcommunity.com/sharedfiles/filedetails/?id=3089486645) |
| Storage Amount Doubled | Ever | [1602889027](https://steamcommunity.com/sharedfiles/filedetails/?id=1602889027) |
| Cubic Cubes ("Foodcubes³") | Nernbutt | [1660366171](https://steamcommunity.com/sharedfiles/filedetails/?id=1660366171) |
| Training Dummy (Attack Stat) Tweak | Kotegiri | [807715809](https://steamcommunity.com/sharedfiles/filedetails/?id=807715809) |
| Guards Give a Shit (AI Enhancement Mod), `GuardsGiveAShit.mod` | Kindrad | read from your install when present |

Since 0.2.0, more small mods, each one data file (`data/<key>.json`) and one row under "Small mods" (Noble Hunter Wear Footwear Now! has two of each): 32 merged whole (four of them since 0.3.0), and since 0.2.3 one
(Hard labor uses strength) carried for its mine storage only. Listed here in the order they load (their conflicts with the rest of the data, and with other mods you may have, are decided in `tools/DataGen/SmallMods.cs`).
The kind is the one the mod uses since 0.2.2 (`src/Settings/SmallModKinds.cs`); four data files still say otherwise and are overridden when
they load: Complex AI - Anti-Assassinate (data: fix), Trade While Disguised, Prisoner Cages Now! and Drinkable Water (data: quality of life):

| Mod | Author | Workshop | Kind |
|---|---|---|---|
| General Balance Fixes | FG | [1630352599](https://steamcommunity.com/sharedfiles/filedetails/?id=1630352599) | balance |
| Weak Enemies' Squads | ( \* ) | [1607917594](https://steamcommunity.com/sharedfiles/filedetails/?id=1607917594) | balance |
| Viable Hive Soldiers | fettzwerg | [1529918442](https://steamcommunity.com/sharedfiles/filedetails/?id=1529918442) | balance |
| Vanilla Armor Colors | SCARaw | [3124062540](https://steamcommunity.com/sharedfiles/filedetails/?id=3124062540) | quality of life |
| Military Crossbowmen | BLKCandy | [1576572699](https://steamcommunity.com/sharedfiles/filedetails/?id=1576572699) | balance |
| Forgiving Toughness | (not named in its file) | [3193815751](https://steamcommunity.com/sharedfiles/filedetails/?id=3193815751) | balance |
| Trade While Disguised | crunk aint dead | [3632920670](https://steamcommunity.com/sharedfiles/filedetails/?id=3632920670) | balance (0.2.2) |
| Stronger Unique Recruits | Garmagic | [3443328075](https://steamcommunity.com/sharedfiles/filedetails/?id=3443328075) | balance |
| 2x Gate Strength | Copper | [1709397606](https://steamcommunity.com/sharedfiles/filedetails/?id=1709397606) | balance |
| NPCs actually use their Splint Kits | FrankieWuzHere | [2914423253](https://steamcommunity.com/sharedfiles/filedetails/?id=2914423253) | fix |
| Copper prices 50% lower | MandalfTheGreen | [3387620331](https://steamcommunity.com/sharedfiles/filedetails/?id=3387620331) | balance |
| Sensible Slavers | Don Fuego | [3033388232](https://steamcommunity.com/sharedfiles/filedetails/?id=3033388232) | balance |
| Prisoner Cages Now! | NinjaBeest | [2761238090](https://steamcommunity.com/sharedfiles/filedetails/?id=2761238090) | balance (0.2.2) |
| Plate Jackets are Equal | SCARaw | [3126362105](https://steamcommunity.com/sharedfiles/filedetails/?id=3126362105) | balance |
| More Skeletons | ShieldSnail | [2915784847](https://steamcommunity.com/sharedfiles/filedetails/?id=2915784847) | balance |
| Complex AI - Anti-Sneak | crunk aint dead | [3466377079](https://steamcommunity.com/sharedfiles/filedetails/?id=3466377079) | balance |
| Complex AI - Anti-Assassinate | crunk aint dead | [3467763726](https://steamcommunity.com/sharedfiles/filedetails/?id=3467763726) | balance (0.2.2) |
| Hard labor uses strength: **its mine storage only** (0.2.3), row "Bigger mine storage" | lucidmadness | [1450242948](https://steamcommunity.com/sharedfiles/filedetails/?id=1450242948) | balance |
| Crossbows are now FUN | Shahryar Saqib | [1354878627](https://steamcommunity.com/sharedfiles/filedetails/?id=1354878627) | balance |
| Drinkable Water | Freeasabird | [1707613827](https://steamcommunity.com/sharedfiles/filedetails/?id=1707613827) | balance (0.2.2) |
| shoes become useful | liu | [2717497633](https://steamcommunity.com/sharedfiles/filedetails/?id=2717497633) | balance |
| Enhanced Shopping Economy | Travbro | [1581929438](https://steamcommunity.com/sharedfiles/filedetails/?id=1581929438) | balance |
| NPC Purchasing Power | Gravenwitch | [3317646548](https://steamcommunity.com/sharedfiles/filedetails/?id=3317646548) | balance |
| Economy and Food Rebalance with More Regional Pricing | Cian | [3342955812](https://steamcommunity.com/sharedfiles/filedetails/?id=3342955812) | balance |
| Shops have more items (Lite) | Dryhand | [2207663571](https://steamcommunity.com/sharedfiles/filedetails/?id=2207663571) | balance |
| Pocket Change 3.0 | Huerta | [2773013218](https://steamcommunity.com/sharedfiles/filedetails/?id=2773013218) | balance |
| NPCs Have Skeleton Repair Kits | clione | [1785085767](https://steamcommunity.com/sharedfiles/filedetails/?id=1785085767) | balance |
| Let's Talk | BLKCandy | [1575316590](https://steamcommunity.com/sharedfiles/filedetails/?id=1575316590) | quality of life |
| Profitable Slavery | Semmy | [1621026948](https://steamcommunity.com/sharedfiles/filedetails/?id=1621026948) | balance |
| Noble Hunter Wear Footwear Now!, rows "Noble Hunters wear sandals" and "Noble Hunters: hive squads" | Souls. | [3240003628](https://steamcommunity.com/sharedfiles/filedetails/?id=3240003628) | fix (sandals), balance (hive squads) (0.3.0) |
| Trade Routes Intensified | Jn.B | [1658170081](https://steamcommunity.com/sharedfiles/filedetails/?id=1658170081) | balance (0.3.0) |
| Food For Everyone! | Squidstick | [1747566489](https://steamcommunity.com/sharedfiles/filedetails/?id=1747566489) | balance (0.3.0) |
| Backpack Distribution | BLKCandy | [1587201079](https://steamcommunity.com/sharedfiles/filedetails/?id=1587201079) | balance (0.3.0) |

Not merged: More Mercenary Contract Options, Fixing Clipping Issues and Minor Mesh Fixes (keep them as separate mods if you use them).
General Balance Fixes' rain particle scripts are not shipped; Fix Portrate's character portraits are no longer carried (0.2.0).
Shidan's race group "Dead Hive" is no longer included (0.2.1): it listed the three Deadhive races (Prince, Soldier, Worker), which mods that make them playable (such as RecruitPrisoners) already put under Hive, so character creation offered them twice; and because the game counts a race as belonging to the last group that lists it, the Deadhive races counted as "Dead Hive" instead of "Hive" (which decides the dialogue lines that reach them and the food they eat). Shidan's other edits of the Deadhive races are kept.

All the fixes and tweaks are their authors' work. Permission to share their changes has **not** been asked yet: see
[`licenses/README.md`](licenses/README.md) and [`licenses/CREDITS.md`](licenses/CREDITS.md).

This mod's own additions: the fixes the compilations left unfinished (a few text fixes and the parts of a mod one source took in that its
file lacks), conflict decisions where the sources disagree, the same skill-cap tiers for every training building, six race rules
worked out on the loaded data (hive dialogue filters), and (0.2.0) **longer mercenary contracts**: every hire menu continues its own
steps up to 16 days at the base game's own price per day (bodyguards 4, 8 and 16 days at 2,000 cats a day; outpost guards 10 to 16 days
at 1,000 or 1,500), written from the base game's data alone (`tools/DataGen/Contracts.cs`). The Foodcube's 2x2 picture
(`icons/Foodcube_2x2.png`) is cut at generation time from the game's own `Foodcube.png`. Three more since 0.3.0:

- **White gorillo fur** (fix): the strands on white gorillos are as light as the fur on their skin, so they no longer look patchy. The
  picture (`textures/KpafWhiteGorilloFur.dds`) is made at generation time from the game's own (`tools/DataGen/GorilloFur.cs`). The idea is
  FieryPhoenix's White Gorillo Fur Fix ([3348770158](https://steamcommunity.com/sharedfiles/filedetails/?id=3348770158)); none of its files is used.
- **Accurate zones** (fix): zones reach the real coast, so weather, farming and spawns fit there. The map (`zones/KpafZones.tga`) is made at
  generation time from the game's own zone and height maps (`tools/DataGen/CoastZones.cs`): 977 coast pixels without a zone take the nearest
  one. The idea is Schizophrenic Cat-Lon's Accurate Zones Patch ([3379831802](https://steamcommunity.com/sharedfiles/filedetails/?id=3379831802)); none of its files is used, and the inner borders that mod
  redraws stay the game's. It steps aside for another mod's zone map.
- **Walls block lamp light** (`src/Lamps`): lamps and carried lanterns no longer shine through walls, floors and roofs. Background threads
  work out once per lamp how far its light gets in each direction, and the lighting looks that up: no ray tracing on the graphics card. It
  steps aside while MeitouClient's own lamp shadows are on, and turns only itself off (with a log line) when a client update changes what it
  relies on.

## How it works

- **Data, not records.** The mod's `.mod` file holds no records. Its changes live in JSON files (`data/*.json`, generated) as **change
  sets**: groups of edits that only make sense together. They are applied at game start in MeitouClient's data phase.
- **Checked first.** An edit applies only while the game still holds the base game's value. If another mod already changed it, the whole
  set is skipped and logged, so this mod never overwrites another mod. A value already equal to the new one counts as already present.
- **Conflicts decided once.** Where the sources change the same thing differently, `conflicts.json` records one decision per conflict,
  so nothing is applied twice and the sources never undo each other.
- **Original mods.** If one of the merged mods is still enabled, its changes are already in the game and this mod skips them; the log, an
  in-world notice and the settings page warn you to disable it.
- **Race rules.** A late pass adds hive races to dialogue filters on the data as loaded, so it also covers other mods' dialogue.
- **Multiplayer.** The changes are fingerprinted for MeitouClient's mod parity, so every player needs the same toggles and decisions.

### Presets and toggles

The settings page has a **preset** (Fixes only, Balanced, Everything or Custom) and one row per source. Each change set has a kind (fix,
quality of life or balance) and a heading; a set applies only while its source, kind and heading are all on. Fixes only turns on fixes,
Balanced adds quality of life, Everything turns on all. A preset turns on each heading and each source row that holds a change of a kind it
keeps (Shidan's NPC gear is off in Fixes only and Balanced): the three compilations, this mod's own fixes and the race rules hold fixes and
stay on in every preset; each small mod's row has one kind, so it follows that:

| Small mods (one "Small mods" group since 0.2.2) | Kind | Fixes only | Balanced | Everything |
|---|---|---|---|---|
| Accurate zones, Fixed Farm Storage, Noble Hunters wear sandals, NPCs actually use their Splint Kits, White gorillo fur | fix | on | on | on |
| Let's Talk, Vanilla Armor Colors | quality of life | off | on | on |
| the other 33: 2x Gate Strength, Backpack Distribution, Bigger mine storage, both Complex AI mods, Copper prices 50% lower, Crossbows are now FUN, Cubic Cubes, Drinkable Water, Economy and Food Rebalance, Enhanced Shopping Economy, Food For Everyone!, Forgiving Toughness, General Balance Fixes, Military Crossbowmen, More Skeletons, Noble Hunters: hive squads, NPC Purchasing Power, NPCs Have Skeleton Repair Kits, Plate Jackets are Equal, Pocket Change 3.0, Prisoner Cages Now!, Profitable Slavery, Sensible Slavers, shoes become useful, Shops have more items (Lite), Storage Amount Doubled, Stronger Unique Recruits, Trade Routes Intensified, Trade While Disguised, Training Dummy (Attack Stat) Tweak, Viable Hive Soldiers, Weak Enemies' Squads | balance | off | off | on |

The longer mercenary contracts (quality of life) are off in Fixes only; Walls block lamp light is on in every preset. A preset sets the toggles only when you pick it; Custom keeps your
own toggles as they are, and a hand change makes the preset Custom. Under Custom (or with **Show all toggles**) every kind and heading
toggle, and the Small mods group, is listed.
An **In force** line sums up what is on, and a **Warning** line names any original mod still enabled. Changes take effect at the next start.

### Troubleshooting helper

The **Troubleshooting** rows find which part of the mod causes a problem, one restart per step. **Start** saves your settings and turns
off about half of the suspected changes (by edit count); after restarting and testing you answer **Still there** or **Gone**, and it
halves again, from headings down to single change sets. **Restore** puts your settings back at any point; **Show** writes the details to
the log. Its state survives restarts.

## Requirements

- Kenshi, with MeitouClient 0.61.0 or later (code-mod API 11).
- The .NET 11 SDK. The build compiles against the `Meitou.References` 0.61.0 package, publicized, as `src/Lamps` and `src/Zones` use the client's
  internals; the tests and tools load the game's assemblies from an installed MeitouClient release, by default 0.61.0.
- To generate the data: the original mods, from the Steam Workshop (subscribe to each one above).

## Generating the data

1. **Get the original mods.** Subscribe to them on the Workshop. DataGen reads the small mods (those of 0.2.0 and 0.3.0 included; `data/hardlabor.json` is hand-written since 0.2.3 and carried as is) from Steam's Workshop folder
   (`steamapps/workshop/content/233860/<id>/`, found from the Kenshi path), and the three compilations from folders next to this project
   (`../Unofficial Patches for Kenshi/`, `../Shidan's Tweaks & Fixes/`, `../CrunkTweakCompilation/`: copy their Workshop folders there,
   or pass `--sources <folder>`).
2. **Run DataGen:**
   ```
   cd tools/DataGen && ~/.dotnet/dotnet run -c Release -- --game /path/to/Kenshi --out ../..
   ```
   It diffs each original against the base game and writes `data/*.json`, `conflicts.json`, `conflicts.md` and `left-out-assets.md`.
   Edits that need files only the original's folder holds (icons, meshes) are left out, as a code mod ships no such files; the three
   files it ships, the Foodcube's picture (`icons/`), the gorillo fur (`textures/`) and the zone map (`zones/`), are made from the game's own. A new
   disagreement between the sources is printed as `NEW conflict`: decide it in `conflicts.json` (the decision is kept on later runs).
   DataGen stops, before writing anything, if a mod it needs is missing and has never been generated.
3. **Check (optional):** Data lint reports problems in the base game or a load order:
   ```
   cd tools/DataLint && ~/.dotnet/dotnet build -c Release
   KENSHI_PATH=/path/to/Kenshi ~/.dotnet/dotnet bin/Release/net11.0/DataLint.dll --base
   ```
4. **Build and test**, below.

## Build, test and install

```
~/.dotnet/dotnet build -c Release
cd tests/EngineTests && ~/.dotnet/dotnet build -c Release && KENSHI_PATH=/path/to/Kenshi ~/.dotnet/dotnet bin/Release/net11.0/EngineTests.dll
```

`KPAF_SOURCES=<folder>` points the tests at the three compilations' folders when they are not next to this project (as DataGen's
`--sources`); `-p:MeitouGameDir=<release folder>` builds and runs the tests on another installed MeitouClient release.

The tests run the engine on the base game and on the original mods read from your install at run time. A scenario whose mod is not
installed is skipped, not failed; without generated data most scenarios have nothing to check. Install by copying
`bin/Release/KenshiPatchesAndFixesMeitou/` to `<Kenshi>/mods/KenshiPatchesAndFixesMeitou/`, enabling it in the launcher and putting it
last in the load order.

## Updating the Workshop item from FCS

FCS (the Forgotten Construction Set) knows a mod in `<Kenshi>/mods/<name>/` is an existing Workshop item from
`_<name>.info`: its `<id>` is the item's id. A mod folder without that file, or with `<id>0</id>` (what FCS writes for a mod it has
never uploaded), is uploaded as a brand new item. The build output therefore always holds the item's identity, byte for byte the files
of the Workshop copy of item 3858034539, and the build stops if the project's `.info` has no id or id 0:

| File in `bin/Release/KenshiPatchesAndFixesMeitou/` | What it is |
|---|---|
| `_KenshiPatchesAndFixesMeitou.info` | `<id>3858034539</id>`, `<mod>KenshiPatchesAndFixesMeitou</mod>`, title and tag |
| `_KenshiPatchesAndFixesMeitou.img` | the Workshop picture |
| `KenshiPatchesAndFixesMeitou.mod` | FCS type 17, 0 records, author, Workshop description (at most 7,700 bytes: the build checks it) and the version (header, now 7) |
| `KenshiPatchesAndFixesMeitou.dll`, `meitou.json`, `data/`, `conflicts.json`, `icons/`, `textures/`, `zones/`, `licenses/` | the mod itself |

The folder, the `.mod`, the `.info`'s `<mod>` and the `_<name>.info` / `_<name>.img` names must all be `KenshiPatchesAndFixesMeitou`.

**Before each upload, raise the version by one** in the `.mod` header (FCS's mod info, or the project's `KenshiPatchesAndFixesMeitou.mod`
with the build carrying it), and raise `version` in `meitou.json` and `<Version>` in the csproj with it if the code changed. The version Kenshi's
and Meitou's mod lists show ("Version: 1") is that header number, which FCS never raises by itself; Steam counts an upload as an update
whether it is raised or not (it compares the files: an upload with no changed file is logged "No content change detected"). The test
`Workshop identity` fails if the build's header version is below the last one uploaded (`MinimumVersion` in `tests/EngineTests/WorkshopScenarios.cs`,
raise it with the header).

After an upload, the copy Steam keeps for your subscription (`steamapps/workshop/content/233860/3858034539`) stays the old one until Steam
downloads the update: compare its `manifest` in `steamapps/workshop/appworkshop_233860.acf` with the last "Uploaded new content (ManifestID
...)" line of Steam's `logs/workshop_log.txt`.

To update:
1. Copy the whole build folder to `<Kenshi>/mods/KenshiPatchesAndFixesMeitou/`, replacing what is there. If a `_KenshiPatchesAndFixesMeitou.info`
   there says `<id>0</id>`, it must be replaced: that is the file that makes FCS see a new mod.
2. Before uploading, open `_KenshiPatchesAndFixesMeitou.info` in that folder and check it says `<id>3858034539</id>`.
3. Upload from FCS: it should offer to update the existing item. If it offers to create one instead, stop and check the `.info` again.
4. If FCS saves a newer `.info`, `.mod` or `.img` (an edited description, picture or title), copy those three files back to the project's
   root so the next build carries them. A rebuild copies them to the output only when the project's copy is newer, so a newer file FCS saved
   in the output folder is not replaced either.

The `.info`'s title reads "Kenshi Patches and Fixes Meitou", as on the Workshop item.

## Folder structure

```
src/                 the mod: Engine (load, check, apply, log), Model (data format), Rules (race rules), Settings (toggles, presets),
                     Troubleshoot (the helper), Ui (page rows, notices), Lamps (walls block lamp light), Zones (accurate zones)
tools/DataGen/       generates data/*.json and conflicts.json from the original mods
tools/DataLint/      reports problems in the base game, a load order, the race rules and the integration of other mods
tests/EngineTests/   console test runner (no framework): engine, settings page, helper and race rule scenarios
licenses/README.md   whose work the data is, and the permissions needed; licenses/CREDITS.md: every author, link and permission status
data/, conflicts.*,  generated; not in this repository
left-out-assets.md, reports/, icons/, textures/, zones/
```

## Changes

- **0.3.0:** four more small mods merged whole, each with its own row: Trade Routes Intensified, Food For Everyone!, Backpack Distribution and
  Noble Hunter Wear Footwear Now! (two rows: the sandals, a fix, and the hive squads, balance); three parts of this mod's own: **White gorillo
  fur**, **Accurate zones** and **Walls block lamp light** (see [What it merges](#what-it-merges)). Where Trade Routes Intensified sets the
  same value as Economy and Food Rebalance (15) or Shops have more items (6), those two win, also under Custom with their rows off. The mod
  finds the player's choices in Meitou's data folder wherever the game was started from. A new Workshop picture. Minimum MeitouClient 0.61.0.
  `.mod` header version 7.
- **0.2.3:** "Hard labor uses strength" is removed: hand mining uses Labouring again, with the base game's hunger (1.2), and the 14 mines
  and rocks it moved stay on the base game's jobs. Only its bigger storage is kept, as its own row **Bigger mine storage** (Small mods,
  balance: on in Everything, off in Fixes only and Balanced): the base game's three hand mining jobs (Ore mine, Stone mine, copper mine) hold
  50 instead of 5 / 10. The game reads a mine's output storage from its job, not its building, so every building on those jobs gets it,
  including the drills that share them (Ore Drill I-III, Copper Ore Drill I-III) and Forgotten Buildings' old stone and quarry mines. Like
  every change, it applies only while the job still holds the base value. The setting keeps its key `HardLaborStrength`: a player who had
  the old row off keeps the storage off. "Hard labor uses strength.mod" is no longer flagged as merged; keep it if you want its Strength
  jobs. To train Strength and Labouring together, use the separate mod
  [Strength Mining Blend Meitou](https://steamcommunity.com/sharedfiles/filedetails/?id=3863276862)
  ([MeitouMiningBlend](https://github.com/kayser195/MeitouMiningBlend)). Minimum MeitouClient 0.49.1. `.mod` header
  version 6.
- **0.2.2:** the settings groups "Small mods taken in whole" and "Small mods" are one group, "Small mods" (fixes, then quality of life, then
  balance); the presets now switch each small mod's row by its kind (Balanced had left the balance small mods' rows on, though their
  changes were held back by the Balance kind toggle); Complex AI - Anti-Assassinate, Trade While Disguised, Prisoner Cages Now! and Drinkable
  Water count as balance, so Fixes only and Balanced no longer apply them. No setting key, type or default changed; a preset saved by 0.2.1
  stays that preset; no data file changed. `.mod` header version 5.
- **0.2.1:** Shidan's race group "Dead Hive" is left out (`tools/DataGen/LeftOut.cs`, `LeftOut.DeadHiveGroup`): with a mod that makes the
  Deadhive races playable they showed twice in character creation and counted as "Dead Hive" instead of Hive. Nothing else changed; no
  setting key or default changed. `.mod` header version 4.
- **0.2.0:** 29 small mods merged whole, each with its own row under "Small mods"; this mod's own longer mercenary contracts (up to 16 days,
  at the base game's price per day); the Foodcube's 2x2 picture cut from the game's own; Fix Portrate's character portraits removed; a record
  removal no longer deletes a record another mod changed. `.mod` header version 3.
- **0.1.0:** first release: the Unofficial Patches for Kenshi, Shidan's Tweaks & Fixes and the Crunk Tweak Compilation, with a few small mods carried in full (storage,
  Foodcube, training dummy and guard mods).

## Licence

The code in this repository (`src/`, `tools/`, `tests/`, the project files and this README) is licensed under the MIT licence
([`LICENSE`](LICENSE)). **It covers this mod's own code only.** The data the mod applies is generated from the original mods and is not
included, because those mods publish no licence; their changes remain their authors' work, and permission to share them has not been
asked yet ([`licenses/README.md`](licenses/README.md)).
