#!/usr/bin/env python3
"""Compose et joue toutes les musiques du jeu.

Usage : tools/musique.py [morceau...]     (sans argument : tous, dans assets/musique)

Chaque morceau est écrit ici, note par note. FluidSynth le joue avec la banque d'instruments MuseScore_General
(licence MIT), puis ffmpeg l'enregistre en Ogg Vorbis.
Prérequis Debian/Ubuntu : apt install fluidsynth musescore-general-soundfont ffmpeg python3-numpy

Écriture : « la mélodie | par mesures », une note = hauteur/durée en temps (A4/1.5), « - » = silence.
Une mesure qui ne tombe pas juste est refusée. Les accords donnent un nom par mesure, ou deux séparés par une virgule.
Le motif « la do si sol la » est la chanson d'Aélis, celle que l'on entend au loin au château : il revient partout.
"""
import os
import random
import re
import struct
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor

import numpy as np

BANK = os.environ.get("BANQUE", "/usr/share/sounds/sf3/MuseScore_General.sf3")
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "musique")
RATE = 44100
TICKS = 480

# Numéros General MIDI.
CELESTA, VIBES, MARIMBA, BELLS, DULCIMER, ORGAN, GUITAR = 8, 11, 12, 14, 15, 19, 24
VIOLIN, CELLO, BASS, TREMOLO, PIZZ, HARP, TIMPANI = 40, 42, 43, 44, 45, 46, 47
STRINGS, SOFT_STRINGS, AAHS, OOHS, TRUMPET, TROMBONE, TUBA, HORN = 48, 49, 52, 53, 56, 57, 58, 60
OBOE, ENGLISH_HORN, BASSOON, CLARINET, FLUTE, RECORDER, FIDDLE, TAIKO = 68, 69, 70, 71, 73, 74, 110, 116
SUSTAINED = {ORGAN, VIOLIN, CELLO, BASS, TREMOLO, STRINGS, SOFT_STRINGS, AAHS, OOHS, TRUMPET, TROMBONE, TUBA, HORN,
             OBOE, ENGLISH_HORN, BASSOON, CLARINET, FLUTE, RECORDER, FIDDLE}

STEPS = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}
KINDS = {"": (0, 4, 7), "m": (0, 3, 7), "5": (0, 7), "sus4": (0, 5, 7), "sus2": (0, 2, 7), "7": (0, 4, 7, 10),
         "m7": (0, 3, 7, 10), "maj7": (0, 4, 7, 11)}


def pitch_class(name):
    return (STEPS[name[0]] + name.count("#") - name[1:].count("b")) % 12


def note(name):
    m = re.fullmatch(r"([A-G][#b]?)(\d)", name)
    if not m:
        raise ValueError(f"note inconnue : {name}")
    # Do bémol et si dièse changent d'octave : ils ne servent pas ici.
    return pitch_class(m[1]) + 12 * (int(m[2]) + 1)


def chord(name):
    """(basse, notes de l'accord), en classes de hauteur."""
    top, _, low = name.partition("/")
    m = re.fullmatch(r"([A-G][#b]?)(.*)", top)
    root = pitch_class(m[1])
    return pitch_class(low) if low else root, [(root + i) % 12 for i in KINDS[m[2]]]


