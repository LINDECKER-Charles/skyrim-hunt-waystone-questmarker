# Way Stones Quest Markers
# Copyright (C) 2027 LINDECKER Charles
# SPDX-License-Identifier: GPL-3.0-or-later
"""Minimal reader of Skyrim SE meshes (NIF 20.2.0.7 / user 12 / BS 100): what a still render of a static needs.

Reads the scene graph (NiNode / BSFadeNode transforms and children) and, for each BSTriShape, its packed vertices
(positions, normals, UVs, vertex colours) and triangles, its BSLightingShaderProperty with its BSShaderTextureSet, and
its NiAlphaProperty. Shapes drawn by another shader (animated effects) are left out. Every other block is skipped by the
size the header gives it; every parsed block must end exactly on that size, so a layout misread fails loudly instead of
returning garbage.
"""
import struct
from dataclasses import dataclass, field

import numpy as np

VERSION, USER_VERSION, BS_VERSION = 0x14020007, 12, 100

# Vertex attributes of a BSTriShape (flags in the top 20 bits of its vertex descriptor).
VF_VERTEX, VF_UV, VF_NORMAL, VF_COLOR = 0x1, 0x2, 0x8, 0x20

# BSLightingShaderProperty "Skyrim Shader Type" → size of its trailing type-specific fields.
_LIGHTING_TAIL = {0: 0, 1: 4, 2: 0, 3: 0, 4: 0, 5: 12, 6: 12, 7: 8, 11: 20, 14: 16, 16: 4}


@dataclass
class Lighting:
    shader_type: int
    flags1: int
    flags2: int
    uv_offset: tuple
    uv_scale: tuple
    textures: list
    emissive: tuple
    emissive_mult: float
    alpha: float
    glossiness: float
    specular: tuple
    specular_strength: float
    extra: tuple  # type-specific fields (environment map: its scale)


@dataclass
class Alpha:
    flags: int
    threshold: int

    @property
    def blend(self):
        return bool(self.flags & 1)

    @property
    def test(self):
        return bool(self.flags & 0x200)


@dataclass
class Shape:
    name: str
    vertices: np.ndarray  # (n, 3) in the mesh's root space (node transforms applied)
    normals: np.ndarray | None
    uv: np.ndarray | None  # (n, 2)
    colors: np.ndarray | None  # (n, 4)
    triangles: np.ndarray  # (m, 3) int
    shader: Lighting
    alpha: Alpha | None


@dataclass
class Nif:
    shapes: list = field(default_factory=list)


class _Reader:
    def __init__(self, data, pos=0):
        self.d, self.p = data, pos

    def take(self, fmt):
        v = struct.unpack_from("<" + fmt, self.d, self.p)
        self.p += struct.calcsize("<" + fmt)
        return v if len(v) > 1 else v[0]

    def array(self, dtype, count):
        a = np.frombuffer(self.d, dtype=dtype, count=count, offset=self.p)
        self.p += a.nbytes
        return a.copy()

    def sized_string(self):
        n = self.take("I")
        s = self.d[self.p:self.p + n].decode("latin-1")
        self.p += n
        return s

    def short_string(self):
        n = self.take("B")
        s = self.d[self.p:self.p + n]
        self.p += n
        return s


def read(path):
    data = open(path, "rb").read()
    head = data.index(b"\n")
    if not data[:head].startswith(b"Gamebryo File Format, Version 20.2.0.7"):
        raise ValueError(f"{path}: not a NIF 20.2.0.7 file")
    r = _Reader(data, head + 1)
    version, endian, user, nblocks, bsver = r.take("IBIII")
    if (version, endian, user, bsver) != (VERSION, 1, USER_VERSION, BS_VERSION):
        raise ValueError(f"{path}: NIF {version:#x} user {user} BS {bsver}: only Skyrim SE (BS 100) is read")
    for _ in range(3):  # export info: author, process script, export script
        r.short_string()
    types = [r.sized_string() for _ in range(r.take("H"))]
    kinds = [types[i & 0x7FFF] for i in r.array("<u2", nblocks)]
    sizes = r.array("<u4", nblocks)
    nstrings, _ = r.take("II")
    strings = [r.sized_string() for _ in range(nstrings)]
    if r.take("I"):
        raise ValueError(f"{path}: NIF groups are not supported")
    offsets = [r.p + int(o) for o in np.concatenate(([0], np.cumsum(sizes, dtype=np.int64)))]
    if offsets[-1] + 8 > len(data):  # footer: roots
        raise ValueError(f"{path}: truncated")
    return _Parser(path, data, kinds, offsets, strings).parse()


