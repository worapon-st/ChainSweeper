"""First Blood (+Mult item -> Mult red). A single big drop. Stand-in source, 1024x1024 on magenta."""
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


mult_l, mult_d, ivory = (255, 110, 100), (178, 58, 51), (244, 241, 234)
cx = 1000
drop = mask(lambda d: (d.ellipse((cx - 650, 700, cx + 650, 2000), fill=255),
                       d.polygon([(cx, 0), (cx + 590, 1080), (cx - 590, 1080)], fill=255)))
drop = drop.filter(ImageFilter.GaussianBlur(30)).point(lambda v: 255 if v > 127 else 0)
art.alpha_composite(layer(drop, gradient((N, N), mult_l, mult_d, horizontal=True)))
# Highlight.
put(lambda d: d.ellipse((cx - 420, 1150, cx - 200, 1560), fill=255), ivory)

finish(art, Path(__file__).with_name("first_blood_source.png"))
