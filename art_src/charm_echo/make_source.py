"""Echo Charm (consumable -> Chip blue). A gem with sound rings. 1024x1024 on magenta."""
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


def gem(light, mid, dark, ox=0, oy=0, s=1.0):
    """Brilliant-cut side view: three crown facets over three pavilion facets."""
    def P(pts):
        return [(ox + 1000 + (x - 1000) * s, oy + 1000 + (y - 1000) * s) for x, y in pts]
    put(lambda d: d.polygon(P([(250, 800), (650, 400), (820, 800)]), fill=255), mid)
    put(lambda d: d.polygon(P([(650, 400), (1350, 400), (1180, 800), (820, 800)]), fill=255), light)
    put(lambda d: d.polygon(P([(1350, 400), (1750, 800), (1180, 800)]), fill=255), dark)
    put(lambda d: d.polygon(P([(250, 800), (820, 800), (1000, 1750)]), fill=255), mid)
    put(lambda d: d.polygon(P([(820, 800), (1180, 800), (1000, 1750)]), fill=255), light)
    put(lambda d: d.polygon(P([(1180, 800), (1750, 800), (1000, 1750)]), fill=255), dark)


gem((90, 190, 255), CHIP, CHIP_D, s=0.62)
# Sound rings on both sides.
for r in (720, 980):
    put(lambda d, r=r: d.arc((1000 - r, 1000 - r, 1000 + r, 1000 + r), -40, 40, fill=255, width=140), CHIP)
    put(lambda d, r=r: d.arc((1000 - r, 1000 - r, 1000 + r, 1000 + r), 140, 220, fill=255, width=140), CHIP)

finish(art, Path(__file__).with_name("charm_echo_source.png"))
