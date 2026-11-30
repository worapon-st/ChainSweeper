"""Pair Up (+Mult item -> Mult red): two identical dice side by side. Stand-in source image, 1024x1024 on magenta."""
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



def die(x0, y0, s):
    put(mask(lambda d: d.rounded_rectangle((x0, y0 + 130, x0 + s, y0 + s + 130), 130, fill=255)), MULT_D)
    put(mask(lambda d: d.rounded_rectangle((x0, y0, x0 + s, y0 + s), 130, fill=255)),
        gradient((N, N), (255, 125, 115), (230, 85, 75)))
    for q in (0.28, 0.72):
        cx, cy = x0 + s * q, y0 + s * q
        put(mask(lambda d, cx=cx, cy=cy: d.ellipse((cx - 125, cy - 125, cx + 125, cy + 125), fill=255)), IVORY)


die(80, 520, 840)
die(1080, 640, 840)

finish(art, Path(__file__).with_name("pair_up_source.png"))
