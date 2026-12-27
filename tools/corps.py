#!/usr/bin/env python3
"""Fabrique les corps réalistes du jeu (assets/corps/*.glb et *.png) à partir des données CC0 de MakeHuman.

Le modèle est mis en forme, habillé, remis bras le long du corps, puis attaché à quinze os :
les articulations de src/Entities/Humanoid.cs, qui garde ainsi toutes ses animations.

Usage : tools/corps.py DOSSIER_ARA3D_DATA/assets DOSSIER_DES_PHOTOS [heros|gobelin|villageois]
Prérequis : pip install numpy pillow
"""
import gzip
import json
import math
import os
import struct
import sys

import numpy as np
from PIL import Image, ImageFilter

DATA, PHOTOS = sys.argv[1:3]
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "corps")
TYPES = dict(Uint32Array="<u4", Uint16Array="<u2", Uint8Array="u1", Float32Array="<f4", Int16Array="<i2")
BONES = ["torso", "chest", "head", "armR", "foreR", "handR", "armL", "foreL", "handL", "legR", "shinR", "footR", "legL", "shinL", "footL"]
PARENT = [-1, 0, 1, 1, 3, 4, 1, 6, 7, -1, 9, 10, -1, 12, 13]

ARM = ("arm", "for", "han")            # os du bras, par leurs trois premières lettres


def pack(name):
    b = gzip.decompress(open(os.path.join(DATA, name), "rb").read())
    n = struct.unpack("<I", b[4:8])[0]
    head, body = json.loads(b[8:8 + n]), b[8 + n:]
    return head["meta"], {a["name"]: np.frombuffer(body, TYPES[a["type"]], a["length"], a["offset"]) for a in head["arrays"]}


META, BASE = pack("base.pack")
TMETA, TARGETS = pack("targets.pack")
NV = META["vertexCount"]
NAMES = [b["name"] for b in META["bones"]]
UP = {b["name"]: b["parent"] for b in META["bones"]}


def morph(v, name, k):
    """Applique une déformation de MakeHuman. Numéros et écarts sont rangés de proche en proche, sur 16 bits."""
    start, count, scale = TMETA["targets"][name]
    s = slice(start, start + count)
    idx = np.cumsum(TARGETS["idx"][s].astype(int))
    for axis, (lo, hi) in enumerate((("xlo", "xhi"), ("ylo", "yhi"), ("zlo", "zhi"))):
        step = TARGETS[lo][s].astype(int) | TARGETS[hi][s].astype(int) << 8
        v[idx, axis] += (np.cumsum(step) & 65535).astype(np.uint16).view(np.int16) * scale * k


def simple_bone(name):
    """Os de MakeHuman -> os du jeu, avec la part qui reste au parent."""
    side = name[-1] if name[-2:] in (".L", ".R") else ""
    stem = name[:-2] if side else name
    if stem.startswith(("upperarm", "shoulder")):
        return "arm" + side
    if stem.startswith("lowerarm"):
        return "fore" + side
    if stem.startswith(("wrist", "metacarpal", "finger")):
        return "hand" + side
    if stem.startswith("upperleg"):
        return "leg" + side
    if stem.startswith("lowerleg"):
        return "shin" + side
    if stem.startswith(("foot", "toe")):
        return "foot" + side
    if stem in ("root", "spine05", "spine04") or stem.startswith("pelvis"):
        return "torso"
    if stem == "neck01" or stem.startswith(("spine", "clavicle", "breast")):
        return "chest"
    return "head"


# Poids de chaque sommet de base, sur tous les os de MakeHuman.
FULL = np.zeros((NV, len(NAMES)), np.float32)
for v in range(NV):
    a, b = BASE["wOff"][v], BASE["wOff"][v + 1]
    np.add.at(FULL[v], BASE["wBone"][a:b], BASE["wVal"][a:b])
FULL /= np.maximum(FULL.sum(1, keepdims=True), 1e-6)


def rot(axis, angle):
    axis = axis / np.linalg.norm(axis)
    x, y, z = axis
    c, s = math.cos(angle), math.sin(angle)
    k = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]])
    return np.eye(3) * c + s * k + (1 - c) * np.outer(axis, axis)


def between(a, b):
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b)
    axis = np.cross(a, b)
    return rot(axis, math.atan2(np.linalg.norm(axis), a @ b)) if np.linalg.norm(axis) > 1e-6 else np.eye(3)


