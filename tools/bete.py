#!/usr/bin/env python3
"""Sculpte la Bête du château (assets/corps/bete.glb et .png).

Même atelier que tools/squelette.py : des volumes fondus, un maillage par articulation, dans le repère de cette
articulation (voir src/Entities/Beast.cs). La planche est peinte ici, sans photo : pelage à gauche, corne à droite.

Usage : tools/bete.py
Prérequis : pip install numpy pillow
"""
import os

import numpy as np
from PIL import Image

from squelette import OUT, cap, carve, ell, fuse, join, mesh, mirror, path, write

rng = np.random.default_rng(11)


def tufts(p, d, count, place, length, thick, k=0.018):
    """Mèches couchées sur le pelage : <place> donne la racine et la direction de chacune."""
    for _ in range(count):
        root, way = place()
        way = np.array(way, np.float32)
        way /= np.linalg.norm(way)
        size = length * rng.uniform(0.7, 1.25)
        tip = np.array(root) + way * size + np.array([0, -0.25 * size, 0])
        near = np.linalg.norm(p - (np.array(root) + tip) / 2, axis=-1) < size + thick * 4
        d = np.where(near, fuse(d, cap(p, root, tip, thick, 0.003), k), d)
    return d


def torso(p):
    global rng
    rng = np.random.default_rng(3)
    m = mirror(p)
    d = join(0.10, ell(p, (0, 0.05, -0.30), (0.215, 0.27, 0.29)), ell(p, (0, 0.03, 0.06), (0.155, 0.185, 0.34)), ell(m, (0.075, 0.03, 0.40), (0.125, 0.175, 0.19)))
    d = fuse(d, ell(m, (0.105, 0.235, -0.31), (0.125, 0.125, 0.18)), 0.07)                      # garrot
    d = fuse(d, cap(p, (0, 0.14, -0.45), (0, 0.22, -0.62), 0.165, 0.125), 0.08)                 # encolure
    for i in range(6):                                                                         # côtes sous la peau
        z = -0.12 + i * 0.058
        d = fuse(d, path(m, [(0.05, 0.175, z - 0.03), (0.150, 0.08, z), (0.140, -0.06, z + 0.02), (0.05, -0.135, z + 0.01)], 0.017, 0.012, 0.01), 0.02)

    def mane():
        a, z = rng.uniform(-1.25, 1.25), rng.uniform(-0.66, -0.08)
        r = 0.205 + 0.05 * np.sin((z + 0.66) * 4)
        y = 0.17 - (z + 0.35) * 0.22
        return (np.sin(a) * r * 0.86, y + np.cos(a) * r * 0.8, z), (np.sin(a) * 0.5, 0.45 * np.cos(a), 1.0)
    d = tufts(p, d, 110, mane, 0.15, 0.026)

    def flank():
        a, z = rng.uniform(1.9, 4.4), rng.uniform(-0.5, 0.5)
        return (np.sin(a) * 0.15, 0.02 + np.cos(a) * 0.16, z), (np.sin(a) * 0.2, -0.5, 0.9)
    d = tufts(p, d, 46, flank, 0.10, 0.018)

    def rump():
        a, z = rng.uniform(-1.5, 1.5), rng.uniform(0.1, 0.56)
        return (np.sin(a) * 0.15, 0.04 + np.cos(a) * 0.15, z), (np.sin(a) * 0.2, 0.15, 1)
    return tufts(p, d, 46, rump, 0.10, 0.02)


def spines(p):
    """Épines de corne le long du dos."""
    d = np.full(p.shape[:-1], 9.0, np.float32)
    for i, z in enumerate(np.linspace(-0.50, 0.44, 9)):
        y = 0.335 - 0.42 * max(0, z + 0.36) ** 1.15 * (1 if z < 0.2 else 0.9)
        h = 0.20 - abs(i - 2.5) * 0.017
        d = np.minimum(d, path(p, [(0, y - 0.03, z), (0, y + h * 0.6, z + 0.045), (0, y + h, z + 0.12)], 0.030, 0.003, 0.01))
    return d


