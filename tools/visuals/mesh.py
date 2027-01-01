# Way Stones Quest Markers
# Copyright (C) 2027 LINDECKER Charles
# SPDX-License-Identifier: GPL-3.0-or-later
"""Software render of a way stone and its chest from the meshes and textures of the game (numpy, no engine emulated).

The parts of a scene are drawn from their NIF (nif.py), placed as the plugin places them: diffuse, normal and specular
mask, environment map and mask, glow map, vertex colours, alpha test. What is under the ground is cut off.

Pipeline: perspective projection, per-triangle rasterization into a G-buffer at SS times the output size, deferred
shading in linear colour under a set of directional lights (a key area light and a sky dome), each with its own shadow
map, which gives soft shadows and ambient occlusion; then a box-filter downsample. The lights are shared out between
the samples of a pixel, so that a pixel receives all of them and a sample only a few. The ground is transparent, except
for the shadow it receives. All of it is numpy in a fixed order: the same inputs give the same bytes.

Renders are cached by the hash of everything they depend on.
"""
import hashlib
import io
import json
import math
import os
from concurrent.futures import ProcessPoolExecutor
from dataclasses import dataclass, replace
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

import nif

SS = 3  # supersampling per axis
GAME_UNITS = 48.0  # game units per scene unit: a way stone is then about 10 units tall
UNIT = 72  # output px per scene unit at the centre of the scene
TARGET = np.array([0.0, 0.0, 5.0])  # centre of the scene, kept at the same place by every render
DISTANCE = 52.0  # from the eye to TARGET, in scene units
WORKERS = 4
CHUNK = 1 << 18  # samples shaded at once
MARGIN = 260  # px around the scene, for its shadow on the ground
FEATHER = 90  # px over which that shadow fades before the edge of the image
GROUPS = SS * SS  # sample s of a pixel is lit by the lights i with i % GROUPS == s

# Shader flags (BSLightingShaderProperty).
ENVIRONMENT, VERTEX_COLORS = 1 << 7, 1 << 5
GLOW, HAIR_TINT = 2, 6  # shader types
DIFFUSE, NORMAL, GLOW_MAP, CUBEMAP, ENV_MASK = 0, 1, 2, 4, 5  # texture slots


@dataclass(frozen=True)
class Camera:
    yaw: float = 212.0  # degrees around the vertical axis, 0 = looking along +y
    pitch: float = 13.0  # degrees above the horizon

    def basis(self):
        a, b = math.radians(self.yaw), math.radians(self.pitch)
        forward = np.array([math.sin(a) * math.cos(b), math.cos(a) * math.cos(b), -math.sin(b)])
        right = _unit(np.cross(forward, [0, 0, 1]))
        return forward, right, np.cross(right, forward)


@dataclass(frozen=True)
class Part:
    """A mesh of the scene, turned around the vertical axis then moved; lengths in game units."""
    mesh: Path
    scale: float = 1.0
    at: tuple = (0.0, 0.0, 0.0)
    turn: float = 0.0  # radians, clockwise seen from above as in the plugin

    def shapes(self):
        c, s = math.cos(self.turn), math.sin(self.turn)
        rotation = np.array([[c, s, 0], [-s, c, 0], [0, 0, 1]])
        return [replace(shape, vertices=(shape.vertices * self.scale @ rotation.T + np.array(self.at)) / GAME_UNITS,
                        normals=shape.normals @ rotation.T)
                for shape in nif.read(self.mesh).shapes]


@dataclass
class Render:
    image: Image.Image  # RGBA, straight alpha, cropped to the scene and its shadow
    ground: tuple  # px of the origin of the scene, on the ground
    top: float  # px of the highest point

    def scaled(self, k):
        size = (max(1, round(self.image.width * k)), max(1, round(self.image.height * k)))
        return Render(self.image.resize(size, Image.Resampling.LANCZOS), (self.ground[0] * k, self.ground[1] * k), self.top * k)


def _unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


def _linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def _srgb(c):
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055)


