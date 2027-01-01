# Way Stones Quest Markers
# Copyright (C) 2027 LINDECKER Charles
# SPDX-License-Identifier: GPL-3.0-or-later
"""The mod as its sources describe it: data/waystones.csv, data/texts/english.json and the Papyrus scripts.

Everything the images say comes from here. The placement of the stones and of their chests comes from
work/game-assets/waystones/waystones.json, read from HuntForTheWayStones.esp by GameAssets and checked against
waystones.csv.
"""
import csv
import json
import math
import re
from dataclasses import dataclass
from functools import cached_property
from pathlib import Path

from game import CELL
from mesh import Part

ROOT = Path(__file__).resolve().parents[2]
STONES, REGIONS = 16, 5
NEAR = 5  # cells: a way stone stands at most this far from the map marker of its place


@dataclass(frozen=True)
class Stone:
    index: int
    region: int
    place: str
    objective: str
    x: float
    y: float
    parts: tuple  # the stone and its chest, as the plugin places them; the chest is the origin and rests on the ground


@dataclass(frozen=True)
class Region:
    key: str
    title: str
    started: str


def scene(stone, chest, models):
    """Parts of a render: the frame is turned with the stone, so that every scene has its arch facing the camera."""
    c, s = math.cos(stone["turnZ"]), math.sin(stone["turnZ"])
    dx, dy, dz = (stone[axis] - chest[axis] for axis in "xyz")
    return (Part(models[0], stone["scale"], (dx * c - dy * s, dx * s + dy * c, dz)),
            Part(models[1], chest["scale"], turn=chest["turnZ"] - stone["turnZ"]))


class Mod:
    def __init__(self, assets):
        self.texts = json.loads((ROOT / "data/texts/english.json").read_text(encoding="utf-8"))
        with open(ROOT / "data/waystones.csv", encoding="utf-8", newline="") as fh:
            rows = list(csv.DictReader(fh))
        plugin = json.loads((Path(assets) / "waystones/waystones.json").read_text(encoding="utf-8"))
        stones, chests = ({p["ref"]: p for p in plugin[kind]} for kind in ("stones", "chests"))
        models = [Path(assets) / plugin[kind] for kind in ("stoneModel", "chestModel")]
        keys = list(dict.fromkeys(r["region"] for r in rows))
        if (len(rows), len(keys)) != (STONES, REGIONS) or set(stones) != {r["stone_ref"] for r in rows} \
                or set(chests) != {r["chest_ref"] for r in rows}:
            raise SystemExit("waystones.csv and HuntForTheWayStones.esp do not hold the same 16 way stones in 5 regions")
        if rows != sorted(rows, key=lambda r: (keys.index(r["region"]), int(r["slot"]))):
            raise SystemExit("waystones.csv is not sorted by region and slot")
        self.regions = [Region(k, self.texts["regions"][k]["title"], self.texts["regions"][k]["started"]) for k in keys]
        self.stones = [
            Stone(i, keys.index(r["region"]), r["place_name"], self.texts["objective"].format(place=r["place_name"]),
                  chests[r["chest_ref"]]["x"], chests[r["chest_ref"]]["y"],
                  scene(stones[r["stone_ref"]], chests[r["chest_ref"]], models))
            for i, r in enumerate(rows)]
        self.models = models

    def quest(self, region):
        return [s for s in self.stones if s.region == region]

    def near(self, place):
        return next(s for s in self.stones if s.place == place)

    def area(self, region):
        """Name of a region, as the menu writes it without its count."""
        return self.texts["menu"][f"Region_{self.regions[region].key}"].replace(" ({})", "")

    def check_positions(self, markers):
        """A way stone must stand near the map marker of its place: a wrong place or axis shows up."""
        by_name = {m["name"]: m for m in markers}
        known = [(s, by_name[s.place]) for s in self.stones if s.place in by_name]
        for s, m in known:
            cells = math.hypot(s.x - m["x"], s.y - m["y"]) / CELL
            if cells > NEAR:
                raise SystemExit(f"the way stone is {cells:.1f} cells away from {s.place}")
        return len(known)

    # ------------------------------------------------------------ scripts
    @cached_property
    def config_psc(self):
        return (ROOT / "src/Papyrus/WayStonesQM_Config.psc").read_text(encoding="utf-8-sig")

    @cached_property
    def name(self):
        return re.search(r'ModName = "([^"]+)"', self.config_psc)[1]

    @cached_property
    def version(self):
        """What Version() of the tracker returns: the "Version" row of the MCM shows it."""
        tracker = (ROOT / "src/Papyrus/WayStonesQM_Tracker.psc").read_text(encoding="utf-8-sig")
        return re.search(r'String Function Version\(\)\s+Return "([^"]+)"', tracker)[1]

    def menu(self, key):
        """English text of the menu entry $WQM_<key>, which the script must use."""
        if f'"$WQM_{key}"' not in self.config_psc:
            raise SystemExit(f"$WQM_{key} is no longer used by WayStonesQM_Config.psc")
        return self.texts["menu"][key]


# One save, shown by every illustration: Haafingar is finished, the next region was unlocked by its first way stone,
# and Falkreath was ticked in the MCM before any way stone was found there.
FOUND = ("Dragon Bridge", "Clearpine Pond", "Dainty Sload", "Brood Cavern", "The Apprentice Doomstone")
TICKED = "falkreath"
TRACKED = "hjaalmarchPale"  # quest open in the journal
STANDING_AT = "The Apprentice Doomstone"  # the last way stone found: the compass is read from there


class Scenario:
    """What the save above gives on screen, by the rules of WayStonesQM_Tracker."""

    def __init__(self, mod):
        keys = [r.key for r in mod.regions]
        self.found = {mod.near(p).index for p in FOUND}
        self.ticked, self.tracked = keys.index(TICKED), keys.index(TRACKED)
        self.size = [len(mod.quest(r)) for r in range(REGIONS)]
        self.count = [sum(s.index in self.found for s in mod.quest(r)) for r in range(REGIONS)]
        self.completed = {r for r in range(REGIONS) if self.count[r] == self.size[r]}
        self.shown = {r for r in range(REGIONS) if self.count[r]} | {self.ticked}
        self.running = sorted(self.shown - self.completed)
        self.marked = [s for s in mod.stones if s.region in self.running and s.index not in self.found]
        self.standing = mod.near(STANDING_AT)
        if (self.tracked not in self.running or not self.count[self.tracked] or not self.completed
                or self.count[self.ticked] or self.standing.index not in self.found):
            raise SystemExit("the scenario of the illustrations contradicts itself")

    def title(self, mod, region):
        """Region and count, as CountRegions writes them in the menu."""
        return f"{mod.area(region)} ({self.count[region]}/{self.size[region]})"
