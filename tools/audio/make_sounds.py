"""Makes every sound and both music loops of Board Box: python tools/audio/make_sounds.py

All of it is computed here, from sine waves and noise. Nothing is recorded or downloaded, so there is nothing to credit.
Needs numpy. The same script always writes the same files (Assets/_Project/Audio/*.wav).
Style guide: soft and wooden. Card flicks, dice on cloth, a wooden clack for a piece, a jingle for coins, a chime for your turn.
"""
import sys
import wave
from pathlib import Path

import numpy as np

RATE = 32000
OUT = Path(__file__).resolve().parents[2] / "Assets" / "_Project" / "Audio"
rng = np.random.default_rng(20261225)


# ---- Building blocks ----

def silence(seconds):
    return np.zeros(int(seconds * RATE))


def times(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def add(track, sound, at, gain=1.0):
    """Mixes a sound into a track. What runs over the end is cut."""
    start = int(at * RATE)
    end = min(len(track), start + len(sound))
    if end > start:
        track[start:end] += sound[: end - start] * gain


def band(sound, low, high):
    """Keeps the frequencies between low and high, with soft edges."""
    spectrum = np.fft.rfft(sound)
    f = np.fft.rfftfreq(len(sound), 1 / RATE)
    keep = 1 / (1 + (low / np.maximum(f, 1)) ** 4) / (1 + (f / high) ** 4)
    return np.fft.irfft(spectrum * keep, len(sound))


def noise(seconds, low, high):
    made = band(rng.standard_normal(int(seconds * RATE)), low, high)
    return made / (np.max(np.abs(made)) + 1e-9)


def swell(seconds, attack, decay):
    """Rises over attack seconds, then falls away. decay is the time to a third."""
    t = times(seconds)
    return np.minimum(1, t / max(attack, 1e-4)) * np.exp(-np.maximum(0, t - attack) / decay)


def note(number):
    """The frequency of a MIDI note. 69 is the A of 440 Hz."""
    return 440 * 2 ** ((number - 69) / 12)


def wood(pitch, seconds=0.22, decay=0.035, click=0.25):
    """A piece of wood on wood: the uneven overtones of a bar, and the tick of the hit."""
    t = times(seconds)
    made = sum(gain * np.sin(2 * np.pi * pitch * ratio * t) * np.exp(-t / (decay / speed))
               for ratio, gain, speed in ((1, 1, 1), (2.76, 0.42, 1.9), (5.4, 0.16, 3.2)))
    add(made, noise(0.012, 1500, 7000) * swell(0.012, 0.0005, 0.003), 0, click)
    return made * np.minimum(1, t / 0.0008)


def kalimba(pitch, seconds=1.1, decay=0.3):
    """A soft plucked note."""
    t = times(seconds)
    made = (np.sin(2 * np.pi * pitch * t) * np.exp(-t / decay)
            + 0.28 * np.sin(2 * np.pi * pitch * 2 * t) * np.exp(-t / (decay * 0.5))
            + 0.12 * np.sin(2 * np.pi * pitch * 5.4 * t) * np.exp(-t / (decay * 0.12)))
    return made * np.minimum(1, t / 0.003) * np.minimum(1, (seconds - t) / 0.06)


def glide(start, end, seconds, bend=1.0):
    """A sine that slides from one frequency to another."""
    t = times(seconds)
    pitch = start + (end - start) * (t / seconds) ** bend
    return np.sin(2 * np.pi * np.cumsum(pitch) / RATE)


def flick(seconds=0.075, low=1400, high=6500):
    """The edge of a card on a finger."""
    return noise(seconds, low, high) * swell(seconds, 0.004, seconds * 0.22)


def coin(pitch, seconds=0.35):
    t = times(seconds)
    return sum(gain * np.sin(2 * np.pi * pitch * ratio * t) * np.exp(-t / decay)
               for ratio, gain, decay in ((1, 1, 0.07), (1.51, 0.6, 0.05), (2.37, 0.35, 0.03))) * np.minimum(1, t / 0.001) * np.minimum(1, (seconds - t) / 0.03)


# ---- The sounds ----

def tap():
    return wood(880, 0.09, 0.012, 0.15)


def refused():
    made = silence(0.26)
    add(made, wood(196, 0.14, 0.03, 0.1), 0)
    add(made, wood(175, 0.14, 0.03, 0.1), 0.1)
    return made


def card_draw():
    made = silence(0.16)
    t = times(0.13)
    slide = noise(0.13, 1800, 5200) * np.sin(np.pi * t / 0.13) ** 2
    add(made, slide, 0, 0.6)
    add(made, flick(0.05, 2500, 7500), 0.09, 0.8)
    return made


def card_play():
    made = silence(0.2)
    add(made, flick(0.07), 0, 0.9)
    t = times(0.14)
    add(made, np.sin(2 * np.pi * 170 * t) * np.exp(-t / 0.028), 0.012, 0.75)
    return made


def shuffle():
    made = silence(0.95)
    at = 0.0
    for i in range(22):
        add(made, flick(0.05, 1300 + 60 * i, 5200 + 90 * i), at, 0.45 + 0.3 * rng.random())
        at += 0.048 - 0.0014 * i
    add(made, card_play(), 0.74, 0.9)
    return made


def special_card():
    made = silence(0.75)
    t = times(0.28)
    add(made, noise(0.28, 900, 4200) * np.sin(np.pi * t / 0.28) ** 2, 0, 0.35)
    for i, n in enumerate((72, 79, 84)):
        add(made, kalimba(note(n), 0.55, 0.14), 0.1 + i * 0.055, 0.6)
    return made


def last_card():
    made = silence(0.95)
    for i, n in enumerate((79, 79, 86)):
        add(made, kalimba(note(n), 0.6, 0.17), i * 0.1, 0.85)
        add(made, wood(note(n) * 0.5, 0.12, 0.02), i * 0.1, 0.4)
    return made


def dice(hits):
    """Dice on cloth. The game shows a number after 0.9 seconds, so the last hit lands there."""
    made = silence(1.05)
    # A brief rattle in the hand, then cloth contacts at DieView's three landings.
    for at in (0.005, 0.048, 0.082):
        add(made, wood(rng.uniform(510, 690), 0.07, 0.009, 0.5), at, 0.24)
    for die in range(hits):
        for at, pitch, gain in ((0.45, 380, 1.0), (0.72, 350, 0.76), (0.90, 300, 0.58)):
            hit = wood(pitch + die * 85 + rng.uniform(-15, 15), 0.14, 0.022, 0.45)
            cloth = noise(0.14, 220, 1650) * swell(0.14, 0.002, 0.032)
            add(made, band(hit, 110, 2600) + 0.32 * cloth, at - die * 0.024, gain)
    return made


def step():
    return wood(560, 0.14, 0.02, 0.3)


def capture():
    made = silence(0.75)
    add(made, wood(410, 0.2, 0.04, 0.5), 0, 1)
    add(made, wood(300, 0.2, 0.05, 0.4), 0.075, 0.9)
    add(made, glide(620, 210, 0.42, 0.7) * swell(0.42, 0.02, 0.16), 0.13, 0.38)
    add(made, wood(230, 0.18, 0.04, 0.3), 0.52, 0.8)
    return made


def home():
    made = silence(1.2)
    add(made, wood(520, 0.16, 0.03), 0, 0.7)
    for i, n in enumerate((72, 76, 79, 84)):
        add(made, kalimba(note(n), 0.9, 0.24), 0.04 + i * 0.075, 0.6)
    return made


def coins(pitches, gap):
    made = silence(gap * len(pitches) + 0.35)
    for i, pitch in enumerate(pitches):
        add(made, coin(pitch * (1 + 0.02 * rng.random())), i * gap, 0.55 + 0.1 * i)
    return made


def coin_gain():
    return coins((2350, 2650, 3000, 3550), 0.055)


def coin_pay():
    return coins((2900, 2500, 2100), 0.075) * 0.85


def build():
    made = silence(0.62)
    for i, pitch in enumerate((340, 340, 450)):
        add(made, wood(pitch, 0.2, 0.035, 0.6), i * 0.13, 0.8 + 0.1 * i)
    add(made, kalimba(note(79), 0.4, 0.1), 0.27, 0.4)
    return made


def your_turn():
    made = silence(1.15)
    add(made, kalimba(note(76), 0.9, 0.26), 0, 0.85)
    add(made, kalimba(note(81), 1.0, 0.32), 0.13, 1)
    return made


def warning():
    made = silence(0.17)
    add(made, wood(1050, 0.15, 0.022, 0.35), 0)
    return made


def chat():
    return glide(480, 860, 0.09, 0.6) * swell(0.09, 0.008, 0.028)


def joined():
    made = silence(0.8)
    add(made, kalimba(note(72), 0.6, 0.17), 0, 0.8)
    add(made, kalimba(note(79), 0.65, 0.2), 0.11, 0.9)
    return made


def left():
    made = silence(0.8)
    add(made, kalimba(note(79), 0.6, 0.15), 0, 0.7)
    add(made, kalimba(note(72), 0.65, 0.18), 0.12, 0.75)
    return made


def win():
    made = silence(2.3)
    for i, n in enumerate((67, 72, 76, 79)):
        add(made, kalimba(note(n), 1.1, 0.3), i * 0.12, 0.75)
        add(made, wood(note(n), 0.16, 0.03), i * 0.12, 0.3)
    for n in (72, 76, 79, 84):
        add(made, kalimba(note(n), 1.6, 0.5), 0.56, 0.5)
    for i, pitch in enumerate((2700, 3200, 3700, 4200)):
        add(made, coin(pitch), 0.62 + i * 0.09, 0.12)
    return made


def lose():
    made = silence(1.7)
    for i, n in enumerate((72, 69, 65, 64)):
        add(made, kalimba(note(n), 1.0, 0.28), i * 0.19, 0.7)
    return made


def pencil(seconds):
    t = times(seconds)
    grain = 0.65 + 0.35 * np.sin(2 * np.pi * 31 * t + 2 * np.sin(2 * np.pi * 7 * t))
    return noise(seconds, 1700, 4800) * grain * np.sin(np.pi * np.minimum(1, t / seconds)) ** 0.7


def mark():
    made = silence(0.27)
    add(made, pencil(0.11), 0, 0.8)
    add(made, pencil(0.12), 0.13, 1)
    return made


def fuse():
    made = noise(1.35, 2500, 9000) * 0.3
    t = times(1.35)
    for _ in range(70):
        add(made, noise(0.012, 2000, 9000) * swell(0.012, 0.0005, 0.003), 1.3 * rng.random() ** 0.7, 0.4 + 0.6 * rng.random())
    return made * (0.35 + 0.65 * t / 1.35) * np.minimum(1, (1.35 - t) / 0.03)


def boom():
    made = silence(1.3)
    t = times(1.2)
    add(made, glide(130, 42, 1.2, 0.35) * np.exp(-t / 0.24), 0, 1)
    add(made, noise(1.2, 60, 1100) * np.exp(-t / 0.16), 0, 0.75)
    add(made, noise(0.05, 900, 5000) * swell(0.05, 0.001, 0.012), 0, 0.5)
    for i in range(9):
        add(made, flick(0.05), 0.28 + i * 0.075 + 0.03 * rng.random(), 0.16 - 0.012 * i)
    return made


def splash():
    made = silence(0.95)
    t = times(0.7)
    add(made, noise(0.7, 500, 5200) * np.minimum(1, t / 0.015) * np.exp(-t / 0.15), 0, 0.7)
    for i in range(6):
        pitch = 420 + 380 * rng.random()
        add(made, glide(pitch, pitch * 1.9, 0.07, 1.4) * swell(0.07, 0.01, 0.025), 0.2 + i * 0.1, 0.32)
    return made


def night():
    made = silence(2.0)
    t = times(1.7)
    pitch = np.interp(t, (0, 0.35, 0.95, 1.7), (290, 455, 440, 300)) * (1 + 0.012 * np.sin(2 * np.pi * 5 * t) * np.minimum(1, t / 0.6))
    phase = 2 * np.pi * np.cumsum(pitch) / RATE
    voice = np.sin(phase) + 0.32 * np.sin(2 * phase) + 0.1 * np.sin(3 * phase)
    add(made, voice * np.interp(t, (0, 0.25, 1.0, 1.7), (0, 1, 0.75, 0)), 0.05, 0.6)
    return made


def day():
    made = silence(1.5)
    for i, n in enumerate((67, 72, 76)):
        add(made, kalimba(note(n), 1.1, 0.32), i * 0.14, 0.6)
    for at in (0.55, 0.68, 0.98):
        add(made, glide(2300, 3200, 0.08, 0.8) * swell(0.08, 0.015, 0.03), at, 0.16)
    return made


def vote():
    made = silence(0.6)
    add(made, wood(260, 0.25, 0.05, 0.6), 0, 1)
    add(made, wood(260, 0.25, 0.05, 0.6), 0.17, 0.9)
    return made


# ---- Music: quiet, slow and without a tune that gets on your nerves ----

def keys(pitch, seconds, decay):
    """An electric piano far away: round, with a slow tremble."""
    t = times(seconds)
    made = (np.sin(2 * np.pi * pitch * t + 0.55 * np.exp(-t / 0.35) * np.sin(2 * np.pi * pitch * t))
            + 0.22 * np.sin(2 * np.pi * pitch * 2.001 * t) * np.exp(-t / (decay * 0.5)))
    return made * np.exp(-t / decay) * np.minimum(1, t / 0.012) * np.minimum(1, (seconds - t) / 0.1) * (1 + 0.09 * np.sin(2 * np.pi * 4.6 * t))


def bass(pitch, seconds):
    t = times(seconds)
    return (np.sin(2 * np.pi * pitch * t) + 0.35 * np.sin(2 * np.pi * pitch * 2 * t) * np.exp(-t / 0.18)) \
        * np.exp(-t / 0.55) * np.minimum(1, t / 0.008) * np.minimum(1, (seconds - t) / 0.03)


def loop(tempo, chords, scale, busy, brushes, seed):
    """One bar for each chord. Tails run over the end into the start, so the loop has no seam."""
    choose = np.random.default_rng(seed)
    beat = 60 / tempo
    bar = beat * 4
    length = int(len(chords) * bar * RATE)
    track = np.zeros(length)

    def put(sound, at, gain):
        where = (int(at * RATE) + np.arange(len(sound))) % length
        np.add.at(track, where, sound * gain)

    last = len(scale) // 2
    for number, (root, notes) in enumerate(chords):
        start = number * bar
        for i, n in enumerate(notes):
            put(keys(note(n), bar * 1.25, 1.5), start + i * 0.028, 0.17)
            if number % 2 == 1:
                put(keys(note(n), bar * 0.7, 0.8), start + beat * 2.5 + i * 0.02, 0.09)
        put(bass(note(root), beat * 2.2), start, 0.42)
        put(bass(note(root + 7), beat * 1.5), start + beat * 2.5, 0.28)
        # A few kalimba notes that wander up and down the scale, and often nothing at all.
        for eighth in range(8):
            if choose.random() > busy * (1.25 if eighth % 2 == 0 else 0.7):
                continue
            last = int(np.clip(last + choose.integers(-2, 3), 0, len(scale) - 1))
            swing = beat * 0.08 if eighth % 2 else 0
            put(kalimba(note(scale[last]), 1.5, 0.42), start + eighth * beat / 2 + swing, 0.15 + 0.05 * choose.random())
        for quarter in range(4):
            soft = 0.05 if quarter % 2 else 0.028
            put(noise(0.16, 2500, 8000) * swell(0.16, 0.02, 0.05), start + quarter * beat, soft * brushes)
            put(noise(0.07, 3500, 9000) * swell(0.07, 0.005, 0.018), start + (quarter + 0.58) * beat, 0.018 * brushes)
    # Compressed files get a hair of silence at their ends. A fade that short cannot be heard, a jump could.
    edge = int(0.012 * RATE)
    track[:edge] *= np.linspace(0, 1, edge)
    track[-edge:] *= np.linspace(1, 0, edge)
    return track


def music_room():
    chords = [(41, (57, 60, 64, 67)), (40, (55, 59, 62, 66)), (38, (53, 57, 60, 64)), (43, (53, 57, 59, 64)),
              (36, (52, 55, 59, 62)), (45, (55, 60, 64, 67)), (38, (53, 57, 60, 64)), (43, (53, 57, 60, 62)),
              (41, (57, 60, 64, 67)), (43, (55, 59, 62, 64)), (40, (55, 59, 62, 64)), (45, (55, 60, 64, 67)),
              (38, (53, 57, 60, 64)), (43, (53, 57, 59, 64)), (36, (52, 55, 59, 62)), (36, (52, 55, 57, 62))]
    return loop(84, chords, (72, 74, 76, 79, 81, 84, 86), 0.36, 1.0, 11)


def music_game():
    chords = [(36, (52, 55, 59, 62)), (45, (52, 55, 60, 64)), (41, (52, 57, 60, 64)), (43, (50, 55, 59, 64)),
              (36, (52, 55, 59, 62)), (45, (52, 55, 60, 64)), (38, (53, 57, 60, 64)), (43, (53, 57, 60, 62)),
              (41, (52, 57, 60, 64)), (40, (50, 55, 59, 62)), (45, (52, 55, 60, 64)), (38, (53, 57, 60, 64)),
              (41, (52, 57, 60, 64)), (43, (53, 57, 60, 62))]
    return loop(70, chords, (67, 69, 72, 74, 76, 79), 0.2, 0.45, 29)


# How loud each one ends up, in dB below full. Louder for news about you, softer for what happens all the time.
SOUNDS = {
    "tap": (tap, -20), "refused": (refused, -15), "card-draw": (card_draw, -15), "card-play": (card_play, -11),
    "shuffle": (shuffle, -13), "special-card": (special_card, -10), "last-card": (last_card, -8),
    "die": (lambda: dice(1), -11), "dice": (lambda: dice(2), -10), "step": (step, -15), "capture": (capture, -9),
    "home": (home, -9), "coin-gain": (coin_gain, -14), "coin-pay": (coin_pay, -15), "build": (build, -10),
    "your-turn": (your_turn, -7), "warning": (warning, -8), "chat": (chat, -14), "joined": (joined, -12),
    "left": (left, -14), "win": (win, -6), "lose": (lose, -9), "mark": (mark, -15), "line": (lambda: pencil(0.5), -13),
    "fuse": (fuse, -14), "boom": (boom, -5), "splash": (splash, -9), "night": (night, -11), "day": (day, -11),
    "vote": (vote, -8), "music-room": (music_room, -9), "music-game": (music_game, -9),
}


def save(name, sound, level):
    if not name.startswith("music"):
        fade = min(len(sound), int(0.02 * RATE))
        sound[-fade:] *= np.linspace(1, 0, fade)
    sound = sound - np.mean(sound)
    sound = sound / np.max(np.abs(sound)) * 10 ** (level / 20)
    with wave.open(str(OUT / f"{name}.wav"), "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes((sound * 32767).round().astype("<i2").tobytes())
    return sound


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for name, (make, level) in SOUNDS.items():
        # Each sound has its own dice, so changing one leaves the others as they are.
        rng = np.random.default_rng(sum(name.encode()) * 7919)
        made = save(name, make(), level)
        if "-v" in sys.argv:
            loud = 20 * np.log10(np.sqrt(np.mean(made ** 2)) + 1e-9)
            print(f"{name:13} {len(made) / RATE:5.2f} s   peak {level:4} dB   average {loud:6.1f} dB")
    print(f"{len(SOUNDS)} files in {OUT}")
