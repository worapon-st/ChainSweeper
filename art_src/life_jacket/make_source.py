"""Life Jacket (utility, Flood -> Ivory body, Water straps): a buoyancy vest with a V neck."""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, str(Path(__file__).parents[1]))
from srcdraw import finish, gradient, layer  # noqa: E402

N = 2000
art = Image.new("RGBA", (N, N), (0, 0, 0, 0))
IVORY, PAPER, ASH = (244, 241, 234), (220, 214, 200), (140, 148, 156)
STONE, STONE_D, STONE_L = (74, 85, 96), (51, 60, 69), (94, 107, 119)
GOLD, GOLD_D, MINT = (245, 177, 67), (176, 122, 30), (95, 211, 154)
MULT, MULT_D, VIOLET, VIOLET_D = (254, 95, 85), (178, 58, 51), (142, 107, 216), (91, 63, 158)
SAND, SAND_D, WATER, WATER_L = (201, 166, 107), (158, 127, 69), (47, 111, 168), (111, 176, 232)


def mask(draw_fn):
    m = Image.new("L", (N, N), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


def put(draw_fn, fill):
    art.alpha_composite(layer(mask(draw_fn), fill))


def coin(cx, cy, r):
    """Gold coin: light-to-dark disc, a thick dark rim ring, a lit centre."""
    put(lambda d: d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=255), gradient((N, N), GOLD, GOLD_D))
    put(lambda d: d.ellipse((cx - r * 0.62, cy - r * 0.62, cx + r * 0.62, cy + r * 0.62), fill=255), GOLD_D)
    put(lambda d: d.ellipse((cx - r * 0.40, cy - r * 0.40, cx + r * 0.40, cy + r * 0.40), fill=255), GOLD)


def star(cx, cy, ro, ri, rot=-90):
    pts = []
    for i in range(10):
        r = ro if i % 2 == 0 else ri
        a = math.radians(rot + i * 36)
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts

# Back collar joining the shoulders.
put(lambda d: d.rounded_rectangle((420, 120, 1580, 460), 160, fill=255), PAPER)
# Two front panels with a V-neck gap.
put(lambda d: d.polygon([(260, 380), (680, 160), (900, 900), (900, 1880), (360, 1880), (240, 1500)], fill=255),
    gradient((N, N), IVORY, PAPER, horizontal=True))
put(lambda d: d.polygon([(1740, 380), (1320, 160), (1100, 900), (1100, 1880), (1640, 1880), (1760, 1500)], fill=255),
    gradient((N, N), PAPER, IVORY, horizontal=True))
# Water straps across the chest.
for y in (1080, 1480):
    put(lambda d, y=y: d.rectangle((200, y, 1800, y + 170), fill=255), gradient((N, N), WATER_L, WATER))
    put(lambda d, y=y: d.rounded_rectangle((880, y - 30, 1120, y + 200), 40, fill=255), STONE_D)
finish(art, Path(__file__).with_name("life_jacket_source.png"))
