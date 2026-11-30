"""Glass Cannon (xMult -> Mult red, Violet accent): a cracked cannon on a big stone wheel, side view."""
import sys
from pathlib import Path

from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parents[1]))
from srcdraw import finish, gradient, layer  # noqa: E402

N = 2000
art = Image.new("RGBA", (N, N), (0, 0, 0, 0))
IVORY, ASH = (244, 241, 234), (140, 148, 156)
STONE_D, STONE_L = (51, 60, 69), (94, 107, 119)
MULT, MULT_D, VIOLET = (254, 95, 85), (178, 58, 51), (142, 107, 216)


def mask(draw_fn):
    m = Image.new("L", (N, N), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


def put(draw_fn, fill):
    art.alpha_composite(layer(mask(draw_fn), fill))


# Barrel drawn level (muzzle right), tilted up by finish. Long and slim so it reads at 16 px.
put(lambda d: (d.ellipse((40, 640, 560, 1160), fill=255),
               d.polygon([(300, 640), (1820, 700), (1820, 1100), (300, 1160)], fill=255)),
    gradient((N, N), MULT, MULT_D))
# Muzzle lip.
put(lambda d: d.rounded_rectangle((1680, 650, 1900, 1150), 50, fill=255), MULT_D)
# Violet band near the breech.
put(lambda d: d.polygon([(560, 654), (720, 662), (720, 1138), (560, 1146)], fill=255), VIOLET)
# Ivory crack: a bold Z jag across the barrel.
put(lambda d: d.line([(1060, 700), (1300, 760), (1060, 1040), (1300, 1100)], fill=255, width=150, joint="curve"), IVORY)
# Big wheel under the breech half.
put(lambda d: d.ellipse((380, 960, 1100, 1680), fill=255), gradient((N, N), STONE_L, STONE_D))
put(lambda d: d.ellipse((620, 1200, 860, 1440), fill=255), ASH)
finish(art, Path(__file__).with_name("glass_cannon_source.png"), rotate=25)
