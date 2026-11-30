"""Rolling Stone (xMult item -> Mult red motion lines, violet accent). A round stone with motion lines. Stand-in source, 1024x1024 on magenta."""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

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
mult_l, mult_d, violet = (255, 110, 100), (178, 58, 51), (142, 107, 216)
stone, stone_l, dark, ash = (74, 85, 96), (94, 107, 119), (51, 60, 69), (140, 148, 156)
# Motion lines trailing to the left.
for y, x0, col in ((620, 80, mult_l), (1000, 0, violet), (1380, 80, mult_d)):
    put(lambda d, y=y, x0=x0: d.rounded_rectangle((x0, y - 100, 900, y + 100), 100, fill=255), col)
# The stone.
put(lambda d: d.ellipse((680, 300, 2000, 1620), fill=255), gradient((N, N), (170, 178, 186), stone))
# Flecks and a highlight.
put(lambda d: d.ellipse((1450, 1100, 1680, 1330), fill=255), dark)
put(lambda d: d.ellipse((1150, 1350, 1310, 1510), fill=255), dark)
put(lambda d: d.ellipse((900, 520, 1160, 720), fill=255), (220, 214, 200))

finish(art, Path(__file__).with_name("rolling_stone_source.png"))