# ---------------------------------------------------------------- textures
def _sample(data, uv):
    """Bilinear, wrapped; uv (..., 2) with v going down the image as in the NIF."""
    h, w = data.shape[:2]
    x, y = uv[..., 0] * w - 0.5, uv[..., 1] * h - 0.5
    x0, y0 = np.floor(x), np.floor(y)
    fx, fy = (x - x0)[..., None].astype(np.float32), (y - y0)[..., None].astype(np.float32)
    x0, y0 = x0.astype(np.int64) % w, y0.astype(np.int64) % h
    x1, y1 = (x0 + 1) % w, (y0 + 1) % h
    top = data[y0, x0] * (1 - fx) + data[y0, x1] * fx
    return top * (1 - fy) + (data[y1, x0] * (1 - fx) + data[y1, x1] * fx) * fy


class Textures:
    """Textures by the path written in the NIF, from the folders given in order."""

    def __init__(self, folders):
        self.folders, self.cache = [Path(f) for f in folders], {}

    def find(self, name):
        rel = name.replace("\\", "/").lower()
        for folder in self.folders:
            if (folder / rel).is_file():
                return folder / rel
        raise SystemExit(f"texture not found: {rel}")

    def _get(self, kind, name, load):
        if (kind, name) not in self.cache:
            self.cache[kind, name] = load(self.find(name))
        return self.cache[kind, name]

    def colour(self, name):
        """RGBA, colour in linear light."""
        def load(path):
            a = np.asarray(Image.open(path).convert("RGBA"), dtype=np.float32) / 255
            return np.concatenate([_linear(a[..., :3]), a[..., 3:]], -1).astype(np.float32)
        return self._get("colour", name, load)

    def raw(self, name):
        return self._get("raw", name, lambda p: np.asarray(Image.open(p).convert("RGBA"), dtype=np.float32) / 255)

    def cubemap(self, name):
        """(6, n, n, 3) faces +x -x +y -y +z -z in linear light (DXT1 cube maps of the game)."""
        def load(path):
            dds = path.read_bytes()
            size, mips = int.from_bytes(dds[16:20], "little"), int.from_bytes(dds[28:32], "little")
            if dds[84:88] != b"DXT1" or len(dds) < 128 + 6 * size * size // 2:
                raise SystemExit(f"{path}: not a DXT1 cube map")
            stride = sum(max(1, (size >> m) // 4) ** 2 * 8 for m in range(mips))
            head = bytearray(dds[:128])
            head[112:116] = bytes(4)  # one flat image, without its mip maps
            head[28:32] = (1).to_bytes(4, "little")
            faces = [Image.open(io.BytesIO(bytes(head) + dds[128 + f * stride:128 + f * stride + size * size // 2]))
                     for f in range(6)]
            return _linear(np.stack([np.asarray(f.convert("RGB"), dtype=np.float32) / 255 for f in faces]))
        return self._get("cube", name, load)


def _reflect(cube, d):
    """Colour of a cube map in the directions d (n, 3), z up."""
    axis = np.abs(d).argmax(1)
    major = np.take_along_axis(d, axis[:, None], 1)[:, 0]
    face = axis * 2 + (major < 0)
    u = np.where(axis == 0, d[:, 1], d[:, 0]) / np.abs(major)
    v = np.where(axis == 2, d[:, 1], d[:, 2]) / np.abs(major)
    n = cube.shape[1]
    x = np.clip((u + 1) / 2 * n, 0, n - 1).astype(np.int64)
    y = np.clip((1 - v) / 2 * n, 0, n - 1).astype(np.int64)
    return cube[face, y, x]


# ---------------------------------------------------------------- lights
@dataclass(frozen=True)
class Light:
    direction: np.ndarray  # towards the light
    colour: np.ndarray
    highlight: bool  # seen as a specular highlight; the sky dome is not


def lights(cam):
    """Lights set around the camera: a key area light on the left, a dim fill, a rim from behind and a sky dome.

    Each source is a multiple of GROUPS lights, so that every sample of a pixel gets its share of each."""
    golden = math.pi * (3 - math.sqrt(5))
    out = []

    def area(yaw, elevation, colour, spread):
        a, e = math.radians(cam.yaw + yaw), math.radians(elevation)
        centre = np.array([math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), math.sin(e)])
        u = _unit(np.cross(centre, [0, 0, 1]))
        v = np.cross(u, centre)
        for i in range(GROUPS):
            r, t = spread * math.sqrt((i + 0.5) / GROUPS), i * golden
            direction = _unit(centre + r * (math.cos(t) * u + math.sin(t) * v))
            out.append(Light(direction, np.array(colour) / GROUPS, True))

    area(-132, 44, (2.45, 2.28, 1.98), 0.28)  # yaw from the viewing direction: 180 is the side of the camera
    area(118, 20, (0.24, 0.30, 0.42), 0.35)
    area(28, 38, (0.85, 1.00, 1.35), 0.30)
    count = 5 * GROUPS
    for i in range(count):  # the lowest quarter is the faint light bounced by the ground
        z = 1 - 1.5 * (i + 0.5) / count
        r, t = math.sqrt(1 - z * z), i * golden
        tone = np.array([0.86, 0.93, 1.06]) if z > 0 else np.array([0.62, 0.55, 0.44])
        out.append(Light(np.array([r * math.cos(t), r * math.sin(t), z]), tone * 1.3 / count, False))
    return out


class Shadows:
    """One depth map per light, splatted from points spread over the surface."""
    SIZE, BIAS = 224, 0.2

    def __init__(self, points, sources):
        self.centre = (points.min(0) + points.max(0)) / 2
        self.scale = self.SIZE / (2.04 * np.linalg.norm(points - self.centre, axis=1).max())
        self.frames, self.maps = [], []
        for light in sources:
            direction = light.direction
            a = _unit(np.cross(direction, [0.3, 0.1, 1.0]))
            b = np.cross(a, direction)
            self.frames.append((a, b, direction))
            x, y, depth = self._project(points, self.frames[-1])
            grid = np.full(self.SIZE * self.SIZE, -np.inf)
            np.maximum.at(grid, y.astype(np.int64) * self.SIZE + x.astype(np.int64), depth)
            self.maps.append(grid.reshape(self.SIZE, self.SIZE))

    def _project(self, points, frame):
        d = points - self.centre
        return d @ frame[0] * self.scale + self.SIZE / 2, d @ frame[1] * self.scale + self.SIZE / 2, d @ frame[2]

    def lit(self, i, points):
        """Share of the light i that reaches the points (2x2 percentage-closer filter)."""
        x, y, depth = self._project(points, self.frames[i])
        x, y = x - 0.5, y - 0.5
        x0, y0 = np.floor(x), np.floor(y)
        fx, fy = x - x0, y - y0
        x0, y0 = x0.astype(np.int64), y0.astype(np.int64)
        edge = self.SIZE + 1  # one empty row and column on each side: what falls outside the map is lit
        grid = np.pad(self.maps[i], 1, constant_values=-np.inf)
        open_ = [grid[np.clip(y0 + dy + 1, 0, edge), np.clip(x0 + dx + 1, 0, edge)] < depth + self.BIAS
                 for dy in (0, 1) for dx in (0, 1)]
        return (open_[0] * (1 - fx) + open_[1] * fx) * (1 - fy) + (open_[2] * (1 - fx) + open_[3] * fx) * fy


# ---------------------------------------------------------------- render
class Renderer:
    def __init__(self, textures):
        self.tex = textures

    def render(self, parts, cam=Camera()):
        shapes = [shape for part in parts for shape in part.shapes()]
        forward, right, up = cam.basis()
        eye = TARGET - forward * DISTANCE

        def project(v):
            d = v - eye
            z = d @ forward
            return np.stack([d @ right, -(d @ up)], 1) * (DISTANCE * UNIT / z)[:, None], z

        projected = [project(s.vertices) for s in shapes]
        low = np.floor(np.min([xy[s.vertices[:, 2] >= 0].min(0) for s, (xy, _) in zip(shapes, projected)], 0)) - MARGIN
        high = np.ceil(np.max([xy[s.vertices[:, 2] >= 0].max(0) for s, (xy, _) in zip(shapes, projected)], 0)) + MARGIN
        w, h = (high - low).astype(int)
        buffers = (np.full((h * SS, w * SS), np.inf), np.full((h * SS, w * SS, 2), -1, np.int32),
                   np.zeros((h * SS, w * SS, 2), np.float32))
        for i, (shape, (xy, z)) in enumerate(zip(shapes, projected)):
            self._rasterize(i, shape, (xy - low) * SS, z, buffers)
        _, ids, bary = buffers

        points = np.concatenate([self._surface_points(s) for s in shapes])
        sources = lights(cam)
        shadows = Shadows(points, sources)
        rgb = np.zeros((h * SS, w * SS, 3), np.float32)
        for i, shape in enumerate(shapes):
            ys, xs = np.nonzero(ids[..., 0] == i)
            for s in range(0, len(ys), CHUNK):
                at = ys[s:s + CHUNK], xs[s:s + CHUNK]
                b = bary[at]
                group = at[0] % SS * SS + at[1] % SS
                rgb[at] = self._shade(shape, ids[at][:, 1], np.column_stack([b, 1 - b.sum(1)]), group, eye, sources,
                                      shadows)

        def down(a):
            return a.reshape(h, SS, w, SS, -1).mean((1, 3))

        alpha = down((ids[..., 0] >= 0).astype(np.float32))
        colour = down(rgb) / np.maximum(alpha, 1e-6)
        colour = np.where(colour > 0.5, 1 - 0.5 * np.exp(-(colour - 0.5) / 0.5), colour)  # soft shoulder
        rgba = np.concatenate([_srgb(np.clip(colour, 0, 1)), alpha], -1)
        image = self._ground_shadow(low, (w, h), cam, eye, points, sources, shadows)
        image.alpha_composite(Image.fromarray(np.round(rgba * 255).astype(np.uint8), "RGBA"))
        ground, _ = project(np.zeros((1, 3)))
        return Render(image, tuple((ground[0] - low).tolist()), float(np.argmax(alpha.max((1, 2)) > 0.5)))

    def _ground_shadow(self, low, size, cam, eye, points, sources, shadows):
        """Black layer whose alpha is the share of light the scene takes from the ground, fading out with distance."""
        (w, h), (forward, right, up) = size, cam.basis()
        ys, xs = np.mgrid[0:h, 0:w]
        rays = (forward + (xs.ravel() + 0.5 + low[0])[:, None] * right / (DISTANCE * UNIT)
                - (ys.ravel() + 0.5 + low[1])[:, None] * up / (DISTANCE * UNIT))
        seen = np.nonzero(rays[:, 2] < -1e-6)[0]
        at = eye - rays[seen] * (eye[2] / rays[seen, 2:3])
        reach = np.abs(points[:, :2]).max()
        fade = np.clip((1.6 - np.linalg.norm(at[:, :2], axis=1) / reach) / 0.6, 0, 1)
        near = fade > 0
        seen, at, fade = seen[near], at[near], fade[near]
        full, lit = 0.0, np.zeros(len(seen))
        for i, light in enumerate(sources):
            if light.direction[2] > 0:
                power = light.direction[2] * light.colour.mean()
                full += power
                lit += power * shadows.lit(i, at + np.array([0, 0, 0.05]))
        alpha = np.zeros(h * w)
        alpha[seen] = (1 - lit / full) * fade * 0.92
        edge = np.minimum(np.minimum(xs, w - 1 - xs), np.minimum(ys, h - 1 - ys)) / FEATHER
        mask = Image.fromarray(np.round(alpha.reshape(h, w) * np.clip(edge, 0, 1) * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(3))
        layer = Image.new("RGBA", size, (4, 5, 8, 0))
        layer.putalpha(mask)
        return layer

    def _opacity(self, shape, uv):
        """Alpha of the diffuse texture where the shape is tested or blended, None for an opaque shape."""
        if shape.alpha is None or not (shape.alpha.blend or shape.alpha.test):
            return None
        return _sample(self.tex.raw(shape.shader.textures[DIFFUSE])[..., 3:], uv)[..., 0]

    def _rasterize(self, index, shape, xy, z, buffers):
        """Nearest fragment per sample: depth, (shape, triangle), perspective-correct barycentrics.

        Blended shapes (beards) are dithered over the samples of a pixel: the downsample turns it into transparency."""
        depth, ids, bary = buffers
        h, w = depth.shape
        dither = (np.array([[0, 7, 3], [6, 5, 2], [4, 1, 8]]) + 0.5) / 9
        masked = shape.alpha is not None and (shape.alpha.blend or shape.alpha.test)
        lows = np.maximum(np.floor(xy[shape.triangles].min(1)).astype(int), 0)
        highs = np.minimum(np.ceil(xy[shape.triangles].max(1)).astype(int), (w - 1, h - 1))
        for t, (i0, i1, i2) in enumerate(shape.triangles):
            (x0, y0), (x1, y1), (x2, y2) = xy[i0], xy[i1], xy[i2]
            area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
            (xmin, ymin), (xmax, ymax) = lows[t], highs[t]
            if abs(area) < 1e-9 or xmin > xmax or ymin > ymax:
                continue
            gx = np.arange(xmin, xmax + 1) + 0.5
            gy = (np.arange(ymin, ymax + 1) + 0.5)[:, None]
            w0 = ((x1 - gx) * (y2 - gy) - (x2 - gx) * (y1 - gy)) / area
            w1 = ((x2 - gx) * (y0 - gy) - (x0 - gx) * (y2 - gy)) / area
            ys, xs = np.nonzero((w0 >= 0) & (w1 >= 0) & (w0 + w1 <= 1))
            if not len(ys):
                continue
            b0, b1 = w0[ys, xs] / z[i0], w1[ys, xs] / z[i1]
            d = 1 / (b0 + b1 + (1 - w0[ys, xs] - w1[ys, xs]) / z[i2])
            b0, b1, ys, xs = b0 * d, b1 * d, ys + ymin, xs + xmin
            keep = (d < depth[ys, xs]) & (np.column_stack([b0, b1, 1 - b0 - b1]) @ shape.vertices[[i0, i1, i2], 2] >= 0)
            if masked:
                uv = np.column_stack([b0, b1, 1 - b0 - b1]) @ shape.uv[[i0, i1, i2]]
                limit = dither[ys % 3, xs % 3] if shape.alpha.blend else shape.alpha.threshold / 255
                keep &= self._opacity(shape, uv) > limit
            ys, xs = ys[keep], xs[keep]
            depth[ys, xs] = d[keep]
            ids[ys, xs] = index, t
            bary[ys, xs, 0], bary[ys, xs, 1] = b0[keep], b1[keep]

    def _surface_points(self, shape, density=500):
        """Points spread evenly over the triangles (about `density` per square unit), holes of the texture excluded."""
        p = shape.vertices[shape.triangles]
        area = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1) / 2
        count = np.ceil(area * density).astype(np.int64) + 1
        t = np.repeat(np.arange(len(p)), count)
        k = np.arange(len(t)) - np.repeat(np.cumsum(count) - count, count) + 0.5
        u, v = k * 0.7548776662466927 % 1, k * 0.5698402909980532 % 1  # low-discrepancy sequence
        flip = u + v > 1
        u, v = np.where(flip, 1 - u, u), np.where(flip, 1 - v, v)
        b = np.column_stack([1 - u - v, u, v])[..., None]
        points = (p[t] * b).sum(1)
        opacity = self._opacity(shape, (shape.uv[shape.triangles[t]] * b).sum(1))
        return points[(points[:, 2] >= 0) & (True if opacity is None else opacity > 0.5)]

    def _shade(self, shape, t, b, group, eye, sources, shadows):
        """Linear colour of samples on the triangles t at the barycentrics b (n, 3)."""
        sh, idx, b = shape.shader, shape.triangles[t], b[..., None]
        names = sh.textures

        def interp(attr):
            return (attr[idx] * b).sum(1)

        pos, uv = interp(shape.vertices), interp(shape.uv)
        view = _unit(eye - pos)
        n = _unit(interp(shape.normals))
        # Some meshes mix the orientations of their faces: whatever is seen is lit from the side it is seen from.
        n = np.where(((n * view).sum(1) < -0.15)[:, None], -n, n)

        spec_mask = np.ones((len(t), 1), np.float32)
        nrm = n
        if names[NORMAL]:
            texel = _sample(self.tex.raw(names[NORMAL]), uv)
            tn, spec_mask = texel[:, :3] * 2 - 1, texel[:, 3:4]
            tan, bit = self._tangents(shape, t, n)
            nrm = _unit(tan * tn[:, 0:1] + bit * tn[:, 1:2] + n * np.maximum(tn[:, 2:3], 0.05))

        albedo = _sample(self.tex.colour(names[DIFFUSE]), uv)[:, :3].astype(np.float64)
        if sh.flags2 & VERTEX_COLORS:
            albedo *= _linear(interp(shape.colors)[:, :3])
        if sh.shader_type == HAIR_TINT:
            albedo *= _linear(np.array(sh.extra)) * 1.3

        gloss = min(max(sh.glossiness, 8.0), 90.0)
        spec_col = np.array(sh.specular) * min(sh.specular_strength, 2.0) * 0.16 * (gloss + 8) / 8
        nv = np.clip((nrm * view).sum(1), 0, 1)
        fresnel = 0.35 + 0.65 * (1 - nv) ** 5
        diffuse, specular = np.zeros((len(t), 3)), np.zeros((len(t), 3))
        members = [np.nonzero(group == g)[0] for g in range(GROUPS)]
        for i, light in enumerate(sources):
            on = members[i % GROUPS]
            lit = (np.clip(nrm[on] @ light.direction, 0, 1) * np.clip(n[on] @ light.direction * 6 + 0.6, 0, 1)
                   * shadows.lit(i, pos[on] + n[on] * 0.1) * GROUPS)[:, None]
            diffuse[on] += lit * light.colour
            if light.highlight:
                half = np.clip((nrm[on] * _unit(view[on] + light.direction)).sum(1), 0, 1) ** gloss
                specular[on] += lit * half[:, None] * light.colour
        out = albedo * diffuse + specular * spec_mask * spec_col * fresnel[:, None]

        ambient = 0.2 + 0.4 * diffuse.mean(1, keepdims=True)
        refl = 2 * (nrm * view).sum(1, keepdims=True) * nrm - view
        if sh.flags1 & ENVIRONMENT:
            mask = _sample(self.tex.raw(names[ENV_MASK]), uv)[:, :1] if names[ENV_MASK] else spec_mask
            out += _reflect(self.tex.cubemap(names[CUBEMAP]), refl) * mask * sh.extra[0] * ambient * 1.1
        else:  # faint sheen of the sky on rubber, cloth and wood
            sky = np.clip(refl[:, 2:3] * 0.8 + 0.25, 0, 1) * np.array([0.8, 0.92, 1.1])
            out += sky * spec_mask * (0.04 + 0.5 * (1 - nv) ** 3)[:, None] * ambient
        if sh.shader_type == GLOW:
            out += _sample(self.tex.colour(names[GLOW_MAP]), uv)[:, :3] * np.array(sh.emissive) * sh.emissive_mult
        return out

    @staticmethod
    def _tangents(shape, t, n):
        """Tangent (dP/du) and bitangent (dP/dv) of the faces, made orthogonal to the normals n."""
        idx = shape.triangles[t]
        p, uv = shape.vertices[idx], shape.uv[idx]
        e1, e2 = p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]
        d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
        sign = np.where(d1[:, :1] * d2[:, 1:] - d2[:, :1] * d1[:, 1:] < 0, -1.0, 1.0)
        tan, bit = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) * sign, (e2 * d1[:, :1] - e1 * d2[:, :1]) * sign
        return tuple(_unit(v - n * (v * n).sum(1, keepdims=True)) for v in (_unit(tan), _unit(bit)))


# ---------------------------------------------------------------- cache and parallel renders
def texture_names(mesh):
    """Textures the render of a mesh reads, as written in the NIF."""
    return sorted({s.shader.textures[i] for s in nif.read(mesh).shapes
                   for i in (DIFFUSE, NORMAL, GLOW_MAP, CUBEMAP, ENV_MASK) if s.shader.textures[i]})


def _cached(parts, folders, cam, cache):
    textures = Textures(folders)
    digest = hashlib.sha256(repr((cam, [(p.scale, p.at, p.turn) for p in parts], np.__version__)).encode())
    names = sorted({name for p in parts for name in texture_names(p.mesh)})
    for path in (Path(__file__), Path(nif.__file__), *(p.mesh for p in parts), *(textures.find(n) for n in names)):
        digest.update(path.read_bytes())
    path = Path(cache) / f"{digest.hexdigest()[:16]}.png"
    if not path.is_file():
        r = Renderer(textures).render(parts, cam)
        partial = path.with_suffix(f".{os.getpid()}.tmp")
        r.image.save(partial, "PNG")
        path.with_suffix(".json").write_text(json.dumps([r.ground, r.top]))
        partial.replace(path)
    return path


def render_all(jobs, folders, cache):
    """{key: Render} of the jobs {key: ([Part], Camera)}, at most WORKERS at once."""
    Path(cache).mkdir(parents=True, exist_ok=True)
    with ProcessPoolExecutor(WORKERS) as pool:
        futures = {key: pool.submit(_cached, parts, folders, cam, cache) for key, (parts, cam) in jobs.items()}
        paths = {key: f.result() for key, f in futures.items()}
    return {key: Render(Image.open(p).convert("RGBA"), *json.loads(p.with_suffix(".json").read_text()))
            for key, p in paths.items()}
