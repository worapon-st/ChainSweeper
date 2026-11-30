"""Lucky Seven (+Mult item -> Mult red): a big slot-machine seven on a reel. Stand-in source image, 1024x1024 on magenta."""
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


# Reel plate with dark bands top and bottom.
put(mask(lambda d: d.rounded_rectangle((150, 80, 1850, 1920), 160, fill=255)), gradient((N, N), IVORY, PAPER))
put(mask(lambda d: d.rounded_rectangle((150, 80, 1850, 260), 80, fill=255)), ASH)
put(mask(lambda d: d.rounded_rectangle((150, 1740, 1850, 1920), 80, fill=255)), ASH)


def seven(d, o=0):
    d.rectangle((420 + o, 420 + o, 1620 + o, 720 + o), fill=255)
    d.polygon([(1220 + o, 720 + o), (1620 + o, 720 + o), (1060 + o, 1620 + o), (640 + o, 1620 + o)], fill=255)


put(mask(lambda d: seven(d, 90)), MULT_D)
put(mask(seven), gradient((N, N), (255, 125, 115), (225, 80, 70)))

finish(art, Path(__file__).with_name("lucky_seven_source.png"))
