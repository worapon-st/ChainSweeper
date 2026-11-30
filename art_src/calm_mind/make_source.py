"""Calm Mind (utility -> Ash / Stone, Mint aura): a meditating head with closed eyes."""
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

# Mint aura ring behind the head.
put(lambda d: d.ellipse((260, 100, 1740, 1580), fill=255), MINT)
put(lambda d: d.ellipse((420, 260, 1580, 1420), fill=255), STONE_D)
# Shoulders.
put(lambda d: d.chord((180, 1380, 1820, 2600), 180, 360, fill=255), gradient((N, N), ASH, STONE, horizontal=True))
# Neck and head, lit from the left.
put(lambda d: d.rectangle((860, 1150, 1140, 1500), fill=255), STONE)
put(lambda d: d.ellipse((560, 380, 1440, 1360), fill=255), gradient((N, N), (190, 196, 202), ASH, horizontal=True))
# Closed eyes (thick down arcs) and a small smile.
put(lambda d: d.arc((640, 700, 920, 940), 20, 160, fill=255, width=120), STONE_D)
put(lambda d: d.arc((1080, 700, 1360, 940), 20, 160, fill=255, width=120), STONE_D)
put(lambda d: d.arc((840, 980, 1160, 1200), 30, 150, fill=255, width=110), STONE_D)
finish(art, Path(__file__).with_name("calm_mind_source.png"))
