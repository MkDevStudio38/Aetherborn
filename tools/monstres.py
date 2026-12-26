#!/usr/bin/env python3
"""Sculpte les bêtes hostiles de l'île (assets/corps/monstres.glb) : loup, sanglier, araignée, scorpion, crapaud.

Même atelier et même format que tools/animaux.py, avec quelques membres de plus, animés par shaders/animal.gdshader :
  8 à 15  pattes d'arachnide, par paires de l'avant vers l'arrière (gauche puis droite)
  16      mâchoire du bas
  17      goitre qui se gonfle
  18, 19  pinces
Une brillance de 2 désigne une partie qui luit dans le noir (les yeux).

Usage : tools/monstres.py
Prérequis : pip install numpy pillow
"""
import numpy as np

import bete
from animaux import BACK_L, FRONT_L, HEAD, TAIL, Animal, flat, limbs, ramp, rgb, write
from squelette import cap, carve, ell, fuse, join, mirror, path

LEG, JAW, POUCH, CLAW = 8, 16, 17, 18
GLOW = 2.0


def tufts(p, d, seed, count, place, length, thick, k=0.012):
    """Mèches couchées, toujours les mêmes d'un appel à l'autre."""
    bete.rng = np.random.default_rng(seed)
    return bete.tufts(p, d, count, lambda: place(bete.rng), length, thick, k)


def blend(out, *layers):
    for k, tone in layers:
        k = np.clip(k, 0, 1)[:, None]
        out = out * (1 - k) + tone * k
    return np.concatenate([out, np.zeros((len(out), 1))], 1)


def base(v, tone):
    return np.tile(tone, (len(v), 1))


