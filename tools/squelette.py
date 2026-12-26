#!/usr/bin/env python3
"""Sculpte le squelette des donjons (assets/corps/squelette.glb et .png).

Chaque os est décrit par des volumes fondus entre eux, puis transformé en maillage : un maillage par articulation,
dans le repère de cette articulation (voir BuildSkeleton dans Humanoid.Breeds.cs). Les creux sont assombris par les sommets.

Usage : tools/squelette.py DOSSIER_DES_PHOTOS
Prérequis : pip install numpy pillow
"""
import json
import os
import struct
import sys

import numpy as np
from PIL import Image

PHOTOS = sys.argv[1] if len(sys.argv) > 1 else ""
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "corps")
rng = np.random.default_rng(5)


# ----- Volumes : distance signée, négative à l'intérieur. -----
def cap(p, a, b, ra, rb=None):
    a, b = np.array(a, np.float32), np.array(b, np.float32)
    ab = b - a
    t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1)
    return np.linalg.norm(p - a - t[..., None] * ab, axis=-1) - (ra + ((ra if rb is None else rb) - ra) * t)


def ell(p, c, r):
    r = np.array(r, np.float32)
    q = (p - np.array(c, np.float32)) / r
    n = np.linalg.norm(q, axis=-1)
    return n * (n - 1) / np.maximum(np.linalg.norm(q / r, axis=-1), 1e-6)


