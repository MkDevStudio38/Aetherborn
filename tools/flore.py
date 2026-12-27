#!/usr/bin/env python3
"""Dessine assets/textures/flore.png : herbes, fougères, fleurs et champignons. Résultat identique à chaque lancement.

Planche de 4 x 3 cases de 512 px, dans l'ordre de l'énumération Flora (src/Art/MeshKit.cs).
Le shader multiplie l'image par deux fois la teinte des sommets : un gris de 0,5 laisse la teinte intacte,
et une image déjà colorée (pétales, chapeaux) se pose sur des sommets blancs.
Prérequis : pip install numpy pillow
"""
import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "textures", "flore.png")
S, SS = 512, 3
N = S * SS
random.seed(11)
rng = np.random.default_rng(11)


def card(fill=(128, 128, 128, 0)):
    im = Image.new("RGBA", (N, N), fill)
    return im, ImageDraw.Draw(im)


def tone(v, warm=0.0):
    """Gris v (0..255) tiré vers le jaune (warm > 0) ou vers le bleu."""
    return tuple(int(np.clip(v * k, 0, 255)) for k in (1 + 0.28 * warm, 1 + 0.05 * warm, 1 - 0.45 * warm)) + (255,)


def half(rgb, k=1.0):
    """Couleur finale voulue (0..255), rangée à moitié."""
    return tuple(int(np.clip(c * k / 2, 0, 255)) for c in rgb) + (255,)


def noise(n, beta, lo=1):
    f = np.fft.fftfreq(n) * n
    r = np.hypot(*np.meshgrid(f, f))
    amp = np.where(r >= lo, 1 / np.maximum(r, 1) ** beta, 0)
    a = np.fft.ifft2(np.fft.fft2(rng.standard_normal((n, n))) * amp).real
    lo, hi = np.percentile(a, [0.5, 99.5])
    return np.clip((a - lo) / (hi - lo), 0, 1)


def curve(p0, p1, p2, steps):
    t = np.linspace(0, 1, steps)[:, None]
    return (1 - t) ** 2 * np.array(p0) + 2 * t * (1 - t) * np.array(p1) + t ** 2 * np.array(p2)


def blade(d, p0, p1, p2, width, low, high, warm, steps=12):
    """Brin courbe : sombre au pied, clair à la pointe, avec un pan éclairé et un pan dans l'ombre."""
    c = curve(p0, p1, p2, steps)
    tan = np.gradient(c, axis=0)
    nor = np.stack([-tan[:, 1], tan[:, 0]], -1) / np.maximum(np.hypot(*tan.T), 1e-3)[:, None]
    w = width * np.clip((1 - np.linspace(0, 1, steps)) * 1.7, 0, 1)[:, None] ** 0.8
    a, b = c - nor * w, c + nor * w
    for i in range(steps - 1):
        v = low + (high - low) * (i / (steps - 2)) ** 0.8
        d.polygon([tuple(a[i]), tuple(a[i + 1]), tuple(c[i + 1]), tuple(c[i])], fill=tone(v * 1.12, warm))
        d.polygon([tuple(c[i]), tuple(c[i + 1]), tuple(b[i + 1]), tuple(b[i])], fill=tone(v * 0.82, warm))
    return c


