# Kenshi Patches and Fixes Meitou

A code mod for [MeitouClient](https://github.com/VlcekM/MeitouClient) (the Kenshi client port, 0.33.0 or later) that merges several Kenshi fix and tweak mods
into one, with no conflicts between them, and lets you turn each part on or off in game. Published on the Steam Workshop as item
[3858034539](https://steamcommunity.com/sharedfiles/filedetails/?id=3858034539).

**This repository holds the code only. The mod does nothing until its data is generated.** The record changes it applies come from the
original mods and are not included here (see [Licence](#licence)): a build from this repository loads, finds no data and changes nothing.
To make a working mod, generate the data from the original mods as described in [Generating the data](#generating-the-data).

## What it merges

Fixes and tweaks from three large compilations, plus a few small mods taken in whole, and a few fixes of its own:

| Mod | Author | Workshop |
|---|---|---|
| Unofficial Patches for Kenshi | GE0DZ (and the many authors it credits) | [2714086775](https://steamcommunity.com/sharedfiles/filedetails/?id=2714086775) |
| Shidan's Tweaks & Fixes | Shidan | [913241774](https://steamcommunity.com/sharedfiles/filedetails/?id=913241774) |
| Crunk Tweak Compilation | crunk aint dead | [3303090579](https://steamcommunity.com/sharedfiles/filedetails/?id=3303090579) |
| Fix Portrate ("Portrait Enlargement") | missile | [2663603800](https://steamcommunity.com/sharedfiles/filedetails/?id=2663603800) |
| Fixed Farm Storage | Swifvente | [3089486645](https://steamcommunity.com/sharedfiles/filedetails/?id=3089486645) |
| Storage Amount Doubled | Ever | [1602889027](https://steamcommunity.com/sharedfiles/filedetails/?id=1602889027) |
| Cubic Cubes ("Foodcubes³") | Nernbutt | [1660366171](https://steamcommunity.com/sharedfiles/filedetails/?id=1660366171) |
| Training Dummy (Attack Stat) Tweak | Kotegiri | [807715809](https://steamcommunity.com/sharedfiles/filedetails/?id=807715809) |
| Guards Give a Shit (AI Enhancement Mod), `GuardsGiveAShit.mod` | Kindrad | read from your install when present |

All the fixes and tweaks are their authors' work. Permission to share their changes has **not** been asked yet: see
[`licenses/README.md`](licenses/README.md).

This mod's own additions: the fixes the compilations left unfinished (a few text fixes and the parts of a mod one source took in that its
file lacks), conflict decisions where the sources disagree, the same skill-cap tiers for every training building, and six race rules
worked out on the loaded data (hive dialogue filters).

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
Balanced adds quality of life, Everything turns on all. Under Custom (or with **Show all toggles**) every kind and heading toggle is listed.
An **In force** line sums up what is on, and a **Warning** line names any original mod still enabled. Changes take effect at the next start.

### Troubleshooting helper

The **Troubleshooting** rows find which part of the mod causes a problem, one restart per step. **Start** saves your settings and turns
off about half of the suspected changes (by edit count); after restarting and testing you answer **Still there** or **Gone**, and it
halves again, from headings down to single change sets. **Restore** puts your settings back at any point; **Show** writes the details to
the log. Its state survives restarts.

## Requirements

- Kenshi, with MeitouClient 0.33.0 or later (code-mod API 9).
- The .NET 11 SDK. The `Meitou.References` 0.33.0 package is restored by the build; the tests and tools also load the game's assemblies
  from an installed MeitouClient release.
- To generate the data: the original mods, from the Steam Workshop (subscribe to each one above).

## Generating the data

1. **Get the original mods.** Subscribe to them on the Workshop. DataGen reads the small mods from Steam's Workshop folder
   (`steamapps/workshop/content/233860/<id>/`, found from the Kenshi path), and the three compilations from folders next to this project
   (`../Unofficial Patches for Kenshi/`, `../Shidan's Tweaks & Fixes/`, `../CrunkTweakCompilation/`: copy their Workshop folders there,
   or pass `--sources <folder>`).
2. **Run DataGen:**
   ```
   cd tools/DataGen && ~/.dotnet/dotnet run -c Release -- --game /path/to/Kenshi --out ../..
   ```
   It diffs each original against the base game and writes `data/*.json`, `conflicts.json`, `conflicts.md` and `left-out-assets.md`.
   Edits that need files only the original's folder holds (icons, meshes) are left out, as a code mod ships no such files. A new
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
| `KenshiPatchesAndFixesMeitou.mod` | FCS type 17, 0 records, author, Workshop description and the version (header, now 2) |
| `KenshiPatchesAndFixesMeitou.dll`, `meitou.json`, `data/`, `conflicts.json`, `licenses/` | the mod itself |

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

The `.info`'s title reads "Kenshi Pathces and Fixes Meitou", as on the Workshop item; fix it in FCS if you want, then copy the file back.

## Folder structure

```
src/                 the mod: Engine (load, check, apply, log), Model (data format), Rules (race rules), Settings (toggles, presets),
                     Troubleshoot (the helper), Ui (page rows, notices)
tools/DataGen/       generates data/*.json and conflicts.json from the original mods
tools/DataLint/      reports problems in the base game, a load order, the race rules and the integration of other mods
tests/EngineTests/   console test runner (no framework): engine, settings page, helper and race rule scenarios
licenses/README.md   whose work the data is, and the permissions needed
data/, conflicts.*,  generated; not in this repository
left-out-assets.md, reports/
```

## Licence

The code in this repository (`src/`, `tools/`, `tests/`, the project files and this README) is licensed under the MIT licence
([`LICENSE`](LICENSE)). **It covers this mod's own code only.** The data the mod applies is generated from the original mods and is not
included, because those mods publish no licence; their changes remain their authors' work, and permission to share them has not been
asked yet ([`licenses/README.md`](licenses/README.md)).
