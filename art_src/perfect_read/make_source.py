"""Perfect Read (+Mult item -> Mult red). An eye whose iris holds a check mark. Stand-in source, 1024x1024 on magenta."""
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


mult_l, mult_d, ivory, paper, dark = (255, 110, 100), (178, 58, 51), (244, 241, 234), (220, 214, 200), (51, 60, 69)
cx, cy = 1000, 1000
# Almond eye: dark lid outline, then ivory white.
eye = mask(lambda d: d.ellipse((-400, 420, 2400, 3220), fill=255))
eye2 = mask(lambda d: d.ellipse((-400, -1220, 2400, 1580), fill=255))
lid = Image.fromarray(((__import__("numpy").array(eye) > 0) & (__import__("numpy").array(eye2) > 0)).astype("uint8") * 255)
art.alpha_composite(layer(lid, dark))
inner = lid.filter(ImageFilter.MinFilter(141))
art.alpha_composite(layer(inner, gradient((N, N), ivory, paper)))
# Iris in Mult red with an ivory check mark instead of a pupil.
put(lambda d: d.ellipse((cx - 420, cy - 420, cx + 420, cy + 420), fill=255), gradient((N, N), mult_l, mult_d))
put(lambda d: d.line([(cx - 230, cy + 10), (cx - 60, cy + 190), (cx + 250, cy - 170)], fill=255, width=150,
                     joint="curve"), ivory)

finish(art, Path(__file__).with_name("perfect_read_source.png"))