def head(p):
    global rng
    rng = np.random.default_rng(5)
    m = mirror(p)
    d = join(0.05, ell(p, (0, 0.04, -0.02), (0.125, 0.130, 0.16)), ell(p, (0, 0.075, -0.17), (0.108, 0.092, 0.135)))
    d = fuse(d, cap(p, (0, 0.060, -0.25), (0, 0.030, -0.43), 0.068, 0.046), 0.045)              # museau
    d = fuse(d, path(m, [(0.022, 0.135, -0.285), (0.066, 0.138, -0.255), (0.100, 0.110, -0.195)], 0.024, 0.020), 0.022)   # arcades
    d = fuse(d, ell(m, (0.078, 0.030, -0.20), (0.042, 0.050, 0.070)), 0.03)                     # joues
    d = carve(d, ell(m, (0.062, 0.096, -0.290), (0.030, 0.019, 0.035)), 0.012)                  # orbites
    d = fuse(d, ell(p, (0, 0.062, -0.462), (0.034, 0.026, 0.026)), 0.014)                       # truffe
    d = carve(d, ell(m, (0.017, 0.062, -0.488), (0.009, 0.010, 0.014)), 0.005)
    for i in range(4):                                                                         # babines plissées
        d = fuse(d, cap(m, (0.010, 0.094 - i * 0.004, -0.33 - i * 0.028), (0.058 - i * 0.004, 0.040, -0.33 - i * 0.028), 0.009, 0.006), 0.008)
    d = carve(d, ell(p, (0, -0.032, -0.36), (0.040, 0.034, 0.13)), 0.014)                       # palais
    d = fuse(d, path(m, [(0.085, 0.135, -0.09), (0.135, 0.195, -0.045), (0.155, 0.235, 0.03)], 0.034, 0.006), 0.02)       # oreilles

    def ruff():
        a = rng.uniform(-2.6, 2.6)
        z = rng.uniform(-0.12, 0.08)
        return (np.sin(a) * 0.108, 0.045 + np.cos(a) * 0.105, z), (np.sin(a) * 0.55, np.cos(a) * 0.35, 1)
    return tufts(p, d, 64, ruff, 0.15, 0.022)


def horns(p):
    m = mirror(p)
    line = [(0.052, 0.150, -0.150), (0.110, 0.215, -0.095), (0.195, 0.262, -0.045), (0.275, 0.325, -0.060), (0.315, 0.420, -0.130), (0.300, 0.505, -0.215)]
    d = path(m, line, 0.040, 0.004, 0.02)
    for i in range(1, 16):                                                                     # anneaux
        t = i / 16 * (len(line) - 1)
        a, b = np.array(line[int(t)]), np.array(line[int(t) + 1])
        c, r = a + (b - a) * (t % 1), 0.040 - 0.036 * i / 16
        d = fuse(d, ell(m, c, (r * 1.22, r * 1.22, r * 0.9)), 0.006)
    d = np.minimum(d, path(m, [(0.195, 0.262, -0.045), (0.265, 0.250, -0.120), (0.285, 0.285, -0.185)], 0.020, 0.003, 0.01))
    for i in range(5):                                                                         # crocs du haut
        z = -0.455 + i * 0.036
        long = (0.050, 0.075, 0.034, 0.030, 0.030)[i]
        d = np.minimum(d, cap(m, (0.022 + i * 0.006, 0.012, z), (0.020 + i * 0.007, 0.012 - long, z + 0.006), 0.0105 if i == 1 else 0.008, 0.002))
    return d


def jaw(p):
    m = mirror(p)
    d = path(m, [(0.066, 0.010, 0.0), (0.052, -0.030, -0.09), (0.028, -0.030, -0.22)], 0.034, 0.020, 0.02)
    d = fuse(d, ell(p, (0, -0.036, -0.215), (0.036, 0.020, 0.036)), 0.02)
    d = fuse(d, ell(p, (0, -0.030, -0.10), (0.050, 0.015, 0.10)), 0.02)
    for i, z in enumerate((-0.05, -0.10, -0.15)):                                               # barbe
        d = fuse(d, cap(p, (0, -0.045, z), (0, -0.115 + i * 0.012, z + 0.05), 0.020, 0.003), 0.015)
    return d


