"""Mulligan (consumable -> Mint). A curved undo arrow. 1024x1024 on magenta."""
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
MINT_D = (60, 160, 110)
# Thick arc from the left round over the top to the lower right.
put(lambda d: d.arc((300, 300, 1800, 1800), 150, 450, fill=255, width=280), gradient((N, N), MINT, MINT_D))
# Arrow head at the left end, pointing down-left.
put(lambda d: d.polygon([(80, 950), (720, 980), (330, 1550)], fill=255), MINT)
put(lambda d: d.arc((420, 420, 1680, 1680), 200, 300, fill=255, width=90), IVORY)

finish(art, Path(__file__).with_name("mulligan_source.png"))
