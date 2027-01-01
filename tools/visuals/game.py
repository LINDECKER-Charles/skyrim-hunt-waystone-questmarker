# Way Stones Quest Markers
# Copyright (C) 2027 LINDECKER Charles
# SPDX-License-Identifier: GPL-3.0-or-later
"""Files of the installed Skyrim Special Edition, as extracted by build.py into work/game-assets/.

Everything here reads files of the game (never versioned) and turns them into in-memory images: the Tamriel terrain
map, interface glyphs and fonts. ARCHIVE_PATTERNS lists the archive paths; build.py adds the two meshes of the scene and
their textures.
"""
import glob
import json
import math
import re
from dataclasses import dataclass
from functools import cached_property
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

import swf

CELL = 4096.0

# Archive paths used by the visuals (regexes for `GameAssets extract`), and what they become.
ARCHIVE_PATTERNS = [
    r"^textures/terrain/tamriel/tamriel\.(16|8)\.-?\d+\.-?\d+\.dds$",  # terrain LOD colour, two levels
    r"^interface/(map|fonts_en)\.swf$",  # quest marker and hold emblems of the world map, UI and book fonts
    r"^interface/(hudmenu|quest_journal)\.swf$",  # compass and journal (illustrations)
    r"^interface/translate_english\.txt$",  # English labels of the menus ($QUESTS, $OBJECTIVES...)
    r"^interface/exported/hudmenu_i2e2\.dds$",  # glow line of the quest notifications
]

# Hold capitals: map.swf emblem and map-marker name in Skyrim.esm.
CAPITALS = ("Windhelm", "Falkreath", "Solitude", "Morthal", "Dawnstar", "Markarth", "Riften", "Whiterun", "Winterhold")


@dataclass(frozen=True)
class Projection:
    """Game coordinates -> image pixels for a cell window [x0, x1) x [y0, y1) scaled to `k` px per cell."""
    x0: float
    y1: float
    k: float

    def __call__(self, x, y):
        return (x / CELL - self.x0) * self.k, (self.y1 - y / CELL) * self.k