def fuse(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


def carve(a, b, k):
    return -fuse(-a, b, k)


def join(k, *shapes):
    d = shapes[0]
    for s in shapes[1:]:
        d = fuse(d, s, k)
    return d


def path(p, pts, ra, rb, k=0.006):
    n = len(pts) - 1
    return join(k, *[cap(p, pts[i], pts[i + 1], ra + (rb - ra) * i / n, ra + (rb - ra) * (i + 1) / n) for i in range(n)])


def mirror(p):
    q = p.copy()
    q[..., 0] = np.abs(q[..., 0])
    return q


def skull(p):
    m = mirror(p)
    d = join(0.03, ell(m, (0, 0.165, 0.022), (0.072, 0.074, 0.092)), ell(m, (0, 0.15, -0.035), (0.058, 0.062, 0.05)))
    d = fuse(d, ell(m, (0, 0.098, -0.052), (0.040, 0.036, 0.036)), 0.022)                      # mâchoire du haut
    d = fuse(d, path(m, [(0.012, 0.146, -0.084), (0.034, 0.150, -0.080), (0.056, 0.140, -0.058)], 0.011, 0.009), 0.012)    # arcades
    d = fuse(d, path(m, [(0.034, 0.104, -0.070), (0.057, 0.107, -0.050), (0.068, 0.114, -0.012), (0.066, 0.118, 0.012)], 0.012, 0.006), 0.010)   # pommettes
    d = carve(d, ell(m, (0.072, 0.142, -0.040), (0.014, 0.030, 0.026)), 0.016)                # tempes
    d = carve(d, ell(m, (0.030, 0.127, -0.084), (0.0185, 0.0165, 0.034)), 0.006)               # orbites
    d = carve(d, join(0.006, ell(m, (0.006, 0.096, -0.092), (0.0075, 0.013, 0.024)), ell(m, (0, 0.108, -0.092), (0.006, 0.010, 0.022))), 0.004)
    d = carve(d, ell(m, (0, 0.062, 0.0), (0.036, 0.030, 0.058)), 0.012)                       # dessous du crâne
    jaw = path(m, [(0, 0.022, -0.078), (0.020, 0.024, -0.073), (0.040, 0.036, -0.042), (0.050, 0.052, -0.006), (0.056, 0.098, 0.006)], 0.0125, 0.0085)
    jaw = fuse(jaw, path(m, [(0, 0.036, -0.078), (0.018, 0.037, -0.073), (0.034, 0.046, -0.046)], 0.008, 0.007), 0.008)
    d = np.minimum(d, jaw)
    for row, (y, z) in enumerate(((0.067, -0.084), (0.050, -0.081))):                          # dents
        for i in range(6):
            a = (i + 0.5) * 0.215
            x = np.sin(a) * 0.036
            back = z + (1 - np.cos(a)) * 0.046
            d = np.minimum(d, ell(m, (x, y, back), (0.0042, 0.0095, 0.0045)))
    neck = join(0.006, *[ell(p, (0, 0.055 - i * 0.026, 0.022 + i * 0.002), (0.021, 0.011, 0.019)) for i in range(5)])
    neck = fuse(neck, join(0.004, *[cap(p, (0, 0.050 - i * 0.026, 0.035), (0, 0.040 - i * 0.026, 0.056), 0.006, 0.004) for i in range(5)]), 0.005)
    return np.minimum(d, neck)


def chest(p):
    m = mirror(p)
    spine = lambda y: 0.030 + 0.030 * np.sin((y + 0.02) / 0.6 * np.pi)
    d = join(0.006, *[ell(p, (0, y, spine(y)), (0.024 - 0.006 * y, 0.0125, 0.021)) for y in np.arange(0.0, 0.6, 0.034)])
    for y in np.arange(0.02, 0.6, 0.034):
        d = fuse(d, cap(p, (0, y, spine(y) + 0.016), (0, y - 0.016, spine(y) + 0.045), 0.007, 0.004), 0.006)
        d = fuse(d, cap(m, (0.012, y, spine(y) + 0.008), (0.036, y + 0.004, spine(y) + 0.020), 0.006, 0.004), 0.005)
    for i in range(10):                                                                        # côtes
        y = 0.545 - i * 0.034
        wide = 0.062 + 0.075 * np.sin(min(1, (i + 1) / 6.5) * np.pi / 2)
        deep = 0.050 + 0.045 * np.sin(min(1, (i + 1) / 6) * np.pi / 2)
        drop, end = 0.045 + 0.011 * i, 2.75 if i < 7 else 2.75 - (i - 6) * 0.42
        pts = []
        for a in np.linspace(0.18, end, 9):
            pts.append((np.sin(a) * wide, y - drop * (a / 2.75) ** 1.3, spine(y) - 0.045 + np.cos(a) * deep + 0.030 * (1 - a / 2.75)))
        d = fuse(d, path(m, pts, 0.0098, 0.0088), 0.004)
    d = fuse(d, path(p, [(0, 0.505, -0.072), (0, 0.42, -0.094), (0, 0.345, -0.099), (0, 0.31, -0.095)], 0.0165, 0.010, 0.012), 0.010)     # sternum
    d = fuse(d, path(m, [(0.012, 0.512, -0.074), (0.07, 0.535, -0.076), (0.125, 0.535, -0.040), (0.178, 0.527, -0.004)], 0.0095, 0.0105), 0.006)
    blade = np.maximum(ell(m, (0.105, 0.44, 0.078), (0.052, 0.085, 0.020)), 0.42 - (m[..., 1] + (0.16 - m[..., 0]) * 0.55) - 0.05)          # omoplates
    d = np.minimum(d, join(0.01, blade, cap(m, (0.07, 0.485, 0.092), (0.178, 0.520, 0.020), 0.009, 0.012)))
    # Bassin : deux ailes creusées, l'anneau et le sacrum.
    wing = carve(ell(m, (0.075, 0.035, 0.010), (0.068, 0.070, 0.062)), ell(m, (0.058, 0.066, -0.020), (0.060, 0.076, 0.060)), 0.010)
    ring = path(m, [(0, -0.050, -0.052), (0.045, -0.035, -0.046), (0.085, -0.012, -0.010), (0.062, -0.060, 0.010), (0.030, -0.070, -0.028), (0, -0.050, -0.052)], 0.0105, 0.0105)
    return fuse(d, join(0.012, wing, ring, ell(m, (0, -0.005, 0.048), (0.040, 0.058, 0.020))), 0.010)


def bone(p, a, b, r, ends):
    a, b = np.array(a), np.array(b)
    side = np.array([1, 0, 0]) * ends * 0.6
    d = cap(p, a, b, r)
    for c in (a, b):
        d = fuse(d, np.minimum(ell(p, c + side, (ends, ends * 1.05, ends)), ell(p, c - side, (ends, ends * 1.05, ends))), 0.024)
    return d


def upper_arm(p):
    return join(0.02, bone(p, (0, -0.015, 0), (0, -0.272, 0), 0.0115, 0.0165), ell(p, (0, -0.004, 0), (0.025, 0.024, 0.024)))


def fore_arm(p):
    d = np.minimum(path(p, [(0.013, -0.014, 0), (0.021, -0.12, 0), (0.012, -0.232, 0)], 0.0095, 0.0115, 0.01), path(p, [(-0.012, 0.010, 0.012), (-0.017, -0.12, 0.006), (-0.012, -0.232, 0)], 0.0115, 0.008, 0.01))
    d = np.minimum(d, join(0.006, *[ell(p, (x, -0.251, 0), (0.0105, 0.012, 0.012)) for x in (-0.016, 0, 0.016)]))
    for i, x in enumerate((-0.026, -0.009, 0.009, 0.026)):                                     # doigts refermés sur la poignée
        q = [(x * 0.7, -0.262, 0), (x, -0.315, -0.006), (x, -0.332, -0.040), (x, -0.306, -0.052), (x, -0.290, -0.036)]
        d = np.minimum(d, join(0.002, *[bone_small(p, q[j], q[j + 1]) for j in range(4)]))
    return np.minimum(d, path(p, [(0.024, -0.262, -0.006), (0.036, -0.285, -0.030), (0.020, -0.300, -0.052)], 0.008, 0.006, 0.003))


def bone_small(p, a, b):
    return join(0.006, cap(p, a, b, 0.0055), ell(p, a, (0.0078,) * 3), ell(p, b, (0.0078,) * 3))


def thigh(p):
    return join(0.02, bone(p, (0, -0.035, 0), (0, -0.395, 0), 0.0145, 0.0225), cap(p, (0.018, -0.03, 0), (-0.022, -0.002, 0), 0.015, 0.023))


def shin(p):
    d = np.minimum(join(0.022, cap(p, (0.004, -0.030, 0), (0.004, -0.375, 0.004), 0.0145, 0.0125), ell(p, (0.004, -0.022, 0), (0.036, 0.020, 0.028)), ell(p, (0.006, -0.376, 0.004), (0.021, 0.017, 0.020))),
                   path(p, [(-0.032, -0.045, 0.012), (-0.030, -0.2, 0.012), (-0.024, -0.385, 0.008)], 0.008, 0.009, 0.01))
    d = np.minimum(d, ell(p, (0.002, -0.004, -0.034), (0.020, 0.023, 0.011)))                  # rotule
    foot = join(0.014, ell(p, (0, -0.412, 0.034), (0.019, 0.022, 0.034)), ell(p, (0, -0.402, -0.004), (0.026, 0.018, 0.034)))
    for i in range(5):
        x = (i - 2) * 0.0155
        far = -0.118 + abs(i - 1.4) * 0.007
        foot = fuse(foot, path(p, [(x * 0.65, -0.408, -0.022), (x, -0.418, far * 0.72), (x * 1.12, -0.427, far - 0.022)], 0.0085, 0.0062, 0.004), 0.004)
    return np.minimum(d, foot)


# ----- Volumes vers maillage (surface nets). -----
def mesh(shape, low, high, step):
    axes = [np.arange(a, b, step, np.float32) for a, b in zip(low, high)]
    grid = np.stack(np.meshgrid(*axes, indexing="ij"), -1)
    d = shape(grid).astype(np.float32)
    inside = d < 0
    corners = [(i, j, k) for i in (0, 1) for j in (0, 1) for k in (0, 1)]
    cut = lambda a, c: a[c[0]:a.shape[0] - 1 + c[0], c[1]:a.shape[1] - 1 + c[1], c[2]:a.shape[2] - 1 + c[2]]
    count = sum(cut(inside, c).astype(int) for c in corners)
    cells = (count > 0) & (count < 8)
    total, hits = np.zeros((*cells.shape, 3), np.float32), np.zeros(cells.shape, np.float32)
    for c in corners:
        for axis in range(3):
            if c[axis]:
                continue
            e = tuple(1 if i == axis else c[i] for i in range(3))
            a, b = cut(d, c), cut(d, e)
            cross = (a < 0) != (b < 0)
            t = np.where(cross, a / np.where(cross, a - b, 1), 0)
            at = np.broadcast_to(np.array(c, np.float32), (*cells.shape, 3)).copy()
            at[..., axis] = t
            total += at * cross[..., None]
            hits += cross
    ids = np.full(cells.shape, -1)
    ids[cells] = np.arange(cells.sum())
    v = (np.argwhere(cells) + total[cells] / hits[cells][:, None]) * step + np.array(low)
    tris = []
    for axis in range(3):
        o1, o2 = [i for i in range(3) if i != axis]
        s = [slice(1, -1)] * 3
        s[axis] = slice(0, -1)
        t = [slice(1, -1)] * 3
        t[axis] = slice(1, None)
        a, b = inside[tuple(s)], inside[tuple(t)]
        at = np.argwhere(a != b) + np.array([0 if i == axis else 1 for i in range(3)])
        quad = []
        for x, y in ((1, 1), (0, 1), (0, 0), (1, 0)):
            q = at.copy()
            q[:, o1] -= x
            q[:, o2] -= y
            quad.append(ids[tuple(q.T)])
        flip = a[a != b] ^ (axis == 1)
        q = np.where(flip[:, None], np.stack(quad, 1), np.stack(quad[::-1], 1))
        tris += [q[:, [0, 1, 2]], q[:, [0, 2, 3]]]
    f = np.concatenate(tris)
    e = step * 0.4
    n = np.stack([shape(v + np.eye(3)[i] * e) - shape(v - np.eye(3)[i] * e) for i in range(3)], -1)
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    # L'ordre des sommets doit donner une face tournée vers le dehors.
    out = np.einsum("ij,ij->i", np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]]), n[f].sum(1))
    f[out < 0] = f[out < 0][:, ::-1]
    # Creux : le vide manque autour du point.
    open_ = sum(np.clip(shape(v + n * h) / h, 0, 1) * w for h, w in ((0.008, 0.3), (0.02, 0.35), (0.045, 0.35)))
    shade = 0.32 + 0.68 * np.clip(open_, 0, 1) ** 1.5
    tint = np.stack([shade, shade ** 1.06, shade ** 1.16], 1)
    axis = np.abs(n).argmax(1)
    u = np.where(axis == 0, v[:, 2], v[:, 0])
    w = np.where(axis == 1, v[:, 2], v[:, 1])
    uv = np.stack([(u * 0.9 + 0.5) * 0.5, np.mod(0.62 - w * 0.9, 1) * 0.98 + 0.01], 1)
    return v, n, uv, tint, f


