"""Draws the menu icon and makes the sound effects of the client part. Run: python3 -I tools/make-assets.py (from the client source folder)."""
import math
import random
import struct
import sys
import wave
from pathlib import Path

from PIL import Image

ROOT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path.cwd()

# The icon: a wooden bucket with a blue fish that jumps out of it, in the pixel style of the hotel.
SIZE = 32
OUTLINE = (24, 24, 28, 255)
WOOD = [(201, 138, 75, 255), (176, 112, 54, 255)]
WOOD_DARK = (122, 74, 34, 255)
BAND = (154, 164, 173, 255)
BAND_DARK = (102, 112, 122, 255)
WATER = (111, 208, 255, 255)
FISH = (79, 163, 224, 255)
FISH_DARK = (45, 111, 168, 255)
FISH_LIGHT = (169, 220, 255, 255)
WHITE = (255, 255, 255, 255)

pixels = {}

for y in range(15, 30):
    half = 10 - (y - 15) * 0.2
    for x in range(SIZE):
        if abs(x + 0.5 - 16) <= half:
            plank = int((x + 0.5 - (16 - half)) // 3) % 2
            colour = WOOD[plank]
            if x + 0.5 - 16 < -half + 2:
                colour = WOOD_DARK
            if y in (17, 26):
                colour = BAND
            if y in (18, 27):
                colour = BAND_DARK
            pixels[(x, y)] = colour

for x in range(7, 25):
    pixels[(x, 14)] = WOOD_DARK
for x in range(8, 24):
    pixels[(x, 15)] = WATER

angle = math.radians(-35)
cx, cy, rx, ry = 17.5, 9.0, 7.2, 3.3
for y in range(0, 16):
    for x in range(4, 30):
        dx, dy = x + 0.5 - cx, y + 0.5 - cy
        u = dx * math.cos(angle) + dy * math.sin(angle)
        v = -dx * math.sin(angle) + dy * math.cos(angle)
        inside = (u / rx) ** 2 + (v / ry) ** 2 <= 1
        reach = -(u + rx)
        tail = -0.8 <= reach <= 4.5 and abs(v) <= reach * 0.95 + 0.9 and not (reach > 2.2 and abs(v) < (reach - 2.2) * 0.9)
        if inside or tail:
            colour = FISH_DARK if v > ry * 0.35 or tail else FISH
            if v < -ry * 0.35 and inside:
                colour = FISH_LIGHT
            pixels[(x, y)] = colour

eye_u, eye_v = rx * 0.55, -ry * 0.15
ex = cx + eye_u * math.cos(angle) - eye_v * math.sin(angle)
ey = cy + eye_u * math.sin(angle) + eye_v * math.cos(angle)
pixels[(int(ex), int(ey))] = WHITE
pixels[(int(ex) + 1, int(ey))] = OUTLINE

for drop in [(5, 12), (27, 13), (26, 10), (6, 9)]:
    pixels[drop] = WATER

icon = Image.new('RGBA', (SIZE, SIZE), (0, 0, 0, 0))
for (x, y), colour in pixels.items():
    icon.putpixel((x, y), colour)
for y in range(SIZE):
    for x in range(SIZE):
        if (x, y) in pixels:
            continue
        if any((x + dx, y + dy) in pixels for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
            icon.putpixel((x, y), OUTLINE)
(ROOT / 'public/img').mkdir(parents=True, exist_ok=True)
icon.save(ROOT / 'public/img/icon.png')

# The sounds: short and soft, so they sit under the sounds of the hotel.
RATE = 22050
random.seed(7)


def silence(seconds):
    return [0.0] * int(RATE * seconds)


def tone(start, end, seconds, volume=0.5, harmonics=(1.0,), attack=0.005):
    samples, phase = [], 0.0
    count = int(RATE * seconds)
    for i in range(count):
        t = i / count
        frequency = start * (end / start) ** t
        phase += 2 * math.pi * frequency / RATE
        envelope = min(1.0, i / (RATE * attack + 1)) * (1 - t) ** 2
        samples.append(volume * envelope * sum(h ** -1.5 * math.sin(phase * h) for h in harmonics))
    return samples


def noise(seconds, volume=0.4, smooth=0.6, fade=2.0):
    samples, last = [], 0.0
    count = int(RATE * seconds)
    for i in range(count):
        last = last * smooth + (random.random() * 2 - 1) * (1 - smooth)
        samples.append(volume * last * (1 - i / count) ** fade)
    return samples


def mix(*parts):
    length = max(offset + len(samples) for offset, samples in parts)
    out = [0.0] * length
    for offset, samples in parts:
        for i, value in enumerate(samples):
            out[offset + i] += value
    return out


def at(seconds):
    return int(RATE * seconds)


def save(name, samples):
    peak = max(1e-6, max(abs(s) for s in samples))
    scale = min(1.0, 0.7 / peak)
    (ROOT / 'public/sounds').mkdir(parents=True, exist_ok=True)
    with wave.open(str(ROOT / f'public/sounds/{name}.wav'), 'wb') as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(b''.join(struct.pack('<h', int(max(-1, min(1, s * scale)) * 32767)) for s in samples))


chime = mix(*[(at(i * 0.085), tone(f, f, 0.32, 0.22, (1.0, 2.0, 3.0))) for i, f in enumerate([1046.5, 1318.5, 1568.0, 2093.0])])

save('cast', mix((0, noise(0.28, 0.25, 0.85, 1.0)), (at(0.3), tone(420, 140, 0.14, 0.6))))
save('bite', mix((0, tone(760, 300, 0.09, 0.55)), (at(0.13), tone(700, 260, 0.1, 0.55))))
save('strike', mix((0, noise(0.32, 0.6, 0.45, 2.5)), (0, tone(160, 70, 0.18, 0.5))))
save('catch', mix((0, noise(0.35, 0.45, 0.5, 2.5)), (at(0.12), chime)))
save('escape', mix((0, tone(520, 170, 0.5, 0.45, (1.0, 2.0))), (at(0.05), noise(0.25, 0.25, 0.5, 2.0))))
print('icon and sounds written to', ROOT)