# ----- Loup -----
def wolf():
    c = Animal(0.8)
    front = lambda m: join(0.025, cap(m, (0.085, 0.58, -0.26), (0.090, 0.38, -0.245), 0.082, 0.047), cap(m, (0.090, 0.38, -0.245), (0.088, 0.09, -0.265), 0.040, 0.028), ell(m, (0.088, 0.035, -0.295), (0.042, 0.037, 0.060)))
    back = lambda m: join(0.025, cap(m, (0.080, 0.60, 0.30), (0.095, 0.42, 0.26), 0.122, 0.066), cap(m, (0.095, 0.42, 0.26), (0.092, 0.25, 0.41), 0.056, 0.032), cap(m, (0.092, 0.25, 0.41), (0.090, 0.07, 0.355), 0.030, 0.026), ell(m, (0.090, 0.033, 0.330), (0.041, 0.036, 0.058)))
    tail = lambda p: path(p, [(0, 0.67, 0.46), (0, 0.56, 0.58), (0, 0.42, 0.64), (0, 0.26, 0.66)], 0.060, 0.034, 0.03)

    def body(p):
        m = mirror(p)
        d = join(0.09, ell(p, (0, 0.590, -0.22), (0.155, 0.200, 0.24)), ell(p, (0, 0.620, 0.08), (0.128, 0.142, 0.28)), ell(m, (0.030, 0.625, 0.31), (0.105, 0.140, 0.17)))
        d = fuse(d, cap(p, (0, 0.66, -0.32), (0, 0.83, -0.52), 0.170, 0.128), 0.08)
        d = fuse(d, ell(m, (0.055, 0.72, -0.22), (0.060, 0.080, 0.12)), 0.05)

        def mane(r):
            a, t = r.uniform(-2.7, 2.7), r.uniform(0, 1)
            w = 0.158 - 0.032 * t
            return (np.sin(a) * w, 0.66 + 0.17 * t + np.cos(a) * w * 0.9, -0.28 - 0.24 * t), (np.sin(a) * 0.6, 0.35 * np.cos(a) - 0.35, 0.9)
        d = tufts(p, d, 21, 100, mane, 0.115, 0.022, 0.018)

        def back_line(r):
            a, z = r.uniform(-1.1, 1.1), r.uniform(-0.15, 0.42)
            return (np.sin(a) * 0.10, 0.625 + np.cos(a) * 0.115, z), (np.sin(a) * 0.3, 0.25, 1)
        d = tufts(p, d, 22, 40, back_line, 0.085, 0.014)
        t = tufts(p, tail(p), 23, 22, lambda r: ((r.uniform(-0.03, 0.03), 0.56 - (y := r.uniform(0, 0.28)), 0.58 + y * 0.28), (r.uniform(-0.5, 0.5), -1, 0.5)), 0.11, 0.021)
        return join(0.035, d, front(m), back(m), t)

    def head(p):
        m = mirror(p)
        d = join(0.045, cap(p, (0, 0.83, -0.50), (0, 0.89, -0.58), 0.112, 0.094), ell(p, (0, 0.912, -0.625), (0.078, 0.070, 0.092)), cap(p, (0, 0.905, -0.69), (0, 0.880, -0.855), 0.047, 0.030))
        d = fuse(d, ell(m, (0.060, 0.865, -0.610), (0.050, 0.058, 0.065)), 0.03)                  # joues
        d = fuse(d, path(m, [(0.018, 0.944, -0.705), (0.048, 0.946, -0.675)], 0.014, 0.012), 0.014)   # arcades
        d = fuse(d, ell(p, (0, 0.893, -0.880), (0.020, 0.016, 0.017)), 0.008)
        d = carve(d, ell(m, (0.046, 0.920, -0.706), (0.017, 0.010, 0.016)), 0.008)
        d = carve(d, ell(p, (0, 0.838, -0.79), (0.026, 0.016, 0.10)), 0.008)
        d = tufts(p, d, 24, 40, lambda r: (((s := r.choice([-1, 1])) * 0.092, r.uniform(0.80, 0.91), r.uniform(-0.61, -0.53)), (s * 0.8, -0.5, 0.8)), 0.075, 0.016)
        ear = carve(cap(m, (0.050, 0.955, -0.585), (0.068, 1.065, -0.575), 0.034, 0.005), cap(m, (0.055, 0.965, -0.618), (0.069, 1.045, -0.598), 0.020, 0.004), 0.006)
        return fuse(d, ear, 0.012)

    def jaw(p):
        return join(0.02, path(mirror(p), [(0.040, 0.850, -0.640), (0.027, 0.838, -0.750), (0.006, 0.838, -0.835)], 0.018, 0.013, 0.02), cap(p, (0, 0.845, -0.66), (0, 0.832, -0.80), 0.022, 0.014))

    dark, grey, pale, black = rgb("6b645e"), rgb("a2978a"), rgb("d8cdb9"), rgb("241e1b")

    def coat(v):
        low = ramp(0.60, 0.44, v[:, 1]) * (v[:, 2] < 0.45)
        saddle = ramp(0.66, 0.77, v[:, 1] + 0.03 * np.sin(v[:, 2] * 23 + v[:, 0] * 31)) * ramp(-0.50, -0.38, v[:, 2])
        mask = ramp(-0.66, -0.71, v[:, 2]) * ramp(0.900, 0.875, v[:, 1])
        return blend(base(v, grey), (low * 0.75, pale), (saddle, dark), (ramp(0.875, 0.835, v[:, 1]) * ramp(-0.5, -0.56, v[:, 2]) * 0.9, pale), (mask, pale),
                     (ramp(0.36, 0.28, v[:, 1]) * ramp(0.60, 0.64, v[:, 2]), black), (ramp(-0.866, -0.874, v[:, 2]), black), (ramp(1.03, 1.06, v[:, 1]), dark))
    c.coat = coat
    c.limbs = limbs(((0, 0.66, -0.30), (0, 0.84, -0.50)), (front, back), (0.56, 0.58), (tail, 0.66, 0.40))
    c.add(body, (-0.26, -0.02, -0.70), (0.26, 1.02, 0.80), 0.0190)
    c.add(head, (-0.17, 0.72, -0.92), (0.17, 1.09, -0.40), 0.0098, lambda v: 1 - ramp(-0.866, -0.874, v[:, 2]), 0.06)
    c.add(jaw, (-0.08, 0.79, -0.87), (0.08, 0.89, -0.60), 0.0085, 0.7, 0.1, lambda v: blend(base(v, pale), (ramp(0.844, 0.852, v[:, 1]), rgb("5a1f1c"))), (JAW, 1))
    teeth = lambda p, y, up, zs: join(0.0005, *[cap(mirror(p), (0.021 - i * 0.003, y, z), (0.019 - i * 0.003, y + up * h, z - 0.003), 0.0052, 0.001) for i, (z, h) in enumerate(zs)])
    c.add(lambda p: teeth(p, 0.862, -1, [(-0.775, 0.018), (-0.800, 0.020), (-0.835, 0.034)]), (-0.04, 0.815, -0.86), (0.04, 0.875, -0.75), 0.0036, 0, 0.6, flat("e8dfc8"), (HEAD, 1))
    c.add(lambda p: teeth(p, 0.846, 1, [(-0.765, 0.014), (-0.790, 0.015), (-0.818, 0.028)]), (-0.04, 0.835, -0.84), (0.04, 0.885, -0.74), 0.0036, 0, 0.6, flat("e8dfc8"), (JAW, 1))
    c.ball((0.042, 0.921, -0.697), 0.0115, "f0b63a", (HEAD, 1), GLOW)
    return c


