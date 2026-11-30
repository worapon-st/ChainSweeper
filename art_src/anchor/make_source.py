"""Anchor (+Mult item -> Mult red). A ship anchor. Stand-in source image, 1024x1024 on magenta."""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parents[1]))
from srcdraw import finish, gradient, layer  # noqa: E402

N = 2000
art = Image.new("RGBA", (N, N), (0, 0, 0, 0))


def mask(draw_fn):
    m = Image.new("L", (N, N), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


def put(draw_fn, fill):
    art.alpha_composite(layer(mask(draw_fn), fill))


MULT, MULT_D = (254, 95, 85), (178, 58, 51)
VIOLET, VIOLET_D = (142, 107, 216), (91, 63, 158)
IVORY, PAPER, ASH = (244, 241, 234), (220, 214, 200), (140, 148, 156)
STONE, STONE_D, STONE_L = (74, 85, 96), (51, 60, 69), (94, 107, 119)
CHIP, CHIP_D = (0, 157, 255), (0, 103, 168)
GOLD, GOLD_D = (245, 177, 67), (176, 122, 30)
MINT = (95, 211, 154)
WATER, WATER_L = (47, 111, 168), (111, 176, 232)
SAND, SAND_D = (201, 166, 107), (158, 127, 69)
g = gradient((N, N), MULT, MULT_D, horizontal=True)
# Ring at the top (hole >= 130 units so it stays open).
ring = mask(lambda d: d.ellipse((740, 100, 1260, 620), fill=255))
ImageDraw.Draw(ring).ellipse((880, 240, 1120, 480), fill=0)
art.alpha_composite(layer(ring, g))
# Shaft and crossbar.
put(lambda d: d.rounded_rectangle((890, 560, 1110, 1800), 60, fill=255), g)
put(lambda d: d.rounded_rectangle((520, 730, 1480, 910), 80, fill=255), g)
# Curved arms: a thick lower arc.
put(lambda d: d.arc((250, 650, 1750, 1880), 20, 160, fill=255, width=210), g)
# Flukes (barbs) at both arm ends.
put(lambda d: d.polygon([(130, 1250), (520, 1330), (330, 1560)], fill=255), MULT_D)
put(lambda d: d.polygon([(1870, 1250), (1480, 1330), (1670, 1560)], fill=255), MULT_D)
# Highlight down the shaft.
put(lambda d: d.rectangle((920, 960, 980, 1600), fill=255), (255, 150, 140))

finish(art, Path(__file__).with_name("anchor_source.png"))
