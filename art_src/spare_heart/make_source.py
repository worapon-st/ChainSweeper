"""Spare Heart (utility item -> Heart colour): a heart with a plus. Stand-in source image, 1024x1024 on magenta."""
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
put(mask(lambda d: (d.ellipse((100, 150, 980, 1030), fill=255), d.ellipse((820, 150, 1700, 1030), fill=255),
                    d.polygon([(150, 780), (1650, 780), (900, 1750)], fill=255)), smooth=40),
    gradient((N, N), HEART, (235, 65, 98)))
put(mask(lambda d: d.ellipse((300, 330, 620, 560), fill=255)), IVORY)
# Plus badge, lower right, with a dark backing.
cx, cy, a, t = 1480, 1480, 430, 170
put(mask(lambda d: (d.rounded_rectangle((cx - a - 90, cy - t - 90, cx + a + 90, cy + t + 90), 80, fill=255),
                    d.rounded_rectangle((cx - t - 90, cy - a - 90, cx + t + 90, cy + a + 90), 80, fill=255))), STONE_D)
put(mask(lambda d: (d.rectangle((cx - a, cy - t, cx + a, cy + t), fill=255),
                    d.rectangle((cx - t, cy - a, cx + t, cy + a), fill=255))), IVORY)

finish(art, Path(__file__).with_name("spare_heart_source.png"))