def rag():
    """Reste de pagne : une bande de tissu autour du bassin, dont le bas est déchiqueté par la découpe de l'image."""
    turn, rows = 28, 6
    v, uv, f = [], [], []
    for j in range(rows + 1):
        t = j / rows
        for i in range(turn + 1):
            a = i / turn * 2 * np.pi
            fold = 1 + 0.09 * t * np.sin(a * 7) + 0.05 * t * np.sin(a * 3 + 1)
            v.append((np.sin(a) * (0.150 + 0.050 * t) * fold, 0.075 - 0.42 * t, 0.004 + np.cos(a) * (0.098 + 0.060 * t) * fold))
            uv.append((0.5 + 0.004 + i / turn * 0.492, 0.004 + t * 0.99))
    for j in range(rows):
        for i in range(turn):
            a = j * (turn + 1) + i
            f += [(a, a + turn + 1, a + 1), (a + 1, a + turn + 1, a + turn + 2)]
    v, f = np.array(v), np.array(f)
    n = np.zeros_like(v)
    c = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    for k in range(3):
        np.add.at(n, f[:, k], c)
    n /= np.linalg.norm(n, axis=1, keepdims=True)
    if (n * v * [1, 0, 1]).sum() < 0:
        n, f = -n, f[:, ::-1]
    return v, n, np.array(uv), np.ones((len(v), 3)), f