def meadow(count, tall, seeds):
    """Touffe vue de côté. Le pied est serré pour cacher la terre, les pointes s'écartent."""
    im, d = card()
    for k in range(count):
        t = k / count
        x = N * (0.5 + random.uniform(-0.40, 0.40))
        off = x / N - 0.5
        h = N * random.uniform(0.45, 1.0) * tall * (1 - abs(off) * 0.75) * (0.8 + 0.2 * (1 - t) + 0.05)
        lean = off * 0.55 * N + random.gauss(0, 0.075) * N
        tx = min(max(x + lean, 14), N - 14)
        droop = random.uniform(0.0, 0.22) * h
        warm = random.uniform(0.7, 1.1) if random.random() < 0.10 else random.gauss(0.05, 0.16)
        v = 98 + 64 * t + random.uniform(-12, 12)
        blade(d, (x, N + 6), (x + lean * 0.12, N - h * 0.75), (tx, N - h + droop), random.uniform(7, 14), v * 0.60, v * 1.22, warm)
    for _ in range(seeds):
        # Tiges montées en graine : un épi léger au bout d'une tige fine.
        x = N * random.uniform(0.28, 0.72)
        h = N * random.uniform(0.84, 0.97)
        tx = min(max(x + (x / N - 0.5) * 0.7 * N + random.uniform(-90, 90), 60), N - 60)
        c = blade(d, (x, N), (x, N - h * 0.7), (tx, N - h), 5, 96, 150, 0.7, 26)
        for i in range(15, 26):
            for side in (-1, 1):
                L = 46 * (1 - (i - 15) / 18)
                a = -math.pi / 2 + side * random.uniform(0.35, 0.8) + (tx - x) / N * 1.2
                p = c[i]
                e = (p[0] + math.cos(a) * L, p[1] + math.sin(a) * L)
                d.line([tuple(p), e], fill=tuple(int(q * random.uniform(0.8, 1.15)) for q in (164, 122, 84)) + (255,), width=13)
    return im


def pinnule(d, x, y, a, length, width, v, warm):
    """Foliole au bord arrondi, un pan clair et un pan sombre."""
    ca, sa = math.cos(a), math.sin(a)
    prof = [(0, 0.55), (0.25, 1), (0.55, 0.95), (0.82, 0.6), (1, 0.0)]
    up = [(x + ca * length * t - sa * width * w, y + sa * length * t + ca * width * w) for t, w in prof]
    dn = [(x + ca * length * t + sa * width * w, y + sa * length * t - ca * width * w) for t, w in prof]
    mid = [(x + ca * length * t, y + sa * length * t) for t, _ in prof]
    d.polygon(up + mid[::-1], fill=tone(v * 1.1, warm))
    d.polygon(dn + mid[::-1], fill=tone(v * 0.84, warm))


def frond():
    """Fronde de fougère, pied en bas : pennes lancéolées, elles-mêmes découpées en folioles séparées."""
    im, d = card()
    c = N / 2
    pairs = 17
    for k in range(pairs):
        t = k / (pairs - 1)
        y = N * (0.93 - 0.90 * t ** 0.93)
        # Contour en fer de lance : large au tiers, effilé vers la pointe.
        L = N * 0.485 * min(1, (0.42 + 2.6 * t)) * (1 - t) ** 0.72 + 10
        gap = N * 0.90 / pairs
        for side in (-1, 1):
            a = -math.pi / 2 + side * (1.36 - 0.55 * t + random.uniform(-0.05, 0.05))
            v = 104 + 34 * t + random.uniform(-10, 10)
            parts = max(3, int(L / 34))
            bend = side * -0.16
            x0, y0 = c, y
            for i in range(parts):
                u = i / parts
                b = a + bend * u
                x1, y1 = x0 + math.cos(b) * L / parts, y0 + math.sin(b) * L / parts
                d.line([(x0, y0), (x1, y1)], fill=tone(v * 0.7, 0.4), width=6)
                size = gap * 0.46 * (1 - u) ** 0.6 + 7
                for s in (-1, 1):
                    pinnule(d, x0, y0, b + s * 1.12, size, 17 * (1 - 0.4 * u), v * random.uniform(0.9, 1.1) * (0.88 + 0.25 * u), random.gauss(0.06, 0.12))
                x0, y0 = x1, y1
    for i in range(20):
        t = i / 20
        d.line([(c, N * (1 - t * 0.96)), (c, N * (1 - (t + 0.05) * 0.96))], fill=tone(112 + 30 * t, 0.35), width=int(12 * (1 - t) + 4))
    return im


