"""Draws the pixel icons of the client part in the style of the hotel: flat colours, a light edge and a dark outline.
Run: python3 -I tools/make-assets.py (from the client source folder)."""
import math
import sys
from pathlib import Path

from PIL import Image

ROOT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path.cwd()
OUT = ROOT / 'public' / 'img'
OUTLINE = (28, 28, 34, 255)
CLEAR = (0, 0, 0, 0)


class Canvas:
    def __init__(self, width, height):
        self.width, self.height = width, height
        self.pixels = {}

    def put(self, x, y, colour):
        if 0 <= x < self.width and 0 <= y < self.height:
            self.pixels[(x, y)] = colour

    def rect(self, x0, y0, x1, y1, colour):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.put(x, y, colour)

    def disc(self, cx, cy, r, colour):
        for y in range(self.height):
            for x in range(self.width):
                if (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= r * r:
                    self.put(x, y, colour)

    def polygon(self, points, colour):
        for y in range(self.height):
            for x in range(self.width):
                if inside(points, x + 0.5, y + 0.5):
                    self.put(x, y, colour)

    def bitmap(self, x0, y0, rows, colour):
        for dy, row in enumerate(rows):
            for dx, cell in enumerate(row):
                if cell == '#':
                    self.put(x0 + dx, y0 + dy, colour)

    def save(self, name, outline=True):
        image = Image.new('RGBA', (self.width, self.height), CLEAR)

        for (x, y), colour in self.pixels.items():
            image.putpixel((x, y), colour)

        if outline:
            filled = set(self.pixels)
            for y in range(self.height):
                for x in range(self.width):
                    if (x, y) not in filled and any((x + dx, y + dy) in filled for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                        image.putpixel((x, y), OUTLINE)

        OUT.mkdir(parents=True, exist_ok=True)
        image.save(OUT / name)


def inside(points, x, y):
    result = False
    j = len(points) - 1
    for i in range(len(points)):
        xi, yi = points[i]
        xj, yj = points[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            result = not result
        j = i
    return result


def star(cx, cy, outer, inner, turn=-math.pi / 2):
    return [(cx + (outer if i % 2 == 0 else inner) * math.cos(turn + i * math.pi / 5), cy + (outer if i % 2 == 0 else inner) * math.sin(turn + i * math.pi / 5)) for i in range(10)]


GOLD = [(255, 214, 74, 255), (242, 165, 49, 255), (255, 244, 186, 255)]
BLUE = [(70, 140, 222, 255), (44, 99, 176, 255), (140, 196, 255, 255)]
WHITE = (255, 255, 255, 255)
PAPER = (240, 243, 248, 255)


def toolbar_icon():
    # A blue ballot box with a voting card that drops in. The card carries a gold star.
    c = Canvas(32, 32)
    c.rect(4, 15, 27, 29, BLUE[0])
    c.rect(4, 26, 27, 29, BLUE[1])
    c.rect(4, 15, 27, 16, BLUE[2])
    c.rect(9, 17, 22, 17, OUTLINE)
    c.rect(10, 2, 21, 16, PAPER)
    c.rect(10, 2, 21, 2, WHITE)
    c.polygon(star(15.95, 9.5, 6.2, 2.7), GOLD[0])
    c.polygon(star(15.95, 10.6, 4.4, 1.9), GOLD[1])
    c.put(14, 6, GOLD[2])
    c.put(15, 5, GOLD[2])
    c.save('icon.png')


def flame():
    c = Canvas(18, 22)
    c.polygon([(9, 1), (14, 8), (16, 14), (14, 19), (9, 21), (4, 19), (2, 14), (4, 9), (6, 11), (7, 5)], (255, 122, 38, 255))
    c.polygon([(9, 8), (12, 13), (12.5, 17), (9, 20), (5.5, 17), (6, 13), (7.5, 14)], (255, 204, 61, 255))
    c.polygon([(9, 14), (10.6, 17), (9, 19.5), (7.4, 17)], (255, 246, 196, 255))
    c.save('flame.png')


def tick():
    c = Canvas(12, 10)
    c.bitmap(1, 1, ['        ##', '       ###', '##    ### ', '###  ###  ', ' ######   ', '  ####    ', '   ##     '], WHITE)
    c.save('tick.png')


def badge_disc(name, fill, edge, light, glyph, glyph_colour=WHITE, size=34):
    c = Canvas(size, size)
    middle = size / 2
    c.disc(middle, middle, middle - 1.5, edge)
    c.disc(middle, middle - 1, middle - 2.5, fill)
    c.disc(middle - 7, middle - 7.5, 2.2, light)
    width = max(len(row) for row in glyph)
    c.bitmap(round(middle - width / 2), round(middle - 1 - len(glyph) / 2), glyph, glyph_colour)
    c.save(name)


CHECK = ['            ##', '           ###', '          ### ', '##       ###  ', '###     ###   ', ' ###   ###    ', '  ### ###     ', '   #####      ', '    ###       ']
INFO = ['###', '###', '   ', '###', '###', '###', '###', '###', '###']
WARNING = ['###', '###', '###', '###', '###', '###', '   ', '###', '###']


def notices():
    badge_disc('voted.png', (76, 199, 96, 255), (46, 150, 70, 255), (160, 236, 170, 255), CHECK, size=40)
    badge_disc('info.png', BLUE[0], BLUE[1], BLUE[2], INFO)
    badge_disc('warning.png', (255, 176, 48, 255), (214, 120, 20, 255), (255, 226, 150, 255), WARNING)

    c = Canvas(34, 34)
    c.disc(17, 17, 15.5, (150, 160, 176, 255))
    c.disc(17, 16, 14, WHITE)
    c.rect(16, 7, 17, 17, OUTLINE)
    c.rect(17, 16, 24, 17, OUTLINE)
    c.disc(17, 17, 1.6, (230, 70, 60, 255))
    c.save('clock.png')

    c = Canvas(34, 30)
    c.rect(2, 4, 29, 27, PAPER)
    c.rect(2, 4, 29, 9, BLUE[0])
    c.rect(2, 4, 29, 4, BLUE[2])
    c.rect(4, 6, 5, 7, WHITE)
    c.rect(7, 6, 8, 7, WHITE)
    c.polygon([(14, 24), (24, 14), (20, 14), (20, 12), (28, 12), (28, 20), (26, 20), (26, 16), (16, 26)], (76, 199, 96, 255))
    c.save('tab.png')


def gift():
    c = Canvas(18, 18)
    red = [(232, 72, 72, 255), (186, 44, 52, 255), (255, 140, 130, 255)]
    c.rect(2, 7, 15, 16, red[0])
    c.rect(2, 13, 15, 16, red[1])
    c.rect(1, 5, 16, 8, red[0])
    c.rect(1, 5, 16, 5, red[2])
    c.rect(8, 5, 9, 16, GOLD[0])
    c.rect(1, 9, 16, 9, OUTLINE)
    c.polygon([(9, 5), (4, 1), (3, 4)], GOLD[0])
    c.polygon([(9, 5), (14, 1), (15, 4)], GOLD[1])
    c.save('gift.png')


def effect():
    c = Canvas(26, 26)
    c.polygon(star(13, 13, 11, 3.6, turn=-math.pi / 2), (184, 120, 255, 255))
    c.polygon(star(13, 13, 6.5, 2.2, turn=-math.pi / 2), (232, 206, 255, 255))
    c.polygon(star(21, 5, 4, 1.4), GOLD[0])
    c.polygon(star(5, 20, 3.4, 1.2), GOLD[0])
    c.save('effect.png')


toolbar_icon()
flame()
tick()
notices()
gift()
effect()
