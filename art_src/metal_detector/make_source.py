"""Metal Detector (consumable -> Ash / Stone). A detector wand with a round head. 1024x1024 on magenta."""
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
# Shaft.
put(lambda d: d.rounded_rectangle((900, 100, 1100, 1450), 70, fill=255), gradient((N, N), ASH, STONE, horizontal=True))
# Grip and arm cuff at the top.
put(lambda d: d.rounded_rectangle((870, 300, 1130, 700), 80, fill=255), STONE_D)
put(lambda d: d.arc((780, 0, 1220, 400), 180, 360, fill=255, width=150), STONE)
# Round search head at the bottom (seen at an angle) with a dark coil ring.
put(lambda d: d.ellipse((350, 1300, 1650, 1950), fill=255), gradient((N, N), ASH, STONE))
put(lambda d: d.ellipse((600, 1470, 1400, 1780), fill=255), STONE_D)
put(lambda d: d.ellipse((780, 1570, 1220, 1680), fill=255), STONE_L)

finish(art, Path(__file__).with_name("metal_detector_source.png"), rotate=-35)
