"""Freeze (consumable -> Ivory / Water light). A snowflake. 1024x1024 on magenta."""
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
g = gradient((N, N), IVORY, WATER_L)
flake = Image.new("L", (N, N), 0)
fd = ImageDraw.Draw(flake)
for k in range(6):
    a = math.radians(90 + k * 60)
    ex, ey = 1000 + 900 * math.cos(a), 1000 - 900 * math.sin(a)
    fd.line([(1000, 1000), (ex, ey)], fill=255, width=210)
    # One V branch per arm.
    bx, by = 1000 + 560 * math.cos(a), 1000 - 560 * math.sin(a)
    for s in (-1, 1):
        b = a + s * math.radians(50)
        fd.line([(bx, by), (bx + 330 * math.cos(b), by - 330 * math.sin(b))], fill=255, width=180)
art.alpha_composite(layer(flake, g))
put(lambda d: d.regular_polygon((1000, 1000, 230), 6, fill=255), WATER_L)

finish(art, Path(__file__).with_name("freeze_source.png"))
