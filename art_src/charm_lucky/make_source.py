"""Lucky Charm (consumable -> Mint). A four-leaf clover. 1024x1024 on magenta."""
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
MINT_D = (60, 160, 110)  # soft shading only; snaps to mint or stone
# Stem.
put(lambda d: d.line([(1000, 1000), (1150, 1500), (1500, 1950)], fill=255, width=200, joint="curve"), MINT)
# Four heart leaves: each is two circles either side of one diagonal.
for k in range(4):
    a = math.radians(45 + k * 90)
    for s in (-1, 1):
        b = a + s * math.radians(32)
        cx, cy = 1000 + 480 * math.cos(b), 1000 + 480 * math.sin(b)
        put(lambda d, cx=cx, cy=cy: d.ellipse((cx - 280, cy - 280, cx + 280, cy + 280), fill=255),
            gradient((N, N), MINT, MINT_D))
# Dark veins between the leaves (gaps >= 130 units).
for k in range(4):
    a = math.radians(k * 90)
    put(lambda d, a=a: d.line([(1000, 1000), (1000 + 900 * math.cos(a), 1000 + 900 * math.sin(a))],
                              fill=255, width=190), STONE_D)
put(lambda d: d.ellipse((900, 900, 1100, 1100), fill=255), STONE_D)
put(lambda d: d.ellipse((560, 420, 760, 560), fill=255), IVORY)

finish(art, Path(__file__).with_name("charm_lucky_source.png"))
