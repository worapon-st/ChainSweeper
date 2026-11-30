"""Odd One (+Chips item -> Chip blue): a big die face showing 3 pips. Stand-in source image, 1024x1024 on magenta."""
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


put(mask(lambda d: d.rounded_rectangle((280, 280, 1880, 1880), 260, fill=255)), CHIP_D)
put(mask(lambda d: d.rounded_rectangle((120, 120, 1720, 1720), 260, fill=255)), gradient((N, N), (70, 200, 255), (0, 140, 225)))
for q in (0.24, 0.5, 0.76):
    cx = cy = 120 + 1600 * q
    put(mask(lambda d, cx=cx, cy=cy: d.ellipse((cx - 180, cy - 180, cx + 180, cy + 180), fill=255)), IVORY)

finish(art, Path(__file__).with_name("odd_one_source.png"))
