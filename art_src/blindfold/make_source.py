"""Blindfold (xMult item -> Mult red, violet accent). A tied cloth band over a plain head. 1024x1024 on magenta."""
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
# Two tails fluttering out to the right from the knot (behind everything).
put(lambda d: d.polygon([(1500, 700), (1650, 620), (1980, 420), (1990, 800)], fill=255), MULT_D)
put(lambda d: d.polygon([(1500, 900), (1650, 1000), (1940, 1300), (1990, 920)], fill=255), MULT_D)
# A plain head silhouette (neutral stone) so the band reads as worn over the eyes.
put(lambda d: d.ellipse((250, 150, 1650, 1700), fill=255), gradient((N, N), ASH, STONE, horizontal=True))
put(lambda d: d.rounded_rectangle((650, 1500, 1250, 1950), 120, fill=255), STONE)
# The band across the eyes, wrapping slightly past the head.
put(lambda d: d.rounded_rectangle((180, 560, 1720, 1060), 120, fill=255), gradient((N, N), MULT, MULT_D))
put(lambda d: d.rectangle((260, 620, 1500, 720), fill=255), (255, 150, 140))
# Knot at the side (violet accent).
put(lambda d: d.ellipse((1450, 600, 1800, 1020), fill=255), VIOLET)

finish(art, Path(__file__).with_name("blindfold_source.png"))
