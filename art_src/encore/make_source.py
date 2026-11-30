"""Encore (xMult item -> Mult red, Violet accent): a star over a stage curtain."""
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

# Dark stage behind the curtain.
put(lambda d: d.rectangle((260, 600, 1740, 1900), fill=255), STONE_D)
# Left and right drapes, lit from the outside edge, gathered toward the bottom.
put(lambda d: d.polygon([(200, 560), (900, 560), (760, 1300), (560, 1900), (200, 1900)], fill=255),
    gradient((N, N), MULT, MULT_D, horizontal=True))
put(lambda d: d.polygon([(1100, 560), (1800, 560), (1800, 1900), (1440, 1900), (1240, 1300)], fill=255),
    gradient((N, N), MULT_D, MULT, horizontal=True))
# Fold lines in each drape.
put(lambda d: d.line([(480, 640), (400, 1880)], fill=255, width=130), MULT_D)
put(lambda d: d.line([(1520, 640), (1600, 1880)], fill=255, width=130), MULT_D)
# Valance across the top.
put(lambda d: d.rounded_rectangle((140, 420, 1860, 680), 60, fill=255), gradient((N, N), MULT, MULT_D))
# Star over the curtain, violet accent with an ivory core.
put(lambda d: d.polygon(star(1000, 520, 470, 210), fill=255), gradient((N, N), VIOLET, VIOLET_D))
put(lambda d: d.polygon(star(1000, 560, 230, 105), fill=255), IVORY)
finish(art, Path(__file__).with_name("encore_source.png"))
