"""Hot Potato (+Mult item -> Mult red heat lines, sand body). 1024x1024 on magenta."""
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
# Potato body: a lumpy oval, lit from the top.
put(lambda d: d.ellipse((150, 950, 1850, 1900), fill=255), gradient((N, N), SAND, SAND_D))
put(lambda d: d.ellipse((900, 880, 1700, 1500), fill=255), gradient((N, N), SAND, SAND_D))
# Eyes (spots) and a highlight.
for x, y in ((520, 1350), (1100, 1620), (1450, 1300)):
    put(lambda d, x=x, y=y: d.ellipse((x - 90, y - 75, x + 90, y + 75), fill=255), SAND_D)
put(lambda d: d.ellipse((380, 1080, 760, 1210), fill=255), (232, 205, 150))
# Three wavy heat lines above, Mult red.
for x0 in (450, 950, 1450):
    pts = [(x0 + 110 * math.sin(t / 6 * math.pi * 2), 820 - t * 110) for t in range(7)]
    put(lambda d, pts=pts: d.line(pts, fill=255, width=170, joint="curve"), MULT)

finish(art, Path(__file__).with_name("hot_potato_source.png"))
