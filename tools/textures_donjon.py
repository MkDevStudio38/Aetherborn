#!/usr/bin/env python3
"""Dessine assets/textures/donjon.png : 1024 px, raccordable, un motif par canal.

R mur en pierres de taille, V dallage, B voûte en moellons, A mousse et salissures.
La teinte vient du donjon (voir shaders/donjon.gdshader).
"""
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from textures import OUT, level, noise, norm, relief, rock, voronoi  # noqa: E402

rng = np.random.default_rng(11)
N = 1024


def blocks(rows, cols, joint, stagger, rough):
    """Pierres taillées aux bords irréguliers, bombées, séparées par un joint creux."""
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    x = x + (noise(N, 1.6, 2, 40) - 0.5) * 16 + (noise(N, 0.8, 30) - 0.5) * 5
    y = y + (noise(N, 1.6, 2, 40) - 0.5) * 16 + (noise(N, 0.8, 30) - 0.5) * 5
    h, w = N / rows, N / cols
    r = np.floor(y / h).astype(int) % rows
    shift = np.where(stagger, (r % 2) * 0.5 + (rng.random(rows) * 0.24)[r], 0) * w
    c = np.floor((x + shift) / w).astype(int) % cols
    u, v = ((x + shift) % w), (y % h)
    edge = np.minimum(np.minimum(u, w - u), np.minimum(v, h - v))
    face = np.clip((edge - joint) / 13, 0, 1)
    dome = np.sqrt(np.clip(face, 0, 1))
    tone = rng.random((rows, cols))[r, c]
    stone = rock(N)
    bump = dome * 1.0 + rough * noise(N, 1.1, 6)
    out = 0.30 + 0.26 * dome + 0.16 * (tone - 0.5) + relief(bump, 0.9) * 0.55 + 0.34 * (stone - stone.mean()) * face
    return np.clip(np.where(edge < joint, 0.17 + 0.1 * stone, out), 0, 1)


def rubble():
    d1, d2, who, count = voronoi(N, 170)
    face = np.clip((d2 - d1) * 5, 0, 1)
    stone = rock(N)
    return np.clip(0.2 + 0.36 * np.sqrt(face) + 0.2 * (rng.random(count)[who] - 0.5) + relief(np.sqrt(face), 0.5) * 0.5 + 0.3 * (stone - stone.mean()), 0, 1)


def moss():
    m = noise(N, 1.3, 2)
    return np.clip(norm(m) * 1.3 - 0.35 + 0.35 * (noise(N, 0.5, 40) - 0.5), 0, 1)


if __name__ == "__main__":
    a = np.stack([level(blocks(8, 4, 5, True, 0.5)), level(blocks(5, 5, 6, True, 0.35)), level(rubble()), moss()], -1)
    Image.fromarray((a * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "donjon.png"))
