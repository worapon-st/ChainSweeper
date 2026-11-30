"""Big Bang (xMult item -> Mult red, violet accent). A starburst explosion. Stand-in source, 1024x1024 on magenta."""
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
mult_l, mult_d, ivory, paper, violet, violet_d = (255, 110, 100), (178, 58, 51), (244, 241, 234), (220, 214, 200), (142, 107, 216), (91, 63, 158)
c = 1000


def star(points, r_out, r_in, turn=0.0):
    pts = []
    for i in range(points * 2):
        r = r_out if i % 2 == 0 else r_in
        a = math.pi * i / points + turn
        pts.append((c + r * math.sin(a), c - r * math.cos(a)))
    return pts


# Violet spikes peeking out behind (the xMult accent).
put(lambda d: d.polygon(star(8, 820, 450, math.pi / 8), fill=255), gradient((N, N), violet, violet_d))
# Main Mult red burst.
put(lambda d: d.polygon(star(8, 1000, 470), fill=255), gradient((N, N), mult_l, mult_d))
# Hot ivory core.
put(lambda d: d.polygon(star(8, 470, 280, math.pi / 8), fill=255), gradient((N, N), ivory, paper))

finish(art, Path(__file__).with_name("big_bang_source.png"))
