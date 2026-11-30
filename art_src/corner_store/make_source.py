"""Corner Store (+Chips item -> Chip blue): a tiny shop front with a striped awning. Stand-in source image, 1024x1024 on magenta."""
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


# Building.
put(mask(lambda d: d.rectangle((260, 700, 1740, 1900), fill=255)), gradient((N, N), PAPER, (190, 184, 170)))
# Window and door.
put(mask(lambda d: d.rectangle((420, 1150, 940, 1580), fill=255)), STONE)
put(mask(lambda d: d.rectangle((470, 1200, 640, 1330), fill=255)), IVORY)
put(mask(lambda d: d.rectangle((1120, 1150, 1560, 1900), fill=255)), STONE_D)
# Awning: Chip blue with ivory stripes and a scalloped edge.
aw = [(250, 250), (1750, 250), (1950, 820), (50, 820)]
put(mask(lambda d: d.polygon(aw, fill=255)), gradient((N, N), (60, 195, 255), (0, 130, 210)))
for i in (1, 3):
    x0, x1 = 250 + i * 300, 250 + (i + 1) * 300
    b0, b1 = 50 + i * 380, 50 + (i + 1) * 380
    put(mask(lambda d, x0=x0, x1=x1, b0=b0, b1=b1: d.polygon([(x0, 250), (x1, 250), (b1, 820), (b0, 820)], fill=255)),
        IVORY)
for i in range(5):
    cx = 50 + i * 380 + 190
    fill = IVORY if i % 2 else CHIP_D
    put(mask(lambda d, cx=cx: d.pieslice((cx - 190, 640, cx + 190, 1000), 0, 180, fill=255)), fill)

finish(art, Path(__file__).with_name("corner_store_source.png"))
