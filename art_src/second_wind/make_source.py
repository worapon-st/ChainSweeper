"""Second Wind (utility item -> Ivory, heart accent): a wind swirl with a small heart. Stand-in source image, 1024x1024 on magenta."""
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

HEART = (255, 77, 109)
wind = gradient((N, N), IVORY, (170, 176, 182), horizontal=True)
W = 170
# Upper gust ending in an upward curl, lower gust ending in a downward curl.
put(mask(lambda d: (d.line([(120, 700), (1200, 700)], fill=255, width=W),
                    d.arc((950, 200, 1450, 700 + W // 2 - 10), 180, 450, fill=255, width=W),
                    d.ellipse((120 - W // 2, 700 - W // 2, 120 + W // 2, 700 + W // 2), fill=255))), wind)
put(mask(lambda d: (d.line([(320, 1130), (900, 1130)], fill=255, width=W),
                    d.arc((650, 1130 - W // 2 + 10, 1150, 1630), 270, 540, fill=255, width=W),
                    d.ellipse((320 - W // 2, 1130 - W // 2, 320 + W // 2, 1130 + W // 2), fill=255))), wind)
# Small heart riding the wind.
put(mask(lambda d: (d.ellipse((1300, 1100, 1620, 1420), fill=255), d.ellipse((1560, 1100, 1880, 1420), fill=255),
                    d.polygon([(1320, 1330), (1860, 1330), (1590, 1720)], fill=255)), smooth=30), HEART)

finish(art, Path(__file__).with_name("second_wind_source.png"))
