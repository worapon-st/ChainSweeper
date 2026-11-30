"""Centre Stage (+Mult item -> Mult red). A spotlight beam on a floor mark. Stand-in source, 1024x1024 on magenta."""
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, str(Path(__file__).parents[1]))
from srcdraw import finish, gradient, layer  # noqa: E402

N = 2000
art = Image.new("RGBA", (N, N), (0, 0, 0, 0))


def mask(draw_fn):
    m = Image.new("L", (N, N), 0)
    draw_fn(ImageDraw.Draw(m))
    return m


def put(draw_fn, fill):
    art.alpha_composite(layer(mask(draw_fn), fill))
mult_l, mult_d, ivory, paper, ash, dark = (255, 110, 100), (178, 58, 51), (244, 241, 234), (220, 214, 200), (140, 148, 156), (51, 60, 69)
# Floor mark: a Mult red disc seen at an angle.
put(lambda d: d.ellipse((150, 1300, 2000, 2000), fill=255), gradient((N, N), mult_l, mult_d))
# Beam: an ivory cone from the lamp (top left) down onto the mark.
put(lambda d: d.polygon([(330, 760), (760, 330), (1800, 1600), (520, 1740)], fill=255),
    gradient((N, N), ivory, paper, horizontal=True))
put(lambda d: d.ellipse((520, 1460, 1820, 1860), fill=255), gradient((N, N), ivory, paper))
# Lamp: a dark can aimed at the mark, with a lit lens across its mouth.
put(lambda d: d.line([(130, 130), (520, 520)], fill=255, width=600), gradient((N, N), (94, 107, 119), dark))
put(lambda d: d.line([(330, 760), (760, 330)], fill=255, width=150), ivory)

finish(art, Path(__file__).with_name("centre_stage_source.png"))
