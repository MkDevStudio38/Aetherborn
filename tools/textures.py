#!/usr/bin/env python3
"""Prépare les textures du jeu (assets/textures). Résultat identique à chaque lancement.

sol.png     cinq carrés raccordables de 1024 px, l'un sous l'autre : herbe, terre, roche, sable, neige.
            RVB = couleur autour du gris moyen, A = hauteur (relief et mélange des matières).
decor.png   planche de 4 x 4 cases de 512 px pour les objets : couleur autour du gris dans RVB, découpe dans A.
eau.png     vaguelettes raccordables.
ciel.png    vapeur raccordable pour les nuages.
La teinte vient toujours des sommets du modèle : une même texture sert à tous les biomes.

Terre, roche, sable, neige, écorce, tissu, métal et bois viennent de photos CC0 (voir assets/textures/SOURCES.md).
Usage : tools/textures.py DOSSIER_DES_PHOTOS
Prérequis : pip install numpy pillow
"""
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "textures")
PHOTOS = sys.argv[1] if len(sys.argv) > 1 else "."
rng = np.random.default_rng(7)
random.seed(7)


def noise(n, beta, lo=1, hi=None):
    """Bruit raccordable, filtré en fréquence (beta élevé = plus doux), ramené à 0..1."""
    f = np.fft.fftfreq(n) * n
    r = np.hypot(*np.meshgrid(f, f))
    amp = np.where(r >= lo, 1 / np.maximum(r, 1) ** beta, 0)
    if hi:
        amp = amp * (r <= hi)
    a = np.fft.ifft2(np.fft.fft2(rng.standard_normal((n, n))) * amp).real
    return norm(a)


def norm(a):
    lo, hi = np.percentile(a, [0.5, 99.5])
    return np.clip((a - lo) / (hi - lo), 0, 1)


