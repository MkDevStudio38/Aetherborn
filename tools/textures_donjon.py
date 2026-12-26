#!/usr/bin/env python3
"""Prépare assets/textures/donjon.png : 1024 px, raccordable, un motif par canal.

R mur en pierres de taille, V dallage, B voûte en moellons, A mousse et salissures.
Chaque pierre reçoit son propre morceau de photo de roche (CC0, voir assets/textures/SOURCES.md).
La teinte vient du donjon (voir shaders/donjon.gdshader).

Usage : tools/textures_donjon.py DOSSIER_DES_PHOTOS
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from textures import OUT, lowpass, noise, norm, photo, voronoi  # noqa: E402

rng = np.random.default_rng(11)
N = 1024


def even(name):
    """Photo de roche en gris, débarrassée de ses grandes taches, moyenne 1."""
    a = photo(name, N, True)
    return np.clip(a / np.maximum(lowpass(a, 4), 0.05), 0.2, 2.2)


ROCK, MOSSY = even("rock_05_2k_jpg/rock_05_diff_2k.jpg"), even("mossy_rock_2k_jpg/mossy_rock_diff_2k.jpg")


def wrap_edt(mask):
    d = distance_transform_edt(np.tile(mask, (3, 3)))
    return d[N:2 * N, N:2 * N]


def stones(who, joint, soft, slope):
    """Habille un plan de pierres numérotées : joint creux et terreux, arêtes usées, une face photo par pierre."""
    seam = np.zeros((N, N), bool)
    for axis in (0, 1):
        seam |= who != np.roll(who, 1, axis)
    edge = wrap_edt(~seam) - joint * (0.5 + 1.1 * noise(N, 1.1, 6))
    count = who.max() + 1
    y, x = np.mgrid[0:N, 0:N]
    ox, oy, turn = rng.integers(0, N, count)[who], rng.integers(0, N, count)[who], (rng.random(count) < 0.5)[who]
    sx, sy = np.where(turn, y, x), np.where(turn, x, y)
    face = np.where((rng.random(count) < 0.6)[who], ROCK[(sy + oy) % N, (sx + ox) % N], MOSSY[(sy + oy) % N, (sx + ox) % N])
    tone = (0.84 + 0.32 * rng.random(count))[who]
    # Chaque face est un peu de travers : elle prend la lumière différemment d'un bord à l'autre.
    height = np.clip(edge / soft, 0, 1) ** 0.6 + face * 0.10
    height = gaussian_filter(height, 1.2, mode="wrap")
    gy, gx = np.roll(height, -1, 0) - np.roll(height, 1, 0), np.roll(height, -1, 1) - np.roll(height, 1, 1)
    light = np.clip(1 + (gy * 1.0 + gx * 0.35) * slope, 0.45, 1.5)
    hollow = 0.42 + 0.58 * np.clip(edge / (soft * 1.6), 0, 1) ** 0.5
    mortar = 0.44 * MOSSY * (0.7 + 0.6 * noise(N, 0.8, 8))
    keep = np.clip(edge / 3 + 0.5, 0, 1)
    a = mortar * (1 - keep) + face * tone * light * hollow * keep
    a = a * (0.86 + 0.28 * noise(N, 1.6, 2, 12))                         # coulures et grandes zones sombres
    return np.clip(0.5 + (a / a.mean() - 1) * 0.42, 0, 1)


def blocks(rows, cols):
    """Rangs de hauteurs inégales, joints décalés, bords cassés."""
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    x = x + (noise(N, 1.7, 2, 60) - 0.5) * 14 + (noise(N, 0.9, 30) - 0.5) * 7
    y = y + (noise(N, 1.7, 2, 60) - 0.5) * 14 + (noise(N, 0.9, 30) - 0.5) * 7
    h = 1 + rng.random(rows) * 0.7
    tops = np.concatenate([[0], np.cumsum(h) / h.sum()]) * N
    r = np.clip(np.searchsorted(tops, y % N, "right") - 1, 0, rows - 1)
    who = np.zeros((N, N), int)
    for k in range(rows):
        w = 1 + rng.random(cols) * 0.9
        cuts = np.concatenate([[0], np.cumsum(w) / w.sum()]) * N
        c = np.clip(np.searchsorted(cuts, (x + rng.random() * N) % N, "right") - 1, 0, cols - 1)
        who = np.where(r == k, k * cols + c, who)
    return who


def moss():
    m = noise(N, 1.3, 2)
    return np.clip(norm(m) * 1.3 - 0.35 + 0.35 * (MOSSY - 1), 0, 1)


if __name__ == "__main__":
    a = np.stack([stones(blocks(7, 4), 3.2, 15, 2.6), stones(blocks(5, 4), 3.0, 11, 1.8), stones(voronoi(N, 150)[2], 4.0, 18, 2.8), moss()], -1)
    Image.fromarray((a * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "donjon.png"))