# ----- Sanglier -----
def boar():
    c = Animal(0.85)
    front = lambda m: join(0.03, cap(m, (0.115, 0.42, -0.26), (0.118, 0.22, -0.25), 0.095, 0.045), cap(m, (0.118, 0.22, -0.25), (0.115, 0.07, -0.26), 0.036, 0.028), ell(m, (0.115, 0.033, -0.272), (0.034, 0.034, 0.043)))
    back = lambda m: join(0.03, cap(m, (0.095, 0.46, 0.32), (0.110, 0.28, 0.29), 0.125, 0.062), cap(m, (0.110, 0.28, 0.29), (0.110, 0.19, 0.36), 0.050, 0.032), cap(m, (0.110, 0.19, 0.36), (0.110, 0.07, 0.335), 0.030, 0.027), ell(m, (0.110, 0.033, 0.322), (0.034, 0.034, 0.043)))
    tail = lambda p: path(p, [(0, 0.55, 0.49), (0, 0.46, 0.54), (0, 0.32, 0.53)], 0.016, 0.009, 0.01)

    def body(p):
        m = mirror(p)
        d = join(0.11, ell(p, (0, 0.520, -0.22), (0.195, 0.265, 0.28)), ell(p, (0, 0.475, 0.10), (0.185, 0.215, 0.32)), ell(m, (0.045, 0.480, 0.31), (0.130, 0.180, 0.18)))
        d = fuse(d, cap(p, (0, 0.72, -0.26), (0, 0.66, 0.02), 0.085, 0.070), 0.09)                # bosse des épaules
        d = fuse(d, cap(p, (0, 0.56, -0.40), (0, 0.53, -0.56), 0.190, 0.150), 0.08)

        def crest(r):
            z = r.uniform(-0.58, 0.30)
            return (r.uniform(-0.035, 0.035), 0.785 - max(0, z + 0.15) * 0.34 - max(0, -0.34 - z) * 0.55, z), (r.uniform(-0.3, 0.3), 0.9, 0.9)
        d = tufts(p, d, 31, 60, crest, 0.12, 0.013, 0.010)

        def flank(r):
            a, z = r.uniform(-2.0, 2.0), r.uniform(-0.40, 0.40)
            return (np.sin(a) * (0.185 - 0.05 * abs(z)), 0.50 + np.cos(a) * 0.20, z), (np.sin(a) * 0.35, -0.35, 1)
        d = tufts(p, d, 32, 80, flank, 0.09, 0.015)
        return np.minimum(join(0.04, d, front(m), back(m)), tail(p))

    def head(p):
        m = mirror(p)
        d = join(0.06, ell(p, (0, 0.535, -0.56), (0.145, 0.160, 0.16)), cap(p, (0, 0.500, -0.66), (0, 0.395, -0.90), 0.105, 0.052))
        d = fuse(d, ell(m, (0.075, 0.430, -0.62), (0.060, 0.075, 0.105)), 0.05)
        d = fuse(d, cap(p, (0, 0.390, -0.915), (0, 0.383, -0.940), 0.050, 0.054), 0.012)          # boutoir
        d = carve(d, ell(m, (0.020, 0.384, -0.999), (0.010, 0.014, 0.022)), 0.005)
        d = fuse(d, path(m, [(0.040, 0.590, -0.705), (0.080, 0.592, -0.665)], 0.020, 0.018), 0.02)
        d = carve(d, ell(m, (0.080, 0.560, -0.706), (0.022, 0.014, 0.020)), 0.010)
        d = carve(d, cap(m, (0.034, 0.352, -0.90), (0.082, 0.380, -0.72), 0.006), 0.010)
        d = tufts(p, d, 33, 30, lambda r: (((s := r.choice([-1, 1])) * r.uniform(0.09, 0.125), r.uniform(0.40, 0.52), r.uniform(-0.66, -0.52)), (s * 0.5, -0.8, 0.7)), 0.09, 0.013)
        ear = carve(cap(m, (0.090, 0.650, -0.545), (0.125, 0.775, -0.545), 0.042, 0.008), cap(m, (0.095, 0.660, -0.585), (0.125, 0.750, -0.573), 0.026, 0.005), 0.006)
        return fuse(d, ear, 0.016)

    brown, dark, grey, snout = rgb("8c6f56"), rgb("4c3c31"), rgb("ab957c"), rgb("9a7365")

    def coat(v):
        streak = 0.5 + 0.5 * np.sin(v[:, 1] * 60 + 3 * np.sin(v[:, 2] * 21))
        return blend(base(v, brown), (streak * 0.35, grey), (ramp(0.66, 0.78, v[:, 1]) * (v[:, 2] > -0.52), dark), (ramp(0.30, 0.18, v[:, 1]), dark), (ramp(-0.70, -0.82, v[:, 2]) * 0.45, grey), (ramp(-0.915, -0.93, v[:, 2]), snout))
    c.coat = coat
    c.limbs = limbs(((0, 0.54, -0.28), (0, 0.53, -0.54)), (front, back), (0.40, 0.44), (tail, 0.54, 0.40))
    c.add(body, (-0.30, -0.02, -0.80), (0.30, 0.98, 0.60), 0.0215)
    c.add(head, (-0.21, 0.27, -1.0), (0.21, 0.80, -0.44), 0.0128, lambda v: 1 - ramp(-0.915, -0.93, v[:, 2]), 0.05)
    c.add(lambda p: join(0.004, path(mirror(p), [(0.045, 0.362, -0.835), (0.082, 0.372, -0.862), (0.102, 0.415, -0.872), (0.098, 0.478, -0.850)], 0.0155, 0.003, 0.008), path(mirror(p), [(0.044, 0.390, -0.800), (0.074, 0.396, -0.812), (0.080, 0.432, -0.815)], 0.011, 0.003, 0.006)),
          (-0.13, 0.33, -0.90), (0.13, 0.50, -0.77), 0.0070, 0, 0.5, flat("e2d6b8"), (HEAD, 1))
    c.ball((0.079, 0.561, -0.698), 0.0125, "c8431c", (HEAD, 1), GLOW)
    return c