def petals(d, count, reach, width, rgb, ragged=0.0, start=0.0, inner=0.1):
    """Couronne de pétales, veinés du cœur vers le bord."""
    c = N / 2
    for k in range(count):
        a = start + k * math.tau / count + random.uniform(-0.04, 0.04)
        L = N * reach * random.uniform(0.94, 1.0)
        jag = [1 + ragged * random.uniform(-1, 1) for _ in range(12)]

        def shape(w):
            pts = []
            for side in (1, -1):
                for q in range(12):
                    t = inner + (1 - inner) * q / 11
                    r = L * t * (jag[q] if q > 8 else 1)
                    # Étroit au cœur, large aux deux tiers, bout arrondi.
                    b = N * width * w * side * math.sin(math.pi * min(1, 0.08 + 0.92 * t ** 1.35)) ** 0.75
                    pts.append((c + math.cos(a) * r - math.sin(a) * b, c + math.sin(a) * r + math.cos(a) * b))
            return pts[:12] + pts[12:][::-1]

        k0 = random.uniform(0.86, 1.0)
        d.polygon(shape(1.0), fill=half(rgb, k0 * 0.80))
        d.polygon(shape(0.86), fill=half(rgb, k0))
        for v in (-0.5, -0.2, 0.15, 0.45):
            b = a + v * width / reach * 0.9
            d.line([(c + math.cos(a) * L * 0.2, c + math.sin(a) * L * 0.2), (c + math.cos(b) * L * 0.86, c + math.sin(b) * L * 0.86)], fill=half(rgb, k0 * 0.88), width=5)


def heart(d, r, rgb, dots=260):
    c = N / 2
    d.ellipse([c - r, c - r, c + r, c + r], fill=half(rgb, 0.6))
    for k in range(dots):
        a, q = k * 2.39996, r * math.sqrt(k / dots) * 0.95
        x, y, s = c + math.cos(a) * q, c + math.sin(a) * q, r * 0.06
        d.ellipse([x - s, y - s, x + s, y + s], fill=half(rgb, 1.15 - 0.5 * q / r * random.random()))


def daisy():
    im, d = card()
    petals(d, 21, 0.485, 0.052, (222, 220, 210), inner=0.2)
    petals(d, 17, 0.46, 0.048, (246, 244, 236), start=0.1, inner=0.2)
    heart(d, N * 0.125, (232, 176, 32))
    return im


def poppy():
    im, d = card()
    petals(d, 4, 0.485, 0.31, (176, 34, 20), 0.12, 0.2, 0.0)
    petals(d, 2, 0.45, 0.30, (206, 48, 28), 0.12, 0.95, 0.0)
    c = N / 2
    for k in range(4):
        a = 0.2 + k * math.tau / 4
        x, y = c + math.cos(a) * N * 0.11, c + math.sin(a) * N * 0.11
        d.ellipse([x - 60, y - 60, x + 60, y + 60], fill=half((52, 18, 24)))
    for k in range(46):
        a, r = k * 2.4, N * random.uniform(0.07, 0.13)
        x, y = c + math.cos(a) * r, c + math.sin(a) * r
        d.line([(c, c), (x, y)], fill=half((40, 26, 34)), width=4)
        d.ellipse([x - 10, y - 10, x + 10, y + 10], fill=half((58, 48, 44)))
    heart(d, N * 0.05, (120, 140, 74), 60)
    return im


def leaf_shape(cx, cy, a, length, width):
    pts = []
    for side, ts in ((1, np.linspace(0, 1, 10)), (-1, np.linspace(1, 0, 10))):
        for t in ts:
            w = side * width * math.sin(math.pi * t ** 0.8)
            # La feuille retombe vers sa pointe.
            pts.append((cx + math.cos(a) * length * t - math.sin(a) * w, cy + math.sin(a) * length * t + math.cos(a) * w + length * 0.35 * t * t))
    return pts