def fangs(p):
    m = mirror(p)
    d = np.full(p.shape[:-1], 9.0, np.float32)
    for i in range(5):
        z = -0.222 + i * 0.036
        long = (0.034, 0.066, 0.030, 0.028, 0.026)[i]
        d = np.minimum(d, cap(m, (0.016 + i * 0.008, -0.022, z), (0.017 + i * 0.008, -0.022 + long, z), 0.0105 if i == 1 else 0.008, 0.002))
    return d


def leg(p, points, radii, paw):
    d = join(0.05, *[cap(p, points[i], points[i + 1], radii[i], radii[i + 1]) for i in range(len(points) - 1)])
    if paw is None:
        return d
    x, y, z = paw
    d = fuse(d, ell(p, (x, y, z), (0.068, 0.038, 0.075)), 0.04)
    for i in range(4):
        a = (i - 1.5) * 0.034
        d = fuse(d, ell(p, (x + a, y - 0.004, z - 0.068 + abs(i - 1.5) * 0.012), (0.021, 0.026, 0.040)), 0.012)
    return d


def fringe(p, d, line, count, seed, length=0.09):
    """Poils longs à l'arrière d'un membre."""
    global rng
    rng = np.random.default_rng(seed)
    a, b, r0, r1 = line

    def place():
        t, x = rng.uniform(0, 1), rng.uniform(-1.4, 1.4)
        c, r = np.array(a) + (np.array(b) - np.array(a)) * t, (r0 + (r1 - r0) * t) * 0.8
        return tuple(c + np.array([np.sin(x) * r, 0, np.cos(x) * r])), (np.sin(x) * 0.5, -0.9, np.cos(x) * 0.7)
    return tufts(p, d, count, place, length, 0.017)


def fore_upper(p):
    d = leg(p, [(0, 0.02, 0), (0.012, -0.16, 0.015), (0.010, -0.345, 0.055)], [0.115, 0.092, 0.058], None)
    return fringe(p, d, ((0, -0.05, 0), (0.01, -0.33, 0.05), 0.105, 0.06), 26, 21)


def fore_lower(p):
    d = leg(p, [(0, 0.005, 0), (-0.004, -0.17, -0.025), (0, -0.345, -0.045)], [0.060, 0.050, 0.042], (0, -0.385, -0.075))
    return fringe(p, d, ((0, -0.02, 0), (0, -0.28, -0.04), 0.058, 0.045), 16, 22, 0.075)


def hind_upper(p):
    d = leg(p, [(0, 0.02, 0.02), (0.018, -0.13, -0.035), (0.018, -0.300, -0.090)], [0.135, 0.118, 0.066], None)
    return fringe(p, d, ((0.01, -0.03, 0.01), (0.02, -0.28, -0.08), 0.13, 0.07), 24, 23)


def hind_lower(p):
    d = leg(p, [(0, 0.0, 0), (0, -0.175, 0.135), (0, -0.405, 0.075)], [0.066, 0.040, 0.038], (0, -0.445, 0.035))
    return fringe(p, d, ((0, -0.02, 0.02), (0, -0.19, 0.13), 0.06, 0.038), 14, 24, 0.075)


def claws(p):
    d = np.full(p.shape[:-1], 9.0, np.float32)
    for i in range(4):
        x, z = (i - 1.5) * 0.034, -0.102 + abs(i - 1.5) * 0.012
        d = np.minimum(d, path(p, [(x, 0.004, z + 0.012), (x, 0.004, z - 0.024), (x, -0.024, z - 0.050)], 0.0125, 0.002, 0.004))
    return d


def tail(p):
    global rng
    rng = np.random.default_rng(9)
    line = [(0, 0, 0), (0, -0.02, 0.16), (0, -0.10, 0.32), (0, -0.15, 0.50)]
    d = path(p, line, 0.050, 0.020, 0.04)

    def place():
        t = rng.uniform(0.1, 2.99)
        a, b = np.array(line[int(t)]), np.array(line[int(t) + 1])
        x = rng.uniform(0, 6.28)
        return tuple(a + (b - a) * (t % 1) + np.array([np.sin(x), np.cos(x), 0]) * 0.03), (np.sin(x) * 0.35, np.cos(x) * 0.3 - 0.3, 1)
    return tufts(p, d, 60, place, 0.15, 0.021)


