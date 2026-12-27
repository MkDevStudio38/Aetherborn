#!/usr/bin/env python3
"""Fabrique les bruitages de assets/sons à partir d'enregistrements libres (CC0).

    tools/sons.py MIROIR FREESOUND [nom ...]

MIROIR    : dossier qui contient les dépôts GitHub zuujis-cc0/opengameart-sound-effect, -2, … -12
FREESOUND : dossier public/sounds du dépôt GitHub ChrisWu132/game-sfx
Demande numpy, scipy et ffmpeg. Chaque bruit a plusieurs versions, tirées au hasard dans le jeu :
nom_1.ogg, nom_2.ogg… Toutes sont ramenées au même volume ressenti.
La provenance de chaque fichier est écrite dans assets/sons/SOURCES.md.
"""
import json
import re
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import numpy as np
from scipy.signal import butter, resample, sosfilt

RATE = 44100
OUT = Path(__file__).resolve().parent.parent / "assets" / "sons"
MIRROR, FREE = Path(), Path()
used, cache = {}, {}


def find(ref):
    """« 9:paquet/fichier » dans le miroir d'OpenGameArt, ou « F:dossier/fichier » chez game-sfx."""
    if ref in cache:
        return cache[ref]
    where, path = ref.split(":", 1)
    if where == "F":
        file = FREE / path
    else:
        pack, name = path.split("/", 1)
        root = MIRROR / ("opengameart-sound-effect" + ("" if where == "1" else "-" + where)) / pack
        found = sorted(p for p in root.rglob("*") if p.name == name)
        if not found:
            sys.exit(f"introuvable : {ref}")
        file = found[0]
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(file), "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"], capture_output=True, check=True).stdout
    cache[ref] = np.frombuffer(raw, np.float32).astype(np.float64)
    return cache[ref]


def band(x, low=None, high=None):
    if low:
        x = sosfilt(butter(2, low, "high", fs=RATE, output="sos"), x)
    if high:
        x = sosfilt(butter(2, high, "low", fs=RATE, output="sos"), x)
    return x


def cut(ref, start=0.0, end=None, pitch=1.0, gain=1.0, at=0.0, low=None, high=None, out=0.04):
    """Un extrait : de start à end (secondes), rejoué pitch fois plus vite, donc plus aigu, et posé à l'instant at."""
    x = find(ref)[int(start * RATE):int(end * RATE) if end else None].copy()
    if end is None and start == 0:           # sans silence autour
        loud = np.flatnonzero(np.abs(x) > np.abs(x).max() * 0.02)
        x = x[max(0, loud[0] - 60):loud[-1] + 400]
    x /= np.abs(x).max() + 1e-9
    if pitch != 1:
        x = resample(x, int(len(x) / pitch))
    x = band(x, low, high)
    a, b = min(len(x), 100), min(len(x), int(out * RATE))
    x[:a] *= np.linspace(0, 1, a)
    x[-b:] *= np.linspace(1, 0, b) ** 1.5
    return ref, x * gain, int(at * RATE)


def loudness(x):
    """Volume ressenti : le quart de seconde le plus fort, sans les graves que l'on entend peu."""
    y, w = band(x, 150) ** 2, int(0.12 * RATE)
    y = np.concatenate([y, np.zeros(w)])
    total = np.concatenate([[0], np.cumsum(y)])
    return np.sqrt((total[w:] - total[:-w]).max() / w)


def mix(layers):
    x = np.zeros(max(len(s) + at for _, s, at in layers))
    for _, s, at in layers:
        x[at:at + len(s)] += s
    x = band(x, 35)
    for _ in range(3):                        # le limiteur baisse un peu le volume : on recommence
        x *= 0.17 / (loudness(x) + 1e-9)
        over = np.abs(x) > 0.6
        x[over] = np.sign(x[over]) * (0.6 + 0.28 * np.tanh((np.abs(x[over]) - 0.6) / 0.28))
    return x


def each(pattern, names, **how):
    return [[cut(pattern.format(n), **how)] for n in names]


def bones(order, step, pitch=1.0, late=0.0):
    """Des os qui s'entrechoquent, à un rythme irrégulier."""
    at, layers = late, []
    for i, n in enumerate(order):
        layers.append(cut(f"9:bones-rattle/{n}.ogg", pitch=pitch * (1 + 0.05 * ((i * 7) % 5 - 2)), gain=1 - 0.4 * ((i * 3) % 4) / 4, at=at))
        at += step * (0.7 + 0.6 * ((i * 5) % 7) / 6)
    return layers


