#!/usr/bin/env python3
"""Sculpte les animaux de l'île (assets/corps/animaux.glb) et peint leurs pelages (assets/corps/pelage.png).

Même atelier que tools/squelette.py : des volumes fondus entre eux. Chaque animal est d'une seule pièce, tourné vers -Z.
Il n'a pas de squelette : chaque sommet sait à quel membre il appartient, et shaders/animal.gdshader les fait bouger.

  COLOR_0     teinte (linéaire), alpha = part de la toison ou des taches, selon l'espèce
  TEXCOORD_0  x = pelage (0 = peau nue, corne), y = brillance
  TEXCOORD_1  x = membre / 8 (0 corps, 1 tête, 2 à 5 pattes, 6 queue, 7 ailes), y = part du mouvement suivie

Usage : tools/animaux.py
Prérequis : pip install numpy pillow
"""
import json
import os
import struct

import numpy as np
from PIL import Image

from squelette import OUT, cap, carve, ell, fuse, join, mesh, mirror, path

HEAD, FRONT_L, FRONT_R, BACK_L, BACK_R, TAIL, WING = range(1, 8)


def rgb(code):
    c = np.array([int(code[i:i + 2], 16) for i in (0, 2, 4)]) / 255
    # Exposant adouci : la restitution du jeu assombrit et sature les teintes moyennes.
    return c ** 1.6


