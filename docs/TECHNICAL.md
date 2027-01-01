# How Way Stones Quest Markers works

For contributors. The player-facing description is in the [README](../README.md), the reasons behind the choices in
[DESIGN.md](DESIGN.md) (in French). Paths are relative to the repository root.

## What is shipped

`dist/` is the mod folder, identical in the archive and in MO2 (`src/WayStonesQuestMarkers/ModLayout.cs`).

| File | Role |
|---|---|
| `WayStonesQuestMarkers.esp` | generated plugin, light and localized: 7 quests and 2 messages, no override |
| `Strings/*` | quest texts, one set of tables per language of the game |
| `Interface/translations/*` | menu texts, same languages |
| `Scripts/*.pex`, `Source/Scripts/*` | the 4 scripts, their sources and the license |

Masters: `Skyrim.esm` and `HuntForTheWayStones.esp`.

## Records

| FormID | Record | Content |
|---|---|---|
| `0x800` | `WayStonesQM_TrackerQuest` | always running, script `WayStonesQM_Tracker`. Alias 0 is the player, aliases 1 to 16 the chests; each carries a script that reports its events |
| `0x801` | `WayStonesQM_MenuQuest` | the SkyUI menu |
| `0x802` | `WayStonesQM_WelcomeMessage` | points to the menu once |
| `0x803` | `WayStonesQM_MissingMessage` | message box: how many way stones the loaded plugin lacks |
| `0x810` to `0x814` | `WayStonesQM_Quest_<Region>` | the 5 region quests: one objective per way stone, stage 10 to start, stage 100 to complete |

These FormIDs, and the order of `data/waystones.csv`, are stored in saves: they never change between releases.

A region quest has two aliases per way stone: `Chest1`…, forced on the placed chests and targeted by the markers, and
`Place1`…, on locations. An objective reads `Find the way stone near <Alias=Place1>`, so the journal shows the name of
the place in the language of the game. None of these aliases is a *quest object*: the mod never locks an item.

## What Hunt For The Way Stones gives

16 way stones, each with a chest between its two stones. Every chest holds one *Way Stone Note* and never refills. The
mod has no script, quest nor global: the state of these chests is all there is to read.

Its chests are not flagged persistent. The mod relies on the engine keeping every reference of a plain `.esp` in memory,
which it does not do for a master (`ESM`). A conversion to `ESL` breaks it in another way: some of its FormIDs are above
`0xFFF`, so they all have to be renumbered. Hence:

- the build refuses a converted plugin (`Stones/WayStonesMod.cs`);
- in game, `ChestOf` looks a chest up again by FormID when its property is empty, and the menu shows how many of the 16
  are recognised. Below 16, a message box says so, once per number missing;
- once the original file is back, each load fills the aliases left empty, in the tracker quest and in the region quests
  already running (`FollowChest`): the engine only fills forced aliases when a quest starts.

## When a way stone is found

`WayStonesQM_Tracker` records a find from three sources, and a find is never lost:

- **the chest**: `WayStonesQM_ChestAlias` reports it once it is unlocked or opened;
- **the note**: `WayStonesQM_PlayerAlias` reports the chest it was taken from;
- **a scan** at the first start and on every load, for what was opened before the installation: the chest no longer
  holds its note. If more chests are empty than the player carries notes, a chest must also be unlocked to count.

Ticking a way stone in the menu records a find by hand. Unticking one holds against the scan, until its chest is opened
again.

## One pass for everything

Events and menu choices only record a fact and ask for an update. `OnUpdate`, which the engine does not run while a menu
is open, then compares each region quest with what it should be and changes what differs. It can run at any time, in any
order, as often as needed.

For each region, the menu keeps a choice: *follows the finds* (at first), *shown* or *hidden*. A region that follows the
finds has a quest once one of its way stones is found, if *Unlock with the first way stone* is on. *Quests and markers*
comes before everything else.

A quest hidden is stopped after its objectives are hidden. Shown again, it starts afresh, and the way stones found in the
meantime are completed at once. A region with nothing left to find never starts a quest: one finished while hidden, or
before the installation, only reads *Completed* in the menu.

The menu only reads values computed outside it, names included: native calls made while a menu is open wait for the next
frame.

The regions show their count through a slot: the script passes `$WQM_Region_haafingar{1/3}`, SkyUI empties the braces,
looks `$WQM_Region_haafingar{}` up and puts the count back. The key needs its `{}` in the translation files
(`Texts/MenuTranslations.cs`).

## Build and verification

```
dotnet run --project src/WayStonesQuestMarkers -- build
```

1. `Stones/` reads `data/waystones.csv` and checks each line against the installed `HuntForTheWayStones.esp`: way stone,
   chest, note.
2. `Generation/` writes the plugin and its text tables to `work/build/`.
3. `Papyrus/` compiles the scripts, or takes those of `dist/` when they come from the current sources: the compiler
   never produces the same bytes twice.
4. `Verification/` reads the folder back from disk and compares it with the table, the texts, the sources, every
   installed `HuntForTheWayStones.esp` and the places of the game.
5. Only a folder that passes replaces `dist/`, with its report, [verification.md](verification.md).

`package` and `deploy` verify `dist/` again first. `package --from-dist`, for a machine without the game, only accepts
the files listed in the committed report.

The tests need neither the game nor Hunt For The Way Stones: they build a small equivalent of both, then break one file
at a time and expect the matching check, and only that one, to fail.

Nothing here runs the game: behaviour in game is checked by hand.
