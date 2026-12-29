#!/usr/bin/env python3
"""Prépare les matières des villages en qualité ultra, dans le même ordre que village.png, en 1024 px.

village_riche.png    couleur autour du gris moyen dans RVB, bois refait : veines, nœuds et fentes de séchage.
village_relief.png   R, V = pente (normale), B = rugosité, A = creux que la lumière atteint mal.
La pente est calculée ici, sur des hauteurs non arrondies : la lire dans l'image finie donnerait des marches.

Usage : tools/village_riche.py DOSSIER_DES_PHOTOS DOSSIER_WOOD048
Photos CC0 : voir assets/textures/SOURCES.md. Prérequis : pip install numpy pillow scipy
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import textures_village as village  # noqa: E402
from textures import OUT, noise, photo  # noqa: E402

N = 1024
rng = np.random.default_rng(48)
y, x = np.mgrid[0:N, 0:N].astype(np.float32)


def blur(a, *s):
    return gaussian_filter(a, s if len(s) > 1 else s[0], mode="wrap")


def oak():
    """Bois veiné, fil à la verticale, et la même photo sans ses fibres les plus fines, pour le relief."""
    im = Image.open(os.path.join(sys.argv[2], "Wood048_1K-JPG_Color.jpg")).convert("L")
    a = np.asarray(im, np.float32).T / 255
    a = a / blur(a, 160)
    return blur(a, 0.8, 0.6)


GRAIN = oak()
TONE = photo("Wood027_2K-JPG/Wood027_2K_Color.jpg", N, True).T
TONE = blur(TONE / blur(TONE, 120), 3, 1.2)


def boards(count, cracks, knots, scale=1.0):
    """Planches verticales. Rend la clarté et la hauteur."""
    w = N / count
    k = np.clip(x // w, 0, count - 1).astype(int)
    u = x - k * w
    sway = np.zeros((N, N), np.float32)
    dark = np.zeros((N, N), np.float32)
    ring = np.zeros((N, N), np.float32)
    # Le fil contourne chaque nœud.
    for i in range(count):
        for _ in range(rng.poisson(knots)):
            cx, cy, r = (i + rng.uniform(0.25, 0.75)) * w, rng.uniform(0, N), rng.uniform(7, 13) * scale
            dx, dy = x - cx, (y - cy + N / 2) % N - N / 2
            d = np.hypot(dx, dy / 1.35)
            here = k == i
            sway += here * np.sign(dx) * r * 1.5 * np.exp(-(dy / (r * 5)) ** 2) * np.exp(-np.abs(dx) / (r * 3)) * np.clip(np.abs(dx) / r, 0, 1)
            dark = np.maximum(dark, here * np.clip(1.25 - d / r, 0, 1))
            ring += here * np.exp(-((d - r) / (r * 0.18)) ** 2) * 0.5
    sx, sy = rng.integers(0, N, count)[k], rng.integers(0, N, count)[k]
    flip = np.where(rng.random(count) < 0.5, -1, 1)[k]
    at = [(y * flip + sy) % N, ((x - sway) * 0.8 + sx) % N]
    face = map_coordinates(GRAIN, at, order=1, mode="wrap")
    soft = map_coordinates(TONE, at, order=1, mode="wrap")
    # Fentes de séchage : longues, fines, dans le fil, plus larges au milieu.
    split = np.zeros((N, N), np.float32)
    for i in range(count):
        for _ in range(rng.poisson(cracks)):
            cx, cy, half = (i + rng.uniform(0.14, 0.86)) * w, rng.uniform(0, N), rng.uniform(60, 260) * scale
            wide = rng.uniform(0.9, 3.2) * scale
            dy = (y - cy + N / 2) % N - N / 2
            t = np.clip(1 - np.abs(dy) / half, 0, 1)
            wander = np.interp(np.arange(N), np.arange(0, N + 1, 32), np.cumsum(rng.normal(0, 1.5, N // 32 + 1)))
            wander -= wander[0]
            line = cx + wander[np.abs(dy).astype(int) % N] * np.sign(dy) * 0.6
            split = np.maximum(split, (k == i) * (t > 0) * np.exp(-((x - sway * 0.5 - line) / (wide * t ** 0.6 + 0.3)) ** 2) * np.clip(t * 4, 0, 1))
    edge = np.minimum(u, w - u)
    gap = np.clip(1 - edge / 3.0, 0, 1) if count > 1 else np.zeros((N, N), np.float32)
    worn = np.clip(edge / 9.0, 0, 1) ** 0.6 if count > 1 else np.ones((N, N), np.float32)
    level = rng.uniform(0.84, 1.14, count)[k] if count > 1 else 1.0
    broad = 0.88 + 0.24 * noise(N, 1.7, 1, 8)
    tone = (1 + (face - 1) * 0.62) * (1 + (soft - 1) * 0.7) * level * broad
    tone *= (1 - 0.45 * dark) * (1 - 0.25 * ring) * (1 - 0.82 * split) * (0.72 + 0.28 * worn) * (1 - 0.85 * gap)
    height = blur((face - 1) * 1.1, 1.6, 1.0) - blur(split, 0.7) * 3.0 - gap * 4.0 + worn * 1.4 + dark * 0.35 - ring * 0.5
    return tone, height, np.clip(1 - split * 0.7 - gap * 0.8, 0, 1)


def shingles(rows=6, cols=6):
    """Bardeaux fendus, en rangs décalés, chacun taillé dans un autre morceau de bois."""
    h, w = N / rows, N / cols
    r = (y // h).astype(int)
    xs = (x + (r % 2) * w / 2 + r * 14) % N
    c = np.clip(xs // w, 0, cols - 1).astype(int)
    who = r * cols + c
    total = rows * cols
    v, u = (y - r * h) / h, np.minimum(xs % w, w - xs % w)
    face = map_coordinates(GRAIN, [(y + rng.integers(0, N, total)[who]) % N, (x + rng.integers(0, N, total)[who]) % N], order=1, mode="wrap")
    end = 1 - (rng.random(total) * 0.14)[who]
    side = np.clip(u / 5, 0, 1)
    below = np.clip((v - end) * h / 3, 0, 1)                      # sous le bout du bardeau : l'ombre du rang suivant
    tone = (1 + (face - 1) * 0.7) * rng.uniform(0.76, 1.2, total)[who] * (0.78 + 0.3 * v) * (0.35 + 0.65 * side) * (1 - 0.6 * below)
    height = blur((face - 1) * 1.2, 1.4) + v * 5 * (1 - below) + side * 2.0
    return tone, height, np.clip((0.4 + 0.6 * side) * (1 - 0.5 * below), 0, 1)


def pack(rgb, height, strength, rough, hollow):
    height = blur(height, 0.8)
    nx, ny = (np.roll(height, 1, 1) - np.roll(height, -1, 1)) * strength, (np.roll(height, 1, 0) - np.roll(height, -1, 0)) * strength
    size = np.sqrt(nx * nx + ny * ny + 1)
    return np.clip(rgb, 0, 1), np.clip(np.dstack([nx / size * 0.5 + 0.5, ny / size * 0.5 + 0.5, np.full((N, N), rough) if np.isscalar(rough) else rough, hollow]), 0, 1)


def wooden(parts, strength):
    tone, height, hollow = parts
    tone = tone / tone.mean() * 0.5
    # Les creux tirent vers le brun, les crêtes vers le miel.
    warm = np.clip(np.abs(tone - 0.5) * 0.14, 0, 0.05) + 0.012
    return pack(np.dstack([tone + warm, tone, tone - warm]), height, strength, np.clip(0.86 - (tone - 0.5) * 0.35, 0.6, 0.95), hollow)


def plain(name, strength, rough, soft=1.2, upscale=False):
    """Matière reprise de textures_village.py, en plus fin, et sans son grain le plus serré."""
    village.N = 512 if upscale else N
    a = getattr(village, name)()
    if upscale:
        big = np.dstack([a] * 1)
        a = np.asarray(Image.fromarray((np.tile(big, (3, 3, 1)) * 255).astype(np.uint8)).resize((3 * N, 3 * N), Image.BICUBIC), np.float32)[N:2 * N, N:2 * N] / 255
    gray = a[..., :2].mean(-1)
    a = np.dstack([blur(a[..., c], 0.7) for c in range(3)])
    return pack(a, blur(gray, soft) * 4, strength, rough, np.clip(0.55 + blur(gray, 3) * 0.9, 0, 1))


def main():
    layers = [
        plain("plaster", 1.2, 0.95, 2.0), wooden(boards(6, 1.6, 0.7), 1.0), plain("thatch", 1.0, 0.95, upscale=True), plain("stone", 1.6, 0.88, 1.6),
        wooden(shingles(), 0.9), wooden(boards(1, 13, 3.0, 1.7), 1.1), plain("cloth", 0.7, 0.95), plain("iron", 0.8, 0.55),
    ]
    for i, name in enumerate(("village_riche", "village_relief")):
        a = np.concatenate([layer[i] for layer in layers])
        Image.fromarray((a * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, name + ".png"))


if __name__ == "__main__":
    main()
