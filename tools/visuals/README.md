# Visuals

One command renders the images of `docs/images/` from the installed Skyrim Special Edition and Hunt For The Way Stones:

    python -I tools/visuals/build.py --game "<Skyrim Special Edition>" --way-stones "<Hunt For The Way Stones>"
    python -I tools/visuals/build.py --game … --way-stones … --keep    # reuse what work/game-assets/ holds

`--game` is the folder that holds `Data/`, `--way-stones` the mod folder that holds `HuntForTheWayStones.esp`. Both are
only read. `-I` because the scripts parse files of the game and of the mod.

Needs: the .NET SDK of `global.json` (on the `PATH`, or the folder in `DOTNET_ROOT`), Python 3.13, Pillow and numpy.
Nothing is downloaded. A full run takes about two minutes, with four processes at most.

| Image | Size | Content |
|---|---|---|
| `logo` | 1024x1024, transparent | a way stone and its quest marker on a round badge |
| `banner` | 1280x400 | README header, FOMOD installer |
| `nexus-header` | 1300x372 | wide header of the mod page, its bottom left free for the name |
| `nexus-cover` | 1920x1080 | main image of the mod page |
| `region-unlock` | 1920x1080 | one way stone opened, then the others of its region marked |
| `way-stones-map` | 1600x1200 | the 16 way stones on the map of the province, by region |
| `illustration-journal` | 1920x1080 | a region quest in progress in the journal |
| `illustration-mcm`, `illustration-mcm-way-stones` | 1600x900 | the two pages of the configuration menu |
| `illustration-compass` | 1240x230 | the compass with quest markers |

## Steps

1. **`GameAssets/`** (C# + Mutagen) writes to the gitignored `work/game-assets/`:
   - `world`: landscape heights, water levels and map markers of Tamriel, from `Skyrim.esm`;
   - `waystones`: position, rotation and scale of each way stone and chest, and the models of both, from
     `HuntForTheWayStones.esp`;
   - `extract`: the interface files and terrain textures of `game.ARCHIVE_PATTERNS`, the two models, and their textures
     as listed by the meshes.
2. **`data.py`** joins them with `data/waystones.csv` and `data/texts/english.json`, and holds the scenario of the
   illustrations. Names, places, titles, objectives and menu labels are never retyped.
3. **`mesh.py`** renders the way stones from their meshes (`nif.py`) and textures, with numpy only. Renders are cached
   in `work/game-assets/renders/` by the hash of everything they depend on.
4. **`render.py`** composes the logo and the visuals, **`illustrations.py`** the `illustration-*.png`; `game.py` and
   `swf.py` turn the game files into terrain, glyphs and text.

## The way stones

Each one is drawn with its chest as the plugin places them: same distance, same scale, same rotation. The ground is the
flat level of the chest; what goes below it is cut off.

Perspective camera, rasterization at 3x3 samples per pixel, deferred shading in linear light: diffuse, normal map and
specular mask, vertex colours, alpha test. A key area light, a fill, a rim light and a sky dome have one shadow map per
light, hence the soft shadows, on the ground too, and the ambient occlusion. It approximates the game's shaders, it
emulates none.

## Notices

Every image but the logo says that it is not an in-game screenshot: `render.notice` for the visuals,
`illustrations.stamp`, their only way out, for the illustrations. The pieces of the latter are the vector shapes of the
game's interface movies, placed where the movies place them; what a menu fills in at run time is laid out here. One
scenario (`data.Scenario`) is shared by all of them and follows the rules of `WayStonesQM_Tracker`: Haafingar completed,
Hjaalmarch and the Pale unlocked by a find, Falkreath ticked by hand before any way stone was found there.

- **Journal**: objectives in index order; completed quests are left out of the list.
- **Compass**: read from the last way stone found, at the heading that shows the most markers.
- **MCM**: drawn plainly with the game's typefaces, **without any SkyUI file**.

## Checks

The build stops if:

- the way stones of `waystones.csv` and of `HuntForTheWayStones.esp` differ, or one stands far from the map marker of its
  place (15 places have one);
- a mesh block does not end where its header says, or a texture is missing;
- a name has no free room on a map, or a help text runs out of its panel;
- the scenario contradicts itself, or a label shown is no longer used by `WayStonesQM_Config.psc`.

Two runs on the same inputs, with the same Pillow and numpy, give identical files. The SHA-256 of each image is printed.

Credits and licensing: [`docs/images/CREDITS.md`](../../docs/images/CREDITS.md).
