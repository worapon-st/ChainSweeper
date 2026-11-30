"""Chain Reactor (Legendary xMult item -> Mult red, violet accent): chain links around an atom. Stand-in source image, 1024x1024 on magenta."""
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, str(Path(__file__).parents[1]))
from srcdraw import finish, gradient, layer  # noqa: E402

N = 2000
art = Image.new("RGBA", (N, N), (0, 0, 0, 0))
CHIP, CHIP_D = (40, 180, 255), (0, 100, 165)
MULT, MULT_D = (255, 110, 100), (175, 55, 48)
IVORY, PAPER, ASH = (246, 243, 236), (218, 212, 198), (140, 148, 156)
STONE, STONE_D, STONE_L = (74, 85, 96), (50, 58, 68), (96, 108, 120)
VIOLET, VIOLET_D = (142, 107, 216), (91, 63, 158)


def mask(draw_fn, smooth=0):
    m = Image.new("L", (N, N), 0)
    draw_fn(ImageDraw.Draw(m))
    if smooth:
        m = m.filter(ImageFilter.GaussianBlur(smooth)).point(lambda v: 255 if v > 127 else 0)
    return m


def put(m, fill):
    art.alpha_composite(layer(m, fill))

import math  # noqa: E402

R = 720
metal = gradient((N, N), IVORY, ASH)
for k in range(8):
    ang = k * 45
    tile = Image.new("L", (700, 700), 0)
    td = ImageDraw.Draw(tile)
    if k % 2 == 0:   # link seen face-on, along the ring
        td.ellipse((50, 150, 650, 550), fill=255)
        td.ellipse((190, 280, 510, 420), fill=0)
    else:            # link seen edge-on, across the ring
        td.rounded_rectangle((270, 110, 430, 590), 70, fill=255)
    tile = tile.rotate(-ang - 90, resample=Image.BICUBIC)
    cx = 1000 + R * math.cos(math.radians(ang))
    cy = 1000 + R * math.sin(math.radians(ang))
    m = Image.new("L", (N, N), 0)
    m.paste(tile, (int(cx - 350), int(cy - 350)), tile)
    put(m.point(lambda v: 255 if v > 127 else 0), metal)
# Violet orbits crossing over a red nucleus.
for a in (45, -45):
    o = Image.new("L", (N, N), 0)
    od = ImageDraw.Draw(o)
    od.ellipse((520, 760, 1480, 1240), fill=255)
    od.ellipse((650, 890, 1350, 1110), fill=0)
    put(o.rotate(a, resample=Image.BICUBIC).point(lambda v: 255 if v > 127 else 0), VIOLET)
put(mask(lambda d: d.ellipse((780, 780, 1220, 1220), fill=255)), gradient((N, N), (255, 130, 120), (175, 55, 48)))

finish(art, Path(__file__).with_name("chain_reactor_source.png"))
