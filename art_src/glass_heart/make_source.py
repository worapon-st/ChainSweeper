"""Glass Heart (xMult item -> Mult red, violet accent). A cracked heart. Stand-in source, 1024x1024 on magenta."""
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
heart = mask(lambda d: (d.ellipse((0, 100, 1080, 1180), fill=255), d.ellipse((920, 100, 2000, 1180), fill=255),
                        d.polygon([(70, 860), (1930, 860), (1000, 1950)], fill=255)))
heart = heart.filter(ImageFilter.GaussianBlur(25)).point(lambda v: 255 if v > 127 else 0)
art.alpha_composite(layer(heart, gradient((N, N), mult_l, mult_d)))
# Glassy highlight (ivory) and violet glint.
put(lambda d: d.ellipse((250, 330, 560, 640), fill=255), ivory)
put(lambda d: d.ellipse((1480, 380, 1700, 600), fill=255), violet)
# Crack: a dark zigzag from the top dip down the middle.
put(lambda d: d.line([(1000, 300), (880, 700), (1130, 1000), (900, 1350), (1040, 1700)], fill=255, width=150,
                     joint="curve"), dark)

finish(art, Path(__file__).with_name("glass_heart_source.png"))