class Body:
    def __init__(self, shape):
        self.v = BASE["positions"].reshape(-1, 3).astype(np.float64).copy()
        for name, k in shape.items():
            for n in ([name.replace("*", s) for s in "lr"] if "*" in name else [name]):
                morph(self.v, n, k)
        self.parts = []
        self.layers = {}            # pièces d'armure, affichées seulement quand elles sont portées
        self.hidden = np.zeros(NV, bool)
        self.pose()

    def joint(self, key):
        return self.v[META["joints"][key]].mean(0)

    def head(self, bone):
        return self.joint(bone + "____head")

    def pose(self):
        """Bras et jambes à la verticale, doigts repliés : la position où tous les angles du jeu valent zéro."""
        self.R = {}
        self.T = {}
        turn = {}
        down = np.array([0, -1.0, 0])
        for s, sign in ((".L", 1), (".R", -1)):
            sh, el, wr = self.head("upperarm01" + s), self.head("lowerarm01" + s), self.head("wrist" + s)
            r1 = between(el - sh, np.array([sign * 0.10, -1, 0.0]))
            r2 = between(r1 @ (wr - el), np.array([sign * 0.02, -1, 0.05]))
            turn["upperarm01" + s], turn["lowerarm01" + s] = r1, r2
            hip, knee, ankle = self.head("upperleg01" + s), self.head("lowerleg01" + s), self.head("foot" + s)
            r3 = between(knee - hip, np.array([sign * 0.02, -1, 0]))
            r4 = between(r3 @ (ankle - knee), np.array([0, -1.0, -0.02]))
            turn["upperleg01" + s], turn["lowerleg01" + s] = r3, r4
            turn["foot" + s] = (r4 @ r3).T
            # Doigts : flexion autour de l'axe avant-arrière de la paume, qui regarde la cuisse.
            for f in range(1, 6):
                for j, deg in enumerate((38, 55, 35) if f > 1 else (12, 18, 18)):
                    turn[f"finger{f}-{j + 1}{s}"] = rot(np.array([0.25 if f == 1 else 0, 0, -sign * 1.0]), math.radians(deg))
        for name in self.order():
            p = UP[name]
            pr, pt = (self.R[p], self.T[p]) if p else (np.eye(3), np.zeros(3))
            r = turn.get(name, np.eye(3)) @ pr
            h = self.head(name)
            self.R[name], self.T[name] = r, pr @ h + pt - r @ h

    @staticmethod
    def order():
        done, out = {None, ""}, []
        left = list(NAMES)
        while left:
            for n in list(left):
                if UP[n] in done:
                    out.append(n)
                    done.add(n)
                    left.remove(n)
        return out

    def posed(self, v, w):
        out = np.zeros_like(v)
        for i, n in enumerate(NAMES):
            m = w[:, i] > 0
            if m.any():
                out[m] += w[m, i, None] * (v[m] @ self.R[n].T + self.T[n])
        return out

    def at(self, bone):
        """Articulation après mise en pose."""
        return self.R[bone] @ self.head(bone) + self.T[bone]

    def add(self, v, w, faces, uvs, cell, keep=None, push=0.0):
        """faces : listes de (sommet, uv). keep(face) filtre ; push gonfle la surface, pour une pièce portée par-dessus."""
        if keep is not None:
            faces = [f for f in faces if keep(f)]
        if push:
            n = normals(v, faces)
            v = v + n * push
        self.parts.append((v, w, faces, uvs, cell))

    def skin(self, cell, keep):
        faces = quads(np.full(META["faceCount"], 4), BASE["faceVerts"], BASE["faceUVs"])
        self.add(self.v, FULL, faces, BASE["uvs"].reshape(-1, 2), cell, keep)

    def proxy(self, name):
        meta, a = pack(f"proxies/{name}.pack")
        refs, k = a["refs"].reshape(-1, 3), a["weights"].reshape(-1, 3).astype(np.float64)
        scale = np.array([abs(self.v[p][i] - self.v[q][i]) / d for i, (p, q, d) in enumerate(meta["scale"])])
        v = (self.v[refs] * k[..., None]).sum(1) + a["offsets"].reshape(-1, 3) * scale
        w = np.clip((FULL[refs] * k[..., None]).sum(1), 0, None).astype(np.float32)
        w /= np.maximum(w.sum(1, keepdims=True), 1e-6)
        faces = quads(a["faceSizes"], a["faceVerts"], a["faceUVs"])
        hidden = np.zeros(NV, bool)
        hidden[a["deleteVerts"]] = True
        return v, w, faces, a["uvs"].reshape(-1, 2), hidden, refs

    def wear(self, name, cell, keep=None, push=0.0, hide=True):
        v, w, faces, uvs, hidden, _ = self.proxy(name)
        if hide:
            self.hidden |= hidden
        self.add(v, w, faces, uvs, cell, (lambda f: keep(v[[i for i, _ in f]].mean(0))) if keep else None, push)


    def outfit(self, name, waist):
        """Tenue en deux matières : pantalon sous la taille, chemise au-dessus."""
        v, w, faces, uvs, hidden, _ = self.proxy(name)
        self.hidden |= hidden
        legs = self.joint("spine05____head")[1] + 0.55
        arms = [i for i, n in enumerate(NAMES) if simple_bone(n)[:3] in ARM]
        is_shirt = lambda f: v[[i for i, _ in f], 1].mean() > legs or w[[i for i, _ in f]][:, arms].sum() > 1
        self.add(v, w, faces, uvs, "trousers", lambda f: not is_shirt(f))
        self.add(v, w, faces, uvs, "shirt", is_shirt)

    def tunic(self, cell, waist, hem, push, flare):
        """Tunique raccourcie à mi-cuisse et évasée sous la ceinture."""
        v, w, faces, uvs, _, _ = self.proxy("outfit_wdg_mycenaean_tunic")
        n = normals(v, faces)
        low = np.clip((waist - v[:, 1]) / 5, 0, 1)
        out = n * np.array([1, 0, 1])
        v = v + n * push + out * (low * flare)[:, None]
        p = self.posed(v, w)
        self.add(v, w, faces, uvs, cell, lambda f: p[[i for i, _ in f], 1].mean() > hem)