# ----- Pattes d'arachnide -----
def leg_pair(c, j, points, radii, step, fur, gloss, coat):
    """Deux pattes symétriques, d'un seul tenant : la carte graphique les balance autour de la hanche."""
    for side in (0, 1):
        s = -1 if side == 0 else 1
        pts = [np.array(q) * [s, 1, 1] for q in points]
        shape = lambda p: join(0.010, *[cap(p, pts[i], pts[i + 1], radii[i], radii[i + 1]) for i in range(len(pts) - 1)], *[ell(p, q, (r * 1.22,) * 3) for q, r in zip(pts[1:-1], radii[1:-1])])
        low, high = np.min(pts, 0) - max(radii) * 1.6, np.max(pts, 0) + max(radii) * 1.6
        c.add(shape, low, high, step, fur, gloss, coat, (LEG + 2 * j + side, 1))


# ----- Araignée -----
def spider():
    c = Animal(0.7)

    def body(p):
        m = mirror(p)
        d = join(0.03, ell(p, (0, 0.430, -0.16), (0.165, 0.105, 0.200)), ell(p, (0, 0.470, -0.29), (0.095, 0.080, 0.090)))
        for z in (-0.25, -0.17, -0.09, -0.01):
            d = fuse(d, ell(m, (0.125, 0.405, z), (0.055, 0.045, 0.034)), 0.02)
        d = fuse(d, cap(p, (0, 0.440, 0.02), (0, 0.460, 0.10), 0.045, 0.05), 0.025)
        belly = join(0.06, ell(p, (0, 0.520, 0.36), (0.250, 0.225, 0.310)), ell(p, (0, 0.470, 0.60), (0.110, 0.100, 0.120)))

        def bristle(r):
            a, t = r.uniform(-2.2, 2.2), r.uniform(0.35, 2.7)
            n = np.array([np.sin(a) * np.sin(t), np.cos(a) * np.sin(t), -np.cos(t)])
            return tuple(np.array([0, 0.52, 0.36]) + n * [0.245, 0.22, 0.30]), tuple(n + [0, 0, 0.9])
        belly = tufts(p, belly, 41, 130, bristle, 0.065, 0.0085, 0.008)
        return np.minimum(d, belly)

    black, brown, rust, bone = rgb("4a3f3b"), rgb("80624e"), rgb("b06a3c"), rgb("dcc08e")

    def coat(v):
        z = v[:, 2]
        chevron = (0.5 + 0.5 * np.sin((z + np.abs(v[:, 0]) * 1.1) * 44)) ** 3 * ramp(0.14, 0.20, z) * ramp(0.19, 0.10, np.abs(v[:, 0])) * ramp(0.52, 0.62, v[:, 1])
        ray = (0.5 + 0.5 * np.cos(np.arctan2(v[:, 0], z + 0.12) * 8)) ** 2 * (z < 0.02) * ramp(0.44, 0.50, v[:, 1])
        return blend(base(v, black), (ramp(0.40, 0.66, v[:, 1]), brown), (chevron * 0.9, bone), (ray * 0.6, rust))
    c.add(body, (-0.32, 0.22, -0.42), (0.32, 0.82, 0.78), 0.0215, 0.8, 0.12, coat, (0, 0))
    banded = lambda v: blend(base(v, black), ((0.5 + 0.5 * np.sin(np.hypot(v[:, 0], v[:, 2]) * 34)) ** 2 * 0.8, rust), (ramp(0.10, 0.02, v[:, 1]) * 0.6, black))
    for j, (z, a, far) in enumerate(((-0.25, -0.95, 0.94), (-0.17, -0.32, 0.86), (-0.09, 0.30, 0.86), (-0.01, 0.86, 1.02))):
        way = np.array([np.cos(a), 0, np.sin(a)])
        hip = np.array([0.135, 0.405, z])
        at = lambda r, y: tuple(hip * [1, 0, 1] + way * r + [0, y, 0])
        leg_pair(c, j, [tuple(hip), at(0.10, 0.47), at(far * 0.40, 0.80), at(far * 0.66, 0.42), at(far * 0.80, 0.0)], [0.038, 0.042, 0.032, 0.025, 0.013], 0.0195, 0.7, 0.15, banded)
    c.add(lambda p: join(0.012, cap(mirror(p), (0.050, 0.440, -0.335), (0.052, 0.355, -0.385), 0.040, 0.034)), (-0.12, 0.29, -0.45), (0.12, 0.51, -0.27), 0.0120, 0.6, 0.2, flat("6a4a3c"), (HEAD, 0.6))
    c.add(lambda p: path(mirror(p), [(0.054, 0.345, -0.400), (0.050, 0.270, -0.415), (0.030, 0.205, -0.385)], 0.0165, 0.002, 0.008), (-0.09, 0.19, -0.44), (0.09, 0.38, -0.36), 0.0075, 0, 0.8, flat("120c0c"), (HEAD, 0.6))
    c.add(lambda p: path(mirror(p), [(0.105, 0.410, -0.300), (0.150, 0.440, -0.420), (0.120, 0.300, -0.500), (0.100, 0.230, -0.490)], 0.022, 0.014, 0.01), (-0.19, 0.19, -0.54), (0.19, 0.48, -0.26), 0.0115, 0.6, 0.15, banded, (HEAD, 0.6))
    for x, y, z, r in ((0.024, 0.508, -0.366, 0.0185), (0.062, 0.505, -0.348, 0.0135), (0.030, 0.541, -0.334, 0.0115), (0.074, 0.532, -0.308, 0.0105)):
        c.ball((x, y, z), r, "d0281c", (0, 0), GLOW)
    return c