def horny(part):
    """Range un maillage dans la moitié « corne » de la planche."""
    v, n, uv, tint, f = part
    return v, n, uv + [0.5, 0], tint, f


def paint(size=1024):
    """Moitié gauche : pelage sombre, mèche par mèche. Moitié droite : corne striée."""
    half = size // 2
    r = np.random.default_rng(2)
    fur = np.full((size, half), 0.34, np.float32)
    ys = np.arange(size)
    for _ in range(26000):
        x, y, n = r.integers(0, half), r.integers(0, size), r.integers(18, 64)
        lean, tone = r.normal(0, 0.16), np.clip(r.normal(0.40, 0.17), 0.08, 1)
        t = np.arange(n)
        cols, rows = (x + lean * t + 2 * np.sin(t / 11 + x)).astype(int) % half, ys[(y + t) % size]
        k = np.sin(np.pi * t / n) * 0.75
        for side, fade in ((0, 1), (1, 0.6)):
            c = (cols + side) % half
            fur[rows, c] = fur[rows, c] * (1 - k * fade) + tone * k * fade
    low = np.asarray(Image.fromarray((r.random((16, 8)) * 255).astype(np.uint8)).resize((half, size), Image.BICUBIC), np.float32) / 255
    fur *= 0.72 + 0.5 * low
    coat = fur[..., None] * np.array([0.62, 0.60, 0.70]) + np.clip(fur - 0.5, 0, 1)[..., None] * np.array([0.35, 0.33, 0.30])
    noise = np.asarray(Image.fromarray((r.random((256, 24)) * 255).astype(np.uint8)).resize((half, size), Image.BICUBIC), np.float32) / 255
    grain = np.asarray(Image.fromarray((r.random((24, 128)) * 255).astype(np.uint8)).resize((half, size), Image.BICUBIC), np.float32) / 255
    horn = np.array([0.60, 0.53, 0.42]) * (0.45 + 0.42 * noise + 0.35 * grain)[..., None]
    rgb = np.concatenate([coat, horn], 1)
    rgba = np.dstack([np.clip(rgb, 0, 1), np.ones((size, size))])
    Image.fromarray((rgba * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "bete.png"))


if __name__ == "__main__":
    write({
        "torse": mesh(torso, (-0.42, -0.36, -0.86), (0.42, 0.52, 0.80), 0.0220),
        "epines": horny(mesh(spines, (-0.05, -0.05, -0.56), (0.05, 0.60, 0.64), 0.0150)),
        "tete": mesh(head, (-0.32, -0.24, -0.52), (0.32, 0.32, 0.32), 0.0155),
        "cornes": horny(mesh(horns, (-0.37, -0.09, -0.50), (0.37, 0.54, 0.02), 0.0105)),
        "machoire": mesh(jaw, (-0.12, -0.15, -0.28), (0.12, 0.06, 0.06), 0.0130),
        "crocs": horny(mesh(fangs, (-0.08, -0.04, -0.25), (0.08, 0.07, -0.04), 0.0055)),
        "avant": mesh(fore_upper, (-0.20, -0.48, -0.16), (0.20, 0.17, 0.24), 0.0185),
        "avant_bas": mesh(fore_lower, (-0.13, -0.46, -0.24), (0.13, 0.09, 0.16), 0.0155),
        "arriere": mesh(hind_upper, (-0.22, -0.44, -0.24), (0.22, 0.19, 0.26), 0.0190),
        "arriere_bas": mesh(hind_lower, (-0.13, -0.52, -0.13), (0.13, 0.09, 0.27), 0.0155),
        "griffes": horny(mesh(claws, (-0.08, -0.035, -0.17), (0.08, 0.025, -0.06), 0.0055)),
        "queue": mesh(tail, (-0.17, -0.36, -0.08), (0.17, 0.13, 0.76), 0.0185),
    }, "bete")
    paint()
