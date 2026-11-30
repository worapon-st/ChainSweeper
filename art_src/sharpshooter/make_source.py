"""Sharpshooter (+Mult item -> Mult red). A crosshair target. Stand-in source, 1024x1024 on magenta."""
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


mult_l, mult_d, ivory, paper = (255, 110, 100), (178, 58, 51), (244, 241, 234), (220, 214, 200)
c = 1000
# Ivory scope face, Mult red ring.
put(lambda d: d.ellipse((c - 850, c - 850, c + 850, c + 850), fill=255), gradient((N, N), mult_l, mult_d))
put(lambda d: d.ellipse((c - 590, c - 590, c + 590, c + 590), fill=255), gradient((N, N), ivory, paper))
# Cross hairs reaching past the ring, with a gap round the centre.
for a, b in (((c, 0), (c, c - 280)), ((c, c + 280), (c, N)), ((0, c), (c - 280, c)), ((c + 280, c), (N, c))):
    put(lambda d, a=a, b=b: d.line([a, b], fill=255, width=200), mult_d)
# Centre dot.
put(lambda d: d.ellipse((c - 140, c - 140, c + 140, c + 140), fill=255), mult_l)

finish(art, Path(__file__).with_name("sharpshooter_source.png"))