def ramp(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def lumps(p, size, depth):
    """Relief frisé d'une toison."""
    q = p / size
    a = np.sin(q[..., 0] * 5.1 + 2 * np.sin(q[..., 2] * 2.3)) * np.sin(q[..., 1] * 5.7 + 1.3) * np.sin(q[..., 2] * 5.3 + 1.7 * np.sin(q[..., 1] * 2.1))
    b = np.sin(q[..., 0] * 9.7 + 0.7) * np.sin(q[..., 1] * 10.3) * np.sin(q[..., 2] * 9.1 + 2.1)
    return (a + 0.5 * b) * depth


class Animal:
    """Pièces d'un animal : volumes, teintes et membres."""

    def __init__(self, size):
        self.size, self.pieces = size, []
        self.shapes, self.coats = {}, []

    def add(self, shape, low, high, step, fur=1.0, gloss=0.0, coat=None, part=None):
        """<coat> donne la teinte d'un point ; <part> le membre d'office, sinon il se déduit de la position."""
        v, n, _, _, f = mesh(shape, low, high, step)
        free = sum(np.clip(shape(v + n * h * self.size) / (h * self.size), 0, 1) * w for h, w in ((0.02, 0.3), (0.06, 0.35), (0.14, 0.35)))
        shade = 0.42 + 0.58 * np.clip(free, 0, 1) ** 1.3
        # Le ventre reçoit moins de ciel que le dos.
        shade *= 0.80 + 0.20 * np.clip(n[:, 1] * 0.5 + 0.7, 0, 1)
        color = np.zeros((len(v), 4))
        tint = (coat or self.coat)(v)
        color[:, :3] = tint[:, :3] * shade[:, None]
        color[:, 3] = tint[:, 3] if tint.shape[1] > 3 else 0
        limb = self.limbs(v) if part is None else np.tile(np.array(part, float), (len(v), 1))
        self.pieces.append((v, n, np.tile([fur, gloss], (len(v), 1)) if np.isscalar(fur) else np.stack([fur(v), np.full(len(v), gloss)], 1), limb, color, f))

    def ball(self, at, r, code, part, gloss=1.0, both=True):
        for s in (1, -1) if both else (1,):
            c = np.array(at) * [s, 1, 1]
            self.add(lambda p: ell(p, c, (r,) * 3), c - r * 1.4, c + r * 1.4, r * 0.55, 0, gloss, flat(code), part)

    def build(self):
        out, base = [[] for _ in range(6)], 0
        for v, n, m, l, c, f in self.pieces:
            for o, a in zip(out, (v, n, m, l, c, f + base)):
                o.append(a)
            base += len(v)
        return [np.concatenate(o) for o in out]


def flat(code, extra=0.0):
    return lambda v: np.tile([*rgb(code), extra], (len(v), 1))


def limbs(neck, legs, hips, tail=None, wing=None):
    """Membre de chaque sommet. neck = (base, tête, rayon, début du mouvement) ; legs = volumes avant et arrière."""
    def of(v):
        m, out = mirror(v), np.zeros((len(v), 2))
        a, b = np.array(neck[0]), np.array(neck[1])
        t = ((v - a) @ (b - a)) / ((b - a) @ (b - a))
        w = ramp(0.0, 1.0, t)
        out[:, 0], out[:, 1] = np.where(w > 0, HEAD, 0), w
        for shape, hip, left in zip(legs, hips, (FRONT_L, BACK_L)):
            near = ramp(0.035 * hip, -0.005, shape(m)) if left else 0
            k = near * ramp(hip, hip * 0.62, v[:, 1])
            mine = (k > 0.001) & (v[:, 1] < hip) & (out[:, 1] < 0.3)
            out[mine, 0] = np.where(v[mine, 0] < 0, left, left + 1)
            out[mine, 1] = k[mine]
        if tail:
            shape, top, low = tail
            mine = shape(v) < 0.012
            out[mine, 0], out[mine, 1] = TAIL, ramp(top, low, v[mine, 1])
        return out
    return of


# ----- Vache -----
def cow():
    c = Animal(1.3)
    front = lambda m: join(0.05, cap(m, (0.16, 0.92, -0.42), (0.175, 0.58, -0.40), 0.14, 0.085), cap(m, (0.175, 0.58, -0.40), (0.175, 0.36, -0.42), 0.075, 0.060), cap(m, (0.175, 0.36, -0.425), (0.175, 0.12, -0.41), 0.054, 0.038), ell(m, (0.175, 0.10, -0.415), (0.050, 0.045, 0.052)))
    back = lambda m: join(0.05, cap(m, (0.15, 0.98, 0.52), (0.19, 0.70, 0.44), 0.20, 0.125), cap(m, (0.19, 0.70, 0.45), (0.185, 0.44, 0.665), 0.105, 0.055), cap(m, (0.185, 0.44, 0.665), (0.185, 0.12, 0.615), 0.055, 0.040), ell(m, (0.185, 0.10, 0.605), (0.052, 0.045, 0.054)))
    tail = lambda p: join(0.02, path(p, [(0, 1.24, 0.74), (0, 1.14, 0.87), (0, 0.62, 0.90)], 0.034, 0.018, 0.02), ell(p, (0, 0.50, 0.90), (0.045, 0.14, 0.045)))

    def body(p):
        m = mirror(p)
        d = join(0.14, ell(p, (0, 0.97, -0.36), (0.255, 0.37, 0.40)), ell(p, (0, 0.93, 0.12), (0.325, 0.36, 0.56)), ell(m, (0.11, 1.03, 0.56), (0.19, 0.27, 0.27)))
        d = fuse(d, cap(p, (0, 1.24, -0.42), (0, 1.235, 0.66), 0.085, 0.080), 0.08)
        d = fuse(d, ell(m, (0.205, 1.18, 0.47), (0.065, 0.05, 0.07)), 0.07)                       # hanches
        d = fuse(d, ell(m, (0.16, 1.05, -0.42), (0.11, 0.24, 0.15)), 0.09)                        # épaules
        d = fuse(d, cap(p, (0, 1.10, -0.60), (0, 1.22, -1.02), 0.205, 0.135), 0.12)
        d = fuse(d, cap(p, (0, 0.80, -0.62), (0, 1.02, -1.00), 0.060, 0.045), 0.10)               # fanon
        d = fuse(d, ell(p, (0, 0.62, 0.40), (0.135, 0.11, 0.17)), 0.05)
        d = fuse(d, ell(np.stack([m[..., 0], p[..., 1], np.abs(p[..., 2] - 0.40)], -1), (0.055, 0.51, 0.055), (0.018, 0.045, 0.018)), 0.02)
        return np.minimum(join(0.07, d, front(m), back(m)), tail(p))

    def head(p):
        m = mirror(p)
        d = join(0.07, cap(p, (0, 1.19, -0.92), (0, 1.25, -1.06), 0.150, 0.130), ell(p, (0, 1.285, -1.11), (0.130, 0.130, 0.140)), cap(p, (0, 1.25, -1.17), (0, 1.075, -1.44), 0.108, 0.080))
        d = fuse(d, ell(p, (0, 1.045, -1.475), (0.098, 0.074, 0.062)), 0.04)                      # mufle
        d = fuse(d, cap(p, (0, 1.10, -1.18), (0, 1.00, -1.42), 0.070, 0.055), 0.05)
        d = fuse(d, ell(m, (0.105, 1.285, -1.195), (0.032, 0.026, 0.040)), 0.03)                  # paupières
        d = carve(d, ell(m, (0.048, 1.065, -1.535), (0.017, 0.014, 0.022)), 0.01)
        d = carve(d, cap(m, (0, 0.995, -1.535), (0.09, 1.02, -1.42), 0.006), 0.012)
        ear = carve(ell(m, (0.225, 1.300, -1.045), (0.125, 0.055, 0.030)), ell(m, (0.245, 1.300, -1.085), (0.095, 0.036, 0.030)), 0.012)
        return fuse(fuse(d, ear, 0.02), ell(p, (0, 1.415, -1.10), (0.075, 0.045, 0.06)), 0.04)

    white, pink, hoof = rgb("e9e2d6"), rgb("c9988a"), rgb("3a322c")

    def coat(v):
        out = np.tile([*white, 1.0], (len(v), 1))
        muzzle = ramp(-1.40, -1.47, v[:, 2])[:, None]
        udder = (ramp(0.67, 0.60, v[:, 1]) * ramp(0.16, 0.12, np.abs(v[:, 0])) * (np.abs(v[:, 2] - 0.4) < 0.24))[:, None]
        low = ramp(0.105, 0.075, v[:, 1])[:, None]
        for k, tone in ((muzzle, pink), (udder, pink), (low, hoof)):
            out[:, :3] = out[:, :3] * (1 - k) + tone * k
            out[:, 3] *= 1 - k[:, 0]
        out[:, 3] *= ramp(0.30, 0.55, v[:, 1])
        # Liste blanche sur le chanfrein.
        out[:, 3] *= 1 - ramp(-1.10, -1.20, v[:, 2]) * ramp(0.075, 0.045, np.abs(v[:, 0]))
        return out
    c.coat = coat
    c.limbs = limbs(((0, 1.05, -0.52), (0, 1.22, -1.0)), (front, back), (0.88, 0.92), (tail, 1.2, 0.5))
    fur = lambda v: 1 - np.maximum(ramp(-1.42, -1.47, v[:, 2]), ramp(0.105, 0.075, v[:, 1]))
    c.add(body, (-0.46, -0.02, -1.0), (0.46, 1.42, 1.02), 0.038, fur)
    c.add(head, (-0.42, 0.90, -1.60), (0.42, 1.52, -0.86), 0.021, fur, 0.1)
    c.add(lambda p: path(mirror(p), [(0.085, 1.395, -1.085), (0.175, 1.445, -1.09), (0.215, 1.545, -1.14)], 0.030, 0.006, 0.02), (-0.27, 1.33, -1.2), (0.27, 1.6, -1.02), 0.014, 0, 0.35, flat("b9a98a"), (HEAD, 1))
    c.ball((0.116, 1.283, -1.205), 0.025, "120c08", (HEAD, 1))
    return c


# ----- Mouton -----
def sheep():
    c = Animal(0.7)
    front = lambda m: join(0.02, cap(m, (0.095, 0.40, -0.23), (0.095, 0.24, -0.225), 0.055, 0.032), cap(m, (0.095, 0.24, -0.225), (0.095, 0.06, -0.22), 0.028, 0.022), ell(m, (0.095, 0.03, -0.23), (0.028, 0.032, 0.036)))
    back = lambda m: join(0.02, cap(m, (0.105, 0.44, 0.26), (0.105, 0.28, 0.24), 0.080, 0.045), cap(m, (0.105, 0.28, 0.24), (0.105, 0.20, 0.30), 0.040, 0.026), cap(m, (0.105, 0.20, 0.30), (0.105, 0.06, 0.28), 0.026, 0.022), ell(m, (0.105, 0.03, 0.27), (0.028, 0.032, 0.036)))
    tail = lambda p: ell(p, (0, 0.48, 0.44), (0.045, 0.10, 0.045))

    def fleece(p):
        d = join(0.09, ell(p, (0, 0.52, -0.18), (0.185, 0.215, 0.22)), ell(p, (0, 0.52, 0.08), (0.215, 0.225, 0.30)), ell(p, (0, 0.53, 0.24), (0.185, 0.205, 0.18)))
        d = fuse(d, cap(p, (0, 0.62, -0.30), (0, 0.72, -0.44), 0.125, 0.095), 0.07)
        d = fuse(d, ell(p, (0, 0.815, -0.455), (0.066, 0.045, 0.07)), 0.04)
        return fuse(d, tail(p), 0.03) + lumps(p, 0.22, 0.014)

    def bare(p):
        m = mirror(p)
        d = join(0.035, cap(p, (0, 0.70, -0.40), (0, 0.76, -0.47), 0.072, 0.066), ell(p, (0, 0.770, -0.49), (0.062, 0.064, 0.075)), cap(p, (0, 0.750, -0.53), (0, 0.675, -0.645), 0.049, 0.034))
        d = fuse(d, ell(p, (0, 0.662, -0.660), (0.034, 0.028, 0.024)), 0.018)
        d = fuse(d, ell(m, (0.050, 0.775, -0.535), (0.016, 0.013, 0.020)), 0.015)
        d = carve(d, ell(m, (0.014, 0.668, -0.684), (0.005, 0.009, 0.008)), 0.004)
        d = fuse(d, ell(m, (0.112, 0.765, -0.455), (0.062, 0.026, 0.016)), 0.012)
        return np.minimum(d, np.minimum(front(m), back(m)))

    face, hoof = rgb("4a3f38"), rgb("241e1a")

    def coat(v):
        k = ramp(0.06, 0.045, v[:, 1])[:, None]
        return np.concatenate([face * (1 - k) + hoof * k, np.zeros((len(v), 1))], 1)
    c.limbs = limbs(((0, 0.58, -0.24), (0, 0.74, -0.44)), (front, back), (0.38, 0.42), (tail, 0.55, 0.40))
    c.add(fleece, (-0.28, 0.24, -0.60), (0.28, 0.92, 0.56), 0.0235, 1, 0, flat("ddd3bf", 1))
    c.add(bare, (-0.20, -0.02, -0.72), (0.20, 0.88, 0.40), 0.0125, 0.55, 0.05, coat)
    c.ball((0.056, 0.774, -0.545), 0.012, "140f0a", (HEAD, 1))
    return c


# ----- Cochon -----
def pig():
    c = Animal(0.65)
    front = lambda m: join(0.03, cap(m, (0.115, 0.36, -0.27), (0.120, 0.18, -0.265), 0.088, 0.048), cap(m, (0.120, 0.18, -0.265), (0.120, 0.06, -0.265), 0.041, 0.034), ell(m, (0.120, 0.03, -0.275), (0.038, 0.032, 0.044)))
    back = lambda m: join(0.03, cap(m, (0.115, 0.40, 0.30), (0.125, 0.23, 0.27), 0.125, 0.068), cap(m, (0.125, 0.23, 0.27), (0.125, 0.16, 0.325), 0.058, 0.040), cap(m, (0.125, 0.16, 0.325), (0.125, 0.06, 0.31), 0.040, 0.034), ell(m, (0.125, 0.03, 0.30), (0.038, 0.032, 0.044)))
    curl = [(np.sin(a) * 0.028, 0.50 + np.cos(a) * 0.028 - 0.02, 0.475 + a * 0.011) for a in np.linspace(0, 7.5, 12)]
    tail = lambda p: path(p, curl, 0.013, 0.006, 0.006)

    def body(p):
        m = mirror(p)
        d = join(0.10, ell(p, (0, 0.405, -0.20), (0.195, 0.215, 0.27)), ell(p, (0, 0.390, 0.06), (0.215, 0.225, 0.36)), ell(m, (0.055, 0.43, 0.29), (0.150, 0.195, 0.19)))
        d = fuse(d, cap(p, (0, 0.44, -0.36), (0, 0.46, -0.50), 0.165, 0.130), 0.08)
        return np.minimum(join(0.045, d, front(m), back(m)), tail(p))

    def head(p):
        m = mirror(p)
        d = join(0.05, ell(p, (0, 0.465, -0.50), (0.130, 0.130, 0.13)), cap(p, (0, 0.440, -0.58), (0, 0.395, -0.725), 0.090, 0.058))
        d = fuse(d, ell(m, (0.070, 0.385, -0.56), (0.055, 0.060, 0.085)), 0.04)
        d = fuse(d, cap(p, (0, 0.392, -0.735), (0, 0.388, -0.765), 0.056, 0.058), 0.012)          # groin
        d = carve(d, ell(m, (0.021, 0.390, -0.826), (0.011, 0.016, 0.022)), 0.005)
        d = carve(d, cap(m, (0, 0.338, -0.74), (0.062, 0.355, -0.62), 0.005), 0.010)
        d = fuse(d, ell(m, (0.075, 0.500, -0.605), (0.020, 0.015, 0.022)), 0.02)
        ear = lambda k: ell(m, (0.105 + k, 0.575, -0.545 - k), (0.062, 0.075, 0.018))
        return fuse(d, carve(ear(0), ell(m, (0.107, 0.570, -0.570), (0.046, 0.058, 0.018)), 0.006), 0.018)

    skin, snout, hoof = rgb("cf9a86"), rgb("bf7a6c"), rgb("55443a")

    def coat(v):
        out = np.tile([*skin, 0.0], (len(v), 1))
        for k, tone in ((ramp(-0.735, -0.76, v[:, 2]), snout), (ramp(0.055, 0.035, v[:, 1]), hoof)):
            out[:, :3] = out[:, :3] * (1 - k[:, None]) + tone * k[:, None]
        out[:, 3] = ramp(0.22, 0.36, v[:, 1]) * ramp(-0.62, -0.5, v[:, 2])
        return out
    c.coat = coat
    c.limbs = limbs(((0, 0.42, -0.28), (0, 0.45, -0.48)), (front, back), (0.33, 0.36), (tail, 0.55, 0.47))
    c.add(body, (-0.28, -0.02, -0.68), (0.28, 0.68, 0.62), 0.0225, 0.45, 0.08)
    c.add(head, (-0.22, 0.28, -0.84), (0.22, 0.70, -0.42), 0.0145, 0.40, 0.10)
    c.ball((0.083, 0.492, -0.622), 0.0125, "1c120d", (HEAD, 1))
    return c


# ----- Poule -----
def hen():
    c = Animal(0.4)
    none = lambda m: np.full(m.shape[:-1], 9.0)
    leg = lambda m: join(0.006, cap(m, (0.045, 0.16, 0.02), (0.045, 0.085, 0.030), 0.026, 0.011), cap(m, (0.045, 0.085, 0.030), (0.045, 0.015, 0.012), 0.0085, 0.0085),
                         *[cap(m, (0.045, 0.012, 0.012), (0.045 + np.sin(a) * 0.052, 0.006, 0.012 - np.cos(a) * 0.052), 0.0075, 0.004) for a in (-0.55, 0, 0.55, 3.14)])

    def body(p):
        m = mirror(p)
        d = join(0.05, ell(p, (0, 0.225, -0.035), (0.092, 0.095, 0.115)), ell(p, (0, 0.235, 0.055), (0.078, 0.080, 0.12)))
        d = fuse(d, cap(p, (0, 0.265, -0.09), (0, 0.375, -0.135), 0.066, 0.036), 0.045)
        for i, (x, y, z) in enumerate(((0.012, 0.395, 0.205), (0.030, 0.365, 0.235), (0.045, 0.325, 0.245), (0.020, 0.300, 0.235))):
            d = fuse(d, cap(m, (0.010 + i * 0.006, 0.255, 0.105), (x, y, z), 0.028, 0.014), 0.018)
        d = fuse(d, ell(m, (0.048, 0.165, 0.02), (0.036, 0.045, 0.042)), 0.02)
        return d

    wing = lambda p: join(0.015, ell(mirror(p), (0.086, 0.245, 0.005), (0.020, 0.062, 0.095)), cap(mirror(p), (0.088, 0.245, 0.05), (0.066, 0.215, 0.145), 0.028, 0.008))
    head = lambda p: join(0.014, cap(p, (0, 0.355, -0.128), (0, 0.392, -0.142), 0.037, 0.032), ell(p, (0, 0.408, -0.152), (0.030, 0.031, 0.037)))

    def comb(p):
        d = join(0.008, *[ell(p, (0, 0.438 + h, z), (0.0055, 0.013 + h, 0.0095)) for z, h in ((-0.178, 0.0), (-0.163, 0.006), (-0.147, 0.008), (-0.131, 0.003))])
        return np.minimum(d, join(0.006, ell(mirror(p), (0.011, 0.378, -0.178), (0.006, 0.017, 0.009)), ell(mirror(p), (0.029, 0.405, -0.160), (0.0035, 0.011, 0.012))))

    body_tone, neck_tone, tail_tone = rgb("8a4a22"), rgb("b8702e"), rgb("241a16")

    def coat(v):
        k = ramp(0.27, 0.34, v[:, 1]) * ramp(0.02, -0.06, v[:, 2])
        out = body_tone * (1 - k[:, None]) + neck_tone * k[:, None]
        t = ramp(0.13, 0.19, v[:, 2])[:, None]
        return np.concatenate([out * (1 - t) + tail_tone * t, np.ones((len(v), 1))], 1)

    c.coat = coat
    c.limbs = limbs(((0, 0.27, -0.07), (0, 0.37, -0.13)), (none, none), (0.1, 0.1))
    c.add(body, (-0.12, 0.10, -0.20), (0.12, 0.44, 0.28), 0.0125)
    c.add(wing, (-0.13, 0.15, -0.12), (0.13, 0.33, 0.18), 0.0095)
    v, n, m, l, col, f = c.pieces[-1]
    l[:, 0], l[:, 1] = WING, ramp(0.31, 0.22, v[:, 1])
    c.add(head, (-0.05, 0.31, -0.20), (0.05, 0.46, -0.08), 0.0068)
    c.add(comb, (-0.04, 0.34, -0.20), (0.04, 0.48, -0.11), 0.0042, 0, 0.2, flat("a8241c"), (HEAD, 1))
    c.add(lambda p: cap(p, (0, 0.404, -0.180), (0, 0.396, -0.212), 0.0125, 0.002), (-0.02, 0.38, -0.225), (0.02, 0.42, -0.165), 0.0045, 0, 0.3, flat("c79a4a"), (HEAD, 1))
    c.add(lambda p: leg(mirror(p)), (-0.12, -0.01, -0.06), (0.12, 0.20, 0.09), 0.0062, 0, 0.1, flat("b98a3c"))
    v, n, m, l, col, f = c.pieces[-1]
    l[:, 0], l[:, 1] = np.where(v[:, 0] < 0, BACK_L, BACK_R), ramp(0.17, 0.12, v[:, 1])
    c.ball((0.0265, 0.413, -0.164), 0.0062, "150c06", (HEAD, 1))
    return c


# ----- Lapin -----
def rabbit():
    c = Animal(0.25)
    front = lambda m: join(0.01, cap(m, (0.030, 0.095, -0.075), (0.030, 0.015, -0.085), 0.021, 0.0125), ell(m, (0.030, 0.012, -0.095), (0.013, 0.012, 0.022)))
    back = lambda m: join(0.015, ell(m, (0.048, 0.075, 0.070), (0.034, 0.055, 0.060)), cap(m, (0.052, 0.030, 0.090), (0.052, 0.014, 0.010), 0.018, 0.0125))

    def body(p):
        m = mirror(p)
        d = join(0.04, ell(p, (0, 0.110, 0.045), (0.066, 0.075, 0.090)), ell(p, (0, 0.105, -0.045), (0.047, 0.056, 0.070)), cap(p, (0, 0.125, -0.085), (0, 0.155, -0.115), 0.040, 0.034))
        return join(0.018, d, front(m), back(m), ell(p, (0, 0.110, 0.140), (0.022, 0.024, 0.020)))

    def head(p):
        m = mirror(p)
        d = join(0.018, cap(p, (0, 0.145, -0.10), (0, 0.160, -0.12), 0.033, 0.034), ell(p, (0, 0.172, -0.135), (0.033, 0.034, 0.042)), ell(p, (0, 0.160, -0.170), (0.021, 0.020, 0.021)))
        ear = carve(cap(m, (0.014, 0.195, -0.115), (0.030, 0.285, -0.090), 0.0125, 0.0105), cap(m, (0.017, 0.210, -0.130), (0.031, 0.275, -0.107), 0.008, 0.007), 0.004)
        return fuse(d, ear, 0.008)

    brown, pale, white = rgb("8a7458"), rgb("b7a487"), rgb("e6dfd2")

    def coat(v):
        k = ramp(0.09, 0.03, v[:, 1])[:, None]
        out = brown * (1 - k) + pale * k
        t = (ramp(0.125, 0.140, v[:, 2]) * ramp(0.15, 0.13, v[:, 1]))[:, None]
        return np.concatenate([out * (1 - t) + white * t, np.zeros((len(v), 1))], 1)
    c.coat = coat
    c.limbs = limbs(((0, 0.115, -0.07), (0, 0.15, -0.11)), (front, back), (0.085, 0.085))
    c.add(body, (-0.10, -0.01, -0.16), (0.10, 0.21, 0.18), 0.0085)
    c.add(head, (-0.06, 0.09, -0.21), (0.06, 0.31, -0.06), 0.0058)
    c.ball((0.0285, 0.180, -0.146), 0.0075, "120b07", (HEAD, 1))
    c.ball((0, 0.166, -0.1905), 0.0045, "8a5a50", (HEAD, 1), 0.3, False)
    return c


# ----- Cerf -----
def deer(antlers):
    c = Animal(1.05)
    front = lambda m: join(0.03, cap(m, (0.095, 0.80, -0.32), (0.100, 0.54, -0.315), 0.090, 0.046), cap(m, (0.100, 0.54, -0.315), (0.100, 0.34, -0.325), 0.040, 0.029), cap(m, (0.100, 0.34, -0.325), (0.100, 0.075, -0.315), 0.025, 0.019), ell(m, (0.100, 0.035, -0.33), (0.026, 0.036, 0.040)))
    back = lambda m: join(0.03, cap(m, (0.090, 0.84, 0.34), (0.110, 0.62, 0.30), 0.135, 0.082), cap(m, (0.110, 0.62, 0.30), (0.110, 0.415, 0.465), 0.066, 0.031), cap(m, (0.110, 0.415, 0.465), (0.110, 0.075, 0.420), 0.030, 0.020), ell(m, (0.110, 0.035, 0.405), (0.026, 0.036, 0.040)))
    tail = lambda p: ell(p, (0, 0.86, 0.52), (0.032, 0.075, 0.030))

    def body(p):
        m = mirror(p)
        d = join(0.09, ell(p, (0, 0.80, -0.26), (0.150, 0.205, 0.25)), ell(p, (0, 0.815, 0.05), (0.160, 0.175, 0.33)), ell(m, (0.055, 0.865, 0.32), (0.115, 0.155, 0.18)))
        d = fuse(d, cap(p, (0, 0.90, -0.40), (0, 1.22, -0.61), 0.122, 0.070), 0.09)
        return join(0.03, d, front(m), back(m), tail(p))

    def head(p):
        m = mirror(p)
        d = join(0.035, cap(p, (0, 1.17, -0.575), (0, 1.25, -0.64), 0.077, 0.070), ell(p, (0, 1.275, -0.68), (0.066, 0.068, 0.085)), cap(p, (0, 1.255, -0.735), (0, 1.185, -0.875), 0.050, 0.033))
        d = fuse(d, ell(p, (0, 1.178, -0.892), (0.034, 0.029, 0.026)), 0.016)
        d = fuse(d, ell(m, (0.054, 1.285, -0.728), (0.018, 0.015, 0.024)), 0.016)
        ear = carve(ell(m, (0.135, 1.335, -0.630), (0.085, 0.036, 0.020)), ell(m, (0.145, 1.337, -0.655), (0.066, 0.025, 0.018)), 0.006)
        return fuse(d, ear, 0.012)

    red, pale, nose, hoof, white = rgb("8d5e38"), rgb("c8ab84"), rgb("1c1613"), rgb("2b221c"), rgb("ddd0b8")

    def coat(v):
        out = np.tile(red, (len(v), 1))
        rump = ramp(0.40, 0.47, v[:, 2]) * ramp(0.66, 0.76, v[:, 1]) * ramp(0.12, 0.08, np.abs(v[:, 0]))
        throat = ramp(-0.70, -0.76, v[:, 2]) * ramp(1.20, 1.16, v[:, 1] + (v[:, 2] + 0.8) * -0.3)
        belly = ramp(0.68, 0.61, v[:, 1]) * (np.abs(v[:, 0]) < 0.10) * (np.abs(v[:, 2]) < 0.26)
        for k, tone in ((belly, pale), (throat, pale), (rump, white), (ramp(-0.885, -0.90, v[:, 2]), nose), (ramp(0.06, 0.04, v[:, 1]), hoof)):
            out = out * (1 - k[:, None]) + tone * k[:, None]
        # Dos plus sombre.
        return np.concatenate([out * (1 - 0.25 * ramp(0.93, 1.0, v[:, 1]) * (v[:, 2] > -0.45))[:, None], np.zeros((len(v), 1))], 1)
    c.coat = coat
    c.limbs = limbs(((0, 0.86, -0.32), (0, 1.20, -0.60)), (front, back), (0.76, 0.78), (tail, 0.93, 0.80))
    c.add(body, (-0.27, -0.02, -0.74), (0.27, 1.32, 0.62), 0.0265)
    c.add(head, (-0.25, 1.05, -0.95), (0.25, 1.42, -0.52), 0.0155, lambda v: 1 - ramp(-0.885, -0.90, v[:, 2]), 0.08)
    c.ball((0.0605, 1.283, -0.737), 0.0145, "0f0a07", (HEAD, 1))
    if antlers:
        beam = [(0.035, 1.335, -0.665), (0.110, 1.460, -0.590), (0.215, 1.600, -0.560), (0.235, 1.760, -0.635)]
        tines = [((0.062, 1.380, -0.640), (0.085, 1.455, -0.765)), ((0.150, 1.515, -0.575), (0.150, 1.620, -0.700)), ((0.220, 1.625, -0.570), (0.300, 1.735, -0.530)), ((0.228, 1.695, -0.603), (0.170, 1.800, -0.590))]
        c.add(lambda p: join(0.012, path(mirror(p), beam, 0.021, 0.006, 0.01), *[cap(mirror(p), a, b, 0.013, 0.004) for a, b in tines]), (-0.33, 1.30, -0.80), (0.33, 1.84, -0.49), 0.0115, 0, 0.15, flat("8f7556"), (HEAD, 1))
    return c


def write(animals, file="animaux.glb"):
    views, accessors, meshes, nodes, data = [], [], [], [], b""
    for name, animal in animals.items():
        v, n, uv, limb, color, f = animal.build()
        limb = limb * [1 / 8, 1]
        ref = []
        for array, kind, component in ((v.astype("<f4"), "VEC3", 5126), (n.astype("<f4"), "VEC3", 5126), (uv.astype("<f4"), "VEC2", 5126), (limb.astype("<f4"), "VEC2", 5126), (np.clip(color, 0, 1).astype("<f4"), "VEC4", 5126), (f.astype("<u4").reshape(-1), "SCALAR", 5125)):
            views.append({"buffer": 0, "byteOffset": len(data), "byteLength": array.nbytes})
            acc = {"bufferView": len(views) - 1, "componentType": component, "type": kind, "count": len(array)}
            if not ref:
                acc |= {"min": array.min(0).tolist(), "max": array.max(0).tolist()}
            accessors.append(acc)
            ref.append(len(accessors) - 1)
            data += array.tobytes()
        meshes.append({"name": name, "primitives": [{"attributes": dict(zip(("POSITION", "NORMAL", "TEXCOORD_0", "TEXCOORD_1", "COLOR_0"), ref)), "indices": ref[5]}]})
        nodes.append({"name": name, "mesh": len(meshes) - 1})
        print(name, len(v), "sommets,", len(f), "triangles")
    js = json.dumps({"asset": {"version": "2.0", "generator": "tools/animaux.py"}, "scene": 0, "scenes": [{"nodes": list(range(len(nodes)))}],
                     "nodes": nodes, "meshes": meshes, "accessors": accessors, "bufferViews": views, "buffers": [{"byteLength": len(data)}]}).encode()
    js += b" " * (-len(js) % 4)
    with open(os.path.join(OUT, file), "wb") as out:
        out.write(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(data)) + struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(data), 0x004E4942) + data)


