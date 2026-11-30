"""Fog Lamp (xMult item -> Mult red, violet accent): an old lantern with a glow. Stand-in source image, 1024x1024 on magenta."""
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


# Handle ring.
put(mask(lambda d: (d.ellipse((680, 60, 1320, 600), fill=255), d.ellipse((830, 210, 1170, 450), fill=0))), MULT_D)
# Cap with a violet knob.
put(mask(lambda d: d.polygon([(620, 470), (1380, 470), (1620, 760), (380, 760)], fill=255)),
    gradient((N, N), (255, 120, 110), (190, 60, 52)))
put(mask(lambda d: d.ellipse((880, 380, 1120, 560), fill=255)), VIOLET)
# Glowing glass with side frame bars.
put(mask(lambda d: d.rectangle((480, 740, 1520, 1600), fill=255)), MULT_D)
put(mask(lambda d: d.rectangle((630, 760, 1370, 1580), fill=255)), gradient((N, N), IVORY, PAPER))
# Flame inside.
put(mask(lambda d: (d.ellipse((840, 1100, 1160, 1460), fill=255),
                    d.polygon([(860, 1220), (1000, 860), (1140, 1220)], fill=255)), smooth=30), MULT)
# Base.
put(mask(lambda d: d.rounded_rectangle((380, 1580, 1620, 1860), 80, fill=255)),
    gradient((N, N), (255, 120, 110), (175, 55, 48)))

finish(art, Path(__file__).with_name("fog_lamp_source.png"))
