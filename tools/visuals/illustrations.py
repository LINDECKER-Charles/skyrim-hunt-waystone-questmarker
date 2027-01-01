# Way Stones Quest Markers
# Copyright (C) 2027 LINDECKER Charles
# SPDX-License-Identifier: GPL-3.0-or-later
"""Illustrations of docs/images/ (illustration-*.png): the mod as the game's interface would show it.

They are illustrations, never screenshots: `stamp`, their only way out, writes a visible notice on them, and no 3D
scene is simulated. Interface pieces are the vector shapes of the game's Scaleform movies, placed where the movie
places them (stage 1280x720, scaled); text fields keep the font, size, colour and letter spacing of the movie. What a
menu fills in at run time is laid out here from data.Scenario, by the rules of the Papyrus scripts. The pages of the
MCM are drawn plainly: no SkyUI file is used.
"""
import math

import numpy as np
from PIL import Image, ImageDraw

import swf
from data import REGIONS, STONES, Scenario
from render import DARK, GREY, LIGHT, UI, WHITE, Painter, darken, save, vignette

NOTICE = "Illustration rendered from the game files — not an in-game screenshot"
STAGE = (1280, 720)  # Scaleform stage of the interface movies
DIM = (150, 150, 148)


class Screen(Painter):
    """An image drawn in stage coordinates of the interface movies, scaled by `k` and shifted by `origin`."""

    def __init__(self, game, img, k, origin=(0, 0)):
        super().__init__(game, img)
        self.k, self.origin = k, origin

    def at(self, x, y):
        return self.origin[0] + x * self.k, self.origin[1] + y * self.k

    def piece(self, movie, cid, x, y, frame=0, sx=1.0, sy=1.0, cx=swf.CxForm(), target=None):
        """Character `cid` of `movie` with its origin at stage (x, y), as PlaceObject would put it."""
        im, (ox, oy) = swf.render_at(movie, cid, self.k, frame, swf.Matrix(sx, 0.0, 0.0, sy), cx)
        px, py = self.at(x, y)
        (target or self.img).alpha_composite(im, (round(px - ox), round(py - oy)))

    def field(self, x, y, width, s, size, colour, align="l", spacing=0.0, font=UI, shrink=False):
        """Text field of a movie at stage (x, y), `width` wide (2 px gutter, first baseline at gutter + ascent)."""
        f = self.game.fonts[font]
        if shrink:
            while size > 8 and self.measure(s, size, spacing, font) > width - 4:
                size -= 0.5
        baseline = y + 2 + f.ascent * size / f.em
        ax = {"l": x + 2, "m": x + width / 2, "r": x + width - 2}[align]
        self.text(self.at(ax, baseline), s, size * self.k, colour, font, align + "s", spacing / size)
        return size

    def measure(self, s, size, spacing=0.0, font=UI):
        """Ink width in stage px."""
        mask, _ = swf.text_mask(self.game.fonts[font], s, size * self.k, spacing / size)
        box = mask.getbbox()
        return (box[2] - box[0]) / self.k if box else 0

    def wrap(self, s, width, size, spacing=0.0, font=UI):
        lines, cur = [], ""
        for word in s.split():
            trial = f"{cur} {word}".strip()
            if cur and self.measure(trial, size, spacing, font) > width - 4:
                lines.append(cur)
                cur = word
            else:
                cur = trial
        return lines + [cur]


def backdrop(size, top=(26, 27, 29), bottom=(10, 11, 12)):
    """Neutral dark background: a vertical gradient and a vignette, no scene."""
    w, h = size
    t = np.linspace(0, 1, h)[:, None, None]
    rgb = np.array(top) * (1 - t) + np.array(bottom) * t
    img = Image.fromarray(np.broadcast_to(rgb, (h, w, 3)).round().astype(np.uint8), "RGB").convert("RGBA")
    darken(img, vignette(size, 120, 0.6))
    return img


def stamp(game, img, name, notice_size):
    """Write illustration-<name>.png with the notice in its bottom right corner."""
    w, h = img.size
    margin = round(notice_size * 0.9)
    Painter(game, img).text((w - margin, h - margin), NOTICE, notice_size, (205, 205, 200), LIGHT, "rs", 0.03,
                            (DARK + (235,), 4))
    save(img.convert("RGB"), f"illustration-{name}")


