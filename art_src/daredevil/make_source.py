"""Daredevil (xMult item -> Mult red, violet bolt). A helmet with a lightning bolt. 1024x1024 on magenta."""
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
# Dome with a flat bottom, lit from the left.
dome = mask(lambda d: d.ellipse((200, 250, 1800, 1850), fill=255))
ImageDraw.Draw(dome).rectangle((0, 1550, N, N), fill=0)
art.alpha_composite(layer(dome, gradient((N, N), MULT, MULT_D, horizontal=True)))
# Brim.
put(lambda d: d.rounded_rectangle((120, 1450, 1880, 1700), 100, fill=255), MULT_D)
# Dark visor with a glint.
put(lambda d: d.rounded_rectangle((900, 950, 1780, 1350), 140, fill=255), STONE_D)
put(lambda d: d.rounded_rectangle((1000, 1020, 1300, 1120), 50, fill=255), STONE_L)
# Lightning bolt on the side (violet accent).
put(lambda d: d.polygon([(800, 360), (380, 980), (620, 980), (430, 1440), (960, 790), (720, 790), (930, 360)],
                        fill=255), VIOLET)

finish(art, Path(__file__).with_name("daredevil_source.png"))
