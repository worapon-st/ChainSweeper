"""Double Down (consumable -> Mult red). A x2 chip stack. 1024x1024 on magenta."""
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
from PIL import ImageFont  # noqa: E402

# Lower chip of the stack peeking out below.
put(lambda d: d.ellipse((150, 380, 1850, 1950), fill=255), MULT_D)
# Top chip (seen from above): red disc, ivory edge notches, darker inner ring.
put(lambda d: d.ellipse((150, 150, 1850, 1750), fill=255), gradient((N, N), MULT, MULT_D))
for k in range(8):
    a = math.radians(k * 45 + 22.5)
    cx, cy = 1000 + 760 * math.cos(a), 950 + 720 * math.sin(a)
    put(lambda d, cx=cx, cy=cy: d.ellipse((cx - 95, cy - 95, cx + 95, cy + 95), fill=255), IVORY)
put(lambda d: d.ellipse((430, 400, 1570, 1500), fill=255), MULT_D)
# Big ivory x2 in the middle.
font = ImageFont.truetype("C:/Windows/Fonts/arialbd.ttf", 820)
put(lambda d: d.text((1010, 950), "2", font=font, fill=255, anchor="lm"), IVORY)
put(lambda d: d.line([(560, 760), (920, 1140)], fill=255, width=170), IVORY)
put(lambda d: d.line([(920, 760), (560, 1140)], fill=255, width=170), IVORY)

finish(art, Path(__file__).with_name("double_down_source.png"))
