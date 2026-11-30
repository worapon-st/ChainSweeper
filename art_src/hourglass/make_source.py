"""Hourglass (utility item -> Ivory / Stone): an hourglass. Stand-in source image, 1024x1024 on magenta."""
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


glass = gradient((N, N), STONE_L, STONE, horizontal=True)
put(mask(lambda d: (d.polygon([(560, 320), (1440, 320), (1440, 580), (1070, 1000), (930, 1000), (560, 580)], fill=255),
                    d.polygon([(560, 1680), (1440, 1680), (1440, 1420), (1070, 1000), (930, 1000), (560, 1420)], fill=255)),
             smooth=50), glass)
# Sand: what's left on top, the stream, and the pile below.
put(mask(lambda d: d.polygon([(760, 730), (1240, 730), (1050, 960), (950, 960)], fill=255)), PAPER)
put(mask(lambda d: d.rectangle((935, 950, 1065, 1450), fill=255)), PAPER)
put(mask(lambda d: d.polygon([(600, 1680), (1400, 1680), (1400, 1560), (1000, 1340), (600, 1560)], fill=255), smooth=40),
    gradient((N, N), IVORY, PAPER))
# Glass gleam.
put(mask(lambda d: d.rounded_rectangle((640, 380, 760, 600), 50, fill=255)), IVORY)
# Posts and caps.
for x in (360, 1500):
    put(mask(lambda d, x=x: d.rectangle((x, 300, x + 140, 1700), fill=255)), ASH)
for y in (100, 1660):
    put(mask(lambda d, y=y: d.rounded_rectangle((260, y, 1740, y + 240), 70, fill=255)), gradient((N, N), IVORY, PAPER))

finish(art, Path(__file__).with_name("hourglass_source.png"))
