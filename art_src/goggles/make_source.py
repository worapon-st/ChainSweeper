"""Goggles (utility, Sandstorm -> Sand lenses, Stone frame): desert goggles with a strap."""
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

# Strap behind.
put(lambda d: d.rounded_rectangle((40, 820, 1960, 1180), 120, fill=255), gradient((N, N), SAND_D, (120, 96, 52)))
# Frames.
for cx in (560, 1440):
    put(lambda d, cx=cx: d.ellipse((cx - 470, 520, cx + 470, 1480), fill=255), gradient((N, N), STONE_L, STONE_D))
put(lambda d: d.rounded_rectangle((860, 860, 1140, 1080), 60, fill=255), STONE)
# Lenses.
for cx in (560, 1440):
    put(lambda d, cx=cx: d.ellipse((cx - 320, 670, cx + 320, 1330), fill=255), gradient((N, N), SAND, SAND_D))
    put(lambda d, cx=cx: d.ellipse((cx - 230, 760, cx - 70, 920), fill=255), IVORY)
finish(art, Path(__file__).with_name("goggles_source.png"))