# ----- Scorpion -----
def scorpion():
    c = Animal(0.7)
    amber, dark, pale = rgb("b87a40"), rgb("6a4028"), rgb("dcae70")

    def body(p):
        m = mirror(p)
        d = join(0.02, ell(p, (0, 0.290, -0.24), (0.165, 0.085, 0.180)), ell(p, (0, 0.275, -0.36), (0.120, 0.060, 0.090)))
        for i in range(7):                                                                       # anneaux de la carapace
            z, w = -0.10 + i * 0.085, 0.175 - 0.0035 * (i - 1.5) ** 2 * (1.4 if i > 2 else 1)
            d = np.minimum(d, ell(p, (0, 0.285, z), (w, 0.088, 0.062)))
        d = fuse(d, ell(p, (0, 0.225, 0.10), (0.125, 0.045, 0.30)), 0.03)
        return fuse(d, cap(m, (0.055, 0.365, -0.33), (0.050, 0.365, -0.17), 0.012, 0.010), 0.012)

    def shell(v):
        return blend(base(v, amber), (ramp(0.30, 0.37, v[:, 1]), dark), ((0.5 + 0.5 * np.sin((v[:, 2] + 0.10) / 0.085 * 2 * np.pi)) * 0.35, dark), (ramp(0.25, 0.20, v[:, 1]), pale))
    c.add(body, (-0.24, 0.14, -0.50), (0.24, 0.42, 0.56), 0.0165, 0.25, 0.30, shell, (0, 0))

    arc = [(0, 0.290, 0.46), (0, 0.360, 0.62), (0, 0.520, 0.76), (0, 0.740, 0.80), (0, 0.940, 0.70), (0, 1.050, 0.52)]

    def tail(p):
        d = np.full(p.shape[:-1], 9.0)
        for i in range(5):
            a, b = np.array(arc[i]), np.array(arc[i + 1])
            r = 0.062 - i * 0.004
            d = np.minimum(d, join(0.012, cap(p, a * 0.88 + b * 0.12, a * 0.12 + b * 0.88, r * 0.82, r), ell(p, b * 0.9 + a * 0.1, (r * 1.10,) * 3)))
        return np.minimum(d, ell(p, (0, 1.055, 0.41), (0.066, 0.062, 0.085)))
    c.add(tail, (-0.10, 0.20, 0.36), (0.10, 1.16, 0.90), 0.0160, 0.2, 0.30, lambda v: blend(base(v, amber), (ramp(0.55, 1.0, v[:, 1]) * 0.8, dark)), (TAIL, 1))
    v, n, m, l, col, f = c.pieces[-1]
    along = np.clip(((v[:, 2] - 0.40) + (v[:, 1] - 0.27)) / 0.42, 0, 1)
    l[:, 1] = along * along * (3 - 2 * along)
    c.add(lambda p: path(p, [(0, 1.060, 0.345), (0, 1.030, 0.270), (0, 0.945, 0.225)], 0.032, 0.002, 0.01), (-0.05, 0.92, 0.19), (0.05, 1.11, 0.39), 0.0090, 0, 0.9, flat("170d0a"), (TAIL, 1))
    joints = lambda v: blend(base(v, pale), (0.5 + 0.5 * np.sin(np.hypot(v[:, 0], v[:, 2]) * 26), amber))
    for j, (z, a, far) in enumerate(((-0.20, -0.62, 0.56), (-0.10, -0.12, 0.62), (0.00, 0.35, 0.68), (0.10, 0.75, 0.76))):
        way = np.array([np.cos(a), 0, np.sin(a)])
        hip = np.array([0.125, 0.255, z])
        at = lambda r, y: tuple(hip * [1, 0, 1] + way * r + [0, y, 0])
        leg_pair(c, j, [tuple(hip), at(far * 0.38, 0.40), at(far * 0.68, 0.24), at(far * 0.92, 0.0)], [0.034, 0.029, 0.022, 0.012], 0.0180, 0.2, 0.25, joints)
    for side, s in enumerate((-1, 1)):
        k = np.array([s, 1, 1])
        arm = lambda p: join(0.012, path(p, [np.array(q) * k for q in ((0.110, 0.270, -0.37), (0.270, 0.330, -0.46), (0.330, 0.320, -0.62))], 0.036, 0.034, 0.012), ell(p, np.array((0.270, 0.330, -0.46)) * k, (0.044,) * 3))

        def claw(p):
            palm = ell(p, np.array((0.325, 0.315, -0.745)) * k, (0.088, 0.066, 0.125))
            fixed = path(p, [np.array(q) * k for q in ((0.375, 0.315, -0.82), (0.385, 0.312, -0.93), (0.325, 0.308, -1.03))], 0.036, 0.007, 0.012)
            thumb = path(p, [np.array(q) * k for q in ((0.270, 0.315, -0.82), (0.235, 0.312, -0.92), (0.275, 0.308, -1.01))], 0.030, 0.006, 0.012)
            return join(0.022, palm, fixed, thumb)
        lo, hi = sorted((s * 0.05, s * 0.46))
        c.add(lambda p: np.minimum(arm(p), claw(p)), (lo, 0.20, -1.07), (hi, 0.42, -0.30), 0.0145, 0.2, 0.32, lambda v: blend(base(v, amber), (ramp(-0.70, -0.95, v[:, 2]), dark)), (CLAW + side, 1))
    c.add(lambda p: cap(mirror(p), (0.030, 0.262, -0.43), (0.022, 0.240, -0.49), 0.026, 0.012), (-0.08, 0.20, -0.52), (0.08, 0.31, -0.38), 0.0090, 0, 0.5, flat("c08a48"), (0, 0))
    c.ball((0.028, 0.366, -0.335), 0.0135, "ffb03a", (0, 0), GLOW)
    c.ball((0.098, 0.318, -0.400), 0.0085, "ffb03a", (0, 0), GLOW)
    return c