def quads(sizes, verts, uvs):
    out, i = [], 0
    for s in sizes:
        out.append([(int(verts[i + j]), int(uvs[i + j])) for j in range(s)])
        i += int(s)
    return out


def normals(v, faces):
    n = np.zeros_like(v)
    for f in faces:
        i = [p for p, _ in f]
        c = np.cross(v[i[1]] - v[i[0]], v[i[2]] - v[i[0]])
        n[i] += c
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)


def export(body, name, size, cells):
    """cells : nom -> (x, y, côté) dans la planche, en fractions."""
    turn = np.array([-0.1, 0.1, -0.1])          # décimètres vers mètres, face à -Z
    ground = min(body.posed(v, w)[sorted({i for f in fs for i, _ in f}), 1].min() for v, w, fs, _, _ in body.parts if fs)
    place = lambda p: (p - np.array([0, ground, 0])) * turn
    pivots = {"torso": body.at("spine05"), "chest": body.at("spine03"), "head": body.at("neck02")}
    for s in "LR":
        pivots.update({"arm" + s: body.at("upperarm01." + s), "fore" + s: body.at("lowerarm01." + s), "leg" + s: body.at("upperleg01." + s), "shin" + s: body.at("lowerleg01." + s),
                       "hand" + s: body.at("wrist." + s), "foot" + s: body.at("foot." + s)})
    pivots = {k: place(p) for k, p in pivots.items()}
    group = np.zeros((len(NAMES), len(BONES)), np.float32)
    for i, n in enumerate(NAMES):
        group[i, BONES.index(simple_bone(n))] = 1
    views, accessors, data = [], [], b""

    def put(array, component, kind, bounds=False):
        nonlocal data
        raw = array.tobytes()
        views.append({"buffer": 0, "byteOffset": len(data), "byteLength": len(raw)})
        acc = {"bufferView": len(views) - 1, "componentType": component, "type": kind, "count": len(array)}
        if bounds:
            acc |= {"min": array.min(0).tolist(), "max": array.max(0).tolist()}
        accessors.append(acc)
        data += raw + b"\0" * (-len(raw) % 4)
        return len(accessors) - 1

    meshes = []
    for layer, parts in {"corps": body.parts, **body.layers}.items():
        pos, nor, uv, joints, weights, index = [], [], [], [], [], []
        for v, w, faces, uvs, cell in parts:
            p = place(body.posed(v, w))
            n = normals(p, faces)
            g = w @ group
            x0, y0, side = cells[cell]
            seen = {}
            for f in faces:
                ids = []
                for key in f:
                    if key not in seen:
                        seen[key] = len(pos)
                        i, t = key
                        pos.append(p[i]); nor.append(n[i])
                        uv.append((x0 + np.clip(uvs[t][0], 0.002, 0.998) * side, y0 + (1 - np.clip(uvs[t][1], 0.002, 0.998)) * side))
                        top = np.argsort(-g[i])[:4]
                        joints.append(top); weights.append(g[i][top] / g[i][top].sum())
                    ids.append(seen[key])
                for j in range(1, len(ids) - 1):
                    index += [ids[0], ids[j], ids[j + 1]]
        attributes = {
            "POSITION": put(np.array(pos, "<f4"), 5126, "VEC3", True), "NORMAL": put(np.array(nor, "<f4"), 5126, "VEC3"), "TEXCOORD_0": put(np.array(uv, "<f4"), 5126, "VEC2"),
            "JOINTS_0": put(np.array(joints, "u1"), 5121, "VEC4"), "WEIGHTS_0": put(np.array(weights, "<f4"), 5126, "VEC4"),
        }
        meshes.append({"name": layer, "primitives": [{"attributes": attributes, "indices": put(np.array(index, "<u4"), 5125, "SCALAR")}]})
        print(name, layer, len(pos), "sommets,", len(index) // 3, "triangles, taille", round(max(float(q[1]) for q in pos), 3))
    inverse = np.tile(np.eye(4, dtype="<f4"), (len(BONES), 1, 1))
    for i, b in enumerate(BONES):
        inverse[i, 3, :3] = -pivots[b]              # colonnes d'abord, comme le veut le format
    binds = put(inverse, 5126, "MAT4")
    nodes = []
    for i, b in enumerate(BONES):
        parent = PARENT[i]
        at = pivots[b] - (pivots[BONES[parent]] if parent >= 0 else 0)
        node = {"name": b, "translation": at.tolist()}
        kids = [j for j, p in enumerate(PARENT) if p == i]
        if kids:
            node["children"] = kids
        nodes.append(node)
    root = len(BONES)
    nodes += [{"name": "os", "children": [i for i, p in enumerate(PARENT) if p < 0]}] + [{"name": m["name"], "mesh": i, "skin": 0} for i, m in enumerate(meshes)]
    gltf = {
        "asset": {"version": "2.0", "generator": "tools/corps.py"}, "scene": 0, "scenes": [{"nodes": list(range(root, len(nodes)))}], "nodes": nodes, "meshes": meshes,
        "skins": [{"joints": list(range(len(BONES))), "inverseBindMatrices": binds, "skeleton": root}],
        "accessors": accessors, "bufferViews": views, "buffers": [{"byteLength": len(data)}],
    }
    js = json.dumps(gltf).encode()
    js += b" " * (-len(js) % 4)
    with open(os.path.join(OUT, name + ".glb"), "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(js) + len(data)) + struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(data), 0x004E4942) + data)


# ----- Textures -----

def tex(name, size):
    return Image.open(os.path.join(DATA, "textures", name)).convert("RGBA").resize((size, size), Image.LANCZOS)


def weave(photo, size, times, color, contrast=1.0, folds=None):
    """Matière photo répétée, ramenée à une couleur ; folds ajoute les plis d'un vêtement."""
    im = Image.open(os.path.join(PHOTOS, photo)).convert("L")
    tile = np.asarray(im.resize((size // times, size // times), Image.LANCZOS), np.float32) / 255
    a = np.tile(tile, (times, times))
    a = np.pad(a, ((0, size - a.shape[0]), (0, size - a.shape[1])), "wrap")
    a = 1 + (a / a.mean() - 1) * contrast
    if folds is not None:
        a = a * folds
    c = np.array([int(color[i:i + 2], 16) for i in (0, 2, 4)]) / 255
    rgb = np.clip(a[..., None] * c, 0, 1)
    return Image.fromarray((np.dstack([rgb, np.ones(a.shape)]) * 255).astype(np.uint8), "RGBA")


def shading(name, size, strength):
    """Plis et coutures d'un vêtement, tirés de la clarté de sa photo."""
    a = np.asarray(tex(name, size).convert("L"), np.float32) / 255
    wide = np.asarray(Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(size / 24)), np.float32) / 255
    return np.clip(1 + (a - wide) / np.maximum(wide, 0.08) * strength, 0.35, 1.7)


def tinted(im, gain, chroma=1.0):
    a = np.asarray(im, np.float32) / 255
    g = a[..., :3].mean(-1, keepdims=True)
    a[..., :3] = np.clip((g + (a[..., :3] - g) * chroma) * np.array(gain), 0, 1)
    return Image.fromarray((a * 255).astype(np.uint8), "RGBA")


def sheet(name, size, cells, images):
    im = Image.new("RGBA", (size, size), (90, 80, 70, 255))
    for key, (x, y, side) in cells.items():
        im.paste(images[key].resize((int(side * size), int(side * size)), Image.LANCZOS), (int(x * size), int(y * size)))
    im.save(os.path.join(OUT, name + ".png"))


CLOTH, LEATHER = "Fabric026_2K-JPG/Fabric026_2K_Color.jpg", "forrest_ground_03_2k_jpg/forrest_ground_03_diff_2k.jpg"
CELLS = {"skin": (0, 0, 0.5), "tunic": (0.5, 0, 0.5), "trousers": (0, 0.5, 0.25), "shirt": (0.25, 0.5, 0.25), "plates": (0, 0.75, 0.25), "leather": (0.5, 0.5, 0.25), "shoes": (0.75, 0.5, 0.25), "hair": (0.5, 0.75, 0.25), "eyes": (0.75, 0.75, 0.125), "brows": (0.875, 0.75, 0.125)}


def shell(body, bones, low, high, cell, push, source=None, rounds=0.5):
    """Pièce plaquée sur le corps ou sur un vêtement (source) : brassard, tige de botte, plastron.
    low et high : hauteurs après mise en pose. L'image fait rounds tours de la pièce."""
    v, w, faces = source or (body.v, FULL, quads(np.full(META["faceCount"], 4), BASE["faceVerts"], BASE["faceUVs"]))
    ids = [NAMES.index(b) for b in bones]
    part = w[:, ids].sum(1)
    p = body.posed(v, w)
    ok = (part > 0.35) & (p[:, 1] > low) & (p[:, 1] < high)
    faces = [f for f in faces if all(ok[i] for i, _ in f)]
    n = normals(v, faces)
    # Dépliage cylindrique autour de la pièce.
    used = sorted({i for f in faces for i, _ in f})
    c = p[used].mean(0)
    uvs, table, out = [], {}, []
    for f in faces:
        a = [math.atan2(p[i, 0] - c[0], p[i, 2] - c[2]) / math.tau + 0.5 for i, _ in f]
        if max(a) - min(a) > 0.5:
            a = [x + 1 if x < 0.5 else x for x in a]
        g = []
        for (i, _), x in zip(f, a):
            key = (i, round(x, 4))
            if key not in table:
                table[key] = len(uvs)
                uvs.append((x * rounds, (p[i, 1] - low) / (high - low) * 0.9 + 0.05))
            g.append((i, table[key]))
        out.append(g)
    body.add(v + n * push, w, out, np.array(uvs), cell)


def belt(body, cell, height, wide, push, color_cell="leather"):
    """Ceinture : un anneau posé sur la tunique, à hauteur de taille."""
    v, w, faces, _, _ = [p for p in body.parts if p[4] == cell][0]
    p = body.posed(v, w)
    near = np.abs(p[:, 1] - height) < 0.9
    c = p[near].mean(0)
    ring_v, ring_w, steps = [], [], 28
    for k in range(steps):
        a = k * math.tau / steps
        d = np.array([math.sin(a), 0, math.cos(a)])
        rel = p[near] - c
        rel[:, 1] = 0
        r = np.linalg.norm(rel, axis=1)
        facing = (rel @ d) / np.maximum(r, 1e-6) > 0.93
        reach = r[facing].max() if facing.any() else r.max()
        src = np.where(near)[0][np.argmin(np.linalg.norm(rel - d * reach, axis=1))]
        for h, extra in ((-wide, -0.03), (-wide * 0.8, push), (wide * 0.8, push), (wide, -0.03)):
            ring_v.append(np.array([c[0], height + h, c[2]]) + d * (reach + extra))
            ring_w.append(w[src])
    # Les points sont déjà en pose : on les ramène avant, la pose les y remettra.
    torso = NAMES.index("spine05")
    r, t = body.R["spine05"], body.T["spine05"]
    ring_v = [(q - t) @ r for q in ring_v]
    weights = np.zeros((len(ring_v), len(NAMES)), np.float32)
    weights[:, torso] = 1
    uvs = np.array([(k / steps * 0.98, j / 3 * 0.2 + 0.4) for k in range(steps + 1) for j in range(4)])
    out = []
    for k in range(steps):
        for j in range(3):
            q = (k + 1) % steps
            out.append([(k * 4 + j, k * 4 + j), (q * 4 + j, (k + 1) * 4 + j), (q * 4 + j + 1, (k + 1) * 4 + j + 1), (k * 4 + j + 1, k * 4 + j + 1)])
    body.add(np.array(ring_v), weights, out, uvs, color_cell)


def armour(b, waist):
    """Plastron, épaulières et jambières moulés sur la tunique et les bottes du héros."""
    clothes = b.parts
    v, w, faces, _, _ = [p for p in clothes if p[4] == "tunic"][0]
    b.parts = b.layers["plastron"] = []
    torso = [n for n in NAMES if simple_bone(n) in ("torso", "chest")]
    neck = b.at("neck01")[1]
    shell(b, torso, waist + 0.75, neck + 0.5, "plates", 0.38, (v, w, faces), 1.0)
    for s in "LR":
        arm = b.at("upperarm01." + s)[1]
        for k in range(3):                       # lames qui se recouvrent
            shell(b, [n for n in NAMES if n.endswith("." + s) and simple_bone(n)[:3] == "arm"], arm - 1.05 - 0.45 * k, arm + 1.3 - 0.75 * k, "plates", 0.72 - 0.14 * k, (v, w, faces), 0.8)
    b.parts = b.layers["bottes"] = []
    ankle, knee = b.at("foot.L")[1], b.at("lowerleg01.L")[1]
    fv, fw, ff, fu, _ = [p for p in clothes if p[4] == "shoes"][0]
    b.add(fv, fw, ff, fu, "plates", push=0.10)
    for s in "LR":
        shell(b, [f"lowerleg01.{s}", f"lowerleg02.{s}", f"foot.{s}"], ankle - 0.1, knee - 0.3, "plates", 0.72, None, 1.0)
    b.parts = clothes


def plates(size):
    """Tôle rayée, montée en lames horizontales rivetées."""
    a = np.asarray(weave("Metal009_2K-JPG/Metal009_2K_Color.jpg", size, 1, "a8a49c", 0.7).convert("L"), np.float32) / 255
    y, x = np.mgrid[0:size, 0:size] / size
    lame = (y * 5) % 1
    a = a * (0.86 + 0.26 * (1 - lame)) * (1 - 0.6 * np.exp(-((lame - 0.97) / 0.03) ** 2))
    dx, dy = ((x * 16) % 1 - 0.5) / 16, (lame - 0.14) / 5
    rivet = np.hypot(dx, dy) * 100
    a = np.where(rivet < 0.75, a * 1.35, np.where(rivet < 1.05, a * 0.55, a))
    soil = np.asarray(Image.open(os.path.join(PHOTOS, "rock_05_2k_jpg/rock_05_diff_2k.jpg")).convert("L").resize((size, size)), np.float32) / 255
    a = np.clip(a * (0.72 + 0.62 * soil), 0, 1)
    return Image.fromarray((np.dstack([a, a * 0.99, a * 0.97, np.ones_like(a)]) * 255).astype(np.uint8), "RGBA")


def hero():
    b = Body({
        "macrodetails/caucasian-male-young": 1, "macrodetails/universal-male-young-maxmuscle-averageweight": 0.35,
        "macrodetails/universal-male-young-averagemuscle-averageweight": 0.65, "macrodetails/height/male-young-averagemuscle-averageweight-minheight": 0.12,
        "chin/chin-width-incr": 0.35, "chin/chin-prominent-incr": 0.3, "head/head-square": 0.25,
    })
    waist = b.at("spine05")[1]
    knee, ankle = b.at("lowerleg01.L")[1], b.at("foot.L")[1]
    elbow, wrist = b.at("lowerarm01.L")[1], b.at("wrist.L")[1]
    b.outfit("outfit_male_casualsuit03", waist)
    b.tunic("tunic", waist, b.at("lowerleg01.L")[1] + 1.5, 0.30, 0.55)
    b.wear("shoes_shoes02", "shoes")
    b.wear("hair_short02", "hair")
    b.wear("eyes_low-poly", "eyes")
    b.wear("eyebrows_eyebrow001", "brows")
    for s in "LR":
        shell(b, [f"lowerleg01.{s}", f"lowerleg02.{s}", f"foot.{s}"], ankle - 0.1, knee - 0.55, "leather", 0.5)
        shell(b, [f"lowerarm01.{s}", f"lowerarm02.{s}"], wrist + 0.15, elbow - 0.7, "leather", 0.24)
    belt(b, "tunic", waist + 0.55, 0.28, 0.12)
    hidden = b.hidden
    b.skin("skin", lambda f: not any(hidden[i] for i, _ in f))
    armour(b, waist)
    export(b, "heros", 2048, CELLS)
    folds = shading("outfit_male_casualsuit03.jpg", 512, 0.9)
    sheet("heros", 2048, CELLS, {
        "skin": tex("skin_young_caucasian_male.jpg", 1024), "tunic": weave(CLOTH, 1024, 5, "3b4d58", 0.7), "trousers": weave(CLOTH, 512, 5, "4b3f33", 0.5, folds), "shirt": weave(CLOTH, 512, 5, "8f8670", 0.6),
        "leather": weave(LEATHER, 512, 1, "4a3222", 1.2), "shoes": tinted(tex("outfit_shoes02.jpg", 512), (0.95, 0.75, 0.6), 0.8), "hair": tinted(tex("hair_short02.png", 512), (0.62, 0.5, 0.42)),
        "plates": plates(512), "eyes": tex("eyes_brown.png", 256), "brows": tex("eyebrows_eyebrow001.png", 256),
    })


def goblin():
    b = Body({
        "macrodetails/caucasian-male-old": 1, "macrodetails/universal-male-old-maxmuscle-minweight": 1, "macrodetails/height/male-old-maxmuscle-minweight-minheight": 1,
        "nose/nose-scale-vert-incr": 1.2, "nose/nose-scale-depth-incr": 1.8, "nose/nose-hump-incr": 1.5, "nose/nose-point-down": 1.6, "nose/nose-volume-incr": 0.6,
        "ears/*-ear-scale-incr": 1.6, "ears/*-ear-shape-pointed": 1.8, "ears/*-ear-wing-incr": 1.6, "ears/*-ear-scale-vert-incr": 1.5,
        "chin/chin-prognathism-incr": 1, "chin/chin-prominent-incr": 1.2, "head/head-scale-horiz-incr": 1.0, "head/head-invertedtriangular": 0.8, "mouth/mouth-scale-horiz-incr": 1.4, "mouth/mouth-angles-down": 1,
        "eyes/*-eye-scale-incr": 0.9,
    })
    waist = b.at("spine05")[1]
    # Grosse tête sur un corps sec.
    neck, big = b.head("neck02"), FULL[:, [i for i, n in enumerate(NAMES) if simple_bone(n) == "head"]].sum(1)
    b.v = b.v + (b.v - neck) * (big * 0.24)[:, None]
    b.pose()
    v, w, faces, uvs, _, refs = b.proxy("body_male1591")
    skull = w[:, [i for i, n in enumerate(NAMES) if simple_bone(n) == "head"]].sum(1)
    b.tunic("tunic", waist, b.at("lowerleg01.L")[1] + 1.9, 0.12, 0.5)
    b.wear("eyes_low-poly", "eyes")
    belt(b, "tunic", waist + 0.55, 0.3, 0.12)
    # Corps allégé, mais tête complète : c'est elle qu'on regarde.
    b.add(v, w, faces, uvs, "skin", lambda f: min(skull[i] for i, _ in f) < 0.8)
    b.skin("skin", lambda f: min(big[i] for i, _ in f) > 0.55)
    export(b, "gobelin", 1024, CELLS)
    cells = {k: c for k, c in CELLS.items() if k != "plates"}
    skin = tinted(tex("skin_old_caucasian_male_bare.jpg", 1024), (0.50, 0.72, 0.42), 0.75)
    sheet("gobelin", 1024, cells, {
        "skin": skin, "tunic": weave(CLOTH, 1024, 5, "4a3a28", 1.0), "trousers": weave(CLOTH, 512, 3, "3a3026"), "leather": weave(LEATHER, 512, 1, "33241a", 1.2),
        "shoes": weave(LEATHER, 512, 1, "33241a"), "hair": tex("hair_short02.png", 256), "eyes": tinted(tex("eyes_brownlight.png", 256), (1.5, 1.2, 0.4)), "brows": tex("eyebrows_eyebrow001.png", 256), "shirt": weave(CLOTH, 256, 2, "4a3a28"),
    })


VILLAGE = {"skin": (0, 0, 0.5), "tunic": (0.5, 0, 0.25), "apron": (0.75, 0, 0.25), "hair": (0.5, 0.25, 0.25), "hair2": (0.75, 0.25, 0.25), "trousers": (0, 0.5, 0.25), "shirt": (0.25, 0.5, 0.25), "leather": (0.5, 0.5, 0.25), "shoes": (0.75, 0.5, 0.25), "eyes": (0, 0.75, 0.125), "brows": (0.125, 0.75, 0.125)}


def cut(v, w, p, faces, uvs, side):
    """Découpe un maillage le long de side(p) = 0 et garde la partie positive : bord net, quel que soit le découpage d'origine."""
    v, w, p, uvs, out, made = list(v), list(w), list(p), list(uvs), [], {}
    g = [side(q) for q in p]
    def between(a, b):
        key = tuple(sorted((a, b)))
        if key not in made:
            (i, s), (j, t) = key
            k = g[i] / (g[i] - g[j])
            for l, m, n in ((v, i, j), (w, i, j), (p, i, j), (uvs, s, t)):
                l.append(np.asarray(l[m]) * (1 - k) + np.asarray(l[n]) * k)
            g.append(0.0)
            made[key] = (len(v) - 1, len(uvs) - 1)
        return made[key]
    for f in faces:
        ring = []
        for a, b in zip(f, list(f[1:]) + [f[0]]):
            a, b = tuple(a), tuple(b)
            if g[a[0]] >= 0:
                ring.append(a)
            if g[a[0]] * g[b[0]] < 0:
                ring.append(between(a, b))
        out += [[ring[0], ring[i], ring[i + 1]] for i in range(1, len(ring) - 1)]
    return np.array(v), np.array(w), np.array(p), out, np.array(uvs)


def villager(name, shape, light, hems, hairs, skin, brows):
    """Habitant : la tunique, le tablier et les coiffures sont des couches à part, teintées par le jeu."""
    outfit = "outfit_male_casualsuit03"
    b = Body(shape)
    waist = b.at("spine05")[1]
    knee, ankle = b.at("lowerleg01.L")[1], b.at("foot.L")[1]
    hem, flare = hems(knee, ankle)
    b.outfit(outfit, waist)
    # Sous la tunique, la chemise ne se voit qu'aux manches et au col.
    v, w, faces, uvs, _ = b.parts.pop()
    q = b.posed(v, w)
    arms = [i for i, n in enumerate(NAMES) if simple_bone(n)[:3] in ARM]
    b.add(v, w, faces, uvs, "shirt", lambda f: w[[i for i, _ in f]][:, arms].sum() > 1.2 or q[[i for i, _ in f], 1].mean() > b.at("neck01")[1] - 1.4)
    b.wear("shoes_shoes02", "shoes")
    b.wear("eyes_low-poly", "eyes")
    b.wear("eyebrows_" + brows, "brows")
    for s in "LR":
        shell(b, [f"lowerleg01.{s}", f"lowerleg02.{s}", f"foot.{s}"], ankle - 0.1, knee - 0.9, "leather", 0.35)
    base = b.parts
    b.parts = b.layers["habit"] = []
    b.tunic("tunic", waist, hem, 0.30, flare)
    v, w, faces, uvs, _ = b.parts[0]
    b.parts = base + b.layers["habit"]
    belt(b, "tunic", waist + 0.55, 0.22, 0.12)
    base.append(b.parts[-1])
    # Tablier : le devant de la tunique, repris un peu plus en avant.
    p = b.posed(v, w)
    n = normals(p, faces)
    faces = [f for f in faces if all(n[i, 2] > 0.05 for i, _ in f)]
    wide = lambda q: np.interp(q[1], [waist - 0.2, waist + 1.4], [1.7, 0.95])
    for side in (lambda q: wide(q) - q[0], lambda q: wide(q) + q[0], lambda q: waist + 3.2 - q[1], lambda q: q[1] - max(hem, knee - 1.2)):
        v, w, p, faces, uvs = cut(v, w, p, faces, uvs, side)
    b.parts = b.layers["tablier"] = []
    b.add(v, w, faces, uvs, "apron", None, 0.2)
    for k, hair in enumerate(hairs):
        b.parts = b.layers[f"cheveux{k + 1}"] = []
        b.wear("hair_" + hair, "hair" if k == 0 else "hair2")
    b.parts = base
    # Mains d'un corps allégé, tête complète sans l'intérieur de la bouche.
    skull = lambda w: w[:, [i for i, n in enumerate(NAMES) if simple_bone(n) == "head"]].sum(1)
    fore = [i for i, n in enumerate(NAMES) if simple_bone(n)[:3] in ARM[1:]]
    v, w, faces, uvs, _, _ = b.proxy(light)
    b.add(v, w, faces, uvs, "skin", lambda f: w[[i for i, _ in f]][:, fore].sum() > 2)
    big, uv = skull(FULL), BASE["uvs"].reshape(-1, 2)
    neck = b.at("neck01")[1] - 0.6
    q = b.posed(b.v, FULL)
    b.skin("skin", lambda f: q[[i for i, _ in f], 1].mean() > neck and FULL[[i for i, _ in f]][:, arms].sum() < 0.4 and uv[[t for _, t in f], 0].mean() > 0.6 and not (uv[[t for _, t in f], 0].mean() > 0.74 and uv[[t for _, t in f], 1].mean() < 0.15) or min(big[i] for i, _ in f) < 0.9 and q[[i for i, _ in f], 1].mean() > neck)
    export(b, name, 1024, VILLAGE)
    folds = shading(outfit + ".jpg", 256, 0.9)
    pale = lambda h, k: tinted(tex(f"hair_{h}.png", 256), (k, k, k), 0.25)
    sheet(name, 1024, VILLAGE, {
        "skin": tex(skin, 512), "tunic": weave(CLOTH, 256, 3, "b4b0a8", 1.0), "apron": weave(LEATHER, 256, 1, "a89c8c", 0.9), "trousers": weave(CLOTH, 256, 3, "4b4236", 0.6, folds), "shirt": weave(CLOTH, 256, 3, "a39a84", 0.7),
        "leather": weave(LEATHER, 256, 1, "4a3222", 1.2), "shoes": tinted(tex("outfit_shoes02.jpg", 256), (0.95, 0.75, 0.6), 0.8), "hair": pale(hairs[0], 1.7), "hair2": pale(hairs[1], 1.7),
        "eyes": tex("eyes_brown.png", 128), "brows": tex(f"eyebrows_{brows}.png", 128),
    })


def villagers():
    villager("villageois", {
        "macrodetails/caucasian-male-young": 0.55, "macrodetails/caucasian-male-old": 0.45, "macrodetails/universal-male-young-averagemuscle-averageweight": 0.6, "macrodetails/universal-male-old-averagemuscle-averageweight": 0.4,
        "nose/nose-volume-incr": 0.5, "nose/nose-hump-incr": 0.4, "chin/chin-width-incr": 0.5, "head/head-round": 0.4,
    }, "body_male1591", lambda knee, ankle: (knee + 0.4, 0.6), ("short04", "short01"), "skin_middleage_caucasian_male.jpg", "eyebrow004")
    villager("villageoise", {
        "macrodetails/caucasian-female-young": 1, "macrodetails/universal-female-young-averagemuscle-averageweight": 1, "macrodetails/height/female-young-averagemuscle-averageweight-minheight": 0.1,
    }, "body_female1605", lambda knee, ankle: (ankle + 0.5, 1.5), ("rehmanpolanski_hair_bun_brown", "braid01"), "skin_young_caucasian_female.jpg", "eyebrow001")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    only = sys.argv[3:] or ["heros", "gobelin", "villageois"]
    for name, make in (("heros", hero), ("gobelin", goblin), ("villageois", villagers)):
        if name in only:
            make()
