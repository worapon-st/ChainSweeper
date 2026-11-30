"""Hex Key (+Chips item -> Chip blue): an L-shaped allen key. Stand-in source image, 1024x1024 on magenta."""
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


# Long arm and short foot, lit face on the left, dark facet on the right.
put(mask(lambda d: (d.rounded_rectangle((650, 250, 1110, 1800), 70, fill=255),
                    d.rounded_rectangle((650, 1340, 1750, 1800), 70, fill=255))), CHIP_D)
put(mask(lambda d: (d.rectangle((650, 310, 930, 1620), fill=255),
                    d.rectangle((710, 1340, 1690, 1580), fill=255))), gradient((N, N), (70, 200, 255), (0, 150, 235)))
# Hexagonal end face on top of the long arm.
put(mask(lambda d: d.polygon([(610, 250), (750, 110), (1010, 110), (1150, 250), (1010, 390), (750, 390)], fill=255)),
    gradient((N, N), IVORY, PAPER))

finish(art, Path(__file__).with_name("hex_key_source.png"), rotate=-20)