TROLL, IDLE, SCRAP = "10:big-scary-troll-sounds/troll-roars_0.ogg", "10:big-scary-troll-sounds/troll-idle-noises_0.ogg", "10:big-scary-troll-sounds/scrapped-troll-sounds.ogg"
SNARL2, SNARL5 = "10:monster-snarls/monster-snarls-2_0.ogg", "10:monster-snarls/monster-snarl-5.ogg"
DOG1, DOG2 = "11:dog-sounds/Dog 1.wav", "11:dog-sounds/Dog 2.wav"
GROWL = "12:silent-beast-growls4/silent_beast_growl{}.mp3"
MOO, BAA, SHEEP = "8:baby-animals-sounds-pack/Moo.ogg", "8:baby-animals-sounds-pack/Baa.ogg", "9:sheep-baa/sheep_baa.flac"
RUMBLE, BOULDER, CAVE = "9:rumble-fx/rumble.wav", "9:moving-boulder/move_boulder_0.ogg", "9:cave-in/cave_in_-_starninjas_0.ogg"
SPELL = "1:150-combat-sound-effects/{}"

RECIPES = {
    # ----- Ferme -----
    "vache": lambda: [[cut(MOO, pitch=p, out=0.15)] for p in (0.82, 0.9, 0.75)],
    "mouton": lambda: [[cut(BAA)], [cut(SHEEP)], [cut(BAA, pitch=0.86)], [cut(SHEEP, pitch=1.12)]],
    "cochon": lambda: [[cut("F:freesound/pig-3.mp3", end=1.33)], [cut("F:freesound/pig-4.mp3", end=1.19)], [cut("F:freesound/pig-1.mp3", 1.85, 2.4)]],
    "poule": lambda: [[cut("F:freesound/chicken-1.mp3")], [cut("F:freesound/chicken-3.mp3", 0.38, 1.5)], [cut("F:freesound/chicken-4.mp3", 0.0, 1.6, out=0.2)], [cut("F:freesound/chicken-4.mp3", 2.4, 4.2, out=0.2)]],

    # ----- Tonnerre : son hennissement, ses sabots, et le sifflet qui l'appelle -----
    "cheval": lambda: [[cut("8:baby-animals-sounds-pack/Whinny.ogg", pitch=p, out=0.15)] for p in (0.92, 1.0, 0.96)],
    "sabot": lambda: [[cut(f"F:impact-sounds/impactSoft_medium_00{n}.mp3", pitch=0.72), cut(f"F:impact-sounds/footstep_grass_00{n}.mp3", pitch=0.7, gain=0.5, at=0.02)] for n in range(5)],
    "sabot_pierre": lambda: [[cut(f"F:impact-sounds/footstep_concrete_00{n}.mp3", pitch=0.8), cut(f"F:impact-sounds/impactPlank_medium_00{n}.mp3", pitch=0.8, gain=0.35)] for n in range(5)],
    "siffler": lambda: [[cut("10:sound-effects-pack/attention-whistle.wav")], [cut("10:sound-effects-pack/attention-whistle.wav", pitch=1.06)]],

    # ----- Bêtes hostiles : repérer le héros, attaquer, être touché, mourir -----
    "loup_alerte": lambda: [[cut(IDLE, 0.02, 1.9, pitch=1.12, out=0.4)], [cut(IDLE, 3.93, 5.7, pitch=1.15, out=0.3)], [cut(IDLE, 8.75, 10.6, pitch=1.2, out=0.4)]],
    "loup_attaque": lambda: [[cut("11:dog-snarl-grunt-grumble/dog-snarl.flac")], [cut("11:dog-snarl-grunt-grumble/dog-grumble.flac", pitch=1.1)], [cut("11:dog-grunt/dog-frieda-grunt-96khz-01.flac")], [cut(DOG2, 8.81, 9.46, pitch=0.85)]],
    "loup_touche": lambda: [[cut(DOG1, 0.05, 0.74, pitch=1.1)], [cut("11:dog-sounds/Dog Bark 2.wav", pitch=1.15)], [cut("11:dog-sounds/Dog Bark 3.wav", pitch=1.2)]],
    "loup_mort": lambda: [[cut(DOG2, 0.05, 0.97, pitch=1.05), cut(DOG1, 2.68, 3.13, gain=0.5, at=0.85)], [cut(DOG1, 0.05, 0.74), cut(DOG1, 5.76, 5.95, gain=0.5, at=0.75)]],
    "loup_hurle": lambda: [[cut("F:freesound/wolf_howl-1.mp3", 0.4, 5.0, out=0.8)], [cut("F:freesound/wolf_howl-2.mp3", 0.0, 4.75, out=0.8)]],
    "sanglier_alerte": lambda: [[cut(SNARL2, 0.3, 2.0, pitch=0.9, out=0.2)], [cut("11:monster-or-beast-sounds/Yucky Beast 6.wav", pitch=0.88)], [cut("11:monster-or-beast-sounds/Yucky Beast 3.wav", pitch=0.88)]],
    "sanglier_attaque": lambda: [[cut("11:monster-or-beast-sounds/Yucky Beast 6.wav", pitch=1.0)], [cut("11:monster-or-beast-sounds/Yucky Beast 5.wav", pitch=0.9)]],
    "sanglier_touche": lambda: [[cut("1:boar-0/boar_0.ogg")], [cut("11:monster-or-beast-sounds/Yucky Beast 1.wav")]],
    "sanglier_mort": lambda: [[cut("8:baby-animals-sounds-pack/Squeal.ogg", pitch=0.9)], [cut("10:80-cc0-creture-sfx-2/die_03.ogg", pitch=0.75)]],
    "araignee_alerte": lambda: [[cut("3:insect-sounds/insect3.ogg", pitch=0.8), cut("9:100-cc0-sfx-2/sfx100v2_air_01.ogg", 0, 0.8, gain=0.35, low=1200, out=0.4)], [cut("3:insect-sounds/insect2.ogg", pitch=0.85), cut("9:100-cc0-sfx-2/sfx100v2_air_02.ogg", gain=0.4, low=900)]],
    "araignee_attaque": lambda: [[cut("11:fantasy-sound-effects-tinysized-sfx/compressed-air-spray-01.wav", gain=0.6, out=0.15), cut("3:insect-sounds/insect4.ogg", pitch=0.8)], [cut("9:100-cc0-sfx-2/sfx100v2_air_02.ogg", 0, 0.5, gain=0.7, low=700, out=0.2), cut("3:insect-sounds/insect3.ogg")]],
    "araignee_touche": lambda: [[cut("3:insect-sounds/insect4.ogg"), cut("3:squish-sounds-effects/squish_02.mp3", gain=0.7)], [cut("3:insect-sounds/insect3.ogg", pitch=1.2), cut("3:squish-sounds-effects/squish_05.mp3", gain=0.7)]],
    "araignee_mort": lambda: [[cut("8:fleshy-bone-breaksnap-sfx/Wet Break 7.wav"), cut("3:insect-sounds/insect2.ogg", pitch=0.7, gain=0.7, at=0.2)], [cut("8:fleshy-bone-breaksnap-sfx/Wet Break 5.wav"), cut("3:insect-sounds/insect3.ogg", pitch=0.65, gain=0.7, at=0.2)]],
    "scorpion_alerte": lambda: [[cut("3:insect-sounds/insect3.ogg", pitch=0.6), cut("10:80-cc0-rpg-sfx/item_stone_03.ogg", pitch=0.9, gain=0.6, at=0.45)], [cut("10:80-cc0-rpg-sfx/item_stone_03.ogg", pitch=0.8), cut("3:insect-sounds/insect3.ogg", pitch=0.7, at=0.2)]],
    "scorpion_attaque": lambda: [[cut("8:deep-bone-crackbreak-sfx/Deep Break 5.wav", pitch=1.2), cut("3:insect-sounds/insect4.ogg", pitch=0.7, gain=0.7)], [cut("8:deep-bone-crackbreak-sfx/Deep Break 8.wav", pitch=1.3), cut("10:80-cc0-rpg-sfx/item_stone_04.ogg", gain=0.6)]],
    "scorpion_touche": lambda: [[cut("9:100-cc0-sfx-2/sfx100v2_stones_02.ogg", pitch=1.15)], [cut("10:80-cc0-rpg-sfx/stones_04.ogg")]],
    "scorpion_mort": lambda: [[cut("8:fleshy-bone-breaksnap-sfx/Wet Break 1.wav", pitch=0.9), cut("3:insect-sounds/insect3.ogg", pitch=0.55, gain=0.7, at=0.25)]],
    "crapaud_alerte": lambda: [[cut("10:monster-5/Monster.wav", 0.04, 1.3, pitch=1.0, out=0.25)], [cut("10:mutant-frog/mutant_frog-1.ogg", pitch=0.72), cut("10:mutant-frog/mutant_frog-1.ogg", pitch=0.66, at=0.55)]],
    "crapaud_attaque": lambda: [[cut("10:mutant-frog/mutant_frog-2.ogg", pitch=0.9)], [cut("10:mutant-frog/mutant_frog-1.ogg", pitch=0.8)]],
    "crapaud_touche": lambda: [[cut("10:mutant-frog/mutant_frog-1.ogg", pitch=1.05)], [cut("1:frog-croaks/croak_02.mp3", pitch=0.9)]],
    "crapaud_mort": lambda: [[cut("10:monster-5/Monster.wav", 1.6, 3.34, pitch=0.85, out=0.5), cut("3:squish-sounds-effects/squish_06.mp3", gain=0.6, at=0.1)], [cut("1:frog-croaks/croak_03.mp3", pitch=0.75), cut("3:squish-sounds-effects/squish_06.mp3", gain=0.6, at=0.3)]],
    "crachat": lambda: [[cut("10:80-cc0-creature-sfx/spit_01.ogg", pitch=0.8), cut("3:squish-sounds-effects/squish_06.mp3", gain=0.6)], [cut("10:80-cc0-creature-sfx/spit_03.ogg", pitch=0.8), cut("3:squish-sounds-effects/squish_01_0.mp3", gain=0.7)]],
    "golem_alerte": lambda: [[cut(BOULDER, pitch=0.6), cut(RUMBLE, 4, 5.8, gain=0.6, out=0.6), cut("10:75-cc0-breaking-falling-hit-sfx/bfh1_rock_falling_03.ogg", pitch=0.7, gain=0.6, at=0.5)], [cut("8:stone-door/stone_door.ogg", pitch=0.8), cut(RUMBLE, 8, 9.8, gain=0.5, out=0.6)]],
    "golem_attaque": lambda: [[cut(BOULDER, pitch=0.8), cut("10:75-cc0-breaking-falling-hit-sfx/bfh1_rock_falling_09.ogg", pitch=0.8, gain=0.5, at=0.2)], [cut("8:stone-door/stone_door.ogg", 0, 0.8, pitch=1.05, out=0.2)]],
    "golem_touche": lambda: [[cut("9:breaking-rock/rock_break_0.ogg")], [cut("10:75-cc0-breaking-falling-hit-sfx/bfh1_rock_falling_05.ogg", pitch=0.8)], [cut("9:100-cc0-sfx-2/sfx100v2_stones_01.ogg", pitch=0.8)]],
    "golem_mort": lambda: [[cut(CAVE, 0, 2.6, out=1.0), cut("9:breaking-rock/rock_break_0.ogg", pitch=0.7, gain=0.8)]],

    # ----- Gobelins, squelettes, feux follets -----
    "gobelin_alerte": lambda: each("3:25-sounds-from-avalanche-minigame/goblin{}.ogg", (0, 1, 2, 3)),
    "gobelin_attaque": lambda: each("11:goblins-sound-pack/goblin-{}.wav", (1, 5, 8, 10)),
    "gobelin_touche": lambda: each("11:goblins-sound-pack/goblin-{}.wav", (2, 11, 13, 14)),
    "gobelin_mort": lambda: each("11:goblins-sound-pack/goblin-{}.wav", (4, 12), pitch=0.92),
    "chef_alerte": lambda: [[cut("8:orc-voice/ORC GROWL.wav")], [cut("8:orc-voice/ORC GROWL 2.wav")], [cut("8:orc-voice/ORC LAUGH.wav", out=0.3)]],
    "chef_attaque": lambda: each("8:orc-voice/ORC {}.wav", ("GRUNT 1", "FIGHT 2", "FIGHT 3")),
    "chef_touche": lambda: each("11:monster-sound-pack-volume-1/{}.wav", ("Monster-1", "Monster-5", "Monster-6")),
    "chef_mort": lambda: [[cut("8:orc-voice/ORC DIES.wav", 4.05, 5.14, pitch=0.85, out=0.4)]],
    "squelette_alerte": lambda: [bones([0, 3, 6, 1, 8, 4], 0.075) + [cut("10:undead-moans/undead-1.ogg", gain=0.45, out=0.3)], bones([5, 9, 2, 8, 3], 0.08) + [cut("10:undead-moans/undead-3.ogg", gain=0.45, out=0.3)]],
    "squelette_attaque": lambda: [bones([2, 6, 9], 0.06) + [cut("10:undead-moans/undead-4.ogg", 0, 0.7, pitch=1.1, gain=0.6, out=0.2)], bones([4, 1, 8], 0.06) + [cut("10:undead-moans/undead-2.ogg", 0, 0.7, pitch=1.1, gain=0.6, out=0.2)]],
    "squelette_touche": lambda: [bones(o, 0.05) + [cut(f"8:deep-bone-crackbreak-sfx/Deep Break {n}.wav", gain=0.8)] for o, n in (([1, 5], 8), ([3, 8], 10), ([6, 0], 2))],
    "squelette_mort": lambda: [[cut("8:deep-bone-crackbreak-sfx/Deep Break 1.wav")] + bones([0, 4, 7, 2, 9, 5, 1, 8, 3, 6, 4], 0.085, 0.95, 0.12), [cut("8:deep-bone-crackbreak-sfx/Deep Break 7.wav")] + bones([3, 8, 1, 6, 0, 9, 4, 2, 7, 5], 0.09, 0.9, 0.12)],
    "follet_alerte": lambda: [[cut("9:7-ghast-sounds/ghast_cries.3.ogg", pitch=1.15, out=0.4), cut("9:100-cc0-sfx-2/sfx100v2_air_02.ogg", gain=0.3)], [cut("9:7-ghast-sounds/ghast_cries.1.ogg", pitch=1.1), cut("9:100-cc0-sfx-2/sfx100v2_air_02.ogg", gain=0.4)]],
    "follet_touche": lambda: [[cut("9:7-ghast-sounds/ghast_hurt.3.ogg", pitch=1.2)], [cut("9:7-ghast-sounds/ghast_cries.1.ogg", 0, 0.45, pitch=1.4, out=0.2)]],
    "follet_mort": lambda: [[cut("9:7-ghast-sounds/ghast_hurt.2.ogg", pitch=1.2, out=0.4), cut("11:ghost/ghost.wav", gain=0.5, at=0.1)]],

    # ----- Gardien de donjon et Bête du château -----
    "gardien_alerte": lambda: [[cut(TROLL, 7.08, 8.7, pitch=0.72, out=0.3), cut(RUMBLE, 4, 6.2, gain=0.4, out=0.8)], [cut(TROLL, 1.86, 2.91, pitch=0.62, out=0.3), cut(RUMBLE, 9, 11, gain=0.4, out=0.8)]],
    "gardien_attaque": lambda: [[cut(TROLL, 3.6, 4.58, pitch=0.8)], [cut(TROLL, 5.35, 6.33, pitch=0.78)], [cut(SCRAP, 0.01, 1.26, pitch=0.85)]],
    "gardien_touche": lambda: [[cut("9:breaking-rock/rock_break_0.ogg", pitch=0.75), cut("10:80-cc0-creature-sfx/roar_01.ogg", pitch=0.75, gain=0.6)], [cut("10:75-cc0-breaking-falling-hit-sfx/bfh1_rock_falling_05.ogg", pitch=0.7), cut("10:80-cc0-rpg-sfx/creature_hurt_01.ogg", pitch=0.75, gain=0.6)]],
    "gardien_mort": lambda: [[cut(SCRAP, 8.19, 9.38, pitch=0.55, out=0.5), cut(CAVE, 0, 3.6, gain=0.9, at=0.9, out=1.2)]],
    "bete_alerte": lambda: [[cut("9:wolf-monster-sound/wolf_monster_6.mp3", pitch=0.72, out=0.3), cut(GROWL.format("_2"), pitch=0.7, gain=0.6, at=0.1, out=0.5)], [cut(GROWL.format(""), pitch=0.85, out=0.5), cut(TROLL, 7.08, 8.7, pitch=0.7, gain=0.7, out=0.3)]],
    "bete_attaque": lambda: [[cut(GROWL.format("_1"), pitch=0.8)], [cut("10:80-cc0-rpg-sfx/creature_roar_02.ogg", pitch=0.7)], [cut("9:bear-growls/bear_02.flac", pitch=0.8)]],
    "bete_touche": lambda: [[cut("10:80-cc0-rpg-sfx/creature_roar_01.ogg", pitch=0.75)], [cut("10:80-cc0-creature-sfx/roar_02.ogg", pitch=0.75)], [cut("9:bear-growls/bear_01.flac", 0, 0.7, pitch=0.8, out=0.2)]],
    "bete_mort": lambda: [[cut("11:monster-or-beast-sounds/Dieing Beast.wav", pitch=0.65, out=0.3), cut(SCRAP, 8.19, 9.38, pitch=0.5, gain=0.7, at=0.3, out=0.8), cut(SPELL.format("low_frequency_explosion_000_48kHz_16bit_2s_84586419_s04.wav"), gain=0.7, at=2.1)]],

    # ----- Combat -----
    "elan": lambda: each("12:swishes-sound-pack/swish-{}.wav", (2, 4, 5, 8, 9)),
    "coup": lambda: each("12:37-hitspunches/hit{}.mp3.flac", ("03", "07", "08", "14", "18", "19")),
    "blesse": lambda: [[cut("F:impact-sounds/impactPunch_heavy_000.mp3"), cut("3:hurt-sound-effects/hurt_01_0.mp3", gain=0.5, at=0.03)], [cut("F:impact-sounds/impactPunch_heavy_002.mp3"), cut("10:80-cc0-creature-sfx/hurt_01.ogg", gain=0.4, at=0.03)], [cut("F:impact-sounds/impactPunch_heavy_003.mp3"), cut("3:hurt-sound-effects/hurt_04.mp3", gain=0.5, at=0.03)]],
    "secousse": lambda: [[cut(SPELL.format("Earth Spell Impact 5_s07.wav"), pitch=0.85, out=0.4), cut(RUMBLE, 4, 5.2, gain=0.4, out=0.6)], [cut(SPELL.format("Earth Spell Impact 4_s07.wav"), pitch=0.85, out=0.4), cut(RUMBLE, 10, 11.2, gain=0.4, out=0.6)]],
    "arc_tend": lambda: [[cut("8:medieval-sound-effects-weapon-textures/English Longbow Draw.wav", a, a + 0.85, low=120, out=0.15), cut("11:fantasy-weapons-and-apparel-sfx-library/quiver-leather-squeeze-0%d.wav" % n, gain=0.35)] for a, n in ((2.72, 5), (11.85, 7), (18.8, 8))],
    "arc_tire": lambda: [[cut("8:medieval-sound-effects-weapon-textures/%s Shoot.wav" % bow, a - 0.01, a + 0.28, out=0.1), cut("12:swishes-sound-pack/swish-%d.wav" % n, gain=0.3, pitch=1.3, at=0.03)] for bow, a, n in (("English Longbow", 0.46, 2), ("English Longbow", 2.11, 4), ("Scythian Recurve", 0.22, 5), ("Scythian Recurve", 2.98, 8))],
    "fleche_plante": lambda: [[cut("8:medieval-sound-effects-weapon-textures/Scythian Recurve %sArrow Approach.wav" % kind, a - 0.02, a + 0.3, out=0.12), cut("F:impact-sounds/impactWood_light_00%d.mp3" % n, gain=0.5, pitch=0.9)] for kind, a, n in (("", 1.17, 0), ("", 2.4, 1), ("Heavy ", 5.23, 2), ("Heavy ", 2.15, 3))],
    "fleche_touche": lambda: [[cut("12:37-hitspunches/hit%s.mp3.flac" % h, gain=0.8, pitch=1.2), cut("8:medieval-sound-effects-weapon-textures/Scythian Recurve Arrow Approach.wav", a - 0.01, a + 0.2, out=0.1)] for h, a in (("03", 1.17), ("08", 2.4), ("14", 4.24))],
    "carquois": lambda: each("11:fantasy-weapons-and-apparel-sfx-library/arrow-return-to-quiver-0{}.wav", (1, 2, 7)),
    "bouclier": lambda: [[cut(f"F:impact-sounds/impactPlank_medium_00{n}.mp3"), cut(f"F:impact-sounds/impactMetal_medium_00{n}.mp3", gain=0.45)] for n in (0, 2, 3)],
    "parade": lambda: [[cut("9:20-sword-sound-effects-attacks-and-clashes/sword_clash.3.ogg", out=0.15), cut("11:fantasy-sound-effects-tinysized-sfx/sword-clash-02.wav", gain=0.7)], [cut("9:20-sword-sound-effects-attacks-and-clashes/sword_clash.10.ogg", out=0.15), cut("11:fantasy-sound-effects-tinysized-sfx/sword-clash-01.wav", gain=0.7)]],
    "garde_brisee": lambda: [[cut("F:impact-sounds/impactWood_heavy_001.mp3", pitch=0.8), cut("8:fleshy-bone-breaksnap-sfx/Wet Break 9.wav", gain=0.5), cut("F:impact-sounds/impactMetal_heavy_002.mp3", gain=0.6, at=0.04)]],
    "sort_feu": lambda: [[cut("9:7-ghast-sounds/ghast_fireball.1.ogg")], [cut("11:fireball-1/105016__julien-matthey__jm-fx-fireball-01.wav", out=0.3)]],
    "sort_eau": lambda: [[cut(SPELL.format(f"Ice Spell Impact {n}_s06.wav"), out=0.3)] for n in (1, 3, 4)],
    "sort_terre": lambda: [[cut(SPELL.format(f"Earth Spell Impact {n}_s07.wav"), out=0.3)] for n in (1, 3)],
    "sort_air": lambda: [[cut(SPELL.format(f"Lightning Spell Impact {n}_s06.wav"), 0, 1.6, out=0.8)] for n in (1, 2)],
    "sort_impact": lambda: [[cut(SPELL.format("Fire Spell Impact 1_s06.wav"), out=0.3)], [cut(SPELL.format("Fire Spell Impact 5_s06.wav"), out=0.3)], [cut(SPELL.format("explosion_crunch_000_48kHz_16bit_0.78s_e875be4e_s04.wav"))]],

    # ----- Gestes de tous les jours -----
    "bois": lambda: [[cut("F:opengameart/wood_chop-1.mp3", 0.02, 0.5, out=0.15)]] + each("F:opengameart/wood_chop-{}.mp3", (2, 3, 4)),
    "pierre": lambda: each("F:impact-sounds/impactMining_00{}.mp3", (0, 1, 2, 3, 4)),
    "terre": lambda: [[cut(f"F:impact-sounds/impactSoft_medium_00{n}.mp3"), cut(f"F:impact-sounds/footstep_snow_00{n}.mp3", gain=0.6, at=0.04), cut("9:shovel-sound/shovel_0.ogg", 0, 0.2, gain=0.3)] for n in (0, 1, 3)],
    "pas_herbe": lambda: each("F:impact-sounds/footstep_grass_00{}.mp3", range(5)),
    "pas_neige": lambda: each("F:impact-sounds/footstep_snow_00{}.mp3", range(5)),
    "pas_pierre": lambda: each("F:impact-sounds/footstep_concrete_00{}.mp3", range(5)),
    "ramasser": lambda: [[cut("F:rpg-audio/handleSmallLeather.mp3")], [cut("F:rpg-audio/handleSmallLeather2.mp3")], [cut("F:rpg-audio/cloth2.mp3")]],
    "manger": lambda: each("F:opengameart/eat-{}.mp3", (1, 2, 3, 4)),
    "coffre": lambda: [[cut("F:rpg-audio/metalLatch.mp3"), cut("F:rpg-audio/doorOpen_1.mp3", at=0.12)], [cut("F:rpg-audio/metalLatch.mp3", pitch=0.9), cut("F:rpg-audio/doorOpen_2.mp3", at=0.12)]],
    "porte": lambda: [[cut("8:stone-door/stone_door.ogg"), cut(RUMBLE, 6, 7.6, gain=0.35, out=0.6)], [cut("8:stone-door/stone_door.ogg", pitch=0.88), cut(RUMBLE, 11, 12.6, gain=0.35, out=0.6)]],
    "porte_bois": lambda: [[cut("F:rpg-audio/doorOpen_1.mp3")], [cut("F:rpg-audio/doorClose_4.mp3")], [cut("F:rpg-audio/doorClose_1.mp3")]],
    "equiper": lambda: each("F:rpg-audio/{}.mp3", ("clothBelt", "clothBelt2", "handleSmallLeather")),
    "pieces": lambda: each("F:rpg-audio/{}.mp3", ("handleCoins", "handleCoins2")),
    "enclume": lambda: each("F:impact-sounds/impactMetal_heavy_00{}.mp3", (0, 2, 3)),
    "lait": lambda: [[cut("11:fantasy-sound-effects-tinysized-sfx/water-pour-01.wav", out=0.2)]],
    "tonte": lambda: [[cut("9:scissors/scissors_0.ogg")]],
    "eau": lambda: [[cut("F:opengameart/pour-1.mp3", 0, 1.3, out=0.4)], [cut("F:opengameart/splash-3.mp3", 0, 1.4, out=0.5)]],
}


