"""Snowball (+Mult -> ivory snow, Mult red plus): a big snowball rolling down a slope after a small one."""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parents[1]))
from srcdraw import finish, gradient, layer  # noqa: E402

N = 2000
art = Image.new("RGBA", (N, N), (0, 0, 0, 0))
IVORY, PAPER, ASH = (244, 241, 234), (220, 214, 200), (140, 148, 156)
STONE_D, STONE_L = (51, 60, 69), (94, 107, 119)
MULT = (254, 95, 85)
EMPTY = Image.new("L", (N, N), 0)


def mask(draw_fn):
    m = Image.new("L", (N, N), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


def put(draw_fn, fill):
    art.alpha_composite(layer(mask(draw_fn), fill))


SLOPE = 0.4
Y0 = 1000
# Slope from top-left down to bottom-right.
put(lambda d: d.polygon([(0, Y0), (2000, Y0 + 2000 * SLOPE), (2000, 2000), (0, 2000)], fill=255),
    gradient((N, N), STONE_L, STONE_D))


def ball(cx, cy, r):
    disc = mask(lambda d: d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=255))
    art.alpha_composite(layer(disc, gradient((N, N), IVORY, PAPER)))
    # Ash shade crescent bottom right.
    lit = mask(lambda d: d.ellipse((cx - r * 1.15, cy - r * 1.15, cx + r * 0.8, cy + r * 0.8), fill=255))
    art.alpha_composite(layer(Image.composite(EMPTY, disc, lit), ASH))


# Balls rest on the slope: centre = surface - r / cos(angle).
k = 1 / math.cos(math.atan(SLOPE))
ball(300, Y0 + SLOPE * 300 - 240 * k, 240)
ball(1370, Y0 + SLOPE * 1370 - 600 * k, 600)
# Red "+" spark: more Mult as it grows.
px, py, a, t = 300, 250, 220, 160
put(lambda d: (d.rectangle((px - a, py - t / 2, px + a, py + t / 2), fill=255),
               d.rectangle((px - t / 2, py - a, px + t / 2, py + a), fill=255)), MULT)
finish(art, Path(__file__).with_name("snowball_source.png"))
