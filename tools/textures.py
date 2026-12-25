#!/usr/bin/env python3
"""Dessine les textures du jeu (assets/textures). Résultat identique à chaque lancement.

sol.png     1024 px, raccordable. Un matériau par canal : R herbe, V terre, B roche, A sable et neige.
decor.png   planche de 4 x 4 cases pour les objets : clair/sombre dans RVB, découpe dans A.
eau.png     vaguelettes raccordables.
La teinte vient toujours des sommets du modèle : une même texture sert à tous les biomes.
Prérequis : pip install numpy pillow
"""
import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "textures")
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


def grass(n):
    im = Image.new("L", (n, n), 92)
    d = ImageDraw.Draw(im)
    patch = noise(n, 1.6, 1, 10)
    total = 15000
    for k in range(total):
        x, y = random.random() * n, random.random() * n
        a = random.gauss(-math.pi / 2, 0.75)
        length, w = random.uniform(16, 40), random.uniform(2.2, 4.8)
        shade = 60 + 105 * (k / total) + 22 * (patch[int(y), int(x)] - 0.5) + random.uniform(-22, 22)
        bend = random.uniform(-0.5, 0.5)
        mx, my = x + math.cos(a) * length * 0.55, y + math.sin(a) * length * 0.55
        tx, ty = mx + math.cos(a + bend) * length * 0.45, my + math.sin(a + bend) * length * 0.45
        px, py = -math.sin(a) * w, math.cos(a) * w
        for ox in (-n, 0, n):
            for oy in (-n, 0, n):
                if -60 < x + ox < n + 60 and -60 < y + oy < n + 60:
                    q = [(x - px, y - py), (mx - px * .7, my - py * .7), (tx, ty), (mx + px * .7, my + py * .7), (x + px, y + py)]
                    d.polygon([(u + ox, v + oy) for u, v in q], fill=int(np.clip(shade, 20, 235)))
    return np.asarray(im.filter(ImageFilter.GaussianBlur(0.8)), np.float32) / 255


def dirt(n):
    base = 0.40 + 0.22 * noise(n, 1.0, 4) + 0.12 * (noise(n, 0.4, 40) - 0.5)
    d1, d2, who, count = voronoi(n, 420)
    size = rng.random(count)[who] * 0.42 - 0.08
    d1 = d1 + (noise(n, 1.0, 8) - 0.5) * 0.22          # contours irréguliers
    stone = np.clip((size - d1) * 14, 0, 1)
    dome = np.clip(1 - (d1 / np.maximum(size, 0.02)) ** 2, 0, 1)
    pebble = 0.50 + 0.10 * np.sqrt(dome) + relief(dome, 0.35) + 0.16 * (rng.random(count)[who] - 0.5)
    ring = np.clip(1 - np.abs(d1 - size - 0.04) * 16, 0, 1) * (size > 0.03)
    return np.clip(base * (1 - stone) + pebble * stone - 0.10 * ring * (1 - stone), 0, 1)


def rock(n):
    # Blocs fracturés à deux échelles, chacun avec son inclinaison, puis du grain.
    out = np.zeros((n, n), np.float32)
    warp = (noise(n, 1.5, 2) - 0.5) * 60
    for cells, weight in ((40, 0.62), (230, 0.3)):
        d1, d2, who, count = voronoi(n, cells)
        y, x = np.mgrid[0:n, 0:n]
        wx, wy = (x + warp.astype(int)) % n, (y + np.roll(warp, 200, 0).astype(int)) % n
        d1, d2, who = d1[wy, wx], d2[wy, wx], who[wy, wx]
        crack = np.clip((d2 - d1) * 6, 0, 1)
        out += weight * ((0.35 + 0.65 * rng.random(count)[who]) * 0.55 + 0.45 * crack)
    streak = noise(n, 1.0, 3)
    return np.clip(0.12 + out * 0.72 + 0.16 * streak + 0.12 * (noise(n, 0.5, 30) - 0.5), 0, 1)


def grain(n):
    y, x = np.mgrid[0:n, 0:n] / n * math.tau
    bend = (noise(n, 1.8, 1, 9) - 0.5) * 9
    ripple = 0.5 + 0.5 * np.sin(x * 3 + y * 15 + bend)
    ripple = ripple ** 1.6
    return np.clip(0.42 + 0.17 * ripple + 0.16 * noise(n, 1.3, 2) + 0.13 * (noise(n, 0.15, 60) - 0.5), 0, 1)


