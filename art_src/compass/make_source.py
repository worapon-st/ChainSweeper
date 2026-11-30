"""Compass (consumable -> Ivory). A compass with a needle. 1024x1024 on magenta."""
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
# Ring loop on top, rim, dark face.
ring = mask(lambda d: d.ellipse((820, 50, 1180, 410), fill=255))
ImageDraw.Draw(ring).ellipse((940, 170, 1060, 290), fill=0)
art.alpha_composite(layer(ring, ASH))
put(lambda d: d.ellipse((150, 250, 1850, 1950), fill=255), gradient((N, N), IVORY, PAPER))
put(lambda d: d.ellipse((380, 480, 1620, 1720), fill=255), STONE_D)
# Needle: ivory north half, ash south half, tilted.
c, L, w = (1000, 1100), 560, 190
a = math.radians(-60)
tip = (c[0] + L * math.cos(a), c[1] + L * math.sin(a))
tail = (c[0] - L * math.cos(a), c[1] - L * math.sin(a))
side1 = (c[0] + w * math.cos(a + math.pi / 2), c[1] + w * math.sin(a + math.pi / 2))
side2 = (c[0] - w * math.cos(a + math.pi / 2), c[1] - w * math.sin(a + math.pi / 2))
put(lambda d: d.polygon([tip, side1, side2], fill=255), IVORY)
put(lambda d: d.polygon([tail, side1, side2], fill=255), ASH)

finish(art, Path(__file__).with_name("compass_source.png"))
