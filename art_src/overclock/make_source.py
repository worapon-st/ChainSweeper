"""Overclock (+Mult item -> Mult red zone). A speed gauge with its needle in the red. Stand-in source, 1024x1024 on magenta."""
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
c, cy = 1000, 1250
box = (c - 1000, cy - 1000, c + 1000, cy + 1000)
# Dark rim (upper half disc plus a base).
put(lambda d: (d.pieslice(box, 180, 360, fill=255), d.rounded_rectangle((0, cy - 60, N, cy + 200), 100, fill=255)),
    gradient((N, N), ash, dark))
inner = (c - 820, cy - 820, c + 820, cy + 820)
put(lambda d: d.pieslice(inner, 180, 360, fill=255), ivory)
# Red zone on the right end of the dial.
put(lambda d: d.pieslice(inner, 285, 360, fill=255), gradient((N, N), mult_l, mult_d))
put(lambda d: d.pieslice((c - 470, cy - 470, c + 470, cy + 470), 180, 360, fill=255), ivory)
# Needle pointing into the red, and its hub.
put(lambda d: d.line([(c, cy), (c + 800 * math.cos(math.radians(-42)), cy + 800 * math.sin(math.radians(-42)))],
                     fill=255, width=210), dark)
put(lambda d: d.ellipse((c - 190, cy - 190, c + 190, cy + 190), fill=255), mult_d)

finish(art, Path(__file__).with_name("overclock_source.png"))
