"""Prospector (+Chips item -> Chip blue): a miner's helmet with a lamp. Stand-in source image, 1024x1024 on magenta."""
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


blue = gradient((N, N), (70, 200, 255), (0, 110, 180))
put(mask(lambda d: d.pieslice((330, 300, 1670, 1640), 180, 360, fill=255)), blue)
put(mask(lambda d: d.rounded_rectangle((120, 920, 1880, 1140), 100, fill=255)), gradient((N, N), (0, 130, 210), CHIP_D))
# Ridge over the dome.
put(mask(lambda d: d.rectangle((930, 300, 1070, 520), fill=255)), CHIP_D)
# Lamp: dark housing, ivory lens.
put(mask(lambda d: d.ellipse((710, 410, 1290, 990), fill=255)), STONE_D)
put(mask(lambda d: d.ellipse((820, 520, 1180, 880), fill=255)), gradient((N, N), IVORY, PAPER))

finish(art, Path(__file__).with_name("prospector_source.png"))
