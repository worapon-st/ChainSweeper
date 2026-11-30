"""Pickaxe Collection (+Mult item -> Mult red). Two crossed pickaxes. Stand-in source, 1024x1024 on magenta."""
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
mult_l, mult_d, ivory, ash, dark = (255, 110, 100), (178, 58, 51), (244, 241, 234), (140, 148, 156), (51, 60, 69)


def pickaxe():
    p = Image.new("RGBA", (N, N), (0, 0, 0, 0))

    def m(fn):
        k = Image.new("L", (N, N), 0)
        fn(ImageDraw.Draw(k))
        return k
    # Handle.
    p.alpha_composite(layer(m(lambda d: d.rounded_rectangle((890, 300, 1110, 2000), 100, fill=255)),
                            gradient((N, N), ivory, ash, horizontal=True)))
    # Curved head: a thick arc band with pointed tips.
    head = m(lambda d: d.chord((380, 220, 1620, 1000), 180, 360, fill=255))
    cut = m(lambda d: d.ellipse((560, 440, 1440, 1000), fill=255))
    head.paste(0, (0, 0), cut)
    p.alpha_composite(layer(head, gradient((N, N), mult_l, mult_d)))
    p.alpha_composite(layer(m(lambda d: d.rounded_rectangle((860, 180, 1140, 480), 50, fill=255)), dark))
    return p


p = pickaxe()
art.alpha_composite(p.rotate(45, resample=Image.BICUBIC, center=(1000, 1400)))
art.alpha_composite(p.rotate(-45, resample=Image.BICUBIC, center=(1000, 1400)))

finish(art, Path(__file__).with_name("pickaxe_collection_source.png"))