def voronoi(n, count):
    """Distances aux deux germes les plus proches et numéro du germe, raccordables."""
    g = max(1, int(math.sqrt(count)))
    cell = n / g
    pts = (np.stack(np.meshgrid(np.arange(g), np.arange(g)), -1) + rng.random((g, g, 2)) * 0.9 + 0.05) * cell
    y, x = np.mgrid[0:n, 0:n].astype(np.float32)
    ci, cj = (x // cell).astype(int), (y // cell).astype(int)
    d1, d2, who = np.full((n, n), 1e9, np.float32), np.full((n, n), 1e9, np.float32), np.zeros((n, n), int)
    for dj in range(-2, 3):
        for di in range(-2, 3):
            i, j = ci + di, cj + dj
            p = pts[j % g, i % g]
            px, py = p[..., 0] + (i - i % g) * cell, p[..., 1] + (j - j % g) * cell
            d = np.hypot(x - px, y - py).astype(np.float32)
            near = d < d1
            d2 = np.where(near, d1, np.minimum(d2, d))
            who = np.where(near, (j % g) * g + i % g, who)
            d1 = np.where(near, d, d1)
    return d1 / cell, d2 / cell, who, g * g


def relief(h, strength):
    """Ombrage doux d'une hauteur, lumière en haut à gauche."""
    gx, gy = np.roll(h, -1, 1) - np.roll(h, 1, 1), np.roll(h, -1, 0) - np.roll(h, 1, 0)
    return -(gx + gy) * strength


def photo(name, size, gray=False):
    """Photo CC0 réduite à la taille voulue, valeurs 0..1."""
    im = Image.open(os.path.join(PHOTOS, name)).convert("L" if gray else "RGB")
    side = min(im.size)
    return np.asarray(im.crop((0, 0, side, side)).resize((size, size), Image.LANCZOS), np.float32) / 255


def lowpass(a, cutoff):
    """Flou raccordable, par fréquence."""
    n = a.shape[0]
    f = np.fft.fftfreq(n) * n
    keep = np.exp(-(np.hypot(*np.meshgrid(f, f)) / cutoff) ** 2)
    if a.ndim == 2:
        return np.fft.ifft2(np.fft.fft2(a) * keep).real
    return np.stack([lowpass(a[..., c], cutoff) for c in range(a.shape[2])], -1)


def neutral(rgb, mean=0.5, flatten=0.0, contrast=1.0, chroma=1.0):
    """Ramène une photo autour d'un gris moyen : la teinte des sommets donnera la couleur.

    flatten efface les grandes taches, qui trahiraient la répétition du carreau."""
    base = rgb.mean((0, 1), keepdims=True)
    if flatten:
        base = base * (1 - flatten) + lowpass(rgb, 3) * flatten
    ratio = rgb / np.maximum(base, 0.02)
    light = ratio.mean(-1, keepdims=True)
    ratio = light + (ratio - light) * chroma
    out = 1 + (ratio - 1) * contrast
    return np.clip(out / out.mean((0, 1), keepdims=True) * mean, 0, 1)


def grass(n):
    """Gazon vu de dessus : des dizaines de milliers de brins fins, du plus enfoui au plus éclairé."""
    m = n * 2
    im = Image.new("RGBA", (m, m), (52, 46, 34, 0))
    d = ImageDraw.Draw(im)
    patch, dry = noise(256, 1.4, 2, 12), noise(256, 1.2, 3, 20)
    total = 52000
    for k in range(total):
        t = k / total
        x, y = random.random() * m, random.random() * m
        px, py = int(x / m * 256), int(y / m * 256)
        a = random.gauss(-math.pi / 2 + (patch[py, px] - 0.5) * 3.2, 0.8)
        length, w = random.uniform(26, 78), random.uniform(1.6, 3.6)
        light = (0.32 + 0.68 * t ** 0.8) * random.uniform(0.8, 1.15) * (0.86 + 0.28 * patch[py, px])
        if random.random() < 0.05 + 0.16 * dry[py, px] ** 2:
            tint = (182, 158, 96)            # brin sec
        else:
            tint = (random.randint(104, 142), random.randint(132, 156), random.randint(56, 88))
        bend = random.uniform(-0.6, 0.6)
        mx, my = x + math.cos(a) * length * 0.55, y + math.sin(a) * length * 0.55
        tx, ty = mx + math.cos(a + bend) * length * 0.45, my + math.sin(a + bend) * length * 0.45
        nx, ny = -math.sin(a) * w, math.cos(a) * w
        low = tuple(int(min(c * light * 0.72, 255)) for c in tint) + (int(200 * t),)
        high = tuple(int(min(c * light * 1.08, 255)) for c in tint) + (int(60 + 195 * t),)
        for ox in (-m, 0, m):
            for oy in (-m, 0, m):
                if -90 < x + ox < m + 90 and -90 < y + oy < m + 90:
                    d.polygon([(x - nx + ox, y - ny + oy), (mx - nx * .8 + ox, my - ny * .8 + oy), (mx + nx * .8 + ox, my + ny * .8 + oy), (x + nx + ox, y + ny + oy)], fill=low)
                    d.polygon([(mx - nx * .8 + ox, my - ny * .8 + oy), (tx + ox, ty + oy), (mx + nx * .8 + ox, my + ny * .8 + oy)], fill=high)
    a = np.asarray(im.reduce(2), np.float32) / 255
    return a[..., :3], a[..., 3]


def grain(n):
    y, x = np.mgrid[0:n, 0:n] / n * math.tau
    bend = (noise(n, 1.8, 1, 9) - 0.5) * 9
    ripple = 0.5 + 0.5 * np.sin(x * 3 + y * 15 + bend)
    ripple = ripple ** 1.6
    return np.clip(0.42 + 0.17 * ripple + 0.16 * noise(n, 1.3, 2) + 0.13 * (noise(n, 0.15, 60) - 0.5), 0, 1)


# ----- Planche du décor -----

S, SS = 512, 2


def card():
    im = Image.new("RGBA", (S * SS, S * SS), (90, 90, 90, 0))
    return im, ImageDraw.Draw(im)


def shade(v, warm=0.0):
    """Gris v (0..255) tiré vers le jaune (warm > 0) ou vers le bleu."""
    return tuple(int(np.clip(v * k, 0, 255)) for k in (1 + 0.22 * warm, 1 + 0.05 * warm, 1 - 0.38 * warm)) + (255,)


def leaf(d, x, y, a, length, width, v, warm):
    """Feuille ombrée : une moitié claire, une moitié sombre, nervure pâle."""
    pts = leaf_shape(x, y, a, length, width)
    d.polygon(pts, fill=shade(v, warm))
    d.polygon(pts[:7], fill=shade(v * 0.78, warm))
    d.line([(x, y), (x + math.cos(a) * length * 0.94, y + math.sin(a) * length * 0.94)], fill=shade(min(v * 1.25, 250), warm + 0.2), width=2)


def leaf_shape(cx, cy, a, length, width):
    pts = []
    for t in np.linspace(0, 1, 7):
        pts.append((cx + math.cos(a) * length * t - math.sin(a) * width * math.sin(math.pi * t ** 0.8), cy + math.sin(a) * length * t + math.cos(a) * width * math.sin(math.pi * t ** 0.8)))
    for t in np.linspace(1, 0, 7):
        pts.append((cx + math.cos(a) * length * t + math.sin(a) * width * math.sin(math.pi * t ** 0.8), cy + math.sin(a) * length * t - math.cos(a) * width * math.sin(math.pi * t ** 0.8)))
    return pts


def leaves():
    """Extrémité de branche : des rameaux qui s'écartent du centre, chacun couvert de petites feuilles."""
    im, d = card()
    n, c = S * SS, S * SS / 2
    twigs = []
    for k in range(34):
        # Rameaux principaux depuis le centre, puis des rameaux secondaires qui comblent le pourtour.
        a0 = k * 2.39996 + random.uniform(-0.3, 0.3)
        out = 0 if k < 10 else c * random.uniform(0.2, 0.5)
        twigs.append((c + math.cos(a0) * out, c + math.sin(a0) * out, a0 + (0 if k < 10 else random.uniform(-0.7, 0.7)), (c * 0.93 - out) * random.uniform(0.7, 1.0)))
    for layer in range(3):
        for x, y, a, reach in twigs:
            a += random.uniform(-0.2, 0.2)
            steps = max(5, int(reach / 30))
            for i in range(steps):
                t = i / steps
                a += random.gauss(0, 0.10)
                nx, ny = x + math.cos(a) * reach / steps, y + math.sin(a) * reach / steps
                if layer == 0:
                    d.line([(x, y), (nx, ny)], fill=shade(62, 0.5), width=max(2, int(9 * (1 - t))))
                x, y = nx, ny
                for side in (-1, 1, random.choice((-1, 1))):
                    b = a + side * random.uniform(0.4, 1.4)
                    L = random.uniform(40, 62) * (1 - 0.25 * t)
                    if math.hypot(x + math.cos(b) * L - c, y + math.sin(b) * L - c) > c * 0.97:
                        continue
                    v = (74 + 44 * layer + 34 * t) * random.uniform(0.82, 1.18) * (1.1 - 0.22 * y / n)
                    leaf(d, x, y, b, L, L * random.uniform(0.2, 0.27), v, random.gauss(0.05, 0.28))
    return im


def needles():
    """Branche de sapin : la base en haut de la case, la pointe en bas."""
    im, d = card()
    n, c = S * SS, S * SS / 2

    def sprig(x, y, a, length, v):
        ex, ey = x + math.cos(a) * length, y + math.sin(a) * length
        d.line([(x, y), (ex, ey)], fill=shade(v * 0.6, 0.6), width=5)
        for i in range(int(length / 4.2)):
            t = i * 4.2 / length
            for side in (-1, 1):
                b = a + side * random.uniform(0.55, 1.0)
                L = random.uniform(26, 40) * (1 - 0.45 * t)
                sx, sy = x + (ex - x) * t, y + (ey - y) * t
                d.line([(sx, sy), (np.clip(sx + math.cos(b) * L, 4, n - 4), np.clip(sy + math.sin(b) * L, 4, n - 4))], fill=shade(v * random.uniform(0.7, 1.25), random.gauss(0, 0.2)), width=3)

    d.line([(c, 0), (c, n * 0.93)], fill=shade(58, 0.6), width=11)
    for layer in range(2):
        for k in range(26):
            t = k / 25
            for side in (-1, 1):
                L = (0.46 * (1 - t) ** 0.8 + 0.07) * n * random.uniform(0.8, 1.02)
                sprig(c, n * 0.90 * t, math.pi / 2 - side * random.uniform(0.75, 1.05), L, 84 + 52 * layer + 26 * t)
    return im


def tuft():
    im, d = card()
    n = S * SS
    for k in range(120):
        t = k / 120
        x = n * random.uniform(0.10, 0.90)
        h = n * random.uniform(0.35, 0.97) * (1 - abs(x / n - 0.5) * 0.8)
        lean = (x / n - 0.5) * 0.5 * n + random.uniform(-70, 70)
        w = random.uniform(3.5, 7.5)
        tx = min(max(x + lean, 8), n - 8)
        warm = 0.9 if random.random() < 0.12 else random.gauss(0.05, 0.2)
        base = 92 + 50 * t
        mid = (x + lean * 0.3, n - h * 0.55)
        d.polygon([(x - w, n), (mid[0] - w * 0.8, mid[1]), (mid[0] + w * 0.8, mid[1]), (x + w, n)], fill=shade(base, warm))
        d.polygon([(x, n), (mid[0], mid[1]), (mid[0] + w * 0.8, mid[1]), (x + w, n)], fill=shade(base * 0.84, warm))
        d.polygon([(mid[0] - w * 0.8, mid[1]), (tx, n - h), (mid[0] + w * 0.8, mid[1])], fill=shade(base * 1.22, warm + 0.12))
        if random.random() < 0.14:           # épi
            for j in range(9):
                d.ellipse([tx - 5 + random.uniform(-4, 4), n - h + j * 9, tx + 5 + random.uniform(-4, 4), n - h + j * 9 + 13], fill=shade(150 + random.uniform(-20, 20), 0.8))
    return im


def frond():
    im, d = card()
    n, c = S * SS, S * SS / 2
    d.line([(c, n), (c, n * 0.05)], fill=shade(84, 0.5), width=8)
    for k in range(34):
        t = k / 33
        y = n * (0.97 - 0.88 * t)
        L = n * 0.44 * math.sin(math.pi * (0.15 + 0.8 * t)) + 12
        for side in (-1, 1):
            a = -math.pi / 2 + side * (1.12 + random.uniform(-0.06, 0.06))
            v = 104 + 46 * t + random.uniform(-14, 14) + 10 * side
            # Chaque penne porte ses propres folioles.
            parts = int(L / 17)
            for i in range(parts):
                u = i / parts
                bx, by = c + math.cos(a) * L * u, y + math.sin(a) * L * u
                for s in (-1, 1):
                    leaf(d, bx, by, a + s * 0.85, 30 * (1 - 0.55 * u), 7, v * random.uniform(0.88, 1.12), random.gauss(0.05, 0.2))
    return im


def vine():
    im, d = card()
    n = S * SS
    for s in range(16):
        x = n * random.uniform(0.06, 0.94)
        end = n * random.uniform(0.5, 0.97)
        y = 0
        while y < end:
            leaf(d, x, y, math.pi / 2 + random.uniform(-0.8, 0.8), 40, 8, random.uniform(80, 190), random.gauss(0.1, 0.25))
            x += random.uniform(-3, 3)
            y += 11
    return im


def flower():
    im, d = card()
    c = S * SS / 2
    for k in range(7):
        a = k * math.tau / 7
        d.polygon(leaf_shape(c, c, a, c * 0.94, c * 0.27), fill=shade(200 + (k % 2) * 28))
    d.ellipse([c - 60, c - 60, c + 60, c + 60], fill=shade(120, 0.8))
    return im


def solid(a):
    """Case pleine, ramenée à la clarté 0,6 que le shader prend pour neutre."""
    if a.ndim == 2:
        a = np.repeat(a[..., None], 3, -1)
    v = (np.clip(a + 0.6 - a.mean(), 0, 1) * 255).astype(np.uint8)
    return Image.fromarray(v, "RGB").convert("RGBA")


def tiles():
    n = S
    y, x = np.mgrid[0:n, 0:n] / n * math.tau
    wob = (noise(n, 1.5, 1, 12) - 0.5) * 5
    birch = 0.70 + 0.16 * (noise(n, 1.2, 2) - 0.5) + 0.08 * (noise(n, 0.4, 20) - 0.5)
    birch_im = Image.fromarray((birch * 255).astype(np.uint8))
    d = ImageDraw.Draw(birch_im)
    for _ in range(70):
        bx, by, bw = random.randint(0, n), random.randint(6, n - 6), random.randint(12, 130)
        for o in (-n, 0, n):
            d.ellipse([bx + o, by, bx + bw + o, by + random.randint(3, 9)], fill=random.randint(45, 105))
    leather = 0.5 + 0.22 * (noise(n, 1.0, 4) - 0.5) + relief(noise(n, 1.1, 14), 0.5) + 0.05 * (noise(n, 0.2, 60) - 0.5)
    hair = 0.5 + 0.26 * (0.5 + 0.5 * np.sin(x * 46 + wob * 1.5)) * (0.5 + 0.5 * noise(n, 1, 2)) + 0.16 * (noise(n, 0.9, 3) - 0.5)
    skin = 0.6 + 0.07 * (noise(n, 1.5, 2) - 0.5) + 0.05 * (noise(n, 0.2, 50) - 0.5)
    cloth = np.tile(photo("Fabric026_2K-JPG/Fabric026_2K_Color.jpg", n // 4), (4, 4, 1))
    pic = lambda name, **k: solid(neutral(photo(name, n), 0.6, **k))
    return {
        "plain": solid(np.full((n, n), 0.6)), "birch": solid(np.asarray(birch_im.filter(ImageFilter.GaussianBlur(0.7)), np.float32) / 255),
        "bark": pic("bark_brown_02_2k_jpg/bark_brown_02_diff_2k.jpg", flatten=0.5, contrast=1.1, chroma=0.7),
        "rock": pic("rock_05_2k_jpg/rock_05_diff_2k.jpg", flatten=0.3, contrast=1.3, chroma=0.6),
        "cloth": solid(neutral(cloth, 0.6, contrast=0.55, chroma=0.3)), "leather": solid(leather), "hair": solid(hair),
        "metal": pic("Metal009_2K-JPG/Metal009_2K_Color.jpg", contrast=1.6, chroma=0.4),
        "wood": pic("Wood027_2K-JPG/Wood027_2K_Color.jpg", contrast=0.9, chroma=0.5), "skin": solid(skin),
    }


def ground():
    """Les cinq matières du sol, dans l'ordre des couches lues par terrain.gdshader."""
    n = 1024
    blades, high = grass(n)
    soil = photo("forrest_ground_03_2k_jpg/forrest_ground_03_diff_2k.jpg", n)
    stone = photo("rock_05_2k_jpg/rock_05_diff_2k.jpg", n)
    dune = photo("sandstone_cracks_2k_jpg/sandstone_cracks_diff_2k.jpg", n)
    snow = photo("Snow003_2K-JPG/Snow003_2K_Color.jpg", n)
    ripples = grain(n)
    fine = noise(n, 0.15, 60)[..., None]
    sand = neutral(dune, contrast=0.35, flatten=0.8) * (0.72 + 0.56 * ripples[..., None]) * (0.94 + 0.12 * fine)
    layers = [
        (neutral(blades, contrast=0.72, flatten=0.4), high),
        (neutral(soil, contrast=1.15, flatten=0.7, chroma=0.8), norm(soil.mean(-1) - lowpass(soil.mean(-1), 8))),
        (neutral(stone, contrast=1.3, flatten=0.6, chroma=0.7), photo("rock_05_2k_jpg/rock_05_disp_2k.jpg", n, True)),
        (neutral(sand), ripples),
        (neutral(snow, contrast=0.45, flatten=0.6), photo("Snow003_2K-JPG/Snow003_2K_Displacement.jpg", n, True)),
    ]
    # Hauteur adoucie : c'est elle qui incline la lumière, un détail trop fin scintillerait.
    return np.concatenate([np.dstack([rgb, norm(lowpass(h, c))]) for (rgb, h), c in zip(layers, (120, 150, 150, 60, 60))], 0)


def main():
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray((ground() * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "sol.png"))

    t = tiles()
    # L'ordre est celui de l'énumération Tex dans src/Art/MeshKit.cs.
    order = [t["plain"], t["bark"], t["birch"], t["rock"], leaves(), needles(), tuft(), frond(), t["cloth"], t["leather"], t["hair"], t["metal"], t["wood"], flower(), vine(), t["skin"]]
    sheet = Image.new("RGBA", (S * 4, S * 4), (90, 90, 90, 0))
    for i, im in enumerate(order):
        sheet.paste(im.resize((S, S), Image.LANCZOS), (i % 4 * S, i // 4 * S))
    sheet.save(os.path.join(OUT, "decor.png"))

    w = 256
    h = norm(noise(w, 1.7, 2, 14) + 0.5 * noise(w, 1.2, 6, 40))
    gx, gy = np.roll(h, -1, 1) - np.roll(h, 1, 1), np.roll(h, -1, 0) - np.roll(h, 1, 0)
    k = 0.5 / max(abs(gx).max(), abs(gy).max())
    water = np.stack([gx * k + 0.5, gy * k + 0.5, h], -1)
    Image.fromarray((water * 255).astype(np.uint8), "RGB").save(os.path.join(OUT, "eau.png"))

    # Vapeur : R masses des cumulus, V voiles étirés, B bourgeonnement des bords.
    n = 512
    puffs = 1 - np.abs(noise(n, 1.1, 4) * 2 - 1)
    mass = norm(noise(n, 1.9, 2, 40) * 0.8 + lowpass(puffs, 40) * 0.35)
    air = np.stack([mass, noise(n, 1.5, 2), norm(noise(n, 1.0, 5) * 0.6 + puffs * 0.4)], -1)
    Image.fromarray((air * 255).astype(np.uint8), "RGB").save(os.path.join(OUT, "ciel.png"))


if __name__ == "__main__":
    main()
