"""Even Keel (+Chips item -> Chip blue): a balance scale, level. Stand-in source image, 1024x1024 on magenta."""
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


metal = gradient((N, N), (200, 206, 212), STONE)
# Base and post.
put(mask(lambda d: d.polygon([(560, 1920), (1440, 1920), (1260, 1700), (740, 1700)], fill=255)), gradient((N, N), STONE, STONE_D))
put(mask(lambda d: d.rectangle((920, 380, 1080, 1720), fill=255)), metal)
# Level beam and knob.
put(mask(lambda d: d.rounded_rectangle((120, 360, 1880, 520), 70, fill=255)), metal)
put(mask(lambda d: d.ellipse((870, 200, 1130, 460), fill=255)), ASH)
# Hangers and Chip-blue pans.
for cx in (330, 1670):
    put(mask(lambda d, cx=cx: d.rectangle((cx - 70, 500, cx + 70, 1060), fill=255)), ASH)
    put(mask(lambda d, cx=cx: d.chord((cx - 320, 760, cx + 320, 1400), 0, 180, fill=255)),
        gradient((N, N), (70, 200, 255), (0, 110, 180)))

finish(art, Path(__file__).with_name("even_keel_source.png"))
