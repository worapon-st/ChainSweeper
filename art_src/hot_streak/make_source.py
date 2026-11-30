"""Hot Streak (xMult item -> Mult red): a flame. Stand-in source image, 1024x1024 on magenta."""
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


outer = mask(lambda d: (d.ellipse((330, 850, 1670, 1960), fill=255),
                        d.polygon([(420, 1250), (980, 40), (1580, 1250)], fill=255),
                        d.polygon([(330, 1450), (200, 560), (820, 1100)], fill=255),
                        d.polygon([(1670, 1450), (1780, 700), (1200, 1100)], fill=255)), smooth=60)
put(outer, gradient((N, N), (190, 60, 52), (255, 115, 105)))
inner = mask(lambda d: (d.ellipse((650, 1250, 1350, 1860), fill=255),
                        d.polygon([(680, 1500), (1060, 640), (1320, 1500)], fill=255)), smooth=50)
put(inner, gradient((N, N), IVORY, PAPER))

finish(art, Path(__file__).with_name("hot_streak_source.png"))