# ---------------------------------------------------------------- compass
def bearing(dx, dy):
    """Compass heading of a direction in game coordinates (x east, y north), degrees clockwise from north."""
    return math.degrees(math.atan2(dx, dy)) % 360


def compass(game, mod, sc):
    """Compass of hudmenu.swf (CompassFrame, then DirectionRect masked by CompassMask_mc) with the quest markers of
    the way stones still to find ("Compass Marker", frame Quest), seen from the last one found."""
    hud = game.hud_swf
    k = 3.0
    w, h = 1240, 230
    img = backdrop((w, h))
    screen = Screen(game, img, k, (w / 2, 18 - 22 * k + 90))

    strip = hud.get(511)  # DirectionRect's letters N E S W N
    letters = sorted((min(x for x, _ in p) + max(x for x, _ in p)) / 2 / swf.TWIPS
                     for fill, polys, _ in strip.paths if fill.color[3] for p in polys)
    north, ppd = letters[0], (letters[-1] - letters[0]) / 360
    win_x0, win_w = -145.0, 290.9  # CompassMask_mc at (-145, -1), shape 509 0..290.9 wide
    half_deg = (win_w / 2 - 9) / ppd  # marker fully inside the window
    bearings = sorted(bearing(s.x - sc.standing.x, s.y - sc.standing.y) for s in sc.marked)

    def rel(b, head):
        return (b - head + 180) % 360 - 180

    def seen(head):
        return [b for b in bearings if abs(rel(b, head)) <= half_deg]

    def readable(head):
        """Markers apart from each other and off the cardinal letters, letters whole (stage px)."""
        xs = sorted(rel(b, head) * ppd for b in seen(head))
        cardinals = [rel(a, head) * ppd for a in (0, 90, 180, 270)]
        return (all(b - a >= 20 for a, b in zip(xs, xs[1:]))
                and all(abs(x - c) >= 16 for x in xs for c in cardinals if abs(c) < win_w / 2)
                and not any(win_w / 2 - 10 < abs(c) < win_w / 2 + 10 for c in cardinals))

    # The heading that shows the most markers, as centred as possible.
    heading = max(filter(readable, range(360)),
                  key=lambda d: (len(seen(d)), -abs(sum(rel(b, d) for b in seen(d))), -d))

    screen.piece(hud, 494, 1, 22)  # CompassFrame
    win = Image.new("RGBA", (round(win_w * k), h))
    wx, _ = screen.at(win_x0, 0)
    sub = Screen(game, win, k, (-win_x0 * k, screen.origin[1]))
    sub.piece(hud, 511, -(north + heading * ppd), 22)  # DirectionRect scrolled to the heading
    for b in seen(heading):
        sub.piece(hud, hud.exports["Compass Marker"], rel(b, heading) * ppd, 22, frame="Quest")
    img.alpha_composite(win, (round(wx), 0))
    print(f"compass: heading {heading}, {len(seen(heading))} of {len(bearings)} markers in view")
    return img