class Game:
    def __init__(self, root):
        self.root = Path(root)

    # ------------------------------------------------------------ interface
    @cached_property
    def map_swf(self):
        return swf.Movie(self.root / "interface/map.swf")

    @cached_property
    def hud_swf(self):
        return swf.Movie(self.root / "interface/hudmenu.swf")

    @cached_property
    def journal_swf(self):
        return swf.Movie(self.root / "interface/quest_journal.swf")

    @cached_property
    def translations(self):
        """$KEY -> English text, as the interface movies resolve their labels."""
        lines = (self.root / "interface/translate_english.txt").read_text(encoding="utf-16").splitlines()
        return dict(ln.split("\t", 1) for ln in lines if ln.startswith("$") and "\t" in ln)

    def tr(self, key):
        return self.translations[key]

    @cached_property
    def fonts(self):
        return swf.Movie(self.root / "interface/fonts_en.swf").fonts()

    def marker(self, height, tint=None):
        """Quest target marker of the world map (map.swf), optionally recoloured; returns (image, origin px)."""
        cx = swf.CxForm()
        if tint:
            # The glyph is a light grey (189) body in a black outline: scale the body to the tint, keep the outline.
            cx = swf.CxForm(tuple(c / 189 for c in tint) + (1.0,), (0, 0, 0, 0))
        return swf.render(self.map_swf, self.map_swf.exports["QuestTargetMarker"], height, 0, cx)

    def emblem(self, capital, height):
        return swf.render(self.map_swf, self.map_swf.exports[f"{capital}CapitolMarker"], height)[0]

    @cached_property
    def glow_line(self):
        """White glow line under the quest notifications of the HUD (256x64, alpha)."""
        return Image.open(self.root / "interface/exported/hudmenu_i2e2.dds").convert("RGBA")

    # ------------------------------------------------------------ world
    @cached_property
    def world(self):
        return json.loads((self.root / "world/world.json").read_text(encoding="utf-8"))

    @cached_property
    def heights(self):
        w = self.world
        return np.fromfile(self.root / "world/heights.f32", dtype="<f4").reshape(w["height"], w["width"])

    def capitals(self):
        """[(name, x, y)] of the hold capitals, from the map markers of Skyrim.esm."""
        by_name = {m["name"]: m for m in self.world["mapMarkers"] if m["type"].endswith("Capitol")}
        return [(name, by_name[name]["x"], by_name[name]["y"]) for name in CAPITALS]

    def _lod(self, level):
        tiles = {}
        for p in glob.glob(str(self.root / f"textures/terrain/tamriel/tamriel.{level}.*.dds")):
            m = re.search(rf"tamriel\.{level}\.(-?\d+)\.(-?\d+)\.dds$", p.replace("\\", "/"))
            if m:
                tiles[(int(m[1]), int(m[2]))] = p
        if not tiles:
            raise FileNotFoundError(f"no LOD level {level} terrain in {self.root}")
        return tiles

    def lod_colour(self, x0, x1, y0, y1, px_per_cell):
        """Terrain LOD diffuse of the cell window, at the coarsest level that holds px_per_cell."""
        level = 8 if px_per_cell > 16 else 16
        tiles = self._lod(level)
        tile_px = Image.open(next(iter(tiles.values()))).width
        ppc = tile_px / level
        out = Image.new("RGB", (round((x1 - x0) * ppc), round((y1 - y0) * ppc)))
        for (tx, ty), path in sorted(tiles.items()):
            if tx + level <= x0 or tx >= x1 or ty + level <= y0 or ty >= y1:
                continue
            out.paste(Image.open(path).convert("RGB"), (round((tx - x0) * ppc), round((y1 - ty - level) * ppc)))
        return out

    def terrain(self, x0, x1, y0, y1, width):
        """Shaded terrain map of the cell window [x0, x1) x [y0, y1) (y1 north), `width` px wide.

        Colour: terrain LOD textures. Relief: hillshade of the Skyrim.esm heightmap. Water: wherever the land lies
        below the water level of its cell (cell water height, else the worldspace default)."""
        w, n = self.world, self.world["samplesPerCell"]
        k = width / (x1 - x0)
        height = round((y1 - y0) * k)
        # Heights for the window, padded with the default land height outside the exported grid.
        rows = np.arange(math.floor((w["cellMax"]["y"] + 1 - y1) * n), math.ceil((w["cellMax"]["y"] + 1 - y0) * n))
        cols = np.arange(math.floor((x0 - w["cellMin"]["x"]) * n), math.ceil((x1 - w["cellMin"]["x"]) * n))
        inside_r = (rows >= 0) & (rows < w["height"])
        inside_c = (cols >= 0) & (cols < w["width"])
        h = np.full((len(rows), len(cols)), w["defaultLandHeight"], dtype=np.float32)
        h[np.ix_(inside_r, inside_c)] = self.heights[np.ix_(rows[inside_r], cols[inside_c])]
        level = np.full((w["height"] // n, w["width"] // n), w["defaultWaterHeight"], dtype=np.float32)
        for key, v in w["cellWaterHeights"].items():
            cx, cy = map(int, key.split(","))
            level[w["cellMax"]["y"] - cy, cx - w["cellMin"]["x"]] = v
        wl = np.full_like(h, w["defaultWaterHeight"])
        wl[np.ix_(inside_r, inside_c)] = level[np.ix_(rows[inside_r] // n, cols[inside_c] // n)]

        gy, gx = np.gradient(h, CELL / n)
        slope = np.arctan(np.hypot(gx, gy) * 1.2)
        aspect = np.arctan2(-gx, gy)
        az, alt = np.radians(315), np.radians(48)
        shade = np.clip(np.sin(alt) * np.cos(slope) + np.cos(alt) * np.sin(slope) * np.cos(az - aspect), 0, 1)
        depth = np.clip((wl - h) / 2500, 0, 1)
        water = h < wl

        def resize(a, mode=Image.Resampling.BICUBIC):
            return np.asarray(Image.fromarray(a.astype(np.float32), "F").resize((width, height), mode))

        colour = np.asarray(self.lod_colour(x0, x1, y0, y1, k).resize((width, height), Image.Resampling.LANCZOS),
                            dtype=np.float32) / 255
        shade, depth = resize(shade), resize(depth)
        wmask = np.asarray(Image.fromarray((water * 255).astype(np.uint8)).resize((width, height), Image.Resampling.BILINEAR)
                           .filter(ImageFilter.GaussianBlur(0.6)), dtype=np.float32)[..., None] / 255
        land = colour * (0.32 + 0.86 * shade[..., None])
        shallow, deep = np.array([0.17, 0.25, 0.31]), np.array([0.06, 0.10, 0.15])
        sea = shallow * (1 - depth[..., None]) + deep * depth[..., None]
        sea = sea * (0.85 + 0.3 * shade[..., None])
        rgb = land * (1 - wmask) + sea * wmask
        img = Image.fromarray((np.clip(rgb, 0, 1) * 255).round().astype(np.uint8), "RGB")
        return img, Projection(x0, y1, k)
