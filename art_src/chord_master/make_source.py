"""Chord Master (+Chips item -> Chip blue): three music notes joined by a beam. Stand-in source image, 1024x1024 on magenta."""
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


heads = [(330, 1650), (1000, 1540), (1670, 1430)]
blue = gradient((N, N), (60, 195, 255), (0, 120, 200))
shape = Image.new("L", (N, N), 0)
d = ImageDraw.Draw(shape)
for cx, cy in heads:
    d.ellipse((cx - 260, cy - 190, cx + 260, cy + 190), fill=255)
    d.rectangle((cx + 260 - 160, 300, cx + 260, cy), fill=255)  # stem on the right of the head
# Thick slanted beam over the stems.
d.polygon([(410, 300), (1930, 120), (1930, 400), (410, 580)], fill=255)
put(shape, blue)
for cx, cy in heads:
    put(mask(lambda d, cx=cx, cy=cy: d.ellipse((cx - 190, cy - 130, cx - 30, cy - 10), fill=255)), IVORY)

finish(art, Path(__file__).with_name("chord_master_source.png"))
