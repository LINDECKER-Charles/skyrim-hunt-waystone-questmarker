# Way Stones Quest Markers
# Copyright (C) 2027 LINDECKER Charles
# SPDX-License-Identifier: GPL-3.0-or-later
"""Compose the logo and the visuals of docs/images/ from the game files and the renders of the way stones.

Called by build.py. Deterministic: same inputs, same Pillow/numpy, same PNG bytes.
"""
import hashlib
import math

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import mesh
import swf
from data import REGIONS, ROOT, STONES

OUT = ROOT / "docs/images"

UI, LIGHT = "Futura Condensed", "Futura CondensedLight"
WHITE, GREY, DARK = (236, 236, 232), (172, 174, 176), (8, 10, 12)
MARKER = (240, 240, 236)  # body of the large markers, a little lighter than the grey of the map
GLOW = (255, 228, 170)

NOTICE = "Rendered from the game files — not an in-game screenshot"

# One colour per region, in the order of waystones.csv, bright enough for the terrain (Okabe-Ito derived).
COLOURS = [(98, 190, 245), (246, 226, 80), (240, 160, 0), (72, 204, 120), (240, 130, 190)]


# ---------------------------------------------------------------- drawing primitives
class Painter:
    """Text and glyphs of the game drawn on an RGBA image; `ss` scales every size (supersampled drawings)."""

    def __init__(self, game, img, ss=1):
        self.game, self.img, self.ss = game, img, ss

    def text(self, xy, s, size, fill, font=UI, anchor="ls", tracking=0.0, halo=None, upper=False):
        """Draw one line; anchor: l/m/r + s (baseline) / m (middle of capitals). Returns its width in px."""
        s = s.upper() if upper else s
        f = self.game.fonts[font]
        mask, base = swf.text_mask(f, s, size * self.ss, tracking)
        bbox = mask.getbbox()
        if bbox is None:
            return 0
        ink_w = bbox[2] - bbox[0]
        x, y = xy[0] * self.ss, xy[1] * self.ss
        x -= bbox[0] + {"l": 0, "m": ink_w / 2, "r": ink_w}[anchor[0]]
        y -= base if anchor[1] == "s" else base - f.ascent * size * self.ss / f.em * 0.36
        pos = (round(x), round(y))
        if halo:
            colour, radius = halo
            r = radius * self.ss
            spread = mask.filter(ImageFilter.MaxFilter(2 * math.ceil(r / 2) + 1)).filter(ImageFilter.GaussianBlur(r / 2))
            self._fill(spread, colour, pos)
        self._fill(mask, fill, pos)
        return ink_w / self.ss

    def _fill(self, mask, colour, pos):
        layer = Image.new("RGBA", mask.size, colour[:3] + (255,))
        alpha = mask if len(colour) == 3 else mask.point(lambda v: v * colour[3] // 255)
        layer.putalpha(alpha)
        self.img.alpha_composite(layer, (max(pos[0], 0), max(pos[1], 0)),
                                 (max(-pos[0], 0), max(-pos[1], 0)))

    def glyph(self, im, origin, xy):
        """Paste a rendered glyph so that its origin lands on xy."""
        self.img.alpha_composite(im, (round(xy[0] * self.ss - origin[0]), round(xy[1] * self.ss - origin[1])))

    def glow_rule(self, cx, y, width, height=26, alpha=1.0):
        """The HUD's notification glow line, stretched; centered on cx."""
        line = self.game.glow_line.resize((round(width * self.ss), round(height * self.ss)), Image.Resampling.BICUBIC)
        if alpha < 1:
            line.putalpha(line.getchannel("A").point(lambda v: round(v * alpha)))
        self.img.alpha_composite(line, (round((cx - width / 2) * self.ss), round((y - height / 2) * self.ss)))


def darken(img, mask, colour=DARK):
    img.alpha_composite(Image.merge("RGBA", (*Image.new("RGB", img.size, colour).split(), mask)))


def ramp(size, stops, horizontal):
    """L mask interpolating (position 0..1, alpha 0..255) stops along one axis."""
    w, h = size
    n = w if horizontal else h
    t = np.linspace(0, 1, n)
    v = np.interp(t, [p for p, _ in stops], [a for _, a in stops]).round().astype(np.uint8)
    a = np.broadcast_to(v[None, :], (h, w)) if horizontal else np.broadcast_to(v[:, None], (h, w))
    return Image.fromarray(np.ascontiguousarray(a), "L")


def vignette(size, strength=200, inner=0.55):
    w, h = size
    ys, xs = np.mgrid[0:h, 0:w]
    d = np.hypot((xs - w / 2) / (w / 2), (ys - h / 2) / (h / 2)) / math.sqrt(2)
    a = np.clip((d - inner * 0.75) / (1 - inner * 0.75), 0, 1) ** 1.6 * strength
    return Image.fromarray(a.round().astype(np.uint8), "L")


def panel(img, box, alpha=170, radius=10):
    """Translucent black panel with a thin light border, as the menus of the game."""
    mask = Image.new("L", img.size)
    ImageDraw.Draw(mask).rounded_rectangle(box, radius, fill=alpha)
    darken(img, mask.filter(ImageFilter.GaussianBlur(1)))
    ImageDraw.Draw(img).rounded_rectangle(box, radius, outline=(200, 200, 196, 90), width=1)


def save(img, name):
    OUT.mkdir(parents=True, exist_ok=True)
    path = OUT / f"{name}.png"
    img.save(path, optimize=True)
    print("wrote", path.name, img.size, hashlib.sha256(path.read_bytes()).hexdigest())


def halo(im, colour, radius, strength):
    """Glyph on a soft glow; returns (image, padding added on each side)."""
    pad = math.ceil(radius * 3)
    alpha = Image.new("L", (im.width + 2 * pad, im.height + 2 * pad))
    alpha.paste(im.getchannel("A"), (pad, pad))
    out = Image.new("RGBA", alpha.size, colour + (0,))
    out.putalpha(alpha.filter(ImageFilter.GaussianBlur(radius)).point(lambda v: min(255, round(v * strength))))
    out.alpha_composite(im, (pad, pad))
    return out, pad


def notice(p, size, text_size=17):
    """What these images are, in their bottom right corner."""
    p.text((size[0] - 14, size[1] - 12), NOTICE, text_size, GREY, LIGHT, "rs", 0.03, (DARK + (230,), 4))


# ---------------------------------------------------------------- the way stones
class Arches:
    """The way stones of the covers, each rendered with its chest as the mod places them, with their shadow."""
    HERO, OTHERS = "Redoran's Retreat", ("Forsaken Cave", "Haemar's Shame", "Clearpine Pond", "Anise's Cabin")
    VIEWS = {(HERO, 14), (HERO, -14), *((place, yaw) for place in OTHERS for yaw in (-24, 24))}

    def __init__(self, mod, folders, cache):
        jobs = {(place, yaw): (mod.near(place).parts, mesh.Camera(yaw, 7)) for place, yaw in sorted(self.VIEWS)}
        self.views = mesh.render_all(jobs, folders, cache)

    def stand(self, img, place, x, ground, unit, yaw, shade=0.0):
        """Draw a way stone with its chest at (x, ground), `unit` px per scene unit; returns the y of its top.

        `shade` darkens it (0..1)."""
        r = self.views[place, yaw].scaled(unit / mesh.UNIT)
        body = r.image
        if shade:
            dark = Image.new("RGBA", body.size, DARK + (255,))
            dark.putalpha(body.getchannel("A"))
            body = Image.blend(body, dark, shade)
        left, top = round(x - r.ground[0]), round(ground - r.ground[1])
        img.alpha_composite(body, (max(left, 0), max(top, 0)), (max(-left, 0), max(-top, 0)))
        return top + r.top


def big_marker(game, img, x, tip, height):
    """Quest marker of the world map, glowing, its tip at (x, tip)."""
    im, _ = game.marker(height, MARKER)
    box = im.getbbox()
    im, pad = halo(im.crop(box), (255, 236, 200), height * 0.045, 1.6)
    img.alpha_composite(im, (round(x - im.width / 2), round(tip + pad - im.height)))


def beckon(game, img, x, ground, unit):
    """The quest marker floating in the arch, above the chest."""
    big_marker(game, img, x, ground - 2.6 * unit, 4.5 * unit)


# ---------------------------------------------------------------- logo, banner, cover
def logo(game, mod, arches):
    """A way stone and its quest marker on a dark round badge, transparent around it: readable at 64 px."""
    s, ss = 1024, 4
    ys, xs = np.mgrid[0:s, 0:s]
    d = np.hypot(xs + 0.5 - s / 2, ys + 0.5 - s / 2) / (s / 2)
    t = np.clip(d, 0, 1)[..., None] ** 1.3
    face = np.round(np.array([52, 68, 98]) * (1 - t) + np.array(DARK) * t).astype(np.uint8)
    img = Image.fromarray(np.concatenate([face, np.full((s, s, 1), 255, np.uint8)], -1), "RGBA")
    arches.stand(img, arches.HERO, s / 2, 790, 57, 14)
    beckon(game, img, s / 2, 790, 57)

    def ring(draw_ring):
        big = Image.new("L", (s * ss, s * ss))
        draw_ring(ImageDraw.Draw(big))
        return big.resize((s, s), Image.Resampling.BOX)

    img.putalpha(ring(lambda c: c.ellipse((2 * ss, 2 * ss, (s - 2) * ss, (s - 2) * ss), fill=255)))
    rim = Image.new("RGBA", (s, s), (200, 200, 196, 0))
    rim.putalpha(ring(lambda c: c.ellipse((14 * ss, 14 * ss, (s - 14) * ss, (s - 14) * ss), outline=150, width=5 * ss)))
    img.alpha_composite(rim)
    return img


def sprinkle(game, img, points, height, keep):
    """Glowing map markers on the points that `keep` accepts."""
    im, origin = game.marker(height)
    im, pad = halo(im, GLOW, height * 0.19, 1.35)
    for x, y in sorted(points, key=lambda p: (p[1], p[0])):
        if keep(x, y):
            img.alpha_composite(im, (round(x - origin[0] - pad), round(y - origin[1] - pad)))


def banner(game, mod, arches):
    w, h = 1280, 400
    x0, x1, cy = -50.0, 42.0, 14.0
    k = w / (x1 - x0)
    terrain, proj = game.terrain(x0, x1, cy - h / k / 2, cy + h / k / 2, w)
    img = terrain.convert("RGBA")
    darken(img, Image.new("L", img.size, 60))
    sprinkle(game, img, [proj(s.x, s.y) for s in mod.stones], 42, lambda x, y: x > 660 and y < 200 and abs(x - 960) > 190)
    darken(img, ramp(img.size, [(0, 245), (.36, 225), (.56, 60), (.7, 0), (1, 40)], horizontal=True))
    darken(img, ramp(img.size, [(0, 90), (.2, 0), (.5, 0), (1, 200)], horizontal=False))
    arches.stand(img, "Haemar's Shame", 730, 330, 15, -24, 0.25)
    arches.stand(img, "Forsaken Cave", 1186, 330, 15, 24, 0.25)
    arches.stand(img, arches.HERO, 960, 370, 32, 14)
    beckon(game, img, 960, 370, 32)
    p = Painter(game, img)
    x = 64
    p.text((x, 104), "Way Stones", 34, GREY, UI, "ls", 0.34, (DARK + (200,), 5), upper=True)
    p.text((x, 182), "Quest Markers", 84, WHITE, UI, "ls", 0.06, (DARK + (220,), 8), upper=True)
    p.glow_rule(x + 250, 208, 500, 26)
    p.text((x, 258), f"{STONES} way stones, {REGIONS} regions, one quest each", 30, WHITE, LIGHT, "ls", 0.02,
           (DARK + (220,), 5))
    p.text((x, 300), "For Hunt For The Way Stones by mrstiffy", 21, GREY, LIGHT, "ls", 0.03, (DARK + (220,), 4))
    p.text((x, 376), NOTICE, 14, GREY, LIGHT, "ls", 0.03, (DARK + (230,), 4))
    return img.convert("RGB")


def header(game, mod, arches):
    """Wide header of the mod page: no text, the bottom left stays free for the name that the site writes there."""
    w, h = 1300, 372
    x0, x1, cy = -50.0, 42.0, 14.0
    k = w / (x1 - x0)
    terrain, proj = game.terrain(x0, x1, cy - h / k / 2, cy + h / k / 2, w)
    img = terrain.convert("RGBA")
    darken(img, Image.new("L", img.size, 50))
    sprinkle(game, img, [proj(s.x, s.y) for s in mod.stones], 42, lambda x, y: y < 210 and abs(x - 960) > 190)
    darken(img, ramp(img.size, [(0, 60), (.2, 0), (.45, 0), (1, 225)], horizontal=False))
    arches.stand(img, "Haemar's Shame", 710, 292, 15, -24, 0.25)
    arches.stand(img, "Forsaken Cave", 1200, 292, 15, 24, 0.25)
    arches.stand(img, arches.HERO, 960, 326, 30, 14)
    beckon(game, img, 960, 326, 30)
    notice(Painter(game, img), (w, h), 14)
    return img.convert("RGB")


def cover(game, mod, arches):
    w, h = 1920, 1080
    south, north = -43.0, 57.0
    x0, x1 = -57, 62
    terrain, _ = game.terrain(x0, x1, south, north, round((x1 - x0) * h / (north - south)))
    img = Image.new("RGBA", (w, h), DARK + (255,))
    ox = (w - terrain.width) // 2
    img.alpha_composite(terrain.convert("RGBA"), (ox, 0))
    darken(img, Image.new("L", img.size, 60))
    edge = ox / w
    darken(img, ramp((w, h), [(0, 255), (edge, 255), (edge + .1, 0), (.9 - edge, 0), (1 - edge, 255), (1, 255)],
                     horizontal=True))
    darken(img, ramp(img.size, [(0, 235), (.16, 170), (.27, 0), (.5, 0), (.78, 120), (.89, 225), (1, 250)],
                     horizontal=False))
    for place, x, ground, unit, yaw, shade in (
            ("Haemar's Shame", 196, 784, 27, -24, 0.34), ("Forsaken Cave", 1730, 784, 26, 24, 0.34),
            ("Anise's Cabin", 440, 842, 36, -24, 0.16), ("Clearpine Pond", 1480, 842, 36, 24, 0.16)):
        arches.stand(img, place, x, ground, unit, yaw, shade)
    arches.stand(img, arches.HERO, w / 2, 900, 62, 14)
    beckon(game, img, w / 2, 900, 62)
    p = Painter(game, img)
    p.text((w / 2, 84), "Way Stones", 40, GREY, UI, "ms", 0.4, (DARK + (200,), 6), upper=True)
    p.text((w / 2, 188), "Quest Markers", 112, WHITE, UI, "ms", 0.07, (DARK + (220,), 12), upper=True)
    p.glow_rule(w / 2, 218, 900, 34)
    p.text((w / 2, 1000), "Open one way stone: its region's quest marks the others", 46, WHITE, LIGHT, "ms", 0.02,
           (DARK + (230,), 6))
    p.text((w / 2, 1046), "For Hunt For The Way Stones by mrstiffy", 27, GREY, LIGHT, "ms", 0.03, (DARK + (230,), 4))
    notice(p, (w, h))
    return img.convert("RGB")


# ---------------------------------------------------------------- maps
def width_of(game, s, size, font, tracking=0.02):
    box = swf.text_mask(game.fonts[font], s, size, tracking)[0].getbbox()
    return box[2] - box[0]


def hull(points):
    """Convex hull (Andrew's monotone chain)."""
    points = sorted(points)

    def half(ps):
        out = []
        for p in ps:
            while len(out) > 1 and ((out[-1][0] - out[-2][0]) * (p[1] - out[-2][1])
                                    <= (out[-1][1] - out[-2][1]) * (p[0] - out[-2][0])):
                out.pop()
            out.append(p)
        return out[:-1]

    return half(points) + half(points[::-1])


def region_area(img, points, colour, reach, fill=52, line=190):
    """Tint the ground around the way stones of a region: their hull, widened by `reach` px and rounded."""
    mask = Image.new("L", img.size)
    draw = ImageDraw.Draw(mask)
    edges = hull(points)
    if len(edges) > 2:
        draw.polygon(edges, fill=255)
    draw.line([*edges, edges[0]], fill=255, width=2 * reach)
    for x, y in edges:
        draw.ellipse((x - reach, y - reach, x + reach, y + reach), fill=255)
    soft = mask.filter(ImageFilter.GaussianBlur(reach * 0.3)).point(lambda v: 255 * (v > 127)).filter(ImageFilter.GaussianBlur(1))
    border = np.asarray(soft, np.int16) - np.asarray(soft.filter(ImageFilter.MinFilter(5)), np.int16)
    darken(img, soft.point(lambda v: v * fill // 255), colour)
    darken(img, Image.fromarray((np.clip(border, 0, 255) * line // 255).astype(np.uint8), "L"), colour)


def place_names(game, points, size, taken, bounds):
    """Side of the name of each marker, without overlap, longest first: {name: (x, y, anchor)} for [(name, x, y)]."""
    mw, mh = 15, 40
    boxes = [*taken, *((x - mw, y - mh, x + mw, y + 2) for _, x, y in points)]
    out = {}
    for name, x, y in sorted(points, key=lambda p: -len(p[0])):
        tw = width_of(game, name, size, UI)
        for anchor, tx, ty, left in (("ls", x + mw + 4, y - 12, 0), ("rs", x - mw - 4, y - 12, tw),
                                     ("ms", x, y + size + 4, tw / 2), ("ms", x, y - mh - 6, tw / 2),
                                     ("ls", x + 2, y - mh - 4, 0), ("rs", x - 2, y - mh - 4, tw),
                                     ("ls", x + 2, y + size + 9, 0), ("rs", x - 2, y + size + 9, tw)):
            box = (tx - left - 2, ty - size * 0.8, tx - left + tw + 2, ty + size * 0.25)
            if (box[0] >= bounds[0] and box[1] >= bounds[1] and box[2] <= bounds[2] and box[3] <= bounds[3]
                    and not any(box[0] < t[2] and t[0] < box[2] and box[1] < t[3] and t[1] < box[3] for t in boxes)):
                boxes.append(box)
                out[name] = tx, ty, anchor
                break
        else:
            raise SystemExit(f"map: no room for {name}")
    return out


def pin(game, p, x, y, height, colour):
    """Quest marker of the world map, the tip of its body at (x, y)."""
    im, _ = game.marker(height, colour)
    box = im.getchannel("A").point(lambda a: 255 * (a > 127)).getbbox()
    p.glyph(im, ((box[0] + box[2]) / 2, box[3] - 4), (x, y))


def stones_map(game, mod, arches):
    w, h = 1600, 1200
    x0, x1, north = -57, 62, 47.5
    k = w / (x1 - x0)
    terrain, proj = game.terrain(x0, x1, north - h / k, north, w)
    img = terrain.convert("RGBA")
    darken(img, Image.new("L", img.size, 64))
    darken(img, vignette(img.size, 190))
    darken(img, ramp(img.size, [(0, 215), (.13, 120), (.22, 0), (.9, 0), (1, 150)], horizontal=False))
    for r in range(REGIONS):
        region_area(img, [proj(s.x, s.y) for s in mod.quest(r)], COLOURS[r], 44)
    p = Painter(game, img)
    taken = [(w / 2 - 420, 0, w / 2 + 420, 156)]  # title
    for name, x, y in game.capitals():
        px, py = proj(x, y)
        em = game.emblem(name, 32)
        p.glyph(em, (em.width / 2, em.height / 2), (px, py))
        tw = width_of(game, name.upper(), 15, UI, 0.06)
        taken += [(px - 14, py - 16, px + 14, py + 16), (px - tw / 2 - 2, py + 18, px + tw / 2 + 2, py + 40)]
        p.text((px, py + 32), name, 15, GREY, UI, "ms", 0.06, (DARK + (230,), 3), upper=True)

    legend = (28, 912, 452, 1168)
    points = [(s.place, *proj(s.x, s.y)) for s in mod.stones]
    names = place_names(game, points, 21, [*taken, legend], (12, 112, w - 12, 1146))
    for s, (name, x, y) in zip(mod.stones, points):
        tx, ty, anchor = names[name]
        pin(game, p, x, y, 42, COLOURS[s.region])
        p.text((tx, ty), name, 21, COLOURS[s.region], UI, anchor, 0.02, (DARK + (255,), 4))

    p.text((w / 2, 74), f"{STONES} way stones, {REGIONS} regions", 56, WHITE, UI, "ms", 0.08, (DARK + (200,), 8), upper=True)
    p.glow_rule(w / 2, 98, 760, 30)
    p.text((w / 2, 140), "One quest per region. Each name is a place near the way stone", 25, GREY, LIGHT, "ms",
           0.02, (DARK + (220,), 5))

    panel(img, legend, 205)
    lx, ly = legend[:2]
    p.text(((lx + legend[2]) / 2, ly + 40), f"{REGIONS} quests", 26, WHITE, UI, "ms", 0.12, upper=True)
    p.glow_rule((lx + legend[2]) / 2, ly + 54, 220, 18, 0.8)
    for r in range(REGIONS):
        y = ly + 94 + r * 34
        im, _ = game.marker(27, COLOURS[r])
        p.glyph(im, (im.width / 2, im.height / 2), (lx + 28, y - 8))
        p.text((lx + 52, y), mod.area(r), 24, COLOURS[r], UI, "ls", 0.03)
        p.text((legend[2] - 20, y), str(len(mod.quest(r))), 24, COLOURS[r], UI, "rs", 0.03)
    notice(p, (w, h))
    return img.convert("RGB")


def unlock(game, mod, arches):
    """The idea of the mod in two maps of the same region: one way stone opened, then the others marked."""
    w, h, gap, top, foot = 1920, 1080, 24, 200, 150
    region, opened = 1, mod.near("The Apprentice Doomstone")
    pw, ph = (w - 3 * gap) // 2, h - top - foot
    stones = mod.quest(region)
    xs, ys = ([getattr(s, axis) / 4096 for s in stones] for axis in "xy")
    cells = max((max(xs) - min(xs)) * 1.42, (max(ys) - min(ys)) * 1.6 * pw / ph)
    cx, cy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
    terrain, proj = game.terrain(cx - cells / 2, cx + cells / 2, cy - cells * ph / pw / 2, cy + cells * ph / pw / 2, pw)
    terrain = terrain.crop((0, 0, pw, ph))
    img = Image.new("RGBA", (w, h), (14, 16, 20, 255))
    p = Painter(game, img)
    p.text((w / 2, 92), "One way stone unlocks its region", 64, WHITE, UI, "ms", 0.06, upper=True)
    p.glow_rule(w / 2, 120, 900, 32)
    p.text((w / 2, 164), mod.regions[region].title, 30, COLOURS[region], UI, "ms", 0.04)
    found = (150, 156, 164)
    for i, (title, line) in enumerate((("You open one", "Its chest counts as found, and the quest starts"),
                                       ("The others are marked", "One objective and one marker for each"))):
        side = terrain.convert("RGBA")
        darken(side, Image.new("L", side.size, 72))
        points = [(s.place, *proj(s.x, s.y)) for s in stones]
        if i:
            region_area(side, [q[1:] for q in points], COLOURS[region], 78)
        q = Painter(game, side)
        names = place_names(game, points, 30, [], (8, 8, pw - 8, ph - 8))
        for s, (name, x, y) in zip(stones, points):
            tx, ty, anchor = names[name]
            if s == opened:
                tick(side, x, y - 16, 26, found if i else WHITE)
                q.text((tx, ty), name, 30, found if i else WHITE, UI, anchor, 0.02, (DARK + (255,), 5))
            elif i:
                pin(game, q, x, y, 64, MARKER)
                q.text((tx, ty), name, 30, WHITE, UI, anchor, 0.02, (DARK + (255,), 5))
        x = gap + i * (pw + gap)
        img.paste(side, (x, top))
        ImageDraw.Draw(img).rectangle((x, top, x + pw - 1, top + ph - 1), outline=(200, 200, 196, 255), width=1)
        p.text((x + pw / 2, top + ph + 56), title, 44, WHITE, UI, "ms", 0.04)
        p.text((x + pw / 2, top + ph + 96), line, 29, GREY, LIGHT, "ms", 0.02)
    notice(p, (w, h))
    return img.convert("RGB")


def tick(img, x, y, size, colour, ss=4):
    """A check mark on a dark disc, for a way stone already opened."""
    n = 2 * size * ss
    disc, mark = Image.new("L", (n, n)), Image.new("L", (n, n))
    ImageDraw.Draw(disc).ellipse((0, 0, n - 1, n - 1), fill=225)
    ImageDraw.Draw(mark).ellipse((2 * ss, 2 * ss, n - 1 - 2 * ss, n - 1 - 2 * ss), outline=255, width=3 * ss)
    ImageDraw.Draw(mark).line([(n * 0.28, n * 0.52), (n * 0.44, n * 0.67), (n * 0.73, n * 0.34)], fill=255,
                              width=5 * ss, joint="curve")
    for mask, fill in ((disc, DARK), (mark, colour)):
        layer = Image.new("RGBA", (2 * size, 2 * size), fill + (255,))
        layer.putalpha(mask.resize(layer.size, Image.Resampling.BOX))
        img.alpha_composite(layer, (round(x - size), round(y - size)))


def main(game, mod, arches):
    for name, make in (("logo", logo), ("banner", banner), ("nexus-header", header), ("nexus-cover", cover),
                       ("way-stones-map", stones_map), ("region-unlock", unlock)):
        save(make(game, mod, arches), name)
