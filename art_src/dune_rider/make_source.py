"""Dune Rider (xMult item -> Mult red board, Sand dune): a red sandboard riding down a dune."""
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

# Dune: gentle lit windward slope up to a crest, steep shadowed slip face.
pts = [(0, 1900)] + [(x, 1900 - 650 * math.sin(math.pi / 2 * x / 1300) ** 1.3) for x in range(0, 1301, 50)] + \
      [(1300 + t, 1250 + 650 * (t / 700) ** 0.8) for t in range(0, 701, 50)] + [(2000, 1900)]
put(lambda d: d.polygon(pts, fill=255), gradient((N, N), (225, 195, 140), SAND))
put(lambda d: d.polygon([(1300, 1250), (2000, 1900), (1500, 1900)], fill=255), SAND_D)
# Red board on the slope (thick, rounded), nose up.
put(lambda d: d.line([(300, 1200), (1300, 700)], fill=255, width=280), gradient((N, N), MULT, MULT_D))
put(lambda d: d.ellipse((160, 1060, 440, 1340), fill=255), MULT)
put(lambda d: d.ellipse((1160, 560, 1440, 840), fill=255), MULT)
# Spray of sand behind.
for (x, y, r) in ((120, 1420, 100), (360, 1500, 90)):
    put(lambda d, x=x, y=y, r=r: d.ellipse((x - r, y - r, x + r, y + r), fill=255), IVORY)
finish(art, Path(__file__).with_name("dune_rider_source.png"))
