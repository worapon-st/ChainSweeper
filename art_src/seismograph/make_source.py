"""Seismograph (utility -> Paper / Stone): a zig-zag trace on a paper strip."""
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

put(lambda d: d.rounded_rectangle((120, 380, 1880, 1620), 60, fill=255), gradient((N, N), IVORY, PAPER))
# Zig-zag trace: three big spikes, flat at both ends.
put(lambda d: d.line([(180, 1000), (420, 1000), (640, 520), (940, 1480), (1220, 560), (1440, 1260),
                      (1580, 1000), (1820, 1000)], fill=255, width=200, joint="curve"), STONE_D)
# Rollers at the ends.
put(lambda d: d.rounded_rectangle((40, 300, 260, 1700), 90, fill=255), gradient((N, N), ASH, STONE, horizontal=True))
put(lambda d: d.rounded_rectangle((1740, 300, 1960, 1700), 90, fill=255), gradient((N, N), ASH, STONE, horizontal=True))
finish(art, Path(__file__).with_name("seismograph_source.png"))