def paint(size=512):
    """Quatre motifs qui se répètent : R poil ras, G toison bouclée, B plumes, A grandes taches."""
    r = np.random.default_rng(4)
    fy, fx = np.meshgrid(np.fft.fftfreq(size) * size, np.fft.fftfreq(size) * size, indexing="ij")

    def noise(sx, sy, low=0.0):
        """Bruit filtré, donc sans raccord : plus sx est grand, plus le détail est fin en largeur."""
        keep = np.exp(-(fx / sx) ** 2 - (fy / sy) ** 2) * (np.hypot(fx, fy) >= low)
        a = np.fft.ifft2(np.fft.fft2(r.normal(size=(size, size))) * keep).real
        return a / a.std()
    norm = lambda a, k=0.22: np.clip(0.5 + a * k, 0, 1)
    fur = norm(noise(120, 9, 3) * 0.8 + noise(50, 5, 2) * 0.6)
    curls = 1 - np.clip(np.abs(noise(26, 26, 9)) * 0.9, 0, 1)
    wool = np.clip(0.92 - curls * 0.55 + noise(110, 110) * 0.06, 0, 1)
    y, x = np.meshgrid(np.arange(size) / size, np.arange(size) / size, indexing="ij")
    rows, cols, feather = 16, 12, np.zeros((size, size))
    for shift in (1, 0):                                                                       # chaque rang recouvre le suivant
        row = np.floor(y * rows + shift)
        u = (x * cols + 0.5 * (row % 2)) % 1 - 0.5
        t = y * rows + shift - row + (1 - shift)
        edge = np.sqrt(np.clip(1 - (u * 1.7) ** 2, 0, 1)) * 0.9 + 0.55 - t
        shade = 0.45 + 0.5 * np.clip(edge * 1.6, 0, 1) - 0.18 * (np.abs(u) < 0.03)
        feather = np.where(edge > 0, shade, feather)
    feather = np.clip(feather * (0.85 + 0.3 * fur), 0, 1)
    blots = norm(noise(3.2, 3.2, 1) + 0.18 * noise(14, 14, 4), 0.25)
    Image.fromarray((np.dstack([fur, wool, feather, blots]) * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "pelage.png"))


if __name__ == "__main__":
    write({"vache": cow(), "mouton": sheep(), "cochon": pig(), "poule": hen(), "lapin": rabbit(), "cerf": deer(True), "biche": deer(False)})
    paint()
