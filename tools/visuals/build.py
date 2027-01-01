#!/usr/bin/env python3
# Way Stones Quest Markers
# Copyright (C) 2027 LINDECKER Charles
# SPDX-License-Identifier: GPL-3.0-or-later
"""Regenerate every image of docs/images/ from the installed Skyrim Special Edition and Hunt For The Way Stones.

Usage (from anywhere; -I because the scripts parse files of the game and of the mod):
    python -I tools/visuals/build.py --game DIR --way-stones DIR [--keep]

1. GameAssets (C# + Mutagen) reads both, read-only, into work/game-assets/ (gitignored): terrain, map markers,
   placement of the way stones and of their chests, interface files, and the two models with their textures.
2. mesh.py renders the way stones, cached in work/game-assets/renders/.
3. render.py composes the logo and the visuals, illustrations.py the illustration-*.png.
Only the rendered PNGs leave work/.
"""
import argparse
import json
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import illustrations  # noqa: E402
import mesh  # noqa: E402
import render  # noqa: E402
from data import ROOT, Mod  # noqa: E402
from game import ARCHIVE_PATTERNS, Game  # noqa: E402

PROJECT = ROOT / "tools/visuals/GameAssets"
ASSETS = ROOT / "work/game-assets"


def extract(game_dir, way_stones):
    dotnet = shutil.which("dotnet", path=os.environ.get("DOTNET_ROOT")) or shutil.which("dotnet")
    if dotnet is None:
        sys.exit("dotnet not found: the .NET SDK of global.json is needed to read the game files")
    env = {**os.environ, "DOTNET_CLI_TELEMETRY_OPTOUT": "1"}
    subprocess.run([dotnet, "build", str(PROJECT), "-c", "Release", "-v", "quiet", "--nologo"], check=True, env=env)

    def run(command, out, *args):
        subprocess.run([dotnet, "run", "--no-build", "--project", str(PROJECT), "-c", "Release", "--", command,
                        "--game", str(game_dir), "--out", str(out), *args], check=True, env=env)

    run("world", ASSETS / "world")
    run("waystones", ASSETS / "waystones", "--way-stones", str(way_stones))
    plugin = json.loads((ASSETS / "waystones/waystones.json").read_text(encoding="utf-8"))
    models = [plugin[kind] for kind in ("stoneModel", "chestModel")]
    run("extract", ASSETS, *ARCHIVE_PATTERNS, *(f"^{re.escape(model)}$" for model in models))
    textures = sorted({name.replace("\\", "/").lower() for m in models for name in mesh.texture_names(ASSETS / m)})
    run("extract", ASSETS, *(f"^{re.escape(name)}$" for name in textures))


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--game", type=Path, required=True, help="Skyrim Special Edition folder")
    ap.add_argument("--way-stones", type=Path, required=True,
                    help="Hunt For The Way Stones folder (holds HuntForTheWayStones.esp)")
    ap.add_argument("--keep", action="store_true", help="reuse work/game-assets/ instead of reading the files again")
    args = ap.parse_args()
    if not args.keep:
        if ASSETS.exists():
            shutil.rmtree(ASSETS)
        extract(args.game, args.way_stones)
    game, mod = Game(ASSETS), Mod(ASSETS)
    checked = mod.check_positions(game.world["mapMarkers"])
    print(f"positions: {checked} way stones checked against the map marker of their place")
    render.main(game, mod, render.Arches(mod, [ASSETS], ASSETS / "renders"))
    illustrations.main(game, mod)


if __name__ == "__main__":
    main()
