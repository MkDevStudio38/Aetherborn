#!/usr/bin/env python3
"""Prépare assets/textures/sol_relief.png, le relief du sol en qualité ultra. À lancer après tools/textures.py.

Cinq carrés de 1024 px, dans le même ordre que sol.png : herbe, terre, roche, sable, neige.
R, V = pente (normale), B = rugosité, A = creux que la lumière atteint mal.
La pente vient de la hauteur rangée dans sol.png, et des photos CC0 là où elles existent (assets/textures/SOURCES.md).

Usage : tools/relief.py DOSSIER_DES_PHOTOS
Prérequis : pip install numpy pillow
"""
import os
import sys

import numpy as np
from PIL import Image

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "textures")
N = 1024
# Force du relief, rugosité sans photo, photos (pente, rugosité, creux).
MATTERS = [
    (9, 0.9, None),
    (5, 0.95, ("forrest_ground_03_2k_jpg/forrest_ground_03_nor_2k.jpg", "forrest_ground_03_2k_jpg/forrest_ground_03_rough_2k.jpg", "forrest_ground_03_2k_jpg/forrest_ground_03_AO_2k.jpg")),
    (10, 0.8, ("rock_05_2k_jpg/rock_05_nor_2k.jpg", "rock_05_2k_jpg/rock_05_rough_2k.jpg", "rock_05_2k_jpg/rock_05_ao_2k.jpg")),
    (7, 0.85, None),
    (4, 0.6, ("Snow003_2K-JPG/Snow003_2K_Normal.jpg", "Snow003_2K-JPG/Snow003_2K_Roughness.jpg", None)),
]


def photo(folder, name, mode):
    return np.asarray(Image.open(os.path.join(folder, name)).convert(mode).resize((N, N), Image.LANCZOS), np.float32) / 255


def main(folder):
    ground = np.asarray(Image.open(os.path.join(OUT, "sol.png")), np.float32) / 255
    out = []
    for i, (strength, flat, photos) in enumerate(MATTERS):
        h = ground[i * N:(i + 1) * N, :, 3]
        nx = (np.roll(h, 1, 1) - np.roll(h, -1, 1)) * strength
        ny = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * strength
        rough, hollow = np.full((N, N), flat), np.clip(0.45 + h * 0.75, 0, 1)
        if photos:
            normal, roughness, occlusion = photos
            a = photo(folder, normal, "RGB") * 2 - 1
            nx, ny = nx * 0.5 + a[..., 0] * 1.4, ny * 0.5 - a[..., 1] * 1.4
            rough = photo(folder, roughness, "L")
            if occlusion:
                hollow = hollow * photo(folder, occlusion, "L")
        size = np.sqrt(nx * nx + ny * ny + 1)
        out.append(np.dstack([nx / size * 0.5 + 0.5, ny / size * 0.5 + 0.5, rough, hollow]))
    sheet = (np.clip(np.concatenate(out), 0, 1) * 255).astype(np.uint8)
    Image.fromarray(sheet, "RGBA").save(os.path.join(OUT, "sol_relief.png"))


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else ".")
