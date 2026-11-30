"""Landslide (+Chips item -> Chip blue): boulders tumbling down a slope. Stand-in source image, 1024x1024 on magenta."""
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


# Stone slope falling from the top-left to the bottom-right.
put(mask(lambda d: d.polygon([(0, 700), (2000, 1500), (2000, 1950), (0, 1950)], fill=255)),
    gradient((N, N), STONE_L, STONE_D))


def rock(cx, cy, r):
    pts = [(cx - r, cy - r * 0.2), (cx - r * 0.5, cy - r), (cx + r * 0.6, cy - r * 0.9),
           (cx + r, cy + r * 0.1), (cx + r * 0.6, cy + r), (cx - r * 0.6, cy + r * 0.9)]
    return mask(lambda d: d.polygon(pts, fill=255), smooth=r // 6)


# Three Chip-blue boulders, biggest at the bottom; slope y = 700 + 0.4 x.
for cx, cy, r in ((330, 470, 260), (1000, 820, 340), (1700, 1150, 380)):
    put(rock(cx, cy, r), gradient((N, N), (70, 200, 255), (0, 105, 170), horizontal=True))
    put(mask(lambda d, cx=cx, cy=cy, r=r: d.ellipse((cx - r * 0.55, cy - r * 0.7, cx - r * 0.05, cy - r * 0.3), fill=255)),
        IVORY)

finish(art, Path(__file__).with_name("landslide_source.png"))