def spike():
    """Hampe de fleurs bleues (sauge des prés), pied en bas."""
    im, d = card()
    c = N / 2
    green = (104, 132, 62)
    for i in range(20):
        d.line([(c, N * (1 - i * 0.048)), (c, N * (1 - (i + 1) * 0.048))], fill=half(green, 0.6 + 0.03 * i), width=16)
    for k in range(5):
        for side in (-1, 1):
            a, L = -0.95 + 0.13 * k, N * (0.36 - 0.045 * k)
            pts = leaf_shape(c, N * (0.98 - 0.06 * k), a if side > 0 else math.pi - a, L, N * 0.028)
            d.polygon(pts, fill=half(green, random.uniform(0.75, 0.95)))
            d.polygon(pts[:len(pts) // 2] + [pts[0]], fill=half(green, random.uniform(1.0, 1.2)))
    for ring in range(15):
        t = ring / 14
        y, r = N * (0.62 - 0.57 * t), N * (0.072 * (1 - t) ** 0.7 + 0.022)
        for k in range(9):
            u = -1 + 2 * k / 8
            x, yy = c + u * r + random.uniform(-10, 10), y + abs(u) * -14 + random.uniform(-12, 12)
            s = 40 * (1 - 0.45 * t)
            rgb = random.choice(((96, 84, 188), (112, 96, 206), (84, 70, 166)))
            d.ellipse([x - s * 0.62, yy - s, x + s * 0.62, yy + s * 0.7], fill=half(rgb, 0.72))
            d.ellipse([x - s * 0.45, yy - s * 0.95, x + s * 0.4, yy + s * 0.2], fill=half(rgb, 1.12))
    return im


def leafy():
    """Feuillage bas au pied des fleurs : feuilles larges mêlées de brins."""
    im, d = card()
    for k in range(46):
        x = N * random.uniform(0.2, 0.8)
        off = x / N - 0.5
        h = N * random.uniform(0.35, 0.95) * (1 - abs(off) * 0.8)
        tx = min(max(x + off * N * 0.7 + random.uniform(-110, 110), 20), N - 20)
        v = 88 + 60 * k / 46
        c = blade(d, (x, N + 5), (x, N - h * 0.7), (tx, N - h), random.uniform(6, 26), v * 0.65, v * 1.2, random.gauss(0.05, 0.15))
        d.line([tuple(p) for p in c[:-1]], fill=tone(v * 1.35, 0.2), width=3)
    return im


def grid():
    y, x = np.mgrid[0:S, 0:S] / S
    return x, y


def full(rgb):
    v = np.clip(rgb * 0.5, 0, 1)
    return Image.fromarray((v * 255).astype(np.uint8), "RGB").convert("RGBA")


def cap():
    """Chapeau d'amanite. En travers : le tour du chapeau. De haut en bas : du sommet vers le bord."""
    x, y = grid()
    n1, n2 = noise(S, 1.4, 2), noise(S, 0.7, 12)
    red = np.stack([0.60 + 0.12 * n1, 0.085 + 0.09 * n1, 0.03 + 0.03 * n1], -1)
    orange = np.array([0.74, 0.27, 0.07])
    rgb = red + (orange - red) * (np.clip((y - 0.72) / 0.28, 0, 1) ** 1.5 * 0.55)[..., None]
    rgb *= (0.86 + 0.28 * n2 * n1)[..., None]
    # Stries fines au bord.
    rgb *= (1 - 0.13 * np.clip((y - 0.84) / 0.12, 0, 1) * (0.5 + 0.5 * np.sin(x * math.tau * 64)))[..., None]
    # Verrues : de petits flocons anguleux, dont la largeur compense le resserrement vers le sommet.
    for k in range(76):
        v = 0.06 + 0.88 * ((k + 0.5) / 76) ** 0.62
        u, r = k * 0.381966 % 1, random.uniform(0.016, 0.034) * (1.15 - 0.45 * v)
        ring = max(math.sin(v * math.pi / 2), 0.16) * 2.6
        dx = (np.abs(x - u + 0.5) % 1 - 0.5) * ring
        ang = np.arctan2(y - v, dx)
        edge = r * (1 + 0.12 * np.sin(ang * 2 + k) + 0.10 * np.sin(ang * 5 + 2 * k))
        dist = np.hypot(dx, y - v) / edge
        m = np.clip((1.05 - dist) * 6, 0, 1)[..., None]
        sh = np.clip((1.45 - dist) * 2, 0, 1)[..., None] * 0.35
        wart = np.array([0.86, 0.80, 0.66]) * (0.72 + 0.34 * n2[..., None]) * (1 - 0.25 * np.clip((y - v) / r, -1, 1))[..., None]
        rgb = rgb * (1 - sh * (1 - m)) * (1 - m) + wart * m
    return full(rgb)


def gills():
    """Lamelles : du pied (haut) vers le bord (bas)."""
    x, y = grid()
    w = 0.5 + 0.5 * np.sin(x * math.tau * 44)
    fine = 0.5 + 0.5 * np.sin(x * math.tau * 88 + 1)
    v = 0.34 + 0.66 * np.maximum(w, fine * np.clip(y * 1.6 - 0.5, 0, 1)) ** 0.8
    v = v * (0.55 + 0.45 * np.clip(y * 2.2, 0, 1))
    return full(np.stack([v, v * 0.97, v * 0.90], -1))


def stem():
    """Pied fibreux, écailleux vers le bas."""
    x, y = grid()
    fib = np.asarray(Image.fromarray((rng.random((S // 16, S)) * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC), np.float32) / 255
    fib = 0.5 * fib + 0.5 * np.roll(fib, 7, 1)
    v = 0.80 + 0.30 * (fib - 0.5) + 0.12 * (noise(S, 1.2, 2) - 0.5)
    scale = np.clip((y - 0.66) * 4, 0, 1) * (np.sin(y * 95 + 3 * np.sin(x * math.tau * 5)) > 0.35)
    v = v * (1 - 0.25 * scale) * (1 - 0.35 * np.clip((y - 0.8) * 5, 0, 1))
    return full(np.stack([v, v * 0.96, v * (0.88 - 0.12 * y)], -1))


def bell():
    """Chapeau des champignons luisants : nervures claires et taches plus lumineuses, en gris."""
    x, y = grid()
    rib = (0.5 + 0.5 * np.cos(x * math.tau * 18)) ** 6 * np.clip(y * 1.5 - 0.3, 0, 1)
    spots = np.clip((noise(S, 0.9, 8) - 0.66) * 6, 0, 1) * (1 - y)
    v = 0.50 + 0.18 * noise(S, 1.3, 2) + 0.55 * rib + 0.5 * spots + 0.5 * np.clip((y - 0.86) * 7, 0, 1)
    return full(np.stack([v, v, v], -1))


def shrink(im):
    """Réduit sans liseré : la couleur est moyennée au prorata de l'opacité."""
    a = np.asarray(im, np.float32) / 255
    al = a[..., 3:]
    f = lambda q: q.reshape(S, SS, S, SS, -1).mean((1, 3))
    rgb, cover = f(a[..., :3] * al), f(al)
    out = np.where(cover > 0.004, rgb / np.maximum(cover, 0.004), 0)
    # Dans les trous, la couleur moyenne du dessin : les versions réduites ne s'assombrissent pas.
    mean = rgb.sum((0, 1)) / max(cover.sum(), 1e-3)
    blur = np.asarray(Image.fromarray((np.clip(cover[..., 0], 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6)), np.float32)[..., None] / 255
    out = np.where(cover > 0.004, out, mean)
    return Image.fromarray((np.dstack([out, np.maximum(cover, blur * 0.9)]) * 255).astype(np.uint8), "RGBA")


def main():
    plain = Image.new("RGBA", (S, S), (128, 128, 128, 255))
    cells = [plain, shrink(meadow(130, 0.86, 0)), shrink(meadow(74, 0.96, 6)), shrink(frond()),
             shrink(daisy()), shrink(poppy()), shrink(spike()), shrink(leafy()),
             cap(), gills(), stem(), bell()]
    sheet = Image.new("RGBA", (S * 4, S * 3), (128, 128, 128, 0))
    for i, im in enumerate(cells):
        sheet.paste(im, (i % 4 * S, i // 4 * S))
    sheet.save(OUT)


if __name__ == "__main__":
    main()