class _Parser:
    def __init__(self, path, data, kinds, offsets, strings):
        self.path, self.data, self.kinds, self.offsets, self.strings = path, data, kinds, offsets, strings
        self.cache = {}

    def string(self, r):
        i = r.take("i")
        return self.strings[i] if i >= 0 else ""

    def block(self, i):
        if i not in self.cache:
            r = _Reader(self.data, self.offsets[i])
            parse = getattr(self, "_" + self.kinds[i], None)
            if parse is None:
                raise ValueError(f"{self.path}: block {i} ({self.kinds[i]}) is not read")
            self.cache[i] = parse(r)
            if r.p != self.offsets[i + 1]:
                raise ValueError(f"{self.path}: block {i} {self.kinds[i]} read {r.p - self.offsets[i]} bytes, "
                                 f"header says {self.offsets[i + 1] - self.offsets[i]}")
        return self.cache[i]

    def parse(self):
        r = _Reader(self.data, self.offsets[-1])
        roots = [r.take("i") for _ in range(r.take("I"))]
        nif = Nif()
        for root in roots:
            self._walk(root, np.eye(4), nif)
        return nif

    def _walk(self, i, parent, nif):
        if i < 0:
            return
        kind = self.kinds[i]
        if kind in ("NiNode", "BSFadeNode"):
            node = self.block(i)
            world = parent @ node["transform"]
            for child in node["children"]:
                self._walk(child, world, nif)
        elif kind == "BSTriShape":
            shape = self.block(i)
            if self.kinds[shape["shader"]] == "BSLightingShaderProperty":
                nif.shapes.append(self._shape(shape, parent))

    # ------------------------------------------------------------------ blocks
    def _net(self, r):
        name = self.string(r)
        r.array("<i4", r.take("I"))  # extra data
        r.take("i")  # controller
        return name

    def _av(self, r):
        name = self._net(r)
        r.take("I")  # flags
        t = np.array(r.take("3f"))
        rot = np.array(r.take("9f")).reshape(3, 3)
        scale = r.take("f")
        r.take("i")  # collision object
        m = np.eye(4)
        m[:3, :3] = rot * scale
        m[:3, 3] = t
        return name, m

    def _NiNode(self, r):
        name, m = self._av(r)
        children = r.array("<i4", r.take("I")).tolist()
        r.array("<i4", r.take("I"))  # effects
        return {"name": name, "transform": m, "children": children}

    _BSFadeNode = _NiNode

    def _BSTriShape(self, r):
        name, m = self._av(r)
        r.take("4f")  # bounding sphere
        skin, shader, alpha = r.take("iii")
        if skin >= 0:
            raise ValueError(f"{self.path}: skinned shapes are not supported")
        desc = r.take("Q")
        ntri, n = r.take("HH")
        size = r.take("I")
        stride = (desc & 15) * 4
        flags = desc >> 44
        if size != n * stride + ntri * 6 or not flags & VF_VERTEX:
            raise ValueError(f"{self.path}: {name}: {size} bytes of data for {n} vertices, {ntri} triangles")
        packed = r.array("u1", n * stride).reshape(n, stride)
        tris = r.array("<u2", 3 * ntri).reshape(ntri, 3).astype(np.int64)
        r.array("u1", r.take("I"))  # particle data

        def field(nibble, dtype, count):
            start = ((desc >> (4 * nibble)) & 15) * 4
            width = np.dtype(dtype).itemsize * count
            return packed[:, start:start + width].copy().view(dtype)

        return {"name": name, "transform": m, "shader": shader, "alpha": alpha, "triangles": tris,
                "vertices": packed[:, :12].copy().view("<f4").astype(np.float64),
                "uv": field(2, "<f2", 2).astype(np.float64) if flags & VF_UV else None,
                "normals": field(4, "u1", 3) / 255.0 * 2 - 1 if flags & VF_NORMAL else None,
                "colors": field(6, "u1", 4).astype(np.float64) / 255 if flags & VF_COLOR else None}

    def _BSLightingShaderProperty(self, r):
        shader_type = r.take("I")
        self._net(r)
        f1, f2 = r.take("II")
        uv_offset, uv_scale = r.take("2f"), r.take("2f")
        texset = r.take("i")
        emissive, emissive_mult = r.take("3f"), r.take("f")
        r.take("I")  # texture clamp mode
        alpha, _refraction, gloss = r.take("3f")
        specular, spec_strength = r.take("3f"), r.take("f")
        r.take("2f")  # lighting effects 1, 2
        tail = _LIGHTING_TAIL.get(shader_type)
        if tail is None:
            raise ValueError(f"{self.path}: shader type {shader_type} is not read")
        extra = r.take(f"{tail // 4}f") if tail else ()
        textures = self.block(texset) if texset >= 0 else []
        return Lighting(shader_type, f1, f2, uv_offset, uv_scale, textures, emissive, emissive_mult, alpha, gloss,
                        specular, spec_strength, extra if isinstance(extra, tuple) else (extra,))

    def _BSShaderTextureSet(self, r):
        return [r.sized_string() for _ in range(r.take("i"))]

    def _NiAlphaProperty(self, r):
        self._net(r)
        return Alpha(r.take("H"), r.take("B"))

    def _shape(self, s, parent):
        world = parent @ s["transform"]
        rot = world[:3, :3]
        lin = rot / np.cbrt(np.linalg.det(rot))  # rotation only, for directions

        normals = s["normals"]
        if normals is not None:
            normals = normals @ lin.T
            normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-12)
        return Shape(s["name"], s["vertices"] @ rot.T + world[:3, 3], normals, s["uv"], s["colors"], s["triangles"],
                     self.block(s["shader"]),
                     self.block(s["alpha"]) if s["alpha"] >= 0 else None)
