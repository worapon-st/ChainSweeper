"""Time Stop (consumable -> Violet). A clock with a pause sign. 1024x1024 on magenta."""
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
# Bells on top.
put(lambda d: d.pieslice((150, 150, 750, 750), 180, 270, fill=255), VIOLET_D)
put(lambda d: d.pieslice((1250, 150, 1850, 750), 270, 360, fill=255), VIOLET_D)
# Violet rim and ivory face.
put(lambda d: d.ellipse((150, 200, 1850, 1900), fill=255), gradient((N, N), VIOLET, VIOLET_D))
put(lambda d: d.ellipse((400, 450, 1600, 1650), fill=255), gradient((N, N), IVORY, PAPER))
# Pause sign: two thick bars.
put(lambda d: d.rounded_rectangle((700, 750, 900, 1350), 40, fill=255), VIOLET_D)
put(lambda d: d.rounded_rectangle((1100, 750, 1300, 1350), 40, fill=255), VIOLET_D)

finish(art, Path(__file__).with_name("time_stop_source.png"))
