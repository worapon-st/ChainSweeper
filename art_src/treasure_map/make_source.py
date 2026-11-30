"""Treasure Map (money item -> Gold): a folded paper map with a dotted path to a gold X."""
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

put(lambda d: d.polygon([(160, 320), (700, 200), (1300, 320), (1860, 200), (1860, 1720), (1300, 1840),
                         (700, 1720), (160, 1840)], fill=255), gradient((N, N), IVORY, PAPER, horizontal=True))
# Fold panels: the middle panel a shade darker.
put(lambda d: d.polygon([(700, 200), (1300, 320), (1300, 1840), (700, 1720)], fill=255), PAPER)
# Dotted path.
for (x, y) in ((360, 1540), (560, 1360), (760, 1240), (980, 1140)):
    put(lambda d, x=x, y=y: d.ellipse((x - 75, y - 75, x + 75, y + 75), fill=255), ASH)
# Gold X.
put(lambda d: d.line([(1140, 540), (1640, 1040)], fill=255, width=220), GOLD)
put(lambda d: d.line([(1640, 540), (1140, 1040)], fill=255, width=220), GOLD)
finish(art, Path(__file__).with_name("treasure_map_source.png"))