class Piece:
    def __init__(self, name, bpm, meter, bars, loop=False, tail=5.0, level=-20.0):
        self.name, self.bpm, self.meter, self.bars, self.loop, self.tail, self.level = name, bpm, meter, bars, loop, tail, level
        self.events, self.channels = [], {}
        self.rng = random.Random(name)

    def channel(self, inst, vol, pan, reverb):
        key = (inst, pan)
        if key not in self.channels:
            free = [c for c in range(16) if c != 9 and c not in self.channels.values()]
            self.channels[key] = c = free[0]
            self.events += [(0, 0, bytes([0xC0 | c, inst])), (0, 0, bytes([0xB0 | c, 7, vol])), (0, 0, bytes([0xB0 | c, 10, pan])),
                            (0, 0, bytes([0xB0 | c, 91, reverb])), (0, 0, bytes([0xB0 | c, 11, 110]))]
        return self.channels[key]

    def play(self, ch, beat, length, key, vel, human=0.012):
        shift = self.rng.gauss(0, human) * self.bpm / 60 if human else 0
        on = max(0, int((beat + max(-0.04, min(0.04, shift))) * TICKS))
        off = max(on + 20, int((beat + length) * TICKS))
        vel = max(1, min(127, int(vel + self.rng.gauss(0, 3))))
        self.events += [(on, 2, bytes([0x90 | ch, key, vel])), (off, 1, bytes([0x80 | ch, key, 0]))]

    def swell(self, ch, beat, length, low=88, high=118):
        """Souffle ou archet : une note tenue monte un peu, puis retombe."""
        n = max(3, int(length * 4))
        for i in range(n):
            x = i / (n - 1)
            v = low + (high - low) * np.sin(np.pi * min(1, x * 0.9 + 0.1)) ** 0.7
            self.events.append((int((beat + x * length * 0.96) * TICKS), 0, bytes([0xB0 | ch, 11, int(v)])))

    def melody(self, inst, bar, text, vel=80, vol=100, pan=64, reverb=70, octave=0, slur=0.98):
        ch = self.channel(inst, vol, pan, reverb)
        for n, line in enumerate(b for b in text.split("|") if b.strip()):
            beat = 0.0
            for token in line.split():
                name, _, d = token.partition("/")
                d = float(d)
                if name != "-":
                    at = (bar + n) * self.meter + beat
                    accent = 6 if beat == 0 else 0
                    self.play(ch, at, d * slur, note(name) + 12 * octave, vel + accent)
                    if inst in SUSTAINED and d * 60 / self.bpm > 0.9:
                        self.swell(ch, at, d)
                beat += d
            if abs(beat - self.meter) > 1e-6:
                raise ValueError(f"{self.name}, mesure {bar + n} : {beat} temps au lieu de {self.meter} : {line}")

    def harmony(self, bar, chords):
        """(temps, durée, basse, notes) de chaque accord."""
        for n, names in enumerate(chords.split()):
            parts = names.split(",")
            for i, name in enumerate(parts):
                d = self.meter / len(parts)
                yield ((bar + n) * self.meter + i * d, d, *chord(name))

    def pad(self, inst, bar, chords, centre=60, voices=4, vel=62, vol=80, pan=64, reverb=80):
        """Accords tenus. Chaque voix va à la note la plus proche ; une note commune est retenue."""
        ch = self.channel(inst, vol, pan, reverb)
        last, held = None, {}
        for at, d, _, tones in self.harmony(bar, chords):
            pool = [k for k in range(centre - 14, centre + 15) if k % 12 in tones]
            if last is None:
                pool.sort(key=lambda k: abs(k - centre))
                now = sorted(pool[:voices])
            else:
                now = []
                for v in last:
                    best = min((k for k in pool if k not in now), key=lambda k: abs(k - v) + 0.08 * abs(k - centre), default=None)
                    if best is not None:
                        now.append(best)
                # Un accord sans tierce sonnerait creux.
                for t in tones[:3]:
                    if all(k % 12 != t for k in now):
                        spare = [k for k in now if sum(j % 12 == k % 12 for j in now) > 1]
                        if spare:
                            now.remove(spare[0])
                            now.append(min((k for k in pool if k % 12 == t), key=lambda k: abs(k - spare[0])))
                now = sorted(set(now))
            for k in list(held):
                if k not in now:
                    self.play(ch, held[k], at - held[k] + 0.05, k, vel, 0.02)
                    del held[k]
            for k in now:
                held.setdefault(k, at)
            self.swell(ch, at, d, 92, 112)
            last, end = now, at + d
        for k, start in held.items():
            self.play(ch, start, end - start, k, vel, 0.02)

    def arp(self, inst, bar, chords, pattern, base=48, step=0.5, vel=62, vol=90, pan=64, reverb=70, ring=2.0, bass=True):
        """Accords égrenés : chaque chiffre est un rang dans l'accord à partir de « base », « . » un silence."""
        ch = self.channel(inst, vol, pan, reverb)
        ranks = pattern.split()
        for at, d, low, tones in self.harmony(bar, chords):
            ladder = [k for k in range(base, base + 48) if k % 12 in tones]
            floor = next(k for k in range(base - 5, base + 7) if k % 12 == low)
            for i in range(int(round(d / step))):
                r = ranks[i % len(ranks)]
                if r == ".":
                    continue
                key = floor if r == "0" and bass else ladder[int(r)]
                self.play(ch, at + i * step, min(step * ring * 2, d - i * step + 0.3), key, vel + (8 if i == 0 else 0) - (i % 2) * 5)

    def bass(self, inst, bar, chords, rhythm="1", base=33, vel=70, vol=95, pan=64, reverb=50, slur=0.95):
        """Basse : « rhythm » donne les durées dans l'accord, en fractions ; un « 5 » devant prend la quinte."""
        ch = self.channel(inst, vol, pan, reverb)
        for at, d, low, tones in self.harmony(bar, chords):
            floor = next(k for k in range(base, base + 12) if k % 12 == low)
            t = 0.0
            for r in rhythm.split():
                fifth, r = r.startswith("5:"), r.removeprefix("5:")
                n = float(r) * d
                key = floor + (7 if fifth and (floor + 7) % 12 in tones else 0)
                self.play(ch, at + t, n * slur, key, vel + (6 if t == 0 else 0))
                t += n

    def riff(self, inst, bar, chords, steps, base=38, step=0.5, vel=84, vol=100, pan=64, reverb=45, short=0.7):
        """Formule rythmique : écarts en demi-tons depuis la fondamentale de chaque accord."""
        ch = self.channel(inst, vol, pan, reverb)
        steps = steps.split()
        for at, d, low, tones in self.harmony(bar, chords):
            floor = next(k for k in range(base, base + 12) if k % 12 == low)
            third = next((i for i in (3, 4) if (low + i) % 12 in tones), 7)
            for i in range(int(round(d / step))):
                s = steps[i % len(steps)]
                if s != ".":
                    self.play(ch, at + i * step, step * short, floor + (third if s == "t" else int(s)), vel + (12 if i % 4 == 0 else 0), 0.005)

    def drums(self, bar, bars, step=0.5, vol=95, reverb=60, **lines):
        """Percussions : une ligne par instrument, « X » fort, « x » doux."""
        keys = dict(tambourin=54, conga_bas=64, conga=63, conga_mat=62, cymbale=49, roulante=59, triangle=81, maracas=70, grosse=35, claves=75)
        self.events += [(0, 0, bytes([0xB9, 7, vol])), (0, 0, bytes([0xB9, 91, reverb]))]
        for name, text in lines.items():
            hits = text.replace(" ", "")
            for i in range(int(bars * self.meter / step)):
                c = hits[i % len(hits)]
                if c != ".":
                    self.play(9, bar * self.meter + i * step, step * 0.9, keys[name], 96 if c == "X" else 58, 0.006)

    def hits(self, inst, bar, bars, key, text, step=0.5, loud=100, soft=66, vol=110, pan=64, reverb=60):
        """Timbales et tambours graves, sur une seule note."""
        ch, text = self.channel(inst, vol, pan, reverb), text.replace(" ", "")
        for i in range(int(bars * self.meter / step)):
            c = text[i % len(text)]
            if c != ".":
                self.play(ch, bar * self.meter + i * step, step * 1.5, note(key), loud if c == "X" else soft, 0.005)

    # ----- Du texte au son. -----

    def midi(self):
        def number(n):
            out = [n & 127]
            while n := n >> 7:
                out.append(n & 127 | 128)
            return bytes(reversed(out))
        track, now = b"\0\xff\x51\x03" + int(60e6 / self.bpm).to_bytes(3, "big"), 0
        for t, _, data in sorted(self.events, key=lambda e: e[:2]):
            track += number(t - now) + data
            now = t
        end = int((self.bars * self.meter + self.tail * self.bpm / 60) * TICKS)
        track += number(max(0, end - now)) + b"\xff\x2f\0"
        return b"MThd" + struct.pack(">IHHH", 6, 0, 1, TICKS) + b"MTrk" + struct.pack(">I", len(track)) + track

    def render(self, folder):
        length = self.bars * self.meter * 60 / self.bpm
        with tempfile.TemporaryDirectory() as tmp:
            mid, raw = os.path.join(tmp, "m.mid"), os.path.join(tmp, "m.raw")
            with open(mid, "wb") as f:
                f.write(self.midi())
            subprocess.run(["fluidsynth", "-ni", "-q", "-g", "0.35", "-r", str(RATE), "-O", "float", "-T", "raw", "-F", raw,
                            "-o", "synth.reverb.room-size=0.82", "-o", "synth.reverb.damp=0.35", "-o", "synth.reverb.width=0.9",
                            "-o", "synth.reverb.level=0.75", "-o", "synth.chorus.active=0", "-o", "synth.polyphony=512", BANK, mid],
                           check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            sound = np.fromfile(raw, np.float32).reshape(-1, 2).astype(np.float64)
        n = int(round(length * RATE))
        if self.loop:
            # La résonance de la fin passe sous le début : la boucle ne s'entend pas.
            body, rest = sound[:n].copy(), sound[n:2 * n]
            body[:len(rest)] += rest
            sound = body
        else:
            sound = sound[:n + int(self.tail * RATE)]
            fade = int(2.5 * RATE)
            sound[-fade:] *= np.linspace(1, 0, fade)[:, None] ** 1.5
        pcm = lambda s: s.astype(np.float32).tobytes()
        source = ["ffmpeg", "-hide_banner", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "2", "-i", "-"]
        report = subprocess.run([*source, "-af", "ebur128", "-f", "null", "-"], input=pcm(sound), capture_output=True, check=True).stderr.decode()
        loud = float(re.findall(r"I:\s+(-?[\d.]+) LUFS", report)[-1])
        sound *= 10 ** ((self.level - loud) / 20)
        # Limiteur doux : seules les pointes au-dessus de 0,7 sont arrondies.
        over = np.abs(sound) > 0.7
        sound[over] = np.sign(sound[over]) * (0.7 + 0.25 * np.tanh((np.abs(sound[over]) - 0.7) / 0.25))
        path = os.path.join(folder, self.name + ".ogg")
        subprocess.run([*source, "-c:a", "libvorbis", "-q:a", "2.5", "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", path], input=pcm(sound), capture_output=True, check=True)
        print(f"{self.name:12} {len(sound) / RATE:6.1f} s  {os.path.getsize(path) / 1024:6.0f} Ko  pointe {np.abs(sound).max():.2f}  écrêté {over.mean() * 100:.3f} %")


# ----- Les morceaux. -----

def titre():
    """Menu : le thème d'Aélis, de la harpe seule à l'orchestre."""
    p = Piece("titre", 72, 4, 31)
    a, b = "Am,G F C G Am,G F G Am", "F G Em Am F G Am E"
    theme = """A4/1.5 C5/.5 B4/1 G4/1 | A4/3 F4/1 | G4/1.5 A4/.5 C5/1 E5/1 | D5/3 B4/1
             | C5/1.5 E5/.5 D5/1 B4/1 | A4/1 C5/1 F5/2 | D5/1 B4/1 G4/1 B4/1 | A4/4"""
    p.arp(HARP, 0, "Am F Am G", "0 2 3 4 5 4 3 2", base=45, vel=92, vol=112, pan=44)
    p.arp(HARP, 4, f"{a} {b} {a} F,G Am", "0 2 3 4 5 4 3 2", base=45, vel=66, vol=112, pan=44)
    p.arp(HARP, 30, "Am", "0 2 3 4 5 6 7 .", base=45, vel=52, pan=44)
    p.melody(FLUTE, 4, theme, vel=78, vol=92, pan=74)
    p.pad(SOFT_STRINGS, 4, a, centre=57, vel=50, vol=70)
    p.pad(STRINGS, 12, f"{b} {a} F,G Am Am", centre=60, vel=62, vol=78)
    p.melody(OBOE, 12, """C5/1 A4/1 F5/2 | E5/.5 D5/1.5 G4/1 B4/1 | B4/1.5 G4/.5 E5/2 | C5/1 B4/.5 C5/.5 A4/2
             | A4/1 C5/1 F5/1 A5/1 | G5/1.5 F5/.5 D5/1 B4/1 | C5/1 E5/1 A5/2 | G#5/2 B5/1 E5/1""", vel=80, vol=90, pan=56)
    p.bass(CELLO, 12, f"{b} {a} F,G Am Am", vel=64, vol=88, pan=80, base=36)
    p.melody(HORN, 20, theme, vel=84, vol=98, pan=52, octave=-1)
    p.melody(VIOLIN, 20, theme, vel=70, vol=78, pan=40)
    p.pad(AAHS, 20, f"{a} F,G Am Am", centre=62, vel=62, vol=72)
    p.hits(TIMPANI, 20, 8, "A2", "x....... ......xX", soft=50, loud=64, vol=88)
    p.melody(FLUTE, 28, "A4/1.5 C5/.5 B4/1 G4/1 | A4/4 | -/4", vel=62, vol=92, pan=74)
    return p


def plaine():
    """Prairies et plages, de jour : une valse au grand air."""
    p = Piece("plaine", 96, 3, 46)
    a, b = "G D/F# Em C G D C D", "Em Bm C G Am C Dsus4 D"
    air = "D5/2 B4/1 | A4/2 D5/1 | G5/2 E5/1 | E5/1 D5/1 C5/1 | B4/2 D5/1 | F#5/1.5 E5/.5 D5/1 | E5/1 G5/1 E5/1 | D5/3"
    rise = "G5/2 F#5/1 | F#5/1 D5/1 B4/1 | C5/1 E5/1 G5/1 | D5/3 | C5/1 E5/1 A5/1 | G5/1 E5/1 C5/1 | D5/2 E5/1 | F#5/3"
    p.arp(HARP, 0, f"G C G D {a} {b} {a} {b} {a} G G", "0 3 4 5 4 3", base=43, vel=58, vol=92, pan=42)
    p.melody(FLUTE, 4, air + "|" + rise, vel=78, vol=92, pan=74)
    p.pad(SOFT_STRINGS, 12, b, centre=59, vel=52, vol=72)
    p.pad(STRINGS, 20, f"{a} {b} {a} G G", centre=59, vel=58, vol=74)
    p.bass(PIZZ, 12, f"{b} {a} {b} {a} G G", vel=66, vol=92, base=36, pan=84)
    p.melody(OBOE, 20, air, vel=78, vol=88, pan=58)
    p.melody(CELLO, 20, "G3/3 | F#3/3 | G3/2 B3/1 | C4/3 | D4/2 B3/1 | A3/3 | G3/2 E3/1 | F#3/3", vel=66, vol=88, pan=88)
    p.melody(VIOLIN, 28, rise, vel=74, vol=84, pan=44)
    p.melody(HORN, 28, "E4/3 | D4/3 | E4/3 | D4/2 B3/1 | C4/3 | E4/3 | G4/3 | A4/3", vel=66, vol=82, pan=54)
    p.melody(FLUTE, 36, air + "| B4/3 | G4/3", vel=74, vol=92, pan=74)
    p.melody(CLARINET, 36, "B4/2 G4/1 | F#4/2 A4/1 | B4/2 G4/1 | G4/2 E4/1 | G4/2 B4/1 | A4/2 F#4/1 | G4/1 E4/1 G4/1 | F#4/3", vel=60, vol=78, pan=60)
    return p


def route():
    """L'aventure : guitare, cor et cordes. Partout de jour sauf au désert, au marais et dans la neige."""
    p = Piece("route", 88, 4, 29)
    a, b = "D C G D D C G Asus4,A", "Bm G D A G D/F# Em A"
    call = """D4/1 A4/2 G4/1 | E4/1 G4/1 C5/2 | B4/1.5 A4/.5 G4/1 B4/1 | A4/4
            | D4/1 A4/2 B4/1 | C5/1.5 B4/.5 G4/1 E4/1 | G4/1 B4/1 D5/2 | D5/2 C#5/2"""
    p.arp(GUITAR, 0, f"D D {a} {b} {a} G D", "0 3 4 5 3 4 5 4", base=40, vel=68, vol=100, pan=48, ring=1.5)
    p.arp(GUITAR, 28, "D", "0 3 4 5 6 . . .", base=40, vel=58, vol=100, pan=48)
    p.melody(HORN, 2, call, vel=78, vol=98, pan=56)
    p.pad(SOFT_STRINGS, 6, "D C G Asus4,A " + b, centre=59, vel=56, vol=74)
    p.melody(OBOE, 10, """B4/1 D5/1 F#5/2 | G5/1.5 F#5/.5 D5/1 B4/1 | A4/1 D5/1 F#5/1 A5/1 | E5/3 C#5/1
             | D5/1 B4/1 G5/2 | F#5/1 E5/.5 D5/.5 A4/2 | B4/1 E5/1 G5/1 F#5/1 | E5/4""", vel=80, vol=90, pan=72)
    p.bass(PIZZ, 10, f"{b} {a} G D D", ".5 5:.5", vel=68, vol=94, base=36, pan=82)
    p.pad(STRINGS, 18, f"{a} G D D", centre=62, vel=66, vol=80)
    p.melody(VIOLIN, 18, call, vel=80, vol=88, pan=40, octave=1)
    p.melody(HORN, 18, call + "| B4/2 G4/2 | A4/4 | -/4", vel=84, vol=98, pan=56)
    p.drums(10, 16, vol=72, conga_bas="x.....x.", tambourin="..x...x.")
    p.hits(TIMPANI, 17, 1, "A2", "....xxxX", soft=50, loud=72, vol=88)
    return p


def foret():
    """Forêt : la clarinette sous les feuilles, en mi dorien."""
    p = Piece("foret", 70, 4, 29)
    a, b = "Em A Em D G A C Bm", "C D Em Em Am Em/G C B"
    song = """E4/1 G4/.5 A4/.5 B4/2 | C#5/1.5 B4/.5 A4/2 | G4/.5 A4/.5 B4/1 E5/2 | D5/1.5 A4/.5 F#4/2
            | G4/1 B4/1 D5/1.5 E5/.5 | C#5/3 A4/1 | G4/1 C5/1 B4/.5 A4/.5 G4/1 | F#4/4"""
    p.arp(HARP, 0, f"Em Em {a} {b} {a} Em Em", "0 3 2 4 3 5 4 3", base=40, vel=56, vol=92, pan=46)
    p.arp(HARP, 28, "Em", "0 2 4 5 7 . . .", base=40, vel=50, vol=92, pan=46)
    p.melody(CLARINET, 2, song, vel=74, vol=96, pan=70)
    p.pad(SOFT_STRINGS, 6, f"G A C Bm {b} {a} Em Em Em", centre=57, vel=52, vol=74)
    p.melody(FLUTE, 10, """E5/1.5 D5/.5 C5/1 G4/1 | A4/1 D5/1 F#5/2 | G5/1 F#5/.5 E5/.5 B4/2 | -/1 E4/1 G4/1 B4/1
             | C5/1.5 B4/.5 A4/1 E4/1 | G4/1 B4/1 E5/2 | E5/1 C5/1 G4/1 E4/1 | F#4/2 D#4/2""", vel=76, vol=90, pan=58)
    p.bass(CELLO, 10, f"{b} {a} Em Em Em", vel=60, vol=84, base=36, pan=84)
    p.melody(ENGLISH_HORN, 18, song, vel=74, vol=90, pan=70)
    p.melody(VIBES, 18, """-/2 B5/1 G5/1 | -/2 E5/1 A5/1 | -/2 G5/1 B5/1 | -/2 A5/1 F#5/1
             | -/2 G5/1 B5/1 | -/2 A5/1 E5/1 | -/2 E5/1 G5/1 | -/2 F#5/1 D5/1 | -/2 B5/1 G5/1 | E5/4 | -/4""", vel=66, vol=104, pan=36)
    return p


def marais():
    """Marais : un basson qui patauge."""
    p = Piece("marais", 62, 4, 21)
    a = "Cm Cm Ab G Cm Fm Db G"
    mud = """C3/1 Eb3/.5 D3/.5 G3/2 | F3/.5 Eb3/.5 D3/1 C3/2 | Eb3/1 C3/1 Ab3/2 | G3/1.5 F3/.5 D3/1 B2/1
           | C3/1 G3/1 Eb4/1 D4/1 | C4/1 Ab3/1 F3/2 | Ab3/1 F3/1 Db3/2 | D3/1 B2/1 G2/2"""
    p.arp(PIZZ, 0, f"Cm Cm {a} {a} Cm Cm", "0 . 3 . 2 . 4 3", base=36, vel=62, vol=94, pan=50)
    p.arp(MARIMBA, 2, f"{a} {a} Cm", ". 4 . . 5 . 3 .", base=48, vel=68, vol=104, pan=78)
    p.melody(BASSOON, 2, mud, vel=80, vol=102, pan=60)
    p.pad(SOFT_STRINGS, 2, f"{a} {a} Cm Cm Cm", centre=55, vel=48, vol=70)
    p.melody(ENGLISH_HORN, 10, mud, vel=74, vol=92, pan=72, octave=1)
    p.melody(CELLO, 10, "C3/4 | C3/4 | Ab2/4 | G2/4 | C3/4 | F2/4 | Db3/4 | G2/4 | C3/4 | C3/4 | -/4", vel=62, vol=84, pan=86)
    p.melody(CELESTA, 10, """-/3 G5/1 | -/4 | -/2 C6/1 Ab5/1 | -/4 | -/3 Eb6/1 | -/4 | -/2 F5/1 Ab5/1 | -/2 B5/1 D6/1 | -/2 C6/2""", vel=64, vol=104, pan=34)
    return p


def desert():
    """Désert : cor anglais et tympanon sur un bourdon de ré."""
    p = Piece("desert", 84, 4, 30)
    a, b = "D D Eb D Gm D Cm D", "Gm Cm D D Eb Cm D D"
    dune = """D4/1.5 Eb4/.5 F#4/1 G4/1 | A4/3 G4/.5 F#4/.5 | G4/1 Bb4/1 A4/.5 G4/.5 Eb4/1 | F#4/1.5 Eb4/.5 D4/2
            | D5/1.5 C5/.5 Bb4/1 A4/1 | A4/1 Bb4/.5 A4/.5 F#4/2 | G4/1 Eb4/1 C4/.5 D4/.5 Eb4/1 | D4/4"""
    p.melody(BASS, 0, "|".join(["D2/4"] * 30), vel=54, vol=84, slur=1.0)
    p.arp(DULCIMER, 0, f"D5 D5 D5 D5 {a} {b} {a} D5 D5", "0 . 2 3 . 2 4 .", base=50, vel=78, vol=108, pan=44, ring=1)
    p.melody(ENGLISH_HORN, 4, dune, vel=82, vol=98, pan=70)
    p.melody(VIOLIN, 12, """Bb4/1 D5/1 G5/2 | Eb5/1.5 D5/.5 C5/1 G4/1 | F#5/1 Eb5/.5 D5/.5 A4/2 | -/1 A4/.5 Bb4/.5 C5/1 D5/1
             | Eb5/2 D5/.5 C5/.5 Bb4/1 | C5/1 Bb4/.5 A4/.5 G4/2 | A4/1 G4/.5 F#4/.5 Eb4/1 F#4/1 | D4/4""", vel=78, vol=88, pan=54)
    p.pad(SOFT_STRINGS, 12, f"{b} {a} D5 D5", centre=57, vel=50, vol=70)
    p.melody(ENGLISH_HORN, 20, dune, vel=82, vol=98, pan=70)
    p.melody(FLUTE, 20, dune, vel=60, vol=78, pan=60, octave=1)
    p.drums(4, 25, vol=84, conga_bas="X.....x.", conga="...x..x.", conga_mat="..x....x", tambourin="....x...")
    return p


def neige():
    """Montagnes et toundra : célesta, cor lointain et cordes froides."""
    p = Piece("neige", 63, 3, 29)
    a, b = "Bm G D A Bm G Em F#sus4,F#sus4,F#", "G A F#m Bm G D/F# Em F#"
    far = "F#4/2 B4/1 | D5/2 B4/1 | A4/2 F#4/1 | E4/3 | F#4/2 B4/1 | D5/1 E5/1 D5/1 | B4/2 G4/1 | F#4/3"
    p.arp(CELESTA, 0, f"Bm Bm {a} {b} {a} Bm Bm", "0 1 2 3 2 1", base=59, vel=62, vol=100, pan=40, bass=False)
    p.pad(SOFT_STRINGS, 2, f"{a} {b} {a} Bm Bm Bm", centre=58, vel=54, vol=78)
    p.melody(HORN, 2, far, vel=70, vol=94, pan=56)
    p.melody(FLUTE, 10, "D5/2 B4/1 | C#5/2 E5/1 | A4/2 C#5/1 | B4/3 | B4/1 D5/1 G5/1 | F#5/2 D5/1 | E5/1 D5/1 B4/1 | C#5/2 A#4/1", vel=74, vol=92, pan=74)
    p.bass(CELLO, 10, f"{b} {a} Bm Bm Bm", vel=58, vol=84, base=36, pan=84)
    p.pad(OOHS, 18, f"{a} Bm Bm Bm", centre=64, vel=56, vol=74, voices=3)
    p.melody(VIOLIN, 18, far, vel=70, vol=82, pan=46, octave=1)
    p.melody(HORN, 18, far, vel=74, vol=94, pan=56)
    return p


def nuit():
    """La nuit, partout dehors : une berceuse, avec la chanson d'Aélis au milieu."""
    p = Piece("nuit", 56, 4, 21)
    a = "Fmaj7 C/E Dm7 Am Fmaj7,G G Am Am"
    soft = a.replace("Fmaj7", "F")          # la septième reste à la harpe : tenue par les cordes, elle frotterait
    lull = """A4/2 C5/1 E5/1 | D5/1 C5/1 G4/2 | F4/1 A4/1 D5/1 C5/1 | C5/.5 B4/.5 A4/3
            | A4/1.5 C5/.5 B4/1 G4/1 | D5/2 B4/1 G4/1 | A4/4 | -/4"""
    p.arp(HARP, 0, f"Fmaj7 Am {a} {a} Fmaj7 Am", "0 2 3 4 5 4 3 .", base=41, vel=48, vol=92, pan=46, ring=3)
    p.pad(SOFT_STRINGS, 0, f"F Am {soft} {soft} F Am Am", centre=57, vel=46, vol=76)
    p.melody(FLUTE, 2, lull, vel=62, vol=90, pan=70)
    p.pad(OOHS, 10, f"{soft} F Am Am", centre=62, vel=46, vol=66, voices=3)
    p.melody(CELLO, 10, lull, vel=68, vol=96, pan=78, octave=-1)
    p.melody(CELESTA, 10, """-/3 E5/1 | -/3 G5/1 | -/3 F5/1 | -/2 E5/1 C5/1 | -/4 | -/3 D5/1 | E5/1.5 C5/.5 B4/1 E5/1 | A5/4 | -/3 E5/1 | C5/1 A4/3""", vel=62, vol=102, pan=36)
    return p


def village():
    """Village, de jour : une gigue de place du marché. Un temps écrit = une croche."""
    p = Piece("village", 270, 6, 76, tail=3)
    a, b = "G G C D G Em C,D G", "Em Bm C G Em Bm C D"
    jig = """D5/2 B4/1 G4/2 B4/1 | D5/2 E5/1 D5/3 | E5/2 G5/1 E5/1 D5/1 C5/1 | A4/2 B4/1 A4/3
           | B4/2 D5/1 G5/2 F#5/1 | E5/2 G5/1 B4/3 | C5/1 E5/1 C5/1 A4/1 D5/1 F#5/1 | G5/5 -/1"""
    turn = """B4/2 E5/1 G5/2 E5/1 | F#5/2 D5/1 B4/3 | C5/2 E5/1 G5/2 E5/1 | D5/1 E5/1 D5/1 B4/3
            | G5/1 F#5/1 E5/1 B4/2 E5/1 | D5/2 F#5/1 B5/3 | G5/1 E5/1 C5/1 E5/1 D5/1 C5/1 | A4/2 F#4/1 D4/3"""
    whole = f"{a} {a} {b} {b} {a} {a} {b} {b} {a}"
    p.arp(GUITAR, 0, f"G G {whole}", "0 . 4 3 . 5", base=43, step=1, vel=70, vol=98, pan=46, ring=1)
    p.bass(PIZZ, 2, whole, ".5 5:.5", vel=74, vol=98, base=36, pan=80)
    p.melody(RECORDER, 2, f"{jig}|{jig}", vel=76, vol=88, pan=72, slur=0.88)
    p.melody(FIDDLE, 18, f"{turn}|{turn}", vel=78, vol=100, pan=54, slur=0.9)
    p.melody(RECORDER, 34, f"{jig}|{jig}", vel=78, vol=88, pan=72, slur=0.88)
    p.melody(FIDDLE, 34, f"{jig}|{jig}", vel=66, vol=100, pan=54, octave=-1, slur=0.9)
    p.melody(FLUTE, 50, f"{turn}|{turn}", vel=76, vol=90, pan=62, slur=0.9)
    p.pad(STRINGS, 50, f"{b} {b} {a}", centre=59, vel=52, vol=66)
    p.melody(RECORDER, 66, jig, vel=80, vol=88, pan=72, slur=0.88)
    p.melody(FIDDLE, 66, jig, vel=76, vol=100, pan=54, slur=0.9)
    p.drums(10, 64, step=1, vol=76, tambourin="x..x.x", conga_bas="X..x..", conga="..x..x")
    p.arp(GUITAR, 74, "G", "0 2 3 4 5 .", base=43, step=1, vel=72, vol=98, pan=46)
    p.melody(RECORDER, 74, "G5/6", vel=70, vol=88, pan=72)
    return p


def profondeurs():
    """Grottes et donjons : un bourdon, des voix, des gouttes de cloche."""
    p = Piece("profondeurs", 50, 4, 18, tail=6, level=-22)
    c = "Cm Cm Ab/C Cm Fm/C Cm Db/C Cm Cm Eb Ab Fm Cm Ab Db G Cm Cm"
    p.melody(BASS, 0, "|".join(["C2/4"] * 17), vel=60, vol=96, slur=1.02)
    p.pad(SOFT_STRINGS, 0, c, centre=50, vel=50, vol=80, voices=3)
    p.pad(OOHS, 4, "Fm/C Cm Db/C Cm Cm Eb Ab Fm Cm Ab Db G Cm", centre=60, vel=50, vol=74, voices=3)
    p.melody(CELESTA, 1, """G5/1 Eb5/1 D5/2 | -/4 | C5/1 G5/3 | -/4 | -/2 C6/1 G5/1 | -/4 | Eb5/1 D5/1 C5/2 | -/4 | G5/1.5 Bb5/.5 G5/2 | -/4
             | C6/1 Ab5/1 F5/2 | -/4 | C5/1.5 Eb5/.5 D5/1 Bb4/1 | -/4 | B4/1 D5/1 G5/2 | -/4""", vel=50, vol=92, pan=38, reverb=110)
    p.melody(BELLS, 0, "C4/4 | -/4 | -/4 | -/4 | F4/4 | -/4 | -/4 | -/4 | C4/4 | -/4 | -/4 | -/4 | C4/4 | -/4 | -/4 | G3/4 | C4/4", vel=44, vol=78, pan=84, reverb=110)
    p.melody(CELLO, 8, "C3/2 Eb3/1 D3/1 | G3/4 | Ab3/2 G3/1 Eb3/1 | F3/4 | C3/1.5 Eb3/.5 D3/1 Bb2/1 | C3/4 | Db3/2 F3/2 | D3/2 B2/2 | C3/4", vel=64, vol=90, pan=74)
    p.hits(TAIKO, 0, 17, "C3", "x....... ........ ........ ......xx", soft=46, vol=92, reverb=100)
    return p


def chateau():
    """Mornebrume : orgue, chœur et glas autour de la chanson d'Aélis."""
    p = Piece("chateau", 58, 4, 21, tail=6)
    c = "Am,G F Dm E Am,G Dm Bb E"
    p.pad(ORGAN, 0, f"Am Am {c} {c} F,G Am Am", centre=52, vel=44, vol=62, voices=3)
    p.bass(BASS, 0, f"Am Am {c} {c} F,G Am Am", vel=62, vol=94, base=33, slur=1)
    p.melody(BELLS, 0, "A3/4 | -/4 | A3/4 | -/4 | -/4 | E4/4 | A3/4 | -/4 | -/4 | E4/4 | A3/4 | -/4 | -/4 | E4/4 | A3/4 | -/4 | -/4 | E4/4 | -/4 | A3/4", vel=52, vol=80, pan=84, reverb=110)
    p.melody(CELESTA, 2, """A4/1.5 C5/.5 B4/1 G4/1 | A4/4 | D5/1.5 F5/.5 E5/1 C5/1 | B4/2 G#4/2
             | A4/1.5 C5/.5 B4/1 G4/1 | A4/2 D5/2 | F5/2 D5/1 Bb4/1 | G#4/4""", vel=84, vol=118, pan=40, reverb=100)
    p.pad(AAHS, 10, f"{c} F,G Am Am", centre=62, vel=58, vol=76)
    p.melody(CELLO, 10, """A3/1.5 C4/.5 B3/1 G3/1 | A3/4 | D3/1 F3/1 A3/2 | G#3/2 E3/2 | C4/1.5 E4/.5 D4/1 B3/1 | A3/2 F3/2 | Bb3/2 F3/1 D3/1 | E3/2 G#3/2
             | A3/1.5 C4/.5 B3/1 G3/1 | A3/4""", vel=76, vol=100, pan=72)
    p.pad(TREMOLO, 14, "Am,G Dm Bb E F,G Am", centre=69, vel=46, vol=62, voices=3)
    p.hits(TIMPANI, 9, 10, "E3", "x....... ........", soft=48, vol=88, reverb=90)
    return p


def combat():
    """Combat : cordes graves, tambours et cors, en boucle."""
    p = Piece("combat", 140, 4, 32, loop=True, level=-18)
    a, b = "Dm Dm Bb C Dm Dm Gm A", "F C Dm Bb Gm Dm Eb A"
    whole = f"Dm Dm Dm A {a} {b} Dm Dm Gm A {a}"
    war = """D4/1.5 E4/.5 F4/2 | A4/1.5 G4/.5 F4/1 E4/1 | D4/1 F4/1 Bb4/2 | G4/2 E4/1 C4/1
           | D4/1.5 E4/.5 F4/1 A4/1 | D5/3 A4/1 | Bb4/1 A4/.5 G4/.5 D4/2 | E4/2 C#4/2"""
    p.riff(STRINGS, 0, whole, "0 0 7 0 t 0 7 0", base=38, vel=88, vol=96, pan=74)
    p.riff(CELLO, 0, whole, "0 0 7 0 t 0 7 0", base=38, vel=88, vol=96, pan=84)
    p.bass(BASS, 0, whole, ".375 .375 .25", vel=88, vol=100, base=26, slur=0.8)
    p.melody(HORN, 4, war, vel=98, vol=104, pan=54)
    p.melody(TROMBONE, 4, war, vel=80, vol=80, pan=72, octave=-1)
    p.melody(VIOLIN, 12, """A4/1 C5/1 F5/2 | E5/1 D5/.5 C5/.5 G4/2 | F4/1 A4/1 D5/2 | D5/1 C5/.5 Bb4/.5 F4/2
             | G4/1 Bb4/1 D5/1 G5/1 | F5/1.5 E5/.5 D5/2 | Eb5/1 D5/.5 Bb4/.5 G4/2 | A4/2 C#5/1 E5/1""", vel=96, vol=92, pan=44)
    p.pad(HORN, 12, b, centre=57, vel=66, vol=104, voices=3, pan=54)
    p.pad(TREMOLO, 20, f"Dm Dm Gm A {a}", centre=67, vel=70, vol=78, voices=3, pan=50)
    p.melody(TRUMPET, 24, war, vel=84, vol=78, pan=60)
    p.melody(HORN, 24, war, vel=98, vol=104, pan=54)
    p.hits(TAIKO, 0, 32, "D3", "X..x..X. X..x.xXx", loud=104, soft=74, vol=112)
    p.hits(TIMPANI, 3, 1, "A2", "x.x.xxXX", loud=96, soft=70, vol=98)
    p.hits(TIMPANI, 20, 4, "D3", "X......x X...x.xx", loud=96, soft=70, vol=98)
    p.hits(TIMPANI, 31, 1, "A2", "x.x.xxXX", loud=96, soft=70, vol=98)
    p.drums(4, 28, vol=80, tambourin="..x...x.")
    p.drums(4, 1, step=4, vol=80, cymbale="x")
    p.drums(24, 1, step=4, vol=80, cymbale="x")
    return p


def bete():
    """La Bête sans nom : la chanson d'Aélis, tordue par les cuivres graves et le chœur. En boucle."""
    p = Piece("bete", 152, 4, 32, loop=True, level=-17)
    a, b = "Am,G Am Bb Am F Dm Bb E", "Am G F E Am Dm Bb E"
    whole = f"Am Am Bb E {a} {b} Am Bb Am E {a}"
    growl = """A3/1.5 C4/.5 B3/1 G3/1 | A3/4 | Bb3/1.5 D4/.5 F4/2 | E4/2 C4/2
             | F4/1.5 A4/.5 G4/1 C4/1 | D4/1 F4/1 A4/2 | Bb4/2 F4/1 D4/1 | E4/2 G#4/2"""
    p.riff(CELLO, 0, whole, "0 0 0 7 0 0 t 7", base=33, vel=94, vol=100, pan=84)
    p.riff(STRINGS, 0, whole, "0 0 0 7 0 0 t 7", base=45, vel=88, vol=88, pan=70)
    p.bass(BASS, 0, whole, ".375 .375 .25", vel=92, vol=104, base=28, slur=0.8)
    p.melody(TROMBONE, 4, growl, vel=100, vol=100, pan=70)
    p.melody(TUBA, 4, growl, vel=86, vol=92, pan=78, octave=-1)
    p.pad(AAHS, 4, f"{a} {b}", centre=63, vel=78, vol=88)
    p.melody(VIOLIN, 12, """A4/1 C5/1 E5/2 | D5/1 B4/1 G4/2 | A4/1 C5/1 F5/1 A5/1 | G#5/2 E5/2
             | A5/1.5 G5/.5 E5/1 C5/1 | D5/1 F5/1 D5/1 A4/1 | Bb4/1 D5/1 F5/1 D5/1 | B4/2 G#4/1 E4/1""", vel=100, vol=94, pan=42)
    p.melody(HORN, 12, "E4/4 | D4/4 | C4/2 F4/2 | E4/4 | E4/4 | F4/4 | F4/2 D4/2 | E4/4", vel=88, vol=98, pan=54)
    p.pad(TREMOLO, 20, "Am Bb Am E", centre=69, vel=76, vol=84, pan=48)
    p.melody(TROMBONE, 24, growl, vel=102, vol=100, pan=70)
    p.melody(HORN, 24, growl, vel=100, vol=98, pan=54)
    p.melody(TRUMPET, 24, growl, vel=82, vol=76, pan=60, octave=1)
    p.pad(AAHS, 20, f"Am Bb Am E {a}", centre=65, vel=88, vol=88)
    p.hits(TAIKO, 0, 32, "C3", "X.xX..X. X.xX.xXX", loud=112, soft=80, vol=116)
    p.hits(TIMPANI, 0, 4, "A2", "X......x X..x..xx", loud=104, soft=76, vol=100)
    p.hits(TIMPANI, 20, 4, "A2", "X......x X..x..xx", loud=104, soft=76, vol=100)
    for bar in (4, 12, 24):
        p.drums(bar, 1, step=4, vol=84, cymbale="X")
    p.melody(BELLS, 4, "|".join(["A3/4", "-/4", "-/4", "-/4"] * 7), vel=72, vol=84, pan=88)
    return p


def fin():
    """L'écran de fin : le même thème, enfin en majeur."""
    p = Piece("fin", 76, 4, 29, tail=6)
    a, b = "A,E D A/C# E F#m D E A", "F#m C#m D A Bm D Esus4 E"
    theme = """A4/1.5 C#5/.5 B4/1 G#4/1 | A4/3 F#4/1 | E4/1 A4/1 C#5/1 E5/1 | B4/3 G#4/1
             | C#5/1.5 E5/.5 C#5/1 A4/1 | D5/1 F#5/1 A5/2 | G#5/1 E5/1 B4/1 D5/1 | C#5/4"""
    p.arp(HARP, 0, f"A D {a} {b} {a} D,E A", "0 2 3 4 5 4 3 2", base=45, vel=62, vol=94, pan=44)
    p.arp(HARP, 28, "A", "0 2 3 4 5 6 7 8", base=45, step=0.25, vel=58, vol=94, pan=44, ring=6)
    p.melody(VIOLIN, 2, theme, vel=76, vol=90, pan=50)
    p.pad(SOFT_STRINGS, 2, a, centre=57, vel=54, vol=76)
    p.pad(STRINGS, 10, f"{b} {a} D,E A A", centre=61, vel=66, vol=82)
    p.melody(FLUTE, 10, """C#5/1 F#5/1 A5/2 | G#5/1 E5/1 C#5/2 | D5/1 F#5/1 A5/1 F#5/1 | E5/3 C#5/1
             | D5/1 B4/1 F#5/2 | F#5/1 E5/.5 D5/.5 A4/2 | A4/2 B4/2 | B4/1 E5/1 G#5/2""", vel=82, vol=92, pan=72)
    p.bass(CELLO, 10, f"{b} {a} D,E A A", vel=68, vol=90, base=36, pan=82)
    p.melody(HORN, 18, theme, vel=88, vol=100, pan=54, octave=-1)
    p.melody(VIOLIN, 18, theme, vel=86, vol=90, pan=50)
    p.melody(FLUTE, 18, theme, vel=72, vol=92, pan=72, octave=0)
    p.pad(AAHS, 18, f"{a} D,E A A", centre=62, vel=68, vol=78)
    p.hits(TIMPANI, 17, 1, "E3", "....xxxX", loud=80, soft=54, vol=94)
    p.hits(TIMPANI, 18, 8, "A2", "X....... ......xx", loud=78, soft=54, vol=94)
    p.drums(18, 1, step=4, vol=74, cymbale="x")
    p.melody(OBOE, 26, "A4/1.5 C#5/.5 B4/1 G#4/1 | A4/4 | -/4", vel=70, vol=88, pan=60)
    return p


ALL = [titre, plaine, route, foret, marais, desert, neige, nuit, village, profondeurs, chateau, combat, bete, fin]

if __name__ == "__main__":
    wanted = sys.argv[1:] or [f.__name__ for f in ALL]
    os.makedirs(OUT, exist_ok=True)
    pieces = [f() for f in ALL if f.__name__ in wanted]
    with ThreadPoolExecutor(os.cpu_count()) as pool:
        list(pool.map(lambda p: p.render(OUT), pieces))
