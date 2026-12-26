#!/usr/bin/env python3
"""Prépare assets/textures/village.png : huit carrés raccordables de 512 px, l'un sous l'autre.

0 crépi, 1 planches, 2 chaume, 3 pierres maçonnées, 4 bardeaux, 5 poutre, 6 toile rayée, 7 fer.
Couleur autour du gris moyen : la teinte vient des sommets du modèle (voir shaders/village.gdshader).
Les matières viennent de photos CC0 (voir assets/textures/SOURCES.md) ; le chaume est dessiné brin par brin.

Usage : tools/textures_village.py DOSSIER_DES_PHOTOS
Prérequis : pip install numpy pillow scipy
"""
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import gaussian_filter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from textures import OUT, neutral, noise, photo  # noqa: E402
import textures_donjon as masonry  # noqa: E402

N = 512
rng = np.random.default_rng(23)
random.seed(23)
WOOD, BARE = "Wood027_2K-JPG/Wood027_2K_Color.jpg", "brown_planks_04_2k_jpg/brown_planks_04_diff_2k.jpg"


def gray3(a):
    return np.repeat(np.clip(a, 0, 1)[..., None], 3, -1)


def warm(a, k):
    """Écart de teinte léger : clair vers le jaune, sombre vers le brun."""
    return np.clip(a[..., None] * np.array([1 + k, 1, 1 - 1.4 * k]), 0, 1)


def plaster():
    """Crépi à la chaux : grain fin, coups de taloche, lézardes et taches de pluie."""
    fine = neutral(photo("sandstone_cracks_2k_jpg/sandstone_cracks_diff_2k.jpg", N), 0.5, 0.95, 0.5, 0.3)
    trowel = gaussian_filter(noise(N, 1.1, 4, 60), (1, 3), mode="wrap")
    a = fine * (0.86 + 0.2 * trowel + 0.14 * noise(N, 1.8, 1, 10))[..., None]
    return np.clip(a / a.mean() * 0.56, 0, 1)


def wood(name):
    return photo(name, N, True) / photo(name, N, True).mean()