def credits():
    """Auteur et page d'origine de chaque enregistrement, d'après les catalogues des deux dépôts."""
    pages, more = {}, {}
    for readme in MIRROR.glob("opengameart-sound-effect*/README.md"):
        for title, author, page in re.findall(r'<b><a href="[^"]+">([^<]+)</a></b><br><sub>by (.*?) · <a href="([^"]+)">source', readme.read_text()):
            pages[page.rsplit("/", 1)[1]] = (title, author, page)
    for kind, files in json.loads((FREE / ".." / ".." / "more-sounds.json").read_text()).items():
        for i, f in enumerate(files):
            more[f"{kind}-{i + 1}"] = f
    rows = []
    for ref, sounds in used.items():
        where, path = ref.split(":", 1)
        folder, name = path.split("/", 1)
        if where == "F" and folder in ("impact-sounds", "rpg-audio"):
            title, author, page = "Impact Sounds" if folder[0] == "i" else "RPG Audio", "Kenney", "https://kenney.nl/assets/" + folder
        elif where == "F":
            f = more[name.removesuffix(".mp3")]
            if "page" in f:
                title, author, page = "Freesound", f["by"], f["page"]
            else:
                name = f["from"].rsplit("/", 1)[1]
                title, author, page = pages[f["from"].split("/")[2]]
        else:
            title, author, page = pages[folder]
        rows.append((page, title, author, name, sounds))
    return rows


