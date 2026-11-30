"""Sand Sifter (Sandstorm utility item -> Sand + Ash): a round sieve with sand falling. Stand-in source image, 1024x1024 on magenta."""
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

SAND, SAND_D = (205, 170, 110), (155, 124, 66)

# Bowl side below the rim.
put(mask(lambda d: d.chord((250, 200, 1750, 1350), 0, 180, fill=255)), gradient((N, N), STONE, STONE_D))
# Rim ring and dark mesh inside.
put(mask(lambda d: d.ellipse((150, 300, 1850, 1000), fill=255)), gradient((N, N), (190, 196, 202), ASH))
put(mask(lambda d: d.ellipse((330, 420, 1670, 880), fill=255)), STONE_D)
# Heap of sand in the sieve.
put(mask(lambda d: d.ellipse((560, 470, 1440, 860), fill=255)), gradient((N, N), SAND, SAND_D))
# Sand falling through, in three staggered columns.
for cx, cy in ((700, 1480), (1000, 1600), (1300, 1480), (700, 1820), (1300, 1820), (1000, 1930)):
    put(mask(lambda d, cx=cx, cy=cy: d.ellipse((cx - 95, cy - 95, cx + 95, cy + 95), fill=255)), SAND)

finish(art, Path(__file__).with_name("sand_sifter_source.png"))