def write(parts, body="squelette"):
    views, accessors, meshes, nodes, data = [], [], [], [], b""
    for name, (v, n, uv, tint, f) in parts.items():
        ref = []
        for array, kind, component in ((v.astype("<f4"), "VEC3", 5126), (n.astype("<f4"), "VEC3", 5126), (uv.astype("<f4"), "VEC2", 5126), (tint.astype("<f4"), "VEC3", 5126), (f.astype("<u4").reshape(-1), "SCALAR", 5125)):
            views.append({"buffer": 0, "byteOffset": len(data), "byteLength": array.nbytes})
            acc = {"bufferView": len(views) - 1, "componentType": component, "type": kind, "count": len(array)}
            if not ref:
                acc |= {"min": array.min(0).tolist(), "max": array.max(0).tolist()}
            accessors.append(acc)
            ref.append(len(accessors) - 1)
            data += array.tobytes()
        meshes.append({"name": name, "primitives": [{"attributes": dict(zip(("POSITION", "NORMAL", "TEXCOORD_0", "COLOR_0"), ref)), "indices": ref[4]}]})
        nodes.append({"name": name, "mesh": len(meshes) - 1})
        print(body, name, len(v), "sommets,", len(f), "triangles")
    js = json.dumps({"asset": {"version": "2.0", "generator": f"tools/{body}.py"}, "scene": 0, "scenes": [{"nodes": list(range(len(nodes)))}],
                     "nodes": nodes, "meshes": meshes, "accessors": accessors, "bufferViews": views, "buffers": [{"byteLength": len(data)}]}).encode()
    js += b" " * (-len(js) % 4)
    with open(os.path.join(OUT, body + ".glb"), "wb") as out:
        out.write(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(data)) + struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(data), 0x004E4942) + data)