def planks(count=6):
    """Planches verticales : chacune prend un autre morceau de la photo, avec sa teinte et ses clous."""
    grain = wood(WOOD).T                                   # fil du bois à la verticale
    y, x = np.mgrid[0:N, 0:N]
    w = N / count
    k = (x // w).astype(int)
    shift = rng.integers(0, N, count)
    a = grain[(y + shift[k]) % N, (x + shift[::-1][k]) % N]
    a = 1 + (a - 1) * 1.5
    a = a * (0.8 + 0.38 * rng.random(count))[k]
    u = np.minimum(x % w, w - x % w)
    a = a * (0.18 + 0.82 * np.clip((u - 0.8) / 3.2, 0, 1) ** 0.7) * (0.9 + 0.2 * noise(N, 1.5, 2, 20))
    for i in range(count):
        for ny in (0.07, 0.57):
            for side in (0.25, 0.75):
                a = a * (1 - 0.65 * np.exp(-(np.hypot(x - (i + side) * w, y - ny * N) / 2.6) ** 2))
    return warm(a / a.mean() * 0.5, 0.05)


def beam():
    grain = wood(WOOD).T
    a = 1 + (np.roll(grain, 90, 0) - 1) * 2.1
    a = a * (0.85 + 0.3 * noise(N, 1.2, 2, 24))
    return warm(a / a.mean() * 0.5, 0.06)


def thatch():
    """Chaume : trois rangs de paille qui se recouvrent, l'ombre sous chaque rang."""
    m = N * 2
    im = Image.new("RGB", (m, m), (40, 34, 24))
    d = ImageDraw.Draw(im)
    rows = 3
    step = m / rows
    for r in range(rows * 2 + 1, -2, -1):                     # du bas vers le haut : le rang du dessus recouvre
        low = r * step / 1 - step * rows * 0.5
        for layer in range(3):
            for _ in range(900):
                x, L = random.uniform(0, m), step * random.uniform(1.0, 1.35)
                end = low + random.gauss(0, step * 0.045) + step * 0.06 * layer
                lean = random.gauss(0, 16)
                v = random.gauss(104 + 26 * layer, 24)
                c = (int(np.clip(v * 1.08, 0, 255)), int(np.clip(v * 0.98, 0, 255)), int(np.clip(v * 0.76, 0, 255)))
                for ox in (-m, 0, m):
                    if -40 < x + ox < m + 40:
                        d.line([(x + ox, end - L), (x + ox + lean, end)], fill=c, width=random.choice((2, 3, 3, 4)))
    a = np.asarray(im.resize((N, N), Image.LANCZOS), np.float32) / 255
    y = (np.mgrid[0:N, 0:N][0] / N * rows + 0.5 + (noise(N, 0.8, 6, 90) - 0.5) * 0.16) % 1
    # Le bout des pailles accroche la lumière, juste dessous c'est l'ombre.
    lip = 0.84 + 0.24 * y ** 1.5 - 0.26 * np.exp(-(y / 0.12) ** 2)
    a = a * (lip * (0.85 + 0.3 * noise(N, 1.5, 2, 16)))[..., None]
    return np.clip(a / a.mean() * 0.5, 0, 1)


def shingles(rows=6, cols=6):
    """Bardeaux de bois fendus, en rangs décalés, bords inégaux."""
    grain = wood(BARE)
    y, x = np.mgrid[0:N, 0:N]
    h, w = N / rows, N / cols
    out = np.zeros((N, N), np.float32)
    for r in range(rows):
        inrow = (y // h).astype(int) == r
        xs = (x + (r % 2) * w / 2 + r * 7) % N
        c = (xs // w).astype(int) % cols
        drop, tone = rng.random(cols) * 0.16, 0.72 + 0.5 * rng.random(cols)
        sx, sy = rng.integers(0, N, cols), rng.integers(0, N, cols)
        v = (y - r * h) / h
        u = np.minimum(xs % w, w - xs % w)
        # Fil du bois dans le sens de la pente.
        face = 1 + (grain.T[(y + sy[c]) % N, (x + sx[c]) % N] - 1) * 1.1
        a = face * tone[c] * (0.62 + 0.5 * v) * (0.25 + 0.75 * np.clip((u - 0.6) / 3, 0, 1))
        end = 1 - drop[c]
        a = np.where(v > end, a * 0.35, np.where(v > end - 0.05, a * 1.22, a))
        out = np.where(inrow, a, out)
    out = out * (0.84 + 0.32 * noise(N, 1.4, 2, 20))
    return warm(out / out.mean() * 0.5, 0.03)


def stone():
    a = masonry.stones(masonry.voronoi(masonry.N, 90)[2], 4.0, 20, 2.4)
    im = Image.fromarray((a * 255).astype(np.uint8)).resize((N, N), Image.LANCZOS)
    a = np.asarray(im, np.float32) / 255
    # Mortier clair entre les moellons.
    return warm(np.clip(a / a.mean() * 0.5, 0, 1), 0.02)


def cloth():
    """Toile de marché : bandes écrues et bandes teintes (la bande écrue est marquée par un bleu plus fort)."""
    weave = photo("Fabric026_2K-JPG/Fabric026_2K_Color.jpg", N, True)
    weave = 1 + (weave / weave.mean() - 1) * 0.8
    x = np.mgrid[0:N, 0:N][1] / N
    band = gaussian_filter(((x * 4) % 1 < 0.5).astype(np.float32), (0, 1), mode="wrap")
    a = weave * (0.88 + 0.24 * noise(N, 1.5, 2, 12)) * 0.5
    return np.clip(np.stack([a * (1 - band) + a * 1.0 * band, a, np.where(band > 0.5, 1.0, 0.0)], -1), 0, 1)


def iron():
    a = photo("Metal009_2K-JPG/Metal009_2K_Color.jpg", N, True)
    rock = photo("rock_05_2k_jpg/rock_05_diff_2k.jpg", N, True)
    a = a / a.mean() * (0.7 + 0.6 * rock / rock.mean() * 0.5)
    return gray3(a / a.mean() * 0.5)


if __name__ == "__main__":
    layers = [plaster(), planks(), thatch(), stone(), shingles(), beam(), cloth(), iron()]
    a = (np.concatenate(layers, 0) * 255).astype(np.uint8)
    Image.fromarray(a, "RGB").save(os.path.join(OUT, "village.png"))
