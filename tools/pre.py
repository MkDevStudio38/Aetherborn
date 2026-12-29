#!/usr/bin/env python3
"""Prépare la prairie en qualité ultra : assets/textures/pre.png, et la couche « herbe » de sol_relief.png. À lancer après tools/relief.py.

pre.png : photo de gazon raccordable de 1024 px. RVB = couleur autour du gris moyen, A = hauteur.
Le grain le plus fin de la photo est fondu : sous de vrais brins, il ne ferait que du bruit.

Usage : tools/pre.py DOSSIER_LEAFY_GRASS
Photo CC0 : voir assets/textures/SOURCES.md. Prérequis : pip install numpy pillow scipy
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from textures import OUT, neutral  # noqa: E402

N = 1024


def load(name, mode="RGB"):
    return np.asarray(Image.open(os.path.join(sys.argv[1], name)).convert(mode), np.float32) / 255


def blur(a, s):
    return np.dstack([gaussian_filter(a[..., c], s, mode="wrap") for c in range(a.shape[2])])


def main():
    photo, slope = load("leafy_grass_diff_1k.jpg"), blur(load("leafy_grass_nor_gl_1k.jpg") * 2 - 1, 1.6)
    # Les feuilles mortes de la photo virent au rouge sur un pré : on garde leur clarté, et une part de leur teinte seulement.
    color = neutral(blur(photo, 0.9), 0.5, 0.85, 1.15, 0.4)
    light = gaussian_filter(color.mean(-1), 2.5, mode="wrap")
    height = np.clip(0.5 + (light - light.mean()) * 2.2, 0, 1)
    Image.fromarray((np.dstack([color, height]) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, "pre.png"))
    path = os.path.join(OUT, "sol_relief.png")
    sheet = np.asarray(Image.open(path)).copy()
    size = np.sqrt((slope ** 2).sum(-1)) + 1e-6
    # La photo donne V vers le haut ; sol_relief.png le compte vers le bas.
    sheet[:N] = (np.clip(np.dstack([slope[..., 0] / size * 0.5 + 0.5, -slope[..., 1] / size * 0.5 + 0.5, np.full((N, N), 0.95), 0.6 + 0.4 * height]), 0, 1) * 255 + 0.5).astype(np.uint8)
    Image.fromarray(sheet).save(path)


if __name__ == "__main__":
    main()
