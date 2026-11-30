"""Defuser's Calm (+Mult item -> Mult red): wire cutters. Stand-in source image, 1024x1024 on magenta."""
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


red = gradient((N, N), (255, 125, 115), (175, 55, 48), horizontal=True)
# Handles, spread at the bottom.
for x in (420, 1580):
    put(mask(lambda d, x=x: (d.line([(1000, 900), (x, 1820)], fill=255, width=280),
                             d.ellipse((x - 140, 1680, x + 140, 1960), fill=255))), red)
# Jaws, slightly open at the tip.
metal = gradient((N, N), (200, 206, 212), STONE, horizontal=True)
put(mask(lambda d: d.polygon([(690, 950), (700, 450), (870, 80), (960, 520), (1000, 900)], fill=255), smooth=25), metal)
put(mask(lambda d: d.polygon([(1310, 950), (1300, 450), (1130, 80), (1040, 520), (1000, 900)], fill=255), smooth=25), metal)
# Pivot.
put(mask(lambda d: d.ellipse((830, 760, 1170, 1100), fill=255)), STONE_D)
put(mask(lambda d: d.ellipse((930, 860, 1070, 1000), fill=255)), ASH)

finish(art, Path(__file__).with_name("defusers_calm_source.png"))