def paint(size=1024):
    """Moitié gauche : os vieilli. Moitié droite : tissu en lambeaux."""
    gray = lambda name, w: np.asarray(Image.open(os.path.join(PHOTOS, name)).convert("L").resize((w, size), Image.LANCZOS), np.float32) / 255
    half = size // 2
    a, b = gray("sandstone_cracks_2k_jpg/sandstone_cracks_diff_2k.jpg", half), gray("rock_05_2k_jpg/rock_05_diff_2k.jpg", half)
    a, b = a / a.mean(), b / b.mean()
    tone = np.clip(1 + (a - 1) * 0.55 + (b - 1) * 0.35, 0.3, 1.4)
    soil = np.clip((1 - tone) * 2.2, 0, 1)[..., None]
    bone_ = np.array([0.92, 0.87, 0.76]) * tone[..., None] * (1 - soil) + np.array([0.42, 0.34, 0.25]) * soil
    c = gray("Fabric026_2K-JPG/Fabric026_2K_Color.jpg", half)
    stain = b * 0.5 + 0.5
    cloth = np.array([0.23, 0.18, 0.15]) * (c / c.mean() * stain)[..., None]
    x = np.arange(half) / half
    edge = 0.72 + sum(np.sin(x * 2 * np.pi * k + rng.random() * 6) * s for k, s in ((3, 0.09), (7, 0.07), (13, 0.06), (29, 0.04)))
    y = np.arange(size)[:, None] / size
    alpha = (y < edge).astype(np.float32)
    rgb = np.concatenate([bone_, cloth], 1)
    rgba = np.dstack([rgb, np.concatenate([np.ones((size, half)), alpha], 1)])
    Image.fromarray((np.clip(rgba, 0, 1) * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "squelette.png"))


if __name__ == "__main__":
    write({
        "head": mesh(skull, (-0.09, -0.08, -0.115), (0.09, 0.26, 0.135), 0.0075),
        "torso": mesh(chest, (-0.22, -0.10, -0.13), (0.22, 0.62, 0.15), 0.0112),
        "arm": mesh(upper_arm, (-0.05, -0.31, -0.05), (0.05, 0.05, 0.05), 0.0075),
        "fore": mesh(fore_arm, (-0.06, -0.36, -0.08), (0.06, 0.04, 0.05), 0.0078),
        "leg": mesh(thigh, (-0.07, -0.44, -0.05), (0.07, 0.05, 0.05), 0.009),
        "shin": mesh(shin, (-0.07, -0.46, -0.17), (0.07, 0.04, 0.09), 0.0095),
        "pagne": rag(),
    })
    paint()
