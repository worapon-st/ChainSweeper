"""Dowsing Rod (utility item -> Paper / Ash, mint accent): a Y-shaped stick. Stand-in source image, 1024x1024 on magenta."""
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

MINT = (95, 211, 154)
wood = gradient((N, N), (232, 226, 212), ASH, horizontal=True)
W = 210
put(mask(lambda d: (d.line([(1000, 1560), (1000, 1000)], fill=255, width=W),
                    d.line([(1000, 1060), (420, 180)], fill=255, width=W),
                    d.line([(1000, 1060), (1580, 180)], fill=255, width=W),
                    d.ellipse((1000 - W // 2, 1000 - W // 2 - 60, 1000 + W // 2, 1000 + W // 2 + 60), fill=255),
                    d.ellipse((1000 - W // 2, 1560 - W // 2, 1000 + W // 2, 1560 + W // 2), fill=255))), wood)
# Grips at the arm tips.
for x in (420, 1580):
    put(mask(lambda d, x=x: d.ellipse((x - 150, 180 - 150, x + 150, 180 + 150), fill=255)), STONE)
# A mint drop where it points.
put(mask(lambda d: (d.ellipse((850, 1700, 1150, 2000), fill=255),
                    d.polygon([(870, 1810), (1000, 1660), (1130, 1810)], fill=255)), smooth=20), MINT)

finish(art, Path(__file__).with_name("dowsing_rod_source.png"))