def level(a, mean=0.5):
    """Même clarté moyenne pour toutes les matières : la teinte des sommets reste juste."""
    return np.clip(a + mean - a.mean(), 0, 1)


# ----- Planche du décor -----

S, SS = 256, 2


def card():
    im = Image.new("LA", (S * SS, S * SS), (110, 0))
    return im, ImageDraw.Draw(im)


def leaf_shape(cx, cy, a, length, width):
    pts = []
    for t in np.linspace(0, 1, 7):
        pts.append((cx + math.cos(a) * length * t - math.sin(a) * width * math.sin(math.pi * t ** 0.8), cy + math.sin(a) * length * t + math.cos(a) * width * math.sin(math.pi * t ** 0.8)))
    for t in np.linspace(1, 0, 7):
        pts.append((cx + math.cos(a) * length * t + math.sin(a) * width * math.sin(math.pi * t ** 0.8), cy + math.sin(a) * length * t - math.cos(a) * width * math.sin(math.pi * t ** 0.8)))
    return pts


def leaves():
    im, d = card()
    n, c = S * SS, S * SS / 2
    for k in range(330):
        t = k / 330
        r = c * 0.80 * math.sqrt(random.random()) * (1.0 - 0.22 * t)
        a = random.random() * math.tau
        x, y = c + math.cos(a) * r, c + math.sin(a) * r
        v = int(np.clip(70 + 120 * t + random.uniform(-25, 25) - (y / n - 0.5) * 40, 30, 240))
        ang = a + random.gauss(0, 0.8)
        L, w = random.uniform(44, 66), random.uniform(13, 19)
        d.polygon(leaf_shape(x, y, ang, L, w), fill=(v, 255))
        d.line([(x, y), (x + math.cos(ang) * L * 0.85, y + math.sin(ang) * L * 0.85)], fill=(int(v * 0.8), 255), width=2)
    return im


def needles():
    # Branche de sapin : la base en haut de la case, la pointe en bas.
    im, d = card()
    n, c = S * SS, S * SS / 2
    d.line([(c, 0), (c, n * 0.93)], fill=(60, 255), width=12)
    for k in range(330):
        t = random.random()
        y = n * (0.0 + 0.88 * t)
        side = random.choice((-1, 1))
        L = (0.47 * (1 - t) ** 0.7 + 0.10) * n * random.uniform(0.75, 1.05)
        a = math.pi / 2 - side * random.uniform(0.75, 1.1)
        v = int(random.uniform(70, 200))
        d.line([(c, y), (min(max(c + math.cos(a) * L, 6), n - 6), min(y + math.sin(a) * L * 0.75, n - 6))], fill=(v, 255), width=random.randint(7, 11))
    return im


def tuft():
    im, d = card()
    n = S * SS
    for k in range(46):
        x = n * random.uniform(0.12, 0.88)
        h = n * random.uniform(0.45, 0.96) * (1 - abs(x / n - 0.5) * 0.7)
        lean = (x / n - 0.5) * 0.5 * n + random.uniform(-40, 40)
        w = random.uniform(6, 11)
        tx = min(max(x + lean, 8), n - 8)
        base, tip = 118 + k, 138 + k
        mid = (x + lean * 0.35, n - h * 0.55)
        d.polygon([(x - w, n), (mid[0] - w * 0.8, mid[1]), (mid[0] + w * 0.8, mid[1]), (x + w, n)], fill=(base, 255))
        d.polygon([(mid[0] - w * 0.8, mid[1]), (tx, n - h), (mid[0] + w * 0.8, mid[1])], fill=(tip, 255))
    return im


def frond():
    im, d = card()
    n, c = S * SS, S * SS / 2
    d.line([(c, n), (c, n * 0.05)], fill=(90, 255), width=9)
    for k in range(26):
        t = k / 25
        y = n * (0.97 - 0.88 * t)
        L = n * 0.44 * math.sin(math.pi * (0.15 + 0.8 * t)) + 12
        for side in (-1, 1):
            a = -math.pi / 2 + side * 1.05
            v = int(120 + 60 * t + random.uniform(-20, 20) + 12 * side)
            d.polygon(leaf_shape(c, y, a, L, 9), fill=(v, 255))
    return im


def vine():
    im, d = card()
    n = S * SS
    for s in range(9):
        x = n * (0.09 + s * 0.103)
        end = n * random.uniform(0.6, 0.97)
        y = 0
        while y < end:
            v = int(random.uniform(90, 200))
            d.polygon(leaf_shape(x, y, math.pi / 2 + random.uniform(-0.8, 0.8), 42, 12), fill=(v, 255))
            y += 15
    return im


