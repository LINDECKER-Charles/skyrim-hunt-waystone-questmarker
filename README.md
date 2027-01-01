<p align="center"><img src="docs/images/banner.png" alt="Way Stones Quest Markers: journal quests and markers for the 16 way stones of Hunt For The Way Stones" width="100%"></p>

# <img src="docs/images/logo.png" alt="" width="48" align="top"> Way Stones Quest Markers

**English** | [Français](README.fr.md)

[![License: GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-blue.svg)](LICENSE)

Journal quests for [Hunt For The Way Stones](https://www.nexusmods.com/skyrimspecialedition/mods/18447) by mrstiffy, for
Skyrim Special Edition. Its 16 way stones are split into 5 regions. Open the first way stone of a region: a quest starts
and marks the others on the map and the compass.

> **Version 0.1.0 is an early version.** Keep a save from before the installation.

## Features

- 5 quests, one per region, with one objective and one marker per way stone.
- The first way stone you open in a region unlocks its quest.
- Stuck with no way stone in a region? Tick it in the menu: its quest starts at once.
- Any region can be hidden, and one switch turns every quest and marker of the mod off. Way stones are still counted.
- A page listing the 16 way stones. The places of a region stay hidden until you unlock it.
- Works on a save in progress: the chests already emptied are recognised.

<p align="center"><img src="docs/images/region-unlock.png" alt="One way stone opened, then the three others of its region marked on the map" width="100%"></p>

## Requirements

- Skyrim Special Edition or Anniversary Edition.
- [Hunt For The Way Stones](https://www.nexusmods.com/skyrimspecialedition/mods/18447), its original file, **not
  converted to ESL or ESM**.
- [SKSE64](https://www.nexusmods.com/skyrimspecialedition/mods/30379) and
  [SkyUI](https://www.nexusmods.com/skyrimspecialedition/mods/12604).

The plugin is light (ESL flag): it takes no regular plugin slot.

## Installation

1. Install Hunt For The Way Stones, then the archive of the
   [latest release](https://github.com/LINDECKER-Charles/skyrim-hunt-waystone-questmarker/releases/latest), with MO2 or
   Vortex.
2. Enable `WayStonesQuestMarkers.esp` and load it **after** `HuntForTheWayStones.esp`, its master.
3. In game, open a way stone chest, or choose your regions in the mod configuration menu, **Way Stones Quest Markers**.

A few seconds after the first load, or once the introduction of a new game gives you the controls, a message points to
the menu.

## The menu

Changes apply when you close the menu. They are saved with your game.

| Regions page | Effect |
|---|---|
| Quests and markers | On by default. Off: every unfinished quest of this mod leaves the journal, with its markers. Your choices are kept. |
| Unlock with the first way stone | On by default. Off: only the regions you tick have a quest. |
| Unlock every region, Hide every region | Ticks or unticks the 5 regions. |
| Forget my choices | The regions you ticked or unticked follow your finds again. |
| Way stones recognised | How many of the 16 the mod found in your game. It should read *16 / 16*. |
| Regions | One box per region, with its count. A finished region reads *Completed*. |

The **Way stones** page lists the 16 way stones by region, each named after a place nearby. Tick one yourself if the game
missed it. The last one of a region ends its quest for good.

<p align="center"><img src="docs/images/illustration-mcm.png" alt="Illustration of the Regions page: Falkreath ticked by hand before any way stone was found there" width="80%"></p>

## Where they are

<details>
<summary>Spoiler: map of the 16 way stones</summary>
<p align="center"><img src="docs/images/way-stones-map.png" alt="The 16 way stones on the map of Skyrim, by region" width="100%"></p>
</details>

## Languages

- The names of the places come from your game, in its language.
- The texts of this mod are in English and French. The other languages of the game get the English ones.

To add one: [CONTRIBUTING](.github/CONTRIBUTING.md).

## Compatibility

- **Nothing is edited**: no record of Hunt For The Way Stones, nor of the game, is overridden. Its chests, their locks and
  their loot stay as they are.
- **Translations of Hunt For The Way Stones** are compatible as long as they keep its FormIDs.
- **Copies converted to ESL or ESM are not supported**: an ESL conversion renumbers the chests, and the game does not keep
  those of an ESM in memory. A message tells how many way stones are missing.

## Limitations

- If the last way stone of a region is opened while its quest is hidden, that quest will not appear among the completed
  ones. The menu reads *Completed*.
- On a save in progress, a way stone counts as found if its chest no longer holds its Way Stone Note. If you carry fewer
  notes than there are emptied chests, the chest must also be unlocked. Tick by hand any way stone this misses.
- As with any mod that has scripts, uninstalling in the middle of a playthrough is not recommended.

## Troubleshooting

1. The menu says it is counting the way stones: close it and come back a few seconds later.
2. *Way stones recognised* is below 16: reinstall the original file of Hunt For The Way Stones.
3. A region is ticked but shows no marker: open the journal and check that its quest is active.
4. The menu is missing: SkyUI or SKSE is not running.
5. Otherwise, [open an issue](https://github.com/LINDECKER-Charles/skyrim-hunt-waystone-questmarker/issues/new/choose)
   with the lines of your Papyrus log that contain `WayStonesQM`.

## How it works

The plugin adds 7 quests and 2 messages, generated by a C# program built on
[Mutagen](https://github.com/Mutagen-Modding/Mutagen) from [`data/waystones.csv`](data/waystones.csv) and
[`data/texts/`](data/texts), then checked against the installed Hunt For The Way Stones before it is published in `dist/`.
The four Papyrus scripts are in [`src/Papyrus`](src/Papyrus). Details: [docs/TECHNICAL.md](docs/TECHNICAL.md).

## License and credits

[GPL-3.0-or-later](LICENSE) for this repository. Hunt For The Way Stones is the work of mrstiffy; none of its files are
here. The pictures show content of Skyrim: it stays Bethesda's, see [docs/images/CREDITS.md](docs/images/CREDITS.md).
