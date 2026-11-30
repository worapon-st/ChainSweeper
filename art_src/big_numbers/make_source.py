"""Big Numbers (+Chips item -> Chip blue): a chunky number 3. Stand-in source image, 1024x1024 on magenta."""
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


def three(d, ox=0, oy=0):
    d.rounded_rectangle((300 + ox, 100 + oy, 1600 + ox, 480 + oy), 90, fill=255)    # top bar
    d.rounded_rectangle((640 + ox, 810 + oy, 1600 + ox, 1190 + oy), 90, fill=255)   # middle bar
    d.rounded_rectangle((300 + ox, 1520 + oy, 1600 + ox, 1900 + oy), 90, fill=255)  # bottom bar
    d.rounded_rectangle((1220 + ox, 100 + oy, 1600 + ox, 1900 + oy), 90, fill=255)  # spine


# Block extrusion down-right, then the lit front face.
put(mask(lambda d: three(d, 120, 120)), CHIP_D)
put(mask(three), gradient((N, N), (70, 200, 255), (0, 145, 230)))
# Highlight on the top bar.
put(mask(lambda d: d.rounded_rectangle((390, 180, 1120, 310), 60, fill=255)), IVORY)

finish(art, Path(__file__).with_name("big_numbers_source.png"))
