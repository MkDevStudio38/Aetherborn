#!/usr/bin/env python3
"""Sculpte Tonnerre, le cheval du roi (assets/corps/cheval.glb), dans le même atelier que tools/animaux.py.

COLOR_0 alpha = 1 sur la robe, 0 sur les crins : seule la robe prend des taches.

Usage : tools/cheval.py
Prérequis : pip install numpy pillow
"""
import numpy as np

from animaux import HEAD, TAIL, Animal, flat, limbs, ramp, rgb, write
from squelette import cap, carve, ell, fuse, join, mirror, path


def horse():
    c = Animal(1.5)
    front = lambda m: join(0.05, cap(m, (0.15, 1.12, -0.52), (0.165, 0.80, -0.50), 0.135, 0.080), cap(m, (0.165, 0.80, -0.50), (0.165, 0.50, -0.52), 0.070, 0.050),
                           ell(m, (0.165, 0.49, -0.525), (0.052, 0.062, 0.056)), cap(m, (0.165, 0.46, -0.52), (0.165, 0.17, -0.51), 0.040, 0.034), cap(m, (0.165, 0.17, -0.51), (0.165, 0.09, -0.555), 0.040, 0.042))
    back = lambda m: join(0.05, cap(m, (0.14, 1.16, 0.62), (0.18, 0.86, 0.52), 0.215, 0.135), cap(m, (0.18, 0.86, 0.52), (0.175, 0.57, 0.735), 0.105, 0.052),
                          ell(m, (0.175, 0.56, 0.745), (0.048, 0.070, 0.060)), cap(m, (0.175, 0.53, 0.735), (0.175, 0.18, 0.695), 0.044, 0.036), cap(m, (0.175, 0.18, 0.695), (0.175, 0.09, 0.655), 0.041, 0.043))
    hoof = lambda m, z: cap(m, (0.170, 0.085, z), (0.170, 0.015, z - 0.022), 0.046, 0.060)

    def body(p):
        m = mirror(p)
        d = join(0.14, ell(p, (0, 1.14, -0.42), (0.245, 0.33, 0.36)), ell(p, (0, 1.12, 0.10), (0.270, 0.30, 0.56)), ell(m, (0.09, 1.20, 0.58), (0.205, 0.275, 0.30)))
        d = fuse(d, cap(p, (0, 1.40, -0.36), (0, 1.415, 0.62), 0.07, 0.075), 0.10)
        d = fuse(d, ell(m, (0.10, 1.04, -0.68), (0.115, 0.17, 0.13)), 0.08)                        # poitrail
        d = fuse(d, cap(p, (0, 1.22, -0.52), (0, 1.62, -0.93), 0.215, 0.120), 0.14)                # encolure
        d = fuse(d, cap(p, (0, 1.42, -0.52), (0, 1.76, -0.89), 0.075, 0.060), 0.09)
        return np.maximum(join(0.06, d, front(m), back(m)), 0.075 - p[..., 1])

    def head(p):
        m = mirror(p)
        d = join(0.05, cap(p, (0, 1.58, -0.88), (0, 1.70, -0.99), 0.125, 0.110), ell(p, (0, 1.725, -1.03), (0.098, 0.112, 0.120)), ell(m, (0.045, 1.625, -1.03), (0.055, 0.105, 0.105)))
        d = fuse(d, cap(p, (0, 1.68, -1.10), (0, 1.44, -1.34), 0.082, 0.062), 0.05)                # chanfrein
        d = fuse(d, cap(p, (0, 1.58, -1.10), (0, 1.40, -1.29), 0.060, 0.045), 0.05)                # ganache
        d = fuse(d, ell(p, (0, 1.405, -1.365), (0.066, 0.062, 0.062)), 0.03)                       # naseaux
        d = fuse(d, ell(m, (0.077, 1.700, -1.095), (0.024, 0.024, 0.034)), 0.025)
        d = carve(d, ell(m, (0.038, 1.415, -1.418), (0.014, 0.020, 0.020)), 0.010)
        d = carve(d, cap(m, (0, 1.362, -1.42), (0.06, 1.385, -1.32), 0.005), 0.010)
        ear = carve(cap(m, (0.055, 1.80, -0.985), (0.072, 1.935, -1.005), 0.036, 0.010), cap(m, (0.062, 1.825, -1.015), (0.076, 1.91, -1.022), 0.019, 0.006), 0.006)
        return fuse(d, ear, 0.02)

    def mane(p):
        d = np.full(p.shape[:-1], 9.0)
        for i in range(13):
            t = i / 12
            top = np.array([0, 1.47 + 0.37 * t, -0.44 - 0.45 * t])
            sway = np.sin(i * 2.1) * 0.02
            d = np.minimum(d, path(p, [top, top + [0.085 + sway * 0.3, -0.02, 0.015], top + [0.150 + sway, -0.17, 0.03 + sway], top + [0.165 + sway, -0.31 - 0.04 * (i % 3), 0.035]], 0.036, 0.012, 0.012))
        # Toupet, entre les oreilles.
        for x in (-0.02, 0.0, 0.022):
            d = np.minimum(d, path(p, [(x * 0.5, 1.845, -1.00), (x, 1.835, -1.09), (x * 1.6, 1.74, -1.155)], 0.026, 0.008, 0.01))
        return d

    def tail(p):
        d = np.full(p.shape[:-1], 9.0)
        for i in range(9):
            a = i * 0.7
            x, z = np.sin(a) * 0.045, np.cos(a) * 0.035
            d = np.minimum(d, path(p, [(0, 1.36, 0.83), (x * 0.6, 1.27, 0.955 + z * 0.4), (x, 0.92, 1.01 + z), (x * 0.7, 0.50 + 0.05 * (i % 3), 0.985 + z * 0.6)], 0.036, 0.014, 0.014))
        return d

    bay, dark, sock = rgb("6e4128"), rgb("1d1613"), rgb("d8cfc2")

    def coat(v):
        out = np.tile(bay, (len(v), 1))
        legs = ramp(0.74, 0.50, v[:, 1])
        muzzle = ramp(-1.28, -1.37, v[:, 2])
        for k, tone in ((legs, dark), (muzzle, dark)):
            out = out * (1 - k[:, None]) + tone * k[:, None]
        white = ramp(0.33, 0.27, v[:, 1]) * (v[:, 2] > 0.3)                                       # balzanes
        blaze = ramp(0.040, 0.022, np.abs(v[:, 0])) * ramp(1.80, 1.74, v[:, 1]) * ramp(1.44, 1.50, v[:, 1]) * (v[:, 2] < -1.06 - (1.72 - v[:, 1]) * 0.55)
        for k in (white, blaze):
            out = out * (1 - k[:, None]) + sock * k[:, None]
        return np.concatenate([out, np.zeros((len(v), 1))], 1)

    c.coat = coat
    c.limbs = limbs(((0, 1.28, -0.50), (0, 1.62, -0.90)), (front, back), (1.02, 1.06))
    c.add(body, (-0.42, 0.04, -1.12), (0.42, 1.90, 1.02), 0.042)
    c.add(head, (-0.18, 1.32, -1.46), (0.18, 1.98, -0.86), 0.022, lambda v: 1 - 0.7 * ramp(-1.30, -1.38, v[:, 2]), 0.10)
    c.add(mane, (-0.10, 1.08, -1.20), (0.26, 1.92, -0.36), 0.019, 0.9, 0.15, flat("2a1f1a"))
    c.add(tail, (-0.12, 0.42, 0.78), (0.12, 1.42, 1.10), 0.022, 0.9, 0.15, flat("2a1f1a"))
    v, n, m, l, col, f = c.pieces[-1]
    l[:, 0], l[:, 1] = TAIL, ramp(1.36, 0.60, v[:, 1])
    for z in (-0.555, 0.655):
        c.add(lambda p, z=z: np.maximum(hoof(mirror(p), z), 0.004 - p[..., 1]), (-0.26, -0.01, z - 0.12), (0.26, 0.15, z + 0.08), 0.016, 0, 0.3, flat("2c2520"))
        v, n, m, l, col, f = c.pieces[-1]
        l[:, 0], l[:, 1] = np.where(v[:, 0] < 0, 2, 3) + (2 if z > 0 else 0), 1
    c.ball((0.090, 1.702, -1.108), 0.021, "120c08", (HEAD, 1))
    return c


if __name__ == "__main__":
    write({"cheval": horse()}, "cheval.glb")
