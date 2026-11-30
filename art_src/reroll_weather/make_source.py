"""Re-roll Weather (consumable -> Ivory / Ash). A cloud with a circular arrow. 1024x1024 on magenta."""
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
cloud = mask(lambda d: (d.ellipse((150, 700, 850, 1400), fill=255), d.ellipse((550, 350, 1450, 1250), fill=255),
                        d.ellipse((1150, 650, 1850, 1350), fill=255),
                        d.rounded_rectangle((150, 1000, 1850, 1400), 200, fill=255)))
art.alpha_composite(layer(cloud, gradient((N, N), IVORY, ASH)))
# Circular arrow (stone) in front of the lower half of the cloud.
put(lambda d: d.arc((500, 880, 1500, 1880), 200, 500, fill=255, width=210), STONE_D)
put(lambda d: d.polygon([(300, 1120), (760, 1090), (560, 1500)], fill=255), STONE_D)

finish(art, Path(__file__).with_name("reroll_weather_source.png"))