# ----- Crapaud -----
def toad():
    c = Animal(0.8)
    front = lambda m: join(0.02, cap(m, (0.230, 0.300, -0.18), (0.345, 0.185, -0.10), 0.080, 0.055), cap(m, (0.345, 0.185, -0.10), (0.300, 0.045, -0.25), 0.052, 0.036), *[cap(m, (0.300, 0.030, -0.25), (0.300 + np.sin(a) * 0.115, 0.014, -0.25 - np.cos(a) * 0.115), 0.022, 0.015) for a in (-0.75, -0.2, 0.35, 0.95)])
    back = lambda m: join(0.03, ell(m, (0.300, 0.215, 0.20), (0.115, 0.135, 0.230)), cap(m, (0.360, 0.150, 0.04), (0.355, 0.060, 0.34), 0.062, 0.042), *[cap(m, (0.360, 0.030, 0.33), (0.375 + np.sin(a) * 0.20, 0.014, 0.33 - np.cos(a) * 0.20), 0.030, 0.016) for a in (-0.30, 0.10, 0.50, 0.90)])
    r = np.random.default_rng(51)
    warts = []
    while len(warts) < 85:
        a, t = r.uniform(-1.45, 1.45), r.uniform(-0.42, 0.44)
        w = np.sqrt(max(0.05, 1 - (t / 0.52) ** 2))
        warts.append((np.sin(a) * 0.315 * w, 0.325 + np.cos(a) * 0.235 * w + 0.03 * (t < 0), t + 0.03, r.uniform(0.013, 0.034)))

    def smooth(p):
        m = mirror(p)
        d = join(0.12, ell(p, (0, 0.310, 0.10), (0.310, 0.245, 0.370)), ell(p, (0, 0.375, -0.22), (0.265, 0.180, 0.240)), ell(p, (0, 0.345, -0.38), (0.225, 0.110, 0.130)))
        d = fuse(d, ell(m, (0.155, 0.500, -0.285), (0.090, 0.085, 0.095)), 0.045)                 # bosses des yeux
        return fuse(d, ell(m, (0.235, 0.440, -0.08), (0.050, 0.045, 0.115)), 0.04)                # glandes à venin

    def settle(q):
        """Ramène une verrue sur la peau, qu'elle soit trop haute ou trop enfoncée."""
        for _ in range(12):
            slope = np.array([smooth(q + e) - smooth(q - e) for e in np.eye(3) * 0.004]) / 0.008
            q = q - slope * smooth(q)
        return q
    warts = [(*settle(np.array(w[:3])), w[3]) for w in warts]

    def body(p):
        m, d = mirror(p), smooth(p)
        for x, y, z, s in warts:
            near = np.abs(p[..., 2] - z) < s * 3
            d = np.where(near, fuse(d, ell(p, (x, y, z), (s, s * 0.85, s)), 0.014), d)
        lip = np.stack([p[..., 0], p[..., 1] - 0.335 - 0.20 * p[..., 0] ** 2, p[..., 2]], -1)
        d = carve(d, np.maximum(np.abs(lip[..., 1]) - 0.007, p[..., 2] + 0.22), 0.014)
        d = carve(d, ell(m, (0.045, 0.415, -0.500), (0.010, 0.009, 0.020)), 0.006)
        return join(0.035, d, front(m), back(m))

    olive, dark, pale, gland = rgb("93a05a"), rgb("5a6238"), rgb("d6cc9c"), rgb("b87e4c")

    def coat(v):
        spots = ramp(0.25, 0.65, np.sin(v[:, 0] * 17 + 1.3 * np.sin(v[:, 2] * 9)) * np.sin(v[:, 2] * 15 + 0.7) * np.sin(v[:, 1] * 13 + 1))
        stripe = ramp(0.030, 0.012, np.abs(v[:, 0])) * ramp(0.40, 0.48, v[:, 1])
        near = np.min([np.linalg.norm(v - np.array(w[:3]), axis=1) / w[3] for w in warts], 0)
        glands = ramp(1.25, 0.95, np.linalg.norm((mirror(v) - np.array((0.235, 0.440, -0.08))) / [0.065, 0.06, 0.13], axis=1))
        return blend(base(v, olive), (spots * 0.8, dark), (ramp(1.3, 0.8, near) * 0.55, gland), (glands, gland), (stripe * 0.6, pale), (ramp(0.27, 0.15, v[:, 1]) * (np.abs(v[:, 0]) < 0.26), pale))
    c.coat = coat

    def parts(v):
        m, out = mirror(v), np.zeros((len(v), 2))
        for shape, left, hip in ((front, FRONT_L, 0.26), (back, BACK_L, 0.26)):
            k = ramp(0.02, -0.005, shape(m)) * ramp(hip, hip * 0.5, v[:, 1])
            mine = k > out[:, 1]
            out[mine, 0], out[mine, 1] = np.where(v[mine, 0] < 0, left, left + 1), k[mine]
        sac = ramp(1.0, 0.45, np.linalg.norm((v - np.array((0, 0.235, -0.36))) / [0.21, 0.13, 0.20], axis=1)) * (v[:, 1] < 0.325)
        mine = sac > 0.01
        out[mine, 0], out[mine, 1] = POUCH, sac[mine]
        return out
    c.limbs = parts
    c.add(body, (-0.62, -0.02, -0.56), (0.62, 0.64, 0.56), 0.0200, 0.3, 0.24)
    c.ball((0.178, 0.527, -0.318), 0.062, "e0a82c", (0, 0), 1.0)
    c.add(lambda p: ell(mirror(p), (0.203, 0.532, -0.360), (0.036, 0.012, 0.024)), (-0.26, 0.50, -0.40), (0.26, 0.56, -0.32), 0.0075, 0, 1.0, flat("0c0a08"), (0, 0))
    return c


if __name__ == "__main__":
    write({"loup": wolf(), "sanglier": boar(), "araignee": spider(), "scorpion": scorpion(), "crapaud": toad()}, "monstres.glb")
