"""Leader (xMult item -> Mult red, violet accent). A crown. Stand-in source image, 1024x1024 on magenta."""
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
# Crown body: band plus three spikes, lit from the top.
put(lambda d: d.polygon([(250, 1650), (250, 700), (620, 1100), (1000, 450), (1380, 1100), (1750, 700),
                         (1750, 1650)], fill=255), gradient((N, N), MULT, MULT_D))
# Ball tips on the spikes (violet accent).
for x, y in ((250, 640), (1000, 390), (1750, 640)):
    put(lambda d, x=x, y=y: d.ellipse((x - 150, y - 150, x + 150, y + 150), fill=255), VIOLET)
# Darker band at the base with violet gems.
put(lambda d: d.rectangle((250, 1330, 1750, 1650), fill=255), MULT_D)
for x in (560, 1000, 1440):
    put(lambda d, x=x: d.ellipse((x - 120, 1370, x + 120, 1610), fill=255), VIOLET)
# Highlight on the body.
put(lambda d: d.polygon([(380, 1000), (520, 1130), (520, 1260), (380, 1260)], fill=255), (255, 150, 140))

finish(art, Path(__file__).with_name("leader_source.png"))