# ---------------------------------------------------------------- journal
def journal(game, mod, sc):
    """Quests page of quest_journal.swf, laid out as its movie places the pieces; lists filled by hand."""
    j = game.journal_swf
    w, h = 1920, 1080
    img = backdrop((w, h))
    screen = Screen(game, img, w / STAGE[0])
    light, active, done = (221, 221, 221), (221, 221, 221), (135, 135, 135)

    screen.piece(j, 699, 157, 46)  # journal frame
    for i, (tx, key) in enumerate(((300, "$QUESTS"), (566, "$GENERAL STATS"), (830, "$SYSTEM"))):
        screen.field(tx + 2, 53 + 2, 152, game.tr(key), 24, WHITE, "m", 0.8)
        if i == 0:  # JournalTab "selected_up": its two arrows
            screen.piece(j, 668, tx + 160, 53 + 7, sx=-1.0)
            screen.piece(j, 668, tx - 5, 53 + 7)

    px, py = 193, 104  # QuestsFader
    screen.piece(j, 533, px + 254, py)  # Divider, frame Right
    screen.piece(j, 536, px + 358, py + 140)  # objectivesHeader
    screen.field(px + 358 + 181, py + 140 + 2, 122, game.tr("$OBJECTIVES"), 24, light, "m", 1.2)

    region = mod.regions[sc.tracked]
    screen.piece(j, 549, px + 598, py + 21, frame=7)  # questTitleEndpieces, frame of the side quests
    screen.field(px + 490, py + 25, 218, region.title.upper(), 24, light, "m", 1.2, shrink=True)
    lines = screen.wrap(region.started, 585, 20, 0.8)
    if len(lines) > 3:
        raise SystemExit("journal: the log entry runs into the objectives")
    for i, line in enumerate(lines):
        screen.field(px + 301, py + 62 + i * 24, 600, line, 20, light, "l", 0.8)

    # Title list (QuestTitleList, centred): the selected quest in Entry8, the other one below it.
    lx, ly = px, py + 22
    screen.field(lx + 2, ly + 201 + 2, 228, region.title.upper(), 27, WHITE, "r", 0.8, shrink=True)
    for i, t in enumerate(t for t in sc.running if t != sc.tracked):
        screen.field(lx + 2, ly + 239 + i * 25 + 3, 228, mod.regions[t].title.upper(), 16, WHITE, "r", 0.8, shrink=True)
        screen.piece(j, 498, lx + 233, ly + 239 + i * 25 + 5)
    screen.piece(j, 498, lx + 233, ly + 201 + 11)  # EquipIcon: both quests are active, StartQuest calls SetActive

    # Objectives (ObjectiveScrollingList at (300, 182)), in index order.
    ox, oy = px + 300, py + 182
    y = 0.0
    for stone in mod.quest(sc.tracked):
        found = stone.index in sc.found
        screen.piece(j, 510 if found else 516, ox, oy + y)  # bullet of frame "Completed" / "Active"
        rows = screen.wrap(stone.objective, 560, 24, 1.2)
        for i, line in enumerate(rows):
            screen.field(ox + 22, oy + y + 3 + i * 26, 560, line, 24, done if found else active, "l", 1.2)
        y += 40 + 26 * (len(rows) - 1)
    return img


# ---------------------------------------------------------------- MCM
class Menu(Painter):
    """A page of WayStonesQM_Config in a plain panel with the game's typefaces."""
    SIZE = (1600, 900)
    COLUMNS, WIDTH, TOP, ROW = (140, 830), 630, 236, 37

    def __init__(self, game, mod, sc, page):
        super().__init__(game, backdrop(self.SIZE, (30, 30, 32), (12, 12, 13)))
        self.mod, self.sc = mod, sc
        w, h = self.SIZE
        self.box = (80, 44, w - 80, h - 58)
        mask = Image.new("L", self.SIZE)
        ImageDraw.Draw(mask).rectangle(self.box, fill=190)
        darken(self.img, mask)
        self.draw = ImageDraw.Draw(self.img)
        self.draw.rectangle(self.box, outline=(200, 200, 196, 110), width=1)
        self.text((w / 2, 104), mod.name, 40, WHITE, UI, "ms", 0.06, upper=True)
        self.glow_rule(w / 2, 122, 600, 22, 0.9)
        for x, key, align in ((w / 2 - 26, "PageRegions", "rs"), (w / 2 + 26, "PageStones", "ls")):
            self.text((x, 162), mod.menu(key), 26, WHITE if key == page else (110, 110, 110), UI, align, 0.04)
        self.draw.line((w / 2, 142, w / 2, 166), fill=(200, 200, 196, 120), width=1)

    def rows(self, column, entries):
        """Draw the rows of a column: None (empty), a header (str) or (label, value, enabled, highlighted)."""
        x = self.COLUMNS[column]
        for i, entry in enumerate(entries):
            y = self.TOP + i * self.ROW
            if entry is None:
                continue
            if isinstance(entry, str):
                self.text((x, y - 5), entry, 26, WHITE, UI, "ls", 0.04)
                self.draw.line((x, y + 4, x + self.WIDTH, y + 4), fill=(200, 200, 196, 120), width=1)
                continue
            label, value, enabled, highlighted = entry
            colour = WHITE if enabled else DIM
            if highlighted:
                light = Image.new("L", self.SIZE)
                ImageDraw.Draw(light).rectangle((x - 12, y - 26, x + self.WIDTH + 12, y + 11), fill=60)
                darken(self.img, light, (255, 255, 255))
            self.text((x, y), label, 23, colour, LIGHT, "ls", 0.02)
            if isinstance(value, bool):
                self.checkbox(x + self.WIDTH, y - 8, value, colour)
            else:
                self.text((x + self.WIDTH, y), value, 23, colour, UI, "rs", 0.02)

    def checkbox(self, right, cy, checked, colour, size=19, ss=4):
        """Plain square box, ticked or not, drawn here."""
        s = size * ss
        mark = Image.new("L", (s + 2 * ss, s + 2 * ss))
        draw = ImageDraw.Draw(mark)
        draw.rectangle((ss, ss, ss + s - 1, ss + s - 1), outline=255, width=2 * ss)
        if checked:
            draw.line([(ss + s * 0.22, ss + s * 0.52), (ss + s * 0.43, ss + s * 0.74), (ss + s * 0.80, ss + s * 0.28)],
                      fill=255, width=3 * ss, joint="curve")
        mark = mark.resize((size + 2, size + 2), Image.Resampling.BOX)
        layer = Image.new("RGBA", mark.size, colour + (255,))
        layer.putalpha(mark)
        self.img.alpha_composite(layer, (round(right - size - 1), round(cy - size / 2 - 1)))

    def info(self, key):
        w = self.SIZE[0]
        self.draw.line((self.box[0] + 40, 756, self.box[2] - 40, 756), fill=(200, 200, 196, 120), width=1)
        lines = Screen(self.game, self.img, 1).wrap(self.mod.menu(key), w - 420, 21, 21 * 0.02, LIGHT)
        if len(lines) > 2:
            raise SystemExit(f"MCM: the help text {key} runs out of its panel")
        for i, line in enumerate(lines):
            self.text((w / 2, 790 + i * 29), line, 21, GREY, LIGHT, "ms", 0.02)


