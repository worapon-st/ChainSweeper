"""Dynamite (consumable -> Mult red). A dynamite stick with a lit fuse. 1024x1024 on magenta."""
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
stick = Image.new("RGBA", (N, N), (0, 0, 0, 0))
stick.alpha_composite(layer(mask(lambda d: d.rounded_rectangle((650, 700, 1350, 1950), 120, fill=255)),
                            gradient((N, N), MULT, MULT_D, horizontal=True)))
stick.alpha_composite(layer(mask(lambda d: d.rectangle((650, 1150, 1350, 1330), fill=255)), PAPER))
stick.alpha_composite(layer(mask(lambda d: d.rectangle((760, 760, 850, 1100), fill=255)), (255, 150, 140)))
art.alpha_composite(stick.rotate(-20, resample=Image.BICUBIC, center=(1000, 1300)))
# Fuse curling up from the top, and the spark.
put(lambda d: d.line([(1110, 760), (1150, 450), (1350, 300)], fill=255, width=140, joint="curve"), STONE_D)
star = [(1450 + (330 if i % 2 == 0 else 140) * math.cos(math.radians(i * 45)),
         230 + (330 if i % 2 == 0 else 140) * math.sin(math.radians(i * 45))) for i in range(8)]
put(lambda d: d.polygon(star, fill=255), IVORY)
put(lambda d: d.ellipse((1370, 150, 1530, 310), fill=255), MULT)

finish(art, Path(__file__).with_name("dynamite_source.png"))