def write(job):
    name, i, layers = job
    x = mix(layers)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "-", "-c:a", "libvorbis", "-q:a", "4", "-map_metadata", "-1", "-bitexact", str(OUT / f"{name}_{i}.ogg")], input=x.astype(np.float32).tobytes(), check=True)
    return len(x) / RATE


def main():
    global MIRROR, FREE
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    MIRROR, FREE = Path(sys.argv[1]), Path(sys.argv[2])
    OUT.mkdir(parents=True, exist_ok=True)
    chosen = sys.argv[3:]
    jobs = []
    for name, recipe in RECIPES.items():
        if chosen and name not in chosen:
            continue
        for old in OUT.glob(name + "_[0-9]*.ogg"):
            old.unlink()
        for i, layers in enumerate(recipe(), 1):
            for ref, _, _ in layers:
                used.setdefault(ref, [])
                if name not in used[ref]:
                    used[ref].append(name)
            jobs.append((name, i, layers))
    with ThreadPoolExecutor() as pool:
        total = sum(pool.map(write, jobs))
    print(f"{len(list(OUT.glob('*.ogg')))} fichiers, {total:.0f} s")
    if chosen:
        return
    lines = ["# Origine des bruitages", "",
             "Tous ces enregistrements sont sous licence CC0 1.0 (domaine public), sans obligation de citation. Merci à leurs auteurs.",
             "Ils sont découpés, mélangés et mis au même volume par `tools/sons.py`.",
             "Copies utilisées : dépôts GitHub `zuujis-cc0/opengameart-sound-effect` à `-12`, et `ChrisWu132/game-sfx`.", "",
             "| Recueil | Auteur | Fichier | Bruitages |", "| --- | --- | --- | --- |"]
    for page, title, author, name, sounds in sorted(credits()):
        lines.append(f"| [{title}]({page}) | {author} | {name} | {', '.join(sounds)} |")
    (OUT / "SOURCES.md").write_text("\n".join(lines) + "\n")


if __name__ == "__main__":
    main()