def flower():
    im, d = card()
    c = S * SS / 2
    for k in range(7):
        a = k * math.tau / 7
        d.polygon(leaf_shape(c, c, a, c * 0.94, c * 0.27), fill=(200 + (k % 2) * 28, 255))
    d.ellipse([c - 60, c - 60, c + 60, c + 60], fill=(105, 255))
    return im


def solid(a):
    v = (np.clip(level(a, 0.6), 0, 1) * 255).astype(np.uint8)
    return Image.merge("LA", (Image.fromarray(v), Image.new("L", v.shape[::-1], 255)))


def tile_noise():
    n = S
    y, x = np.mgrid[0:n, 0:n] / n * math.tau
    wob = (noise(n, 1.5, 1, 12) - 0.5) * 5
    bark = 0.55 * (0.5 + 0.5 * np.sin(x * 11 + wob * 0.8)) ** 0.7 + 0.35 * noise(n, 1.0, 3) + 0.1
    birch = np.full((n, n), 0.68) + 0.12 * (noise(n, 1.2, 2) - 0.5)
    birch_im = Image.fromarray((birch * 255).astype(np.uint8))
    d = ImageDraw.Draw(birch_im)
    for _ in range(26):
        bx, by, bw = random.randint(0, n), random.randint(6, n - 6), random.randint(14, 70)
        for o in (-n, 0, n):
            d.ellipse([bx + o, by, bx + bw + o, by + random.randint(3, 7)], fill=60)
    warp = np.sin(x * 32) * 0.5 + 0.5
    weft = np.sin(y * 32) * 0.5 + 0.5
    check = ((np.sin(x * 16) * np.sin(y * 16)) > 0)
    cloth = 0.52 + 0.13 * np.where(check, warp, weft) + 0.18 * (noise(n, 1.4, 2) - 0.5)
    leather = 0.5 + 0.22 * (noise(n, 1.0, 4) - 0.5) + relief(noise(n, 1.3, 10), 0.25)
    hair = 0.5 + 0.3 * (0.5 + 0.5 * np.sin(x * 21 + wob * 1.5)) * (0.6 + 0.4 * noise(n, 1, 2)) + 0.12 * noise(n, 1.0, 3)
    metal = 0.55 + 0.12 * noise(n, 1.4, 1) + 0.10 * (noise(n, 0.3, 30) - 0.5)
    wood = 0.5 + 0.25 * np.sin(x * 7 + wob * 0.7 + 0.4 * np.sin(y * 2)) * 0.6 + 0.2 * (noise(n, 0.9, 5) - 0.5)
    skin = 0.6 + 0.06 * (noise(n, 1.5, 2) - 0.5)
    stone = rock(1024)[::4, ::4]
    return {"plain": solid(np.full((n, n), 0.6)), "bark": solid(bark), "birch": solid(np.asarray(birch_im) / 255), "rock": solid(stone), "cloth": solid(cloth),
            "leather": solid(leather), "hair": solid(hair), "metal": solid(metal), "wood": solid(wood), "skin": solid(skin)}


def main():
    os.makedirs(OUT, exist_ok=True)
    n = 1024
    ground = np.stack([level(f(n)) for f in (grass, dirt, rock, grain)], -1)
    Image.fromarray((ground * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "sol.png"))

    t = tile_noise()
    # L'ordre est celui de l'énumération Tex dans src/Art/MeshKit.cs.
    order = [t["plain"], t["bark"], t["birch"], t["rock"], leaves(), needles(), tuft(), frond(), t["cloth"], t["leather"], t["hair"], t["metal"], t["wood"], flower(), vine(), t["skin"]]
    sheet = Image.new("LA", (S * 4, S * 4), (110, 0))
    for i, im in enumerate(order):
        sheet.paste(im.resize((S, S), Image.LANCZOS), (i % 4 * S, i // 4 * S))
    sheet.convert("RGBA").save(os.path.join(OUT, "decor.png"))

    w = 256
    h = norm(noise(w, 1.7, 2, 14) + 0.5 * noise(w, 1.2, 6, 40))
    gx, gy = np.roll(h, -1, 1) - np.roll(h, 1, 1), np.roll(h, -1, 0) - np.roll(h, 1, 0)
    k = 0.5 / max(abs(gx).max(), abs(gy).max())
    water = np.stack([gx * k + 0.5, gy * k + 0.5, h], -1)
    Image.fromarray((water * 255).astype(np.uint8), "RGB").save(os.path.join(OUT, "eau.png"))


if __name__ == "__main__":
    main()