def mcm_regions(game, mod, sc):
    """ShowRegionsPage: a region finished, one unlocked by its first way stone, and one ticked by hand, highlighted."""
    m = Menu(game, mod, sc, "PageRegions")
    t = mod.menu
    m.rows(0, [
        t("HeaderQuests"), (t("QuestMode"), True, True, False), (t("AutoUnlock"), True, True, False),
        (t("UnlockAll"), "", True, False), (t("HideAll"), "", True, False), (t("Automatic"), "", True, False), None,
        t("HeaderStatus"), (t("Found"), f"{len(sc.found)} / {STONES}", False, False),
        (t("Recognised"), f"{STONES} / {STONES}", True, False), (t("Version"), mod.version, False, False)])
    m.rows(1, [t("HeaderRegions"), *(
        (sc.title(mod, r), t("Completed"), False, False) if r in sc.completed
        else (sc.title(mod, r), r in sc.shown, True, r == sc.ticked) for r in range(REGIONS))])
    m.info("RegionInfo")
    return m.img


def mcm_stones(game, mod, sc):
    """ShowStonesPage: three regions in the left column, two in the right one; locked regions keep their places hidden."""
    m = Menu(game, mod, sc, "PageStones")
    m.ROW = 33

    def rows(regions):
        out = []
        for r in regions:
            out += [None] * bool(out) + [sc.title(mod, r)]
            out += [(s.place, s.index in sc.found, r not in sc.completed, False) if r in sc.shown
                    else (mod.menu("UnknownPlace"), "", True, False) for s in mod.quest(r)]
        return out

    m.rows(0, rows(range(3)))
    m.rows(1, rows(range(3, REGIONS)))
    m.info("UnknownInfo")
    return m.img


def main(game, mod):
    sc = Scenario(mod)
    print(f"scenario: {len(sc.found)} way stones found, {[mod.area(r) for r in sc.running]} running, "
          f"markers near {[s.place for s in sc.marked]}")
    stamp(game, compass(game, mod, sc), "compass", 17)
    stamp(game, journal(game, mod, sc), "journal", 21)
    stamp(game, mcm_regions(game, mod, sc), "mcm", 19)
    stamp(game, mcm_stones(game, mod, sc), "mcm-way-stones", 19)
