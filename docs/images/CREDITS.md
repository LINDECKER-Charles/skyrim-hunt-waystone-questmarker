# Image credits

The images of this folder are rendered by [`tools/visuals/`](../../tools/visuals/README.md) from an installed copy of
**The Elder Scrolls V: Skyrim Special Edition**, from the positions of **Hunt For The Way Stones**, and from the data and
texts of this repository. No file of the game or of Hunt For The Way Stones is stored here, not even converted: what the
generator reads stays in the gitignored `work/`, only the rendered PNGs are versioned.

**None of them is an in-game screenshot**, and each one says so except the logo. The
`illustration-*.png` show pieces of the game's interface laid out around one scenario.

## Hunt For The Way Stones

[Hunt For The Way Stones](https://www.nexusmods.com/skyrimspecialedition/mods/18447), by **mrstiffy**. Its plugin gives
where the way stones and their chests stand, their size and the way they face. Both use models of the game: it ships
none of its own.

## Skyrim Special Edition (ZeniMax Media / Bethesda Softworks)

| Game files | Used for |
|---|---|
| `meshes/clutter/powershrines/powshrinecircle01.nif`, `meshes/clutter/ruins/ruins_largechest.nif` and their textures | the way stones and their chests |
| `Skyrim.esm`: landscape heights, water levels, map markers | relief and coastlines, hold capitals |
| `textures/terrain/tamriel/` (terrain LOD) | colour of the terrain |
| `interface/map.swf` | the quest marker and the emblems of the hold capitals |
| `interface/hudmenu.swf`, `interface/quest_journal.swf`, `interface/translate_english.txt` | compass and journal |
| `interface/exported/hudmenu_i2e2.dds` | glow line under the titles |
| `interface/fonts_en.swf` | all the text, rasterized from the glyph outlines of its Futura Condensed faces |

Skyrim, The Elder Scrolls and Bethesda are trademarks of ZeniMax Media Inc. and its affiliates. This project is not
affiliated with them, and none of their logos appears in any image.

**No SkyUI file.** The pages of the configuration menu are a plain panel drawn here in the typefaces of the game.

## Colours

The colours of the regions are derived from the **Okabe-Ito** colour-blind-safe palette (Masataka Okabe and Kei Ito).

## License

The generator (`tools/visuals/`) is under the [GPL-3.0-or-later license](../../LICENSE) of this repository. The PNGs are
**not** under GPL-3.0-or-later as a whole: they show content of Skyrim Special Edition (ZeniMax Media / Bethesda
Softworks), which remains theirs and appears here as mod-page material. What this repository adds to it (layout, drawn
elements) is under GPL-3.0-or-later.
