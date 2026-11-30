"""Monochrome (xMult item -> Mult red, violet accent). A circle split half light / half dark. Stand-in source, 1024x1024 on magenta."""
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
mult_l, mult_d, ivory, dark, violet = (255, 110, 100), (178, 58, 51), (244, 241, 234), (51, 60, 69), (142, 107, 216)
c = 1000
put(lambda d: d.ellipse((0, 0, N, N), fill=255), gradient((N, N), mult_l, mult_d))
put(lambda d: d.ellipse((230, 230, N - 230, N - 230), fill=255), ivory)
# Dark half, split on the diagonal.
put(lambda d: d.pieslice((230, 230, N - 230, N - 230), 315, 135, fill=255), dark)
# Violet accent: a small dot in the light half and an ivory one in the dark half.
put(lambda d: d.ellipse((560, 560, 860, 860), fill=255), violet)
put(lambda d: d.ellipse((1140, 1140, 1440, 1440), fill=255), ivory)

finish(art, Path(__file__).with_name("monochrome_source.png"))
